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
        /// <summary>With each one's turn. Also the lock.</summary>
        private static readonly Dictionary<string, int> _recording = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        /// <summary>How many show each one: the next can begin before the last has let go.</summary>
        private static readonly Dictionary<string, int> _watched = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static string _saved;
        private static int _savedTurn, _turns;

        /// <summary>For a match that begins: files can be made and finished in another order than the matches were.</summary>
        internal static int NextTurn()
        {
            lock (_recording)
                return ++_turns;
        }

        internal static void Record(string path, int turn)
        {
            lock (_recording)
                _recording[Full(path)] = turn;
        }

        /// <summary>Its file is closed.</summary>
        internal static void Close(string path, bool saved)
        {
            lock (_recording)
            {
                if (!_recording.TryGetValue(Full(path), out int turn))
                    return;
                _recording.Remove(Full(path));
                if (!saved || turn < _savedTurn)
                    return;
                _saved = Full(path);
                _savedTurn = turn;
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
                return _recording.ContainsKey(Full(path));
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
