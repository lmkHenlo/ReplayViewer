using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Plays one clip at any speed, both ways, at its normal pitch. It lays slices of 20 ms over each other every 10 ms.
    /// The replay's clock alone says where a slice is read, so it can't drift; a slice only moves by up to 10 ms, to join
    /// smoothly with the one before. Around a hit the clip passes at normal speed.
    /// </summary>
    internal sealed unsafe class Stretcher
    {
        internal const int Hop = 480, Slice = 2 * Hop;
        private const int Reach = 480, Half = Slice / 2, KeptAfterHit = 45 * SoundClip.Rate / 1000;
        /// <summary>
        /// At normal speed one that has begun goes on as it is until it is this far off, in samples, as small corrections of the
        /// clock are for what begins next.
        /// </summary>
        private const int Loose = SoundClip.Rate / 200;
        private static readonly float[] Window = MakeWindow();

        private SoundClip _clip;
        private bool _keepHits;
        private readonly float[] _tailLeft = new float[Hop], _tailRight = new float[Hop];
        private readonly float[] _wanted = new float[Slice / SoundClip.Coarser];
        private double _last = double.NaN;
        private int _lastWay;
        private Path _path;

        /// <summary>The clip that it plays. Null when it is free for one.</summary>
        internal SoundClip Clip => _clip;

        /// <summary>Another clip from here on.</summary>
        /// <param name="keepHits">Whether hits pass at normal speed whatever the clock does.</param>
        internal void Begin(SoundClip clip, bool keepHits)
        {
            _clip = clip;
            _keepHits = keepHits;
            _last = double.NaN;
            _path = null;
            Array.Clear(_tailLeft, 0, Hop);
            Array.Clear(_tailRight, 0, Hop);
        }

        /// <summary>Adds what is left of the last slice, which fades out in these 10 ms, and lets go of the clip.</summary>
        internal void End(float[] left, float[] right)
        {
            for (int i = 0; i < Hop; i++)
            {
                left[i] += _tailLeft[i];
                right[i] += _tailRight[i];
            }
            _clip = null;
            _path = null;
        }

        /// <summary>Adds the next 10 ms to both sides.</summary>
        /// <param name="middle">Where the clock is at the middle of the slice, in samples of the clip.</param>
        /// <param name="way">1 forward, -1 in reverse.</param>
        /// <param name="speed">Above 0.</param>
        internal void Add(float[] left, float[] right, double middle, int way, double speed)
        {
            bool kept = false;
            double latest = double.MaxValue;
            // At normal speed everything passes as it is.
            double want = _keepHits && Math.Abs(speed - 1) >= 1e-3 ? PathAt(speed).Place(middle, speed, out kept, out latest) : middle;
            double at = want;
            if (!double.IsNaN(_last) && way == _lastWay)
            {
                double next = _last + way * Hop;
                if (Math.Abs(next - want) < (speed == 1 ? Loose : 2))
                    at = next;
                else if (!kept)
                    at = BestNear(next, want, way, latest);
            }
            int start = (int)Math.Round(at) - way * Half;
            Lay(_clip.Left, _clip.Gain, left, _tailLeft, start, way);
            Lay(_clip.Right, _clip.Gain, right, _tailRight, start, way);
            _last = at;
            _lastWay = way;
        }

        private static float[] MakeWindow()
        {
            var window = new float[Slice];
            for (int i = 0; i < Slice; i++)
                window[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * (i + 0.5) / Slice));
            return window;
        }

        private static void Lay(short[] from, float gain, float[] to, float[] tail, int start, int way)
        {
            int end = start + way * (Slice - 1);
            if (Math.Min(start, end) < 0 || Math.Max(start, end) >= from.Length)
            {
                for (int i = 0; i < Hop; i++)
                    to[i] += tail[i] + Window[i] * gain * At(from, start + way * i);
                for (int i = 0; i < Hop; i++)
                    tail[i] = Window[Hop + i] * gain * At(from, start + way * (Hop + i));
                return;
            }
            fixed (short* clip = from)
            fixed (float* window = Window, rest = tail, sum = to)
            {
                short* p = clip + start;
                for (int i = 0; i < Hop; i++, p += way)
                    sum[i] += rest[i] + window[i] * (gain * *p);
                for (int i = 0; i < Hop; i++, p += way)
                    rest[i] = window[Hop + i] * (gain * *p);
            }
        }

        private static int At(short[] side, int i) => (uint)i < (uint)side.Length ? side[i] : 0;

        private static float At(float[] side, int i) => (uint)i < (uint)side.Length ? side[i] : 0;

        /// <summary>The place near the wanted one whose sound goes on best from the slice before.</summary>
        private double BestNear(double next, double want, int way, double latest)
        {
            const int By = SoundClip.Coarser, Count = Slice / By, Far = Reach / By;
            float[] coarse = _clip.Coarse;
            int goesOn = (int)Math.Round(next / By) - way * Count / 2, middle = (int)Math.Round(want / By) - way * Count / 2;
            for (int i = 0; i < Count; i++)
                _wanted[i] = At(coarse, goesOn + way * i);
            int from = -Far, to = latest < double.MaxValue ? Math.Max(from, Math.Min(Far, (int)((latest - want) / By))) : Far;
            bool inside = middle + Math.Min(0, way * Count) - Far >= 0 && middle + Math.Max(0, way * Count) + Far < coarse.Length;
            // In silence every place is as good, and the wanted one is right.
            int best = Math.Min(Math.Max(0, from), to);
            fixed (float* all = coarse, wanted = _wanted)
            {
                float most = Likeness(all, wanted, middle + best, way, inside);
                // Every second place first, then the neighbours of the best one.
                for (int round = 0; round < 2; round++)
                {
                    int first = round == 0 ? from : Math.Max(from, best - 1), last = round == 0 ? to : Math.Min(to, best + 1);
                    for (int by = first; by <= last; by += 2 - round)
                    {
                        float likeness = Likeness(all, wanted, middle + by, way, inside);
                        if (likeness <= most)
                            continue;
                        most = likeness;
                        best = by;
                    }
                }
            }
            return want + best * By;
        }

        private float Likeness(float* all, float* wanted, int start, int way, bool inside)
        {
            const int Count = Slice / SoundClip.Coarser;
            float product = 0, power = 1e-6f;
            if (inside)
            {
                float* p = all + start;
                int two = 2 * way;
                for (int i = 0; i < Count; i += 8)
                {
                    float a = p[0], b = p[two], c = p[2 * two], d = p[3 * two];
                    product += a * wanted[i] + b * wanted[i + 2] + c * wanted[i + 4] + d * wanted[i + 6];
                    power += a * a + b * b + c * c + d * d;
                    p += 4 * two;
                }
            }
            else
            {
                for (int i = 0; i < Count; i += 2)
                {
                    float a = At(_clip.Coarse, start + way * i);
                    product += a * wanted[i];
                    power += a * a;
                }
            }
            return product <= 0 ? product : product * product / power;
        }

        private Path PathAt(double speed)
        {
            if (_path == null || _path.Speed != speed)
                _path = new Path(_clip, speed);
            return _path;
        }

        /// <summary>
        /// Where in the clip to read at each moment of the replay. Every hit is exactly on its time and passes at normal
        /// speed; what that takes or leaves is made up in the calmer part before the next.
        /// </summary>
        private sealed class Path
        {
            internal readonly double Speed;
            private readonly List<double> _times = new List<double> { 0 }, _places = new List<double> { 0 };
            private readonly List<bool> _kept = new List<bool> { false };

            internal Path(SoundClip clip, double speed)
            {
                Speed = speed;
                double length = clip.Length;
                for (int k = 0; k < clip.Attacks.Length; k++)
                {
                    double hit = clip.Attacks[k], time = Last(_times), place = Last(_places);
                    double after = k + 1 < clip.Attacks.Length ? clip.Attacks[k + 1] : length;
                    double from = Math.Max(hit - Half * speed, time), start = hit - (hit - from) / speed;
                    // Too close to the hit before to give it room of its own.
                    if (start < place || from < time || (hit - from) / speed < Half * 0.5 && hit > Half)
                        continue;
                    if (from > time)
                        Add(from, start, true);
                    else
                        _kept[_kept.Count - 1] = true;
                    double keep = Math.Min(KeptAfterHit, 0.6 * (after - hit) / Math.Max(speed, 1));
                    Add(hit + keep * speed, hit + keep, false);
                }
                Add(length, length, false);
            }

            /// <param name="kept">Whether it passes at normal speed here.</param>
            /// <param name="latest">No slice may be read from after this, or a hit would sound twice.</param>
            internal double Place(double time, double speed, out bool kept, out double latest)
            {
                kept = false;
                latest = double.MaxValue;
                int last = _times.Count - 1;
                if (time < 0)
                    return time / speed;
                if (time >= _times[last])
                    return _places[last] + (time - _times[last]) / speed;
                int i = last - 1;
                while (i > 0 && _times[i] > time)
                    i--;
                kept = _kept[i];
                if (i + 2 <= last)
                    latest = _places[i + 1];
                double width = _times[i + 1] - _times[i];
                return width <= 0 ? _places[i] : _places[i] + (time - _times[i]) / width * (_places[i + 1] - _places[i]);
            }

            private void Add(double time, double place, bool kept)
            {
                _times.Add(time);
                _places.Add(place);
                _kept.Add(kept);
            }

            private static double Last(List<double> all) => all[all.Count - 1];
        }
    }
}
