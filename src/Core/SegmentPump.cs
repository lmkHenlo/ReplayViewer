using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace ReplayViewer
{
    /// <summary>
    /// Packs and writes a match's replay on a thread of its own, so that the game never waits for the disk. Calls only
    /// queue. After a failure they do nothing; <see cref="Failed"/> says why.
    /// </summary>
    internal sealed class SegmentPump : IDisposable
    {
        private const string DiskFull = "Recording stopped: the disk is full.";
        private const string Unwritable = "Recording stopped: the replay file couldn't be written.";
        private const string TooSlow = "Recording stopped: the disk is too slow.";
        /// <summary>What a replay says until it is finished, so that one left by a crash needs nothing more.</summary>
        private const string Unfinished = "the game closed";

        /// <summary>The same for the replay itself, for the list.</summary>
        private static string ReasonOf(string failed) => failed == DiskFull ? "the disk was full" : failed == TooSlow ? "the disk was too slow" : "the file couldn't be written";

        /// <summary>Four minutes of play.</summary>
        private const int MostWaiting = 120;
        private const int Spares = 4;
        private const int ClosingWait = 2000;

        private enum Task { StartHole, Segment, Picture, EndHole, Finish }

        private struct Job
        {
            internal Task Task;
            internal int Hole, Length;
            internal SegmentData Data;
            internal HoleInfo Info;
            internal ReplayInfo Description;
            internal PictureSample Picture;
        }

        // The lock is only ever held to move things in and out of the queue and the spares.
        private readonly object _lock = new object();
        private readonly Queue<Job> _jobs = new Queue<Job>();
        private readonly Stack<SegmentData> _spares = new Stack<SegmentData>();
        private readonly Action<string, Exception> _report;
        private readonly Thread _thread;
        /// <summary>No more calls are taken, and the thread ends when the queue is empty.</summary>
        private bool _closed;
        private volatile string _failed;
        private Exception _cause;
        private volatile int _waiting, _blocks;
        private volatile bool _done;
        private long _bytes;

        // The thread's own.
        private readonly HoleState _state = new HoleState();
        private readonly SegmentData _opening = new SegmentData();
        private readonly ByteWriter _packed = new ByteWriter(1 << 16);
        private Stream _stream;
        private ReplayWriter _writer;
        /// <summary>The newest description that was saved, and what else makes it partial.</summary>
        private ReplayInfo _last;
        private string _otherReason;

        /// <param name="open">Makes the empty file; called on the pump's thread.</param>
        /// <param name="report">
        /// Told once, on the pump's thread, when recording stops: the message, and the error behind it if there is one.
        /// </param>
        internal SegmentPump(Func<Stream> open, ReplayInfo info, Action<string, Exception> report = null)
        {
            _report = report;
            _thread = new Thread(() => Work(open, info)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Replay writer" };
            _thread.Start();
        }

        /// <summary>Null, or why recording stopped.</summary>
        internal string Failed => _failed;

        /// <summary>The error behind <see cref="Failed"/>, or null when there was none.</summary>
        internal Exception Cause => _failed == null ? null : _cause;

        /// <summary>The file is closed: everything is in it, or recording stopped.</summary>
        internal bool Done => _done;

        /// <summary>Segments not written yet.</summary>
        internal int Waiting => _waiting;

        /// <summary>The size of the file so far.</summary>
        internal long Bytes => Interlocked.Read(ref _bytes);

        /// <summary>Blocks written so far.</summary>
        internal int Blocks => _blocks;

        /// <summary>An empty segment, to be filled and given back by sending it.</summary>
        internal SegmentData Rent()
        {
            lock (_lock)
                if (_spares.Count > 0)
                    return _spares.Pop();
            return new SegmentData();
        }

        /// <summary>Everything passed in belongs to the pump from here on, as in the calls below.</summary>
        internal void StartHole(int hole, HoleInfo info, SegmentData state, ReplayInfo soFar) =>
            Add(new Job { Task = Task.StartHole, Hole = hole, Info = info, Data = state, Description = soFar });

        internal void Send(int hole, SegmentData data) => Add(new Job { Task = Task.Segment, Hole = hole, Data = data });

        internal void Send(int hole, PictureSample picture) => Add(new Job { Task = Task.Picture, Hole = hole, Picture = picture });

        internal void EndHole(int hole, int length, ReplayInfo soFar) =>
            Add(new Job { Task = Task.EndHole, Hole = hole, Length = length, Description = soFar });

        /// <summary>Writes the match's own description and closes the file.</summary>
        internal void Finish(ReplayInfo info) => Add(new Job { Task = Task.Finish, Description = info });

        /// <summary>
        /// Writes what waits and closes the file, waiting 2 seconds at most; a slower disk is left to finish behind the
        /// game. Without <see cref="Finish"/> the replay stays partial.
        /// </summary>
        public void Dispose() => Dispose(ClosingWait);

        /// <summary>The same, waiting this long at most.</summary>
        internal void Dispose(int milliseconds)
        {
            lock (_lock)
            {
                _closed = true;
                Monitor.PulseAll(_lock);
            }
            if (Thread.CurrentThread != _thread)
                _thread.Join(milliseconds);
        }

        private void Add(in Job job)
        {
            bool ignored;
            lock (_lock)
            {
                if (job.Task == Task.Segment && _failed == null && !_closed && _waiting >= MostWaiting)
                    Stop(TooSlow, null);
                ignored = _failed != null || _closed;
                if (!ignored)
                {
                    if (job.Task == Task.Segment)
                        _waiting++;
                    else if (job.Task == Task.Finish)
                        _closed = true;
                    _jobs.Enqueue(job);
                    Monitor.PulseAll(_lock);
                }
            }
            // Still handed out again, so that a stopped recording makes no garbage.
            if (ignored && job.Data != null)
                Recycle(job.Data);
        }

        private void Recycle(SegmentData data)
        {
            data.Clear();
            lock (_lock)
                if (_spares.Count < Spares)
                    _spares.Push(data);
        }

        /// <summary>Gives up on the file. Only the first reason counts.</summary>
        private void Stop(string message, Exception cause)
        {
            lock (_lock)
            {
                if (_failed != null)
                    return;
                _cause = cause;
                _failed = message;
                _jobs.Clear();
                _waiting = 0;
                Monitor.PulseAll(_lock);
            }
        }

        /// <summary>False when there is no more to do. <see cref="Stop"/> empties the queue, so a failure ends it too.</summary>
        private bool Next(out Job job)
        {
            lock (_lock)
            {
                while (_jobs.Count == 0 && !_closed && _failed == null)
                    Monitor.Wait(_lock);
                bool any = _jobs.Count > 0;
                job = any ? _jobs.Dequeue() : default;
                return any;
            }
        }

        // Nothing may get out of here: an exception on this thread would end the game.
        private void Work(Func<Stream> open, ReplayInfo info)
        {
            try
            {
                Open(open, info);
                while (Next(out Job job))
                    Do(job);
            }
            catch (Exception e)
            {
                bool full = e is IOException && (e.HResult == unchecked((int)0x80070070) || e.HResult == unchecked((int)0x80070027));
                Stop(full ? DiskFull : Unwritable, e);
            }

            try
            {
                _writer?.Dispose();
            }
            catch (Exception e)
            {
                Stop(Unwritable, e);
            }

            try
            {
                // In place of "the game closed". The file is opened again, as what couldn't be written may still wait in the stream.
                // The description has its place in it already, so this needs no room on the disk.
                if (_failed != null && _writer != null && _stream is FileStream file)
                    ReplayReader.SaveInfo(file.Name, Partial(_last, ReasonOf(_failed)));
            }
            catch (Exception)
            {
                // The reason before stays. The failure that matters is the one that the player is told of.
            }

            try
            {
                if (_failed != null)
                    _report?.Invoke(_failed, _cause);
            }
            catch (Exception)
            {
                // There is nowhere left to say it; Failed still holds the message.
            }
            _done = true;
        }

        private void Open(Func<Stream> open, ReplayInfo info)
        {
            _stream = open();
            string made = _stream is FileStream file && file.Length == 0 ? file.Name : null;
            try
            {
                _writer = new ReplayWriter(_stream, NotFinished(info));
            }
            catch
            {
                // The writer has closed the stream. A file with no front is no use to anyone.
                if (made != null)
                    Remove(made);
                throw;
            }
            Interlocked.Exchange(ref _bytes, _stream.Length);
        }

        private static void Remove(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception)
            {
                // The failure that matters is the one already on its way.
            }
        }

        private ReplayInfo NotFinished(ReplayInfo info)
        {
            _last = info;
            _otherReason = info.Partial ? info.PartialReason : null;
            return Partial(info, Unfinished);
        }

        private ReplayInfo Partial(ReplayInfo info, string reason)
        {
            info.PartialReason = _otherReason == null ? reason : reason + ", " + _otherReason;
            info.Partial = true;
            return info;
        }

        private void Do(in Job job)
        {
            _packed.Clear();
            switch (job.Task)
            {
                case Task.StartHole:
                    _state.Begin(job.Data);
                    job.Info.Write(_packed);
                    job.Data.Start = job.Data.End = 0;
                    SegmentCodec.Pack(job.Data, _packed);
                    Append(ChunkType.HoleStart, job.Hole);
                    AppendBursts(job);
                    AppendSounds(job);
                    _writer.SaveInfo(NotFinished(job.Description));
                    _blocks++;
                    Recycle(job.Data);
                    break;

                case Task.Segment:
                    _state.WriteOpening(_opening);
                    job.Data.Opening = _opening;
                    SegmentCodec.Pack(job.Data, _packed);
                    Append(ChunkType.Segment, job.Hole);
                    AppendBursts(job);
                    AppendSounds(job);
                    _state.Fold(job.Data);
                    _blocks++;
                    Recycle(job.Data);
                    lock (_lock)
                        if (_failed == null)
                            _waiting--;
                    break;

                case Task.Picture:
                    job.Picture.Write(_packed);
                    Append(ChunkType.Pictures, job.Hole);
                    _blocks++;
                    break;

                case Task.EndHole:
                    _packed.I32(job.Length);
                    Append(ChunkType.HoleEnd, job.Hole);
                    _writer.SaveInfo(NotFinished(job.Description));
                    _blocks++;
                    break;

                case Task.Finish:
                    // Should this fail, the one before stays, with the reason for it.
                    _writer.SaveInfo(job.Description);
                    break;
            }
        }

        private void AppendBursts(in Job job)
        {
            if (job.Data.Bursts.Count == 0)
                return;
            _packed.Clear();
            SegmentCodec.PackBursts(job.Data, _packed);
            Append(ChunkType.Bursts, job.Hole);
        }

        private void AppendSounds(in Job job)
        {
            if (!job.Data.HasSounds)
                return;
            _packed.Clear();
            SegmentCodec.PackSounds(job.Data, _packed);
            Append(ChunkType.Sounds, job.Hole);
        }

        private void Append(ChunkType type, int hole)
        {
            _writer.Append(type, hole, _packed.Buffer, _packed.Length);
            Interlocked.Exchange(ref _bytes, _stream.Position);
        }
    }
}
