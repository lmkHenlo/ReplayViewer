using System;
using System.Collections.Concurrent;
using System.Threading;

namespace ReplayViewer
{
    /// <summary>
    /// Deletes the oldest replays over the number that is kept, off the game's thread and never twice at once. What it did is
    /// said by <see cref="Look"/>, on the game's.
    /// </summary>
    internal sealed class Cleanup
    {
        private readonly ReplayLibrary _library;
        private readonly ConcurrentQueue<(string Line, bool IsProblem)> _lines = new ConcurrentQueue<(string, bool)>();
        private readonly object _lock = new object();
        /// <summary>The number to clean up to next. Null when nobody has asked.</summary>
        private int? _wanted;
        private bool _working;
        private volatile bool _stopped;

        internal Cleanup(string folder) => _library = new ReplayLibrary(folder);

        /// <summary>A replay was saved. While it is still at work for an earlier one, it goes through them once more after that.</summary>
        internal void Start(int keep)
        {
            lock (_lock)
            {
                _wanted = keep;
                if (_working || _stopped)
                    return;
                _working = true;
            }
            ThreadPool.QueueUserWorkItem(_ => Work());
        }

        /// <summary>Says what it did, one line in a frame: lowering the number can make it hundreds.</summary>
        internal void Look()
        {
            if (!_lines.TryDequeue(out (string Line, bool IsProblem) said))
                return;
            if (said.IsProblem)
                Plugin.Log?.LogWarning(said.Line);
            else
                Plugin.Log?.LogInfo(said.Line);
        }

        /// <summary>For when the game quits: it leaves it at the file it is at, and what it did is said now.</summary>
        internal void Stop()
        {
            _stopped = true;
            while (!_lines.IsEmpty)
                Look();
        }

        /// <summary>Waits until it is done; false when that takes longer than given.</summary>
        internal bool Flush(int milliseconds)
        {
            lock (_lock)
                return !_working || Monitor.Wait(_lock, milliseconds);
        }

        private void Work()
        {
            while (true)
            {
                int keep;
                lock (_lock)
                {
                    if (_wanted == null || _stopped)
                    {
                        _working = false;
                        Monitor.PulseAll(_lock);
                        return;
                    }
                    keep = _wanted.Value;
                    _wanted = null;
                }
                try
                {
                    _library.DeleteOld(keep, () => _stopped, (line, isProblem) => _lines.Enqueue((line, isProblem)));
                }
                catch (Exception e)
                {
                    _lines.Enqueue(($"Old replays couldn't be deleted to make room ({MessageTally.Causes(e)}).", true));
                }
            }
        }
    }
}
