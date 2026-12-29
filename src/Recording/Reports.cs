using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace ReplayViewer
{
    /// <summary>
    /// Writes check reports, off the game's thread. Writing one again replaces it; of versions that come faster than the
    /// disk is, only the last counts.
    /// </summary>
    internal sealed class Reports
    {
        /// <summary>Beside the replays.</summary>
        internal const string FolderName = "reports";
        /// <summary>What the names of the two reports about a replay have after its own.</summary>
        internal const string Recorded = ".txt", Watched = ".watched.txt";
        /// <summary>And what the picture beside the second one has.</summary>
        internal const string Portraits = ".portraits.png";

        private readonly string _folder;
        // Also the lock.
        private readonly Dictionary<string, Func<byte[]>> _waiting = new Dictionary<string, Func<byte[]>>();
        private bool _writing, _told;
        private volatile Exception _problem;

        internal Reports(string folder) => _folder = folder;

        internal void Write(string name, string text) => Write(name, () => Encoding.UTF8.GetBytes(text));

        /// <param name="make">Makes what is in the file, on another thread. With null there is none, also not from an earlier time.</param>
        internal void Write(string name, Func<byte[]> make)
        {
            lock (_waiting)
            {
                _waiting[name] = make;
                if (_writing)
                    return;
                _writing = true;
            }
            ThreadPool.QueueUserWorkItem(_ => WriteAll());
        }

        /// <summary>Waits until all is written; false when that takes longer than given.</summary>
        internal bool Flush(int milliseconds)
        {
            lock (_waiting)
                return !_writing || Monitor.Wait(_waiting, milliseconds);
        }

        /// <summary>Logs, once, that reports can't be written. For the game's thread.</summary>
        internal void Look()
        {
            if (_told || _problem == null)
                return;
            _told = true;
            Plugin.Log?.LogWarning($"A check report couldn't be written ({_problem.GetType().Name}: {_problem.Message}).");
        }

        private void WriteAll()
        {
            while (true)
            {
                string name = null;
                Func<byte[]> make = null;
                lock (_waiting)
                {
                    foreach (KeyValuePair<string, Func<byte[]>> one in _waiting)
                    {
                        name = one.Key;
                        make = one.Value;
                        break;
                    }
                    if (name == null)
                    {
                        _writing = false;
                        Monitor.PulseAll(_waiting);
                        return;
                    }
                    _waiting.Remove(name);
                }
                try
                {
                    byte[] file = make();
                    string path = Path.Combine(_folder, name);
                    if (file == null)
                    {
                        if (File.Exists(path))
                            File.Delete(path);
                        continue;
                    }
                    Directory.CreateDirectory(_folder);
                    File.WriteAllBytes(path, file);
                }
                catch (Exception e)
                {
                    _problem = e;
                }
            }
        }
    }
}
