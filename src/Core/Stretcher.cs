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
        private const int Reach = 480, Half = Slice / 2;
        /// <summary>A hit may be this far off its time, in samples, so that what rings after it joins in reverse.</summary>
        private const int ReachAtHit = SoundClip.Rate / 400;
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
        private bool _wasKept;

        /// <summary>The clip that it plays. Null when it is free for one.</summary>
        internal SoundClip Clip => _clip;

        /// <summary>Another clip from here on.</summary>
        /// <param name="keepHits">Whether hits pass at normal speed whatever the clock does.</param>
        internal void Begin(SoundClip clip, bool keepHits)
        {
            _clip = clip;
            _keepHits = keepHits;
            _last = double.NaN;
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
        }

        /// <summary>Adds the next 10 ms to both sides.</summary>
        /// <param name="middle">Where the clock is at the middle of the slice, in samples of the clip.</param>
        /// <param name="way">1 forward, -1 in reverse.</param>
        /// <param name="speed">Above 0.</param>
        internal void Add(float[] left, float[] right, double middle, int way, double speed)
        {
            bool kept = false;
            // Far away from the clip it's silent wherever that is, and a place has to fit into a number.
            if (_clip.Loop == 0)
                middle = Math.Min(Math.Max(middle, -SoundClip.Rate), _clip.Length + SoundClip.Rate);
            double latest = double.MaxValue;
            // At normal speed everything passes as it is.
            double want = _keepHits && Math.Abs(speed - 1) >= 1e-3 ? _clip.PathAt(speed).Place(middle, out kept, out latest) : middle;
            if (_clip.Loop > 0)
            {
                want = InLoop(want);
                // The same sound comes again a whole round later.
                _last -= Math.Round((_last - want) / _clip.Loop) * _clip.Loop;
            }
            double at = want;
            if (!double.IsNaN(_last) && way == _lastWay)
            {
                double next = _last + way * Hop;
                if (Math.Abs(next - want) < (speed == 1 ? Loose : kept && _wasKept ? 2 * ReachAtHit : 2))
                    at = next;
                else if (!kept)
                    at = BestNear(next, want, way, Reach, latest);
                // Forward it is calm where such a part begins. In reverse it begins while the hit still rings.
                else if (way < 0)
                    at = BestNear(next, want, way, ReachAtHit, double.MaxValue);
            }
            int start = (int)Math.Round(at) - way * Half;
            Lay(_clip.Left, _clip.Gain, left, _tailLeft, start, way);
            Lay(_clip.Right, _clip.Gain, right, _tailRight, start, way);
            _last = at;
            _lastWay = way;
            _wasKept = kept;
        }

        private double InLoop(double at)
        {
            double over = at - _clip.LoopFrom;
            return over < _clip.Loop ? at : _clip.LoopFrom + over % _clip.Loop;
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
        private double BestNear(double next, double want, int way, int reach, double latest)
        {
            const int By = SoundClip.Coarser, Count = Slice / By;
            int far = reach / By;
            float[] coarse = _clip.Coarse;
            int goesOn = (int)Math.Round(next / By) - way * Count / 2, middle = (int)Math.Round(want / By) - way * Count / 2;
            for (int i = 0; i < Count; i++)
                _wanted[i] = At(coarse, goesOn + way * i);
            int from = -far, to = latest < double.MaxValue ? Math.Max(from, Math.Min(far, (int)((latest - want) / By))) : far;
            bool inside = middle + Math.Min(0, way * Count) - far >= 0 && middle + Math.Max(0, way * Count) + far < coarse.Length;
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
    }
}
