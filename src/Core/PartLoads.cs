namespace ReplayViewer
{
    /// <summary>
    /// Counts the outfit parts and ball skins of a hole, which all load at the same time. They are waited for behind the
    /// loading screen, but not for ever: one that is late still comes while the replay plays.
    /// </summary>
    internal sealed class PartLoads
    {
        private int _ended;

        internal int Asked { get; private set; }
        internal int Failed { get; private set; }
        /// <summary>What hadn't ended yet when the wait did.</summary>
        internal int Late { get; private set; }

        internal bool Done => _ended == Asked;

        /// <summary>What to tell the player, or null when there is nothing to tell.</summary>
        internal string Line => Failed == 0 ? null : Failed == 1 ? "1 outfit part couldn't be loaded." : Failed + " outfit parts couldn't be loaded.";

        internal void Begin() => Asked++;

        internal void End(bool failed)
        {
            _ended++;
            if (failed)
                Failed++;
        }

        internal void StopWaiting() => Late = Asked - _ended;
    }
}
