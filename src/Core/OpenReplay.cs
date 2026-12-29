using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        /// <summary>What was asked for last, and the last of it that somebody waits for.</summary>
        private Task _last = Task.CompletedTask, _urgent = Task.CompletedTask;
        /// <summary>How much of that hasn't begun yet. What isn't urgent makes room for it.</summary>
        private int _waiting;
        /// <summary>What isn't urgent goes on for no longer than this without looking whether it is still wanted, in milliseconds.</summary>
        private const int LongestTurn = 100;

        internal OpenReplay(string path)
        {
            _path = path;
            HeldReplays.Watch(path);
        }

        /// <summary>A hole is still being unpacked, or the file opened.</summary>
        internal bool Busy => !_urgent.IsCompleted;

        // Known once the file is open.

        internal ReplayInfo Info => _reader.Info;
        internal List<HoleIndex> Holes { get; private set; }
        /// <summary>The file ends in the middle of something.</summary>
        internal bool CutOff => _cutOff;

        /// <summary>Opens the file and finds its holes.</summary>
        internal Task Open() => Urgently(() =>
        {
            _reader = ReplayReader.Open(_path);
            List<HoleIndex> holes = _reader.ReadIndex(out _cutOff);
            _pictures = PictureBook.Load(_reader, holes);
            return Holes = holes;
        });

        internal Task<HoleTimeline> Unpack(int hole) => Urgently(() =>
        {
            HoleTimeline unpacked = HoleTimeline.Load(_reader, IndexOf(hole));
            unpacked.Pictures = _pictures.Of(hole);
            return unpacked;
        });

        private HoleIndex IndexOf(int hole) => Holes.Find(h => h.Hole == hole) ?? new HoleIndex();

        /// <summary>For reading the events of a hole alone, with <see cref="ReadOn"/>.</summary>
        internal EventReading EventsOf(int hole, MemoryBudget kept) => new EventReading(_reader, IndexOf(hole), kept);

        /// <summary>
        /// Reads on for a moment, or less when something urgent is asked for: a block that has begun is the most that waits for.
        /// The result is null while there is more to read.
        /// </summary>
        internal Task<HoleEvents> ReadOn(EventReading reading) => Next(() =>
        {
            var time = Stopwatch.StartNew();
            HoleEvents read = null;
            while (read == null && !_letGo && Volatile.Read(ref _waiting) == 0 && time.ElapsedMilliseconds < LongestTurn)
                read = reading.Step();
            return read;
        });

        /// <summary>Lets go of the file: right away, or when what is being read is done.</summary>
        public void Dispose() => Urgently(() =>
        {
            _reader?.Dispose();
            if (!_letGo)
                HeldReplays.StopWatching(_path);
            _letGo = true;
            return true;
        }, TaskContinuationOptions.ExecuteSynchronously);

        private Task<T> Urgently<T>(Func<T> read, TaskContinuationOptions how = TaskContinuationOptions.None)
        {
            Interlocked.Increment(ref _waiting);
            Task<T> next = Next(() =>
            {
                Interlocked.Decrement(ref _waiting);
                return read();
            }, how);
            _urgent = next;
            return next;
        }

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
