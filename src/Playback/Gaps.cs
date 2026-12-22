using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// What can't be shown of a hole and harms little. The log and the check report get each of it once, however many
    /// players it is about.
    /// </summary>
    internal sealed class Gaps
    {
        private const string NoThing = "One object can't be shown.";

        private readonly NoticeLog _told = new NoticeLog(), _failures = new NoticeLog();
        /// <summary>States of animations, by hash, that are known to be missing. They are asked for again every frame.</summary>
        private readonly HashSet<int> _states = new HashSet<int>();
        /// <summary>Null when reports are off.</summary>
        private readonly WatchReport _report;

        internal Gaps(WatchReport report) => _report = report;

        internal void Add(string line)
        {
            if (!_told.First(line))
                return;
            Plugin.Log.LogWarning(line);
            _report?.Off(line);
        }

        internal void NoState(int state)
        {
            if (_states.Add(state))
                Add($"This version of the game has no animation state {state:x8}, so it isn't shown.");
        }

        /// <summary>One of the hole's things, or an item in hand, has failed. The screen says that too.</summary>
        internal void Failed(string key, Exception e)
        {
            string what = $"showing {ThingKey.NameOf(key)} ({MessageTally.Causes(e)})";
            if (!_failures.First(what))
                return;
            Plugin.Log.LogError($"Failed: {what}.\n{e.StackTrace}");
            _report?.Off(what);
            Notices.Show(NoThing);
        }

        /// <summary>Does something that a hole can be shown without. Whether that worked.</summary>
        internal bool Try(string what, Action step)
        {
            try
            {
                step();
                return true;
            }
            catch (Exception e)
            {
                Add($"Not working in this hole: {what} ({MessageTally.Causes(e)}).");
                return false;
            }
        }
    }
}
