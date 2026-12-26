using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ReplayViewer
{
    /// <summary>
    /// A replay that is being watched. Its file is read on a background thread, one thing at a time; what goes wrong is in
    /// the task that was asked for. All calls are for the game's thread, and none waits.
    /// </summary>
    internal sealed class OpenReplay : IDisposable
    {
        private readonly string _path;
        private ReplayReader _reader;
        private bool _cutOff, _letGo;
        private PictureBook _pictures;
        /// <summary>What was asked for last.</summary>
        private Task _last = Task.CompletedTask;

        internal OpenReplay(string path)
        {
            _path = path;
            HeldReplays.Watch(path);
        }

        /// <summary>Something is still being read.</summary>
        internal bool Busy => !_last.IsCompleted;

        // Known once the file is open.

        internal ReplayInfo Info => _reader.Info;
        internal List<HoleIndex> Holes { get; private set; }
        /// <summary>The file ends in the middle of something.</summary>
        internal bool CutOff => _cutOff;

        /// <summary>Opens the file and finds its holes.</summary>
        internal Task Open() => Next(() =>
        {
            _reader = ReplayReader.Open(_path);
            List<HoleIndex> holes = _reader.ReadIndex(out _cutOff);
            _pictures = PictureBook.Load(_reader, holes);
            return Holes = holes;
        });

        internal Task<HoleTimeline> Unpack(int hole) => Next(() =>
        {
            HoleTimeline unpacked = HoleTimeline.Load(_reader, Holes.Find(h => h.Hole == hole) ?? new HoleIndex());
            unpacked.Pictures = _pictures.Of(hole);
            return unpacked;
        });

        /// <summary>Lets go of the file: right away, or when what is being read is done.</summary>
        public void Dispose() => Next(() =>
        {
            _reader?.Dispose();
            if (!_letGo)
                HeldReplays.StopWatching(_path);
            _letGo = true;
            return true;
        }, TaskContinuationOptions.ExecuteSynchronously);

        private Task<T> Next<T>(Func<T> read, TaskContinuationOptions how = TaskContinuationOptions.None)
        {
            Task<T> next = _last.ContinueWith(before =>
            {
                // Looked at, or an error nobody waits for any more would be reported as unnoticed.
                _ = before.Exception;
                return read();
            }, CancellationToken.None, how, TaskScheduler.Default);
            _last = next;
            return next;
        }
    }
}
