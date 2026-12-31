using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Where in the clip to read at each moment of the replay. Every hit is exactly on its time and passes at normal
    /// speed; what that takes or leaves is made up in the calmer part before the next.
    /// </summary>
    internal sealed class SoundPath
    {
        private const int Half = Stretcher.Slice / 2, KeptAfterHit = 45 * SoundClip.Rate / 1000;

        internal readonly double Speed;
        private readonly List<double> _times = new List<double> { 0 }, _places = new List<double> { 0 };
        private readonly List<bool> _kept = new List<bool> { false };

        internal SoundPath(SoundClip clip, double speed)
        {
            Speed = speed;
            double length = clip.Length;
            for (int k = 0; k < clip.Attacks.Length; k++)
            {
                double hit = clip.Attacks[k], time = Last(_times), place = Last(_places);
                double after = k + 1 < clip.Attacks.Length ? clip.Attacks[k + 1] : length;
                double from = hit - Half * speed, start = hit - Half;
                if (from <= 0 && _times.Count == 1)
                    // In front of a clip there is as much silence as it takes.
                    (_times[0], _places[0], _kept[0], time) = (from, start, true, from);
                else if (from < time)
                    (from, start) = (time, hit - (hit - time) / speed);
                // Too close to the hit before to give it room of its own.
                if (start < place || (hit - from) / speed < Half * 0.5)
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
        internal double Place(double time, out bool kept, out double latest)
        {
            kept = false;
            latest = double.MaxValue;
            int last = _times.Count - 1;
            if (time < _times[0])
            {
                latest = _places[0];
                return latest + (time - _times[0]) / Speed;
            }
            if (time >= _times[last])
                return _places[last] + (time - _times[last]) / Speed;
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
