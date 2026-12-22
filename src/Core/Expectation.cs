using System;

namespace ReplayViewer
{
    /// <summary>
    /// What packing and unpacking both know of a list's tracks so far, and what they expect next. They must agree to
    /// the last bit, also between one runtime and another, so this is whole numbers only.
    /// </summary>
    internal sealed class Expectation
    {
        private readonly int _values;
        private int[] _last, _change;
        private int[] _times = new int[16], _gaps = new int[16];
        private int _row, _gap, _gapBefore;

        internal Expectation(int values)
        {
            _values = values;
            _last = new int[_times.Length * values];
            _change = new int[_last.Length];
        }

        internal void AddTrack(int track, int time)
        {
            if (track == _times.Length)
            {
                int length = MemoryBudget.Bigger(track);
                Array.Resize(ref _times, length);
                Array.Resize(ref _gaps, length);
                Array.Resize(ref _last, length * _values);
                Array.Resize(ref _change, length * _values);
            }
            _times[track] = time;
            _gaps[track] = 0;
            Array.Clear(_last, track * _values, _values);
            Array.Clear(_change, track * _values, _values);
        }

        internal void MoveTo(int track, int time)
        {
            _row = track * _values;
            _gap = time - _times[track];
            _gapBefore = _gaps[track];
            _times[track] = time;
            _gaps[track] = _gap;
        }

        internal long Next(int value, bool moving)
        {
            long last = _last[_row + value];
            // After a rest it may move in any way, and what has gone back to 0 mostly stays there.
            if (!moving || last == 0 || _gap <= 0 || _gapBefore <= 0 || _gap > 2L * _gapBefore)
                return last;
            return last + (long)_change[_row + value] * _gap / _gapBefore;
        }

        internal void Keep(int value, int now)
        {
            _change[_row + value] = unchecked(now - _last[_row + value]);
            _last[_row + value] = now;
        }
    }
}
