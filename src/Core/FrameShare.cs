using System;

namespace ReplayViewer
{
    /// <summary>
    /// Spreads work over the frames, so that each of many things has its turn so many times a second and no frame does much
    /// more than another. The things are a ring; each frame takes the next stretch of it.
    /// </summary>
    internal sealed class FrameShare
    {
        private readonly int _perSecond;
        private int _at;
        /// <summary>What is left of a turn. Whole ones that a long frame had no room for aren't made up for.</summary>
        private double _rest;

        internal FrameShare(int perSecond) => _perSecond = perSecond;

        /// <summary>
        /// Whose turn it is in this frame: so many from the first on, beginning again at the end of the list. Never more
        /// than there are, however long the frame was. The list may be another length every time.
        /// </summary>
        /// <param name="seconds">The time since the last frame.</param>
        internal (int First, int Count) Next(int total, float seconds)
        {
            if (total <= 0)
            {
                _at = 0;
                _rest = 0;
                return default;
            }
            if (seconds > 0)
                _rest += (double)total * _perSecond * seconds;
            double due = Math.Floor(_rest);
            _rest -= due;
            var count = (int)Math.Min(due, total);
            int first = _at < total ? _at : 0;
            _at = (first + count) % total;
            return (first, count);
        }
    }
}
