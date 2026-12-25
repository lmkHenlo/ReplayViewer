namespace ReplayViewer
{
    /// <summary>When a player's picture is looked at in a hole. Only one is at a time, so those who have none yet come first.</summary>
    internal sealed class PictureTurn
    {
        /// <summary>Whoever still has the game's own picture after this many looks is only looked at now and then.</summary>
        internal const int SoonLooks = 10;
        internal const int Rarely = 15 * Ticks.PerSecond;

        private int _looks, _due;

        /// <summary>A picture of theirs was saved in an earlier hole.</summary>
        internal bool Known;
        /// <summary>Their own one was read in this hole.</summary>
        internal bool Read;
        /// <summary>The file says which one they have in this hole.</summary>
        internal bool Saved;

        /// <summary>They have none yet, and one may well come soon.</summary>
        private bool IsMissing => !Known && _looks < SoonLooks;

        internal bool IsDue(int now) => !Read && now >= _due;

        internal bool IsBefore(PictureTurn other) => other == null || (IsMissing != other.IsMissing ? IsMissing : _looks < other._looks);

        internal void Looked(int now)
        {
            if (++_looks >= SoonLooks)
                _due = now + Rarely;
        }
    }
}
