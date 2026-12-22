using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>Remembers what was said already, so that fifty missing hover boards make one line.</summary>
    internal sealed class NoticeLog
    {
        /// <summary>More than any real replay has to say. A file can be made to have no end of it.</summary>
        internal const int Most = 50;

        private readonly HashSet<string> _said = new HashSet<string>();

        /// <summary>Whether this is to be said: it is new, and there wasn't too much already.</summary>
        internal bool First(string key) => _said.Count < Most && _said.Add(key);
    }
}
