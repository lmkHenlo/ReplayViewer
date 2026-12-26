using System;
using System.Collections.Generic;
using System.IO;

namespace ReplayViewer
{
    /// <summary>
    /// The replays that this game is recording or showing, and the one it saved last. The system's own locks don't tell those
    /// apart, and let a file be deleted while it is watched. For any thread.
    /// </summary>
    internal static class HeldReplays
    {
        // Also the lock.
        private static readonly HashSet<string> _recording = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>How many show each one: the next can begin before the last has let go.</summary>
        private static readonly Dictionary<string, int> _watched = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static string _saved;

        internal static void Record(string path)
        {
            lock (_recording)
                _recording.Add(Full(path));
        }

        /// <summary>Its file is closed.</summary>
        internal static void Close(string path, bool saved)
        {
            lock (_recording)
            {
                _recording.Remove(Full(path));
                if (saved)
                    _saved = Full(path);
            }
        }

        internal static void Watch(string path)
        {
            lock (_recording)
                _watched[Full(path)] = Watching(path) + 1;
        }

        internal static void StopWatching(string path)
        {
            lock (_recording)
                if (Watching(path) > 1)
                    _watched[Full(path)] = Watching(path) - 1;
                else
                    _watched.Remove(Full(path));
        }

        internal static bool IsRecorded(string path)
        {
            lock (_recording)
                return _recording.Contains(Full(path));
        }

        internal static bool IsWatched(string path)
        {
            lock (_recording)
                return Watching(path) > 0;
        }

        /// <summary>Whether it is the newest there is, whatever its date says: the computer's clock can be wrong.</summary>
        internal static bool IsSavedLast(string path)
        {
            lock (_recording)
                return string.Equals(_saved, Full(path), StringComparison.OrdinalIgnoreCase);
        }

        private static int Watching(string path) => _watched.TryGetValue(Full(path), out int count) ? count : 0;

        /// <summary>One file, one text.</summary>
        private static string Full(string path)
        {
            try
            {
                return Path.GetFullPath(path);
            }
            catch (Exception)
            {
                // There is no such file, then.
                return path ?? "";
            }
        }
    }
}
