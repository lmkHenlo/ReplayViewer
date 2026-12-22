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
        /// <summary>More than any real replay has. A file can be made to have no end of them.</summary>
        private const int Most = 50;

        private readonly HashSet<string> _told = new HashSet<string>();
        /// <summary>Null when reports are off.</summary>
        private readonly WatchReport _report;

        internal Gaps(WatchReport report) => _report = report;

        internal void Add(string line)
        {
            if (_told.Count == Most || !_told.Add(line))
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
