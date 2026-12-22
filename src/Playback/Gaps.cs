using System;

namespace ReplayViewer
{
    /// <summary>
    /// What can't be shown of a hole and harms little. The log and the check report get each of it once, however many
    /// players it is about.
    /// </summary>
    internal sealed class Gaps
    {
        private readonly NoticeLog _told = new NoticeLog();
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

        /// <summary>Does something that a hole can be shown without.</summary>
        internal void Try(string what, Action step)
        {
            try
            {
                step();
            }
            catch (Exception e)
            {
                Add($"Not working in this hole: {what} ({MessageTally.Causes(e)}).");
            }
        }
    }
}
