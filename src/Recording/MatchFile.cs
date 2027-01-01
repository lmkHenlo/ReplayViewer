using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// One match's replay while it is written: its file, its description, and what the log and the report say about it.
    /// All calls are for the game's thread and none waits for the disk, except <see cref="Close"/>.
    /// </summary>
    internal sealed class MatchFile
    {
        internal readonly string Folder;
        internal readonly MatchDescription Description;
        /// <summary>Null when reports are off.</summary>
        internal readonly MatchReport Report;
        /// <summary>What starting the writing thread took, by the <see cref="Stopwatch"/>.</summary>
        internal readonly long ThreadCost;

        private readonly Reports _reports;
        private readonly SegmentPump _pump;
        /// <summary>Holes that ended, until their last block is written.</summary>
        private readonly Queue<(HoleStats Stats, int Blocks)> _ended = new Queue<(HoleStats, int)>();
        private int _hole = -1, _blocks;
        private long _bytes = ReplayLimits.FrontSize;
        private bool _finished, _told, _toldList;
        private string _partial;
        private volatile string _name;
        private volatile Exception _listProblem;

        /// <param name="reports">Where the match's report goes, or null for none.</param>
        /// <param name="open">Makes something else to write to than a new file in the folder.</param>
        internal MatchFile(string folder, MatchDescription description, Reports reports, Func<Stream> open = null)
        {
            Folder = folder;
            Description = description;
            _reports = reports;
            Report = reports == null ? null : new MatchReport();
            string wanted = ReplayNames.For(description.StartedUtc.ToLocalTime(), description.Course);
            ReplayInfo info = description.Make();
            int turn = HeldReplays.NextTurn();
            long from = Stopwatch.GetTimestamp();
            _pump = new SegmentPump(open ?? (() => Open(wanted, info.StartedUtc, turn)), info);
            ThreadCost = Stopwatch.GetTimestamp() - from;
        }

        /// <summary>
        /// Goes through a short made-up match once for nothing, in memory: all the code is compiled then, the writing
        /// thread's too, which would hold up a first frame that needs some of the same. Makes no file and says nothing.
        /// It touches nothing of the game's.
        /// </summary>
        internal static MatchFile Practise()
        {
            var description = new MatchDescription { StartedUtc = DateTime.UtcNow };
            description.Met(0, "", true);
            var file = new MatchFile("", description, new Reports(""), () => new MemoryStream());
            // Something to take out, so that the search for it is compiled as well.
            file.Report.Note("0123456789abcdef");
            var hole = new HoleInfo();
            hole.Players.Add(new PlayerRecord());
            SegmentData state = OneOfEach(), data = OneOfEach();
            var stats = new HoleStats(hole.Number);
            stats.Count(data);
            stats.Line(0);
            file.StartHole(hole, state);
            file.Send(data);
            new PictureNumbers().Learn(1, SmallPicture.Pack(new byte[SmallPicture.FullBytes]), out PictureSample picture);
            file.Send(picture);
            file.EndHole(stats);
            file.Finish(null);
            return file;
        }

        /// <summary>A sample of every kind, so that the code for each is run.</summary>
        private static SegmentData OneOfEach()
        {
            var data = new SegmentData();
            data.Entities.Add(new EntitySample { Id = 1, Here = true, Key = "" });
            data.Poses.Add(new PoseSample { Id = 1, R = Quaternion.identity });
            data.Anims.Add(new AnimSample { Id = 1 });
            data.Numbers.Add(new NumberSample { Id = 1 });
            data.Steps.Add(new StepSample { Id = 1, Text = "" });
            data.Nodes.Add(new NodeSample { Id = 1, R = Quaternion.identity });
            data.Shaders.Add(new ShaderSample { Id = 1 });
            data.Lines.Add(new LineSample { Id = 1 });
            data.Calls.Add(new CallSample { Id = 1 });
            data.Camera.Add(new CameraSample { R = Quaternion.identity });
            data.Screen.Add(new ScreenSample());
            data.Events.Add(new MatchEvent { Text = "" });
            data.Bursts.Add(new BurstSample { Key = "", R = Quaternion.identity });
            data.Sounds.Add(new SoundSample { Id = 1, Key = "" });
            data.SoundPlaces.Add(new SoundPlaceSample { Id = 1 });
            data.SoundValues.Add(new SoundValueSample { Id = 1 });
            data.SoundNames.Add(new SoundNameSample { Key = "" });
            return data;
        }

        /// <summary>The file's name, once there is a file.</summary>
        internal string Name => _name;

        internal bool Failed => _pump.Failed != null;

        /// <summary>Recording itself failed in this match.</summary>
        internal bool IsBroken;

        /// <summary>Everything is in the file, and it is closed.</summary>
        internal bool IsSaved { get; private set; }

        internal SegmentData Rent() => _pump.Rent();

        /// <summary>What is passed in belongs to the writing thread from here on, as in <see cref="Send"/>.</summary>
        internal void StartHole(HoleInfo info, SegmentData state)
        {
            Description.StartHole(info);
            _hole++;
            _blocks++;
            _pump.StartHole(_hole, info, state, Description.Make());
        }

        internal void Send(SegmentData data)
        {
            _blocks++;
            _pump.Send(_hole, data);
        }

        internal void Send(PictureSample picture)
        {
            _blocks++;
            _pump.Send(_hole, picture);
        }

        internal void EndHole(HoleStats stats)
        {
            Description.EndHole(stats.Length);
            _blocks++;
            _pump.EndHole(_hole, stats.Length, Description.Make());
            _ended.Enqueue((stats, _blocks));
        }

        /// <param name="partial">Why the replay isn't whole, or null.</param>
        internal void Finish(string partial)
        {
            _partial = Description.WhyPartial(partial);
            _finished = true;
            _pump.Finish(Description.Make(partial));
        }

        /// <summary>
        /// Says what has been written since the last time, or that recording stopped. False once there is nothing more to
        /// say. Called every frame.
        /// </summary>
        /// <param name="onFail">Is told, once, why recording stopped.</param>
        internal bool Look(Action<string> onFail = null)
        {
            if (_told)
                return false;
            if (_listProblem != null && !_toldList)
            {
                _toldList = true;
                Say(LogLevel.Warning, $"{_name} couldn't be added to {RecordedHere.FileName}, so it is never deleted to make room ({What(_listProblem)}).");
            }
            // Done first: what was written before it is there to be seen.
            bool done = _pump.Done;
            if (_pump.Failed != null)
            {
                LetGo();
                string cause = _pump.Cause == null ? "" : $" ({What(_pump.Cause)})";
                End(LogLevel.Error, _pump.Failed + cause);
                onFail?.Invoke(_pump.Failed);
                return false;
            }
            while (_ended.Count > 0 && _pump.Blocks >= _ended.Peek().Blocks)
            {
                HoleStats stats = _ended.Dequeue().Stats;
                long bytes = _pump.Bytes;
                string line = stats.Line(bytes - _bytes);
                _bytes = bytes;
                Plugin.Log?.LogInfo(line);
                Report?.Hole(line, stats);
                WriteReport();
            }
            if (!_finished || !done)
                return true;
            IsSaved = true;
            LetGo();
            End(LogLevel.Info, Saved());
            return false;
        }

        /// <summary>For when the game quits: writes what waits, for this long at most, and says how it went.</summary>
        internal void Close(int milliseconds = 2000)
        {
            _pump.Dispose(milliseconds);
            Look();
        }

        private void LetGo()
        {
            if (_name != null)
                HeldReplays.Close(Path.Combine(Folder, _name), IsSaved);
        }

        private enum LogLevel { Info, Warning, Error }

        private void End(LogLevel level, string line)
        {
            _told = true;
            Say(level, line);
            Report?.End(line);
            WriteReport();
        }

        private static void Say(LogLevel level, string line)
        {
            switch (level)
            {
                case LogLevel.Info: Plugin.Log?.LogInfo(line); break;
                case LogLevel.Warning: Plugin.Log?.LogWarning(line); break;
                default: Plugin.Log?.LogError(line); break;
            }
        }

        private string Saved()
        {
            ReplayInfo info = Description.Make();
            return (_partial == null ? "Replay saved: " : "Partial replay saved: ")
                   + $"{_name}, {HoleStats.Many(info.Holes.Count, "hole")}, {HoleStats.Clock(info.Seconds * Ticks.PerSecond)}, {HoleStats.Size(_pump.Bytes)}"
                   + (_partial == null ? "." : $" ({_partial}).");
        }

        private void WriteReport()
        {
            if (Report != null && _name != null)
                _reports.Write(_name + Reports.Recorded, Report.Text(Description));
        }

        private static string What(Exception e) => $"{e.GetType().Name}: {e.Message}";

        // On the writing thread.
        private Stream Open(string wanted, DateTime startedUtc, int turn)
        {
            FileStream stream = ReplayNames.Create(Folder, wanted, out string name);
            HeldReplays.Record(Path.Combine(Folder, name), turn);
            _name = name;
            try
            {
                File.AppendAllText(Path.Combine(Folder, RecordedHere.FileName), RecordedHere.Line(name, startedUtc) + Environment.NewLine);
            }
            catch (Exception e)
            {
                _listProblem = e;
            }
            return stream;
        }
    }
}
