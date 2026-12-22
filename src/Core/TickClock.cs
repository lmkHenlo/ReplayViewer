namespace ReplayViewer
{
    /// <summary>
    /// Says which frames save: so many a second, evenly. After a long frame it goes on from there instead of catching up.
    /// </summary>
    internal struct TickClock
    {
        /// <summary>
        /// A frame may be a tick up to a quarter of the time between ticks early. Without that, a game that runs as fast
        /// as the ticks would miss one whenever a frame came a little sooner than the last.
        /// </summary>
        private const int Early = Ticks.PerSecond / 4;

        private readonly int _perSecond;
        /// <summary>When the next one is due, in ticks times <see cref="_perSecond"/>, so that a third of a tick isn't lost each time.</summary>
        private long _due;

        internal TickClock(int perSecond)
        {
            _perSecond = perSecond;
            _due = 0;
        }

        /// <summary>Asked once a frame with the hole's time; the first frame counts.</summary>
        internal bool Step(int now)
        {
            long at = (long)now * _perSecond;
            if (at < _due - Early)
                return false;
            _due += Ticks.PerSecond;
            if (_due <= at)
                _due = at + Ticks.PerSecond;
            return true;
        }
    }
}
