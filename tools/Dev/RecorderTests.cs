using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace ReplayViewer.Dev
{
    internal static partial class Tests
    {
        private static void RecorderTests()
        {
            GateChecks();
            PhaseChecks();
            WaitChecks();
            IdChecks();
            PumpChecks();
        }

        // SampleGate

        private const int Fps = 144;

        private sealed class Gated
        {
            /// <summary>What was saved, by time: a later sample of the same time counts.</summary>
            internal readonly SortedDictionary<int, (Vector3 P, Mark Mark)> Saved = new SortedDictionary<int, (Vector3, Mark)>();
            internal readonly List<(int Time, Vector3 P)> Frames = new List<(int, Vector3)>();
            internal bool HasFrameBefore;
            internal double WorstErrorWhileResting;
            internal List<Mark> Marks => Saved.Values.Select(s => s.Mark).ToList();
            internal double PerSecond => Saved.Count / Ticks.ToSeconds(Frames[Frames.Count - 1].Time);
        }

        /// <summary>Feeds a gate frame by frame, at 30 ticks a second, and keeps what it asks to have saved.</summary>
        private static Gated Film(double seconds, Func<double, Vector3> place, Func<double, Quaternion> turn = null) =>
            Film(Enumerable.Range(0, (int)Math.Round(seconds * Fps) + 1).Select(i => i / (double)Fps), place, turn);

        private static Gated Film(IEnumerable<double> frames, Func<double, Vector3> place, Func<double, Quaternion> turn = null)
        {
            var gate = new SampleGate();
            var film = new Gated();
            int ticks = -1;
            foreach (double t in frames)
            {
                bool tick = (int)(t * 30 + 1e-6) != ticks;
                ticks = (int)(t * 30 + 1e-6);
                Vector3 p = place(t);
                int time = Ticks.From(t);
                film.Frames.Add((time, p));
                if (!gate.Step(time, p, turn?.Invoke(t) ?? Quaternion.identity, tick, out bool previous, out Mark before, out Mark mark))
                    continue;
                if (previous)
                    film.Saved[gate.PreviousTime] = (gate.PreviousP, before);
                film.Saved[time] = (p, mark);
            }
            return film;
        }

        /// <summary>Two seconds of frames that come up to a third early or late.</summary>
        private static List<double> Uneven(int perSecond, int seed)
        {
            var random = new System.Random(seed);
            var frames = new List<double>();
            for (double t = 0; t <= 2; t += (1 + (random.NextDouble() - .5) * .66) / perSecond)
                frames.Add(t);
            return frames;
        }

        /// <summary>A 70 m/s shot that bounces once, at one second: the corners, and whether there is one there and no other.</summary>
        private static (bool Right, string Corners) Shot(int perSecond, int seed)
        {
            const double at = 1.0013;
            var into = new Vector3(42, -56, 0);
            var off = new Vector3(35, 35, 0);
            Gated film = Film(Uneven(perSecond, seed), t => t <= at ? into * (float)t : into * (float)at + off * (float)(t - at));
            List<int> corners = film.Saved.Where(s => s.Value.Mark == Mark.Corner).Select(s => s.Key).ToList();
            return (corners.Count == 1 && Math.Abs(corners[0] - Ticks.From(at)) <= 2 * Ticks.PerSecond / perSecond, string.Join(" ", corners.Take(8)));
        }

        private static Gated Bounce(float speed, double at = 100.5 / Fps)
        {
            var into = new Vector3(speed * .6f, -speed * .8f, 0);
            var off = new Vector3(speed * .5f, speed * .5f, 0);
            Gated film = Film(2, t => t <= at ? into * (float)t : into * (float)at + off * (float)(t - at));
            int last = Ticks.From(Math.Floor(at * Fps) / Fps);
            film.HasFrameBefore = film.Saved.TryGetValue(last, out var saved) && saved.Mark == Mark.Corner;
            return film;
        }

        private static Gated RestThenMove(double restSeconds, float speed = 5)
        {
            var start = new Vector3(10, 2, 3);
            Gated film = Film(restSeconds + 1, t => start + new Vector3((float)Math.Max(0, t - restSeconds) * speed, 0, 0));
            foreach ((int time, Vector3 p) in film.Frames.Where(f => f.Time <= Ticks.From(restSeconds)))
                film.WorstErrorWhileResting = Math.Max(film.WorstErrorWhileResting, Vector3.Distance(p, Between(film, time)));
            return film;
        }

        private static Vector3 Between(Gated film, int time)
        {
            KeyValuePair<int, (Vector3 P, Mark Mark)> before = film.Saved.Last(s => s.Key <= time);
            KeyValuePair<int, (Vector3 P, Mark Mark)> after = film.Saved.FirstOrDefault(s => s.Key >= time);
            if (after.Key <= before.Key)
                return before.Value.P;
            float t = (time - before.Key) / (float)(after.Key - before.Key);
            return before.Value.P + (after.Value.P - before.Value.P) * t;
        }

        private static Gated Teleport(float metres)
        {
            return Film(1, t => new Vector3((float)t * 5 + (t >= 1 ? metres : 0), 0, 0));
        }

        private static void GateChecks()
        {
            Check(Bounce(speed: 30).Marks.Count(m => m == Mark.Corner) == 1 && Bounce(30).HasFrameBefore, "a bounce between ticks is saved exactly");
            Check(Bounce(30).PerSecond <= 34, "and costs few extra samples");
            Check(Bounce(30, 100.0 / Fps).Marks.Count(m => m == Mark.Corner) == 1, "a bounce right on a frame is one corner");
            Check(RestThenMove(restSeconds: 3).WorstErrorWhileResting == 0, "nothing drifts before it starts moving");
            Check(RestThenMove(3, 1).WorstErrorWhileResting == 0, "nor before it starts slowly");
            Check(RestThenMove(3, 1).Marks.All(m => m == Mark.None), "a slow start is no corner");
            Check(RestThenMove(3, 0).Saved.Count == 1, "what never moves is saved once");
            Gated turner = Film(4, t => new Vector3((float)Math.Max(0, t - 3), 0, 0), t => new Quaternion(0, (float)Math.Sin(t), 0, (float)Math.Cos(t)));
            Check(turner.Frames.Where(f => f.Time <= Ticks.From(3)).All(f => Between(turner, f.Time).x == 0),
                "nothing drifts before what turns on the spot walks off");
            Check(Teleport(metres: 12).Marks.Last() == Mark.Jump, "a teleport is marked");
            Gated jump = Teleport(12);
            Check(jump.Saved.ContainsKey(jump.Frames[jump.Frames.Count - 2].Time) && jump.Marks.Count(m => m != Mark.None) == 1,
                "the frame before a teleport is saved unmarked");
            Gated landed = Film(2, t => new Vector3(t >= 1 ? 40 : 0, 0, 0));
            Check(landed.Marks.Count(m => m == Mark.Jump) == 1 && landed.Marks.All(m => m != Mark.Corner), "landing from a teleport is no corner");

            Gated spun = Film(1, t => Vector3.zero, t => new Quaternion(0, (float)Math.Sin(t * 40), 0, (float)Math.Cos(t * 40)));
            Check(spun.Saved.Count >= 29 && spun.Saved.Count <= 31, $"turning alone is saved on ticks only, not {spun.Saved.Count} times");

            Gated fast = Film(Enumerable.Range(0, 61).Select(i => i / 30.0), t => new Vector3((float)t * 90, 0, 0));
            Check(fast.Marks.All(m => m == Mark.None), $"a ball at 90 m/s seen 30 times a second never jumps: {fast.Marks.Count(m => m != Mark.None)} marks");
            Check(fast.PerSecond > 29 && fast.PerSecond < 32, $"and is saved 30 times a second, not {fast.PerSecond:F1}");
            // Away and back again, or on to somewhere else, on the very next frame.
            foreach (Vector3 second in new[] { new Vector3(12, 0, 12), Vector3.zero, new Vector3(200, 0, 0) })
            {
                double one = 144 / (double)Fps, two = 145 / (double)Fps;
                Gated twice = Film(2, t => (t < one ? Vector3.zero : t < two ? new Vector3(12, 0, 0) : second) + new Vector3(0, 0, (float)t * 5));
                Check(new[] { one, two }.All(t => twice.Saved.TryGetValue(Ticks.From(t), out var s) && s.Mark == Mark.Jump)
                      && twice.Marks.Count(m => m != Mark.None) == 2, $"two teleports in two frames are two jumps and no more, to {second.x}, {second.z}");
            }
            foreach (int perSecond in new[] { 360, 500 })
                for (int seed = 1; seed <= 10; seed++)
                {
                    (bool right, string corners) = Shot(perSecond, seed);
                    Check(right, $"a 70 m/s shot at {perSecond} frames has one corner, at its bounce (run {seed}): {corners}");
                }

            var gate = new SampleGate();
            Quaternion still = Quaternion.identity;
            Check(gate.Step(100, Vector3.zero, still, false, out bool previous, out _, out Mark mark) && !previous && mark == Mark.None,
                "the first place is always saved");
            Check(!gate.Step(200, new Vector3(.0005f, 0, 0), still, true, out _, out _, out _), "less than a millimetre isn't a move");
            Check(gate.Step(300, new Vector3(.0015f, 0, 0), still, true, out _, out _, out _), "over a millimetre is, on a tick");
            Check(!gate.Step(300, new Vector3(9, 0, 0), still, true, out previous, out _, out _) && !previous, "a second call at one time saves nothing");
            Check(!gate.Step(250, new Vector3(9, 0, 0), still, true, out previous, out _, out _) && !previous, "nor does a time that goes back");
            Check(!gate.Step(400, new Vector3(float.NaN, 0, 0), still, true, out _, out _, out _), "a place that is no number isn't saved");
            Check(gate.Step(500, new Vector3(.01f, 0, 0), still, true, out _, out _, out _), "and saving goes on after it");
        }

        // MatchPhase

        /// <summary>
        /// Steps through a match, one word a frame. "next" is a scene change, "menu" an announced exit, "drop" a lost
        /// connection, "last" the end of the course's last hole, "loading" a new scene whose objects aren't there yet.
        /// </summary>
        private static (string Signals, string Partial) Walk(string words, MatchPhase phase = null, int firstHole = 0)
        {
            phase ??= new MatchPhase();
            var signals = new List<string>();
            int hole = firstHole, state = 0;
            foreach (string word in words.Split(' '))
            {
                var now = new MatchInputs { InCourse = true, Connected = true, CourseHole = hole };
                switch (word)
                {
                    case "overview": state = MatchPhase.HoleOverview; break;
                    case "teeoff": state = MatchPhase.TeeOff; break;
                    case "playing": state = MatchPhase.Ongoing; break;
                    case "ended": state = MatchPhase.Ended; break;
                    case "last": state = MatchPhase.Ended; now.LastHole = true; break;
                    case "next": now.ChangingScene = true; hole++; break;
                    case "range": now.DrivingRange = true; state = 0; hole = 0; break;
                    case "menu": now.Leaving = true; break;
                    case "logout": now.LoginLost = true; break;
                    case "drop": now.Connected = false; now.InCourse = false; break;
                    case "loading": now.InCourse = false; break;
                    default: throw new ArgumentException(word);
                }
                now.State = now.InCourse ? state : 0;
                for (Signal s = phase.Step(now); s != Signal.None; s = phase.Step(now))
                    signals.Add(s == Signal.StartHole ? "start" : s == Signal.EndHole ? "end" : "finished");
            }
            return (string.Join(" ", signals), phase.PartialReason);
        }

        private static void PhaseChecks()
        {
            Check(Walk("overview teeoff playing ended next overview teeoff ended range") == ("start end start end finished", null), "two holes, one match, complete");
            Check(Walk("playing ended range").Partial == "joined on hole 1", "joining after the tee-off is partial");
            Check(Walk("overview teeoff playing menu").Partial == "left on hole 1", "leaving early is partial");
            Check(Walk("range").Signals == "", "the driving range isn't recorded");
            Check(Walk("overview").Signals == "", "nor is the fly-over");

            Check(Walk("teeoff ended", firstHole: 2) == ("start", "joined on hole 3"), "a first hole that isn't the course's first is joined late");
            Check(Walk("teeoff playing drop") == ("start end finished", "connection lost on hole 1"), "a drop during a hole");
            Check(Walk("teeoff ended next drop") == ("start end finished", "connection lost after hole 1"), "a drop between holes");
            Check(Walk("teeoff ended drop") == ("start end finished", "connection lost after hole 1"), "a drop after the hole ended");
            Check(Walk("teeoff ended menu") == ("start end finished", "left after hole 1"), "leaving after a hole that wasn't the last");
            Check(Walk("teeoff ended next menu") == ("start end finished", "left after hole 1"), "leaving while the next hole loads");
            Check(Walk("teeoff next menu") == ("start end finished", "left on hole 1"), "leaving after a change cut the hole short");
            Check(Walk("teeoff last menu") == ("start end finished", null), "leaving after the last hole is complete");
            Check(Walk("teeoff last drop") == ("start end finished", null), "so is a drop after it");
            Check(Walk("teeoff ended next range") == ("start end finished", null), "the host ending the course early is complete");
            Check(Walk("teeoff playing next range") == ("start end finished", "left on hole 1"), "back to the range during a hole");
            Check(Walk("playing menu", firstHole: 1).Partial == "joined on hole 2, left on hole 2", "joining and leaving in one match");
            Check(Walk("teeoff ended next loading teeoff ended range") == ("start end start end finished", null),
                "a new scene that isn't filled yet doesn't end the match");
            Check(Walk("teeoff overview teeoff playing").Signals == "start", "a hole that starts over in place is still one hole");
            Check(Walk("range overview teeoff last range") == ("start end finished", null), "a range visit before the first match");
            Check(Walk("teeoff menu playing playing").Signals == "start end finished", "nothing starts in the scene that is being left");

            // Losing the online login, the game exits to the menu by itself, while everything is still there and connected.
            Check(Walk("teeoff playing logout") == ("start end finished", "connection lost on hole 1"), "a lost login ends the hole and the match at once");
            Check(Walk("teeoff ended logout") == ("start end finished", "connection lost after hole 1"), "between holes too");
            Check(Walk("teeoff logout playing playing") == ("start end finished", "connection lost on hole 1"), "and nothing starts in the scene being left");
            Check(Walk("teeoff logout loading teeoff").Signals == "start end finished start", "the next scene records again");

            var phase = new MatchPhase();
            Check(Walk("playing", phase, 3).Partial == "joined on hole 4" && phase.HoleNumber == 4, "the hole's number counts from 1");
            Walk("range", phase);
            Check(phase.Partial && phase.PartialReason == "joined on hole 4, left on hole 4", "the reasons are there after the match ended");
            Check(Walk("overview teeoff last range", phase) == ("start end finished", null) && !phase.Partial, "the next match starts clean");

            phase = new MatchPhase();
            var now = new MatchInputs { InCourse = true, Connected = true, State = MatchPhase.TeeOff };
            Check(phase.Step(now) == Signal.StartHole && phase.Step(now) == Signal.None, "one hole starts once");
            now.Leaving = true;
            Check(phase.Step(now) == Signal.EndHole && phase.Step(now) == Signal.EndMatch && phase.Step(now) == Signal.None,
                "leaving ends the hole, then the match, one a call");
        }

        // ArrivalWait

        private static bool Waits(ArrivalWait wait, double at, bool arrived = false, int scene = 1, int state = MatchPhase.TeeOff, Action<Spoil> spoil = null)
        {
            var now = new Spoil { Inputs = new MatchInputs { InCourse = true, Connected = true, State = state } };
            spoil?.Invoke(now);
            return wait.Step(now.Inputs, now.Exiting, scene, arrived, at);
        }

        private sealed class Spoil
        {
            internal MatchInputs Inputs;
            internal bool Exiting;
        }

        private static void WaitChecks()
        {
            var wait = new ArrivalWait();
            Check(Waits(wait, 0, arrived: true), "a hole with you in it starts at once");
            Check(!Waits(wait, 1) && !Waits(wait, 10.9) && Waits(wait, 11.1), "without you, 10 seconds after it could first start");
            Check(!Waits(wait, 12, state: MatchPhase.HoleOverview) && !Waits(wait, 30) && !Waits(wait, 39) && Waits(wait, 40.5),
                "the fly-over doesn't count");

            var spoils = new (string What, Action<Spoil> How)[]
            {
                ("out of a course", s => s.Inputs.InCourse = false),
                ("on the driving range", s => s.Inputs.DrivingRange = true),
                ("changing scene", s => s.Inputs.ChangingScene = true),
                ("disconnected", s => s.Inputs.Connected = false),
                ("leaving", s => s.Inputs.Leaving = true),
                ("losing the login", s => s.Inputs.LoginLost = true),
                ("in a scene being left", s => s.Exiting = true),
            };
            foreach ((string what, Action<Spoil> how) in spoils)
            {
                wait = new ArrivalWait();
                Waits(wait, 0);
                Check(!Waits(wait, 20, arrived: true, spoil: how), $"nothing starts while {what}");
                Check(!Waits(wait, 21) && Waits(wait, 31.5), $"and the wait starts over after being {what}");
            }

            wait = new ArrivalWait();
            Waits(wait, 0, arrived: true);
            wait.HoleEnded();
            Check(!Waits(wait, 1, state: MatchPhase.Ended) && !Waits(wait, 20, state: MatchPhase.Ended) && !Waits(wait, 21, arrived: true, state: MatchPhase.Ended),
                "nothing starts in a scene whose hole has ended");
            Check(!Waits(wait, 30, scene: 2) && !Waits(wait, 39, scene: 2) && Waits(wait, 40.5, scene: 2), "and the next scene's wait counts from its own start");
            wait.HoleEnded();
            Waits(wait, 50, scene: 2, state: MatchPhase.Initializing);
            Check(Waits(wait, 51, arrived: true, scene: 2), "a course that begins another hole is a new one");
        }

        // EntityIds

        private static void IdChecks()
        {
            var ids = new EntityIds();
            int first = ids.Of(EntityKind.Spawned, 77, out _);
            ids.Gone(EntityKind.Spawned, 77);
            Check(ids.Of(EntityKind.Spawned, 77, out bool isNew) != first && isNew, "a new object that reuses a number is a new object");
            ids.NewHole();
            Check(ids.Of(EntityKind.Player, 5, out _) == 1, "each hole starts again at 1");
            Check(ids.Of(EntityKind.Player, 5, out isNew) == 1 && !isNew, "one that is still there keeps its id");
            Check(ids.Of(EntityKind.Ball, 5, out isNew) == 2 && isNew, "each kind has its own keys");
            ids.Gone(EntityKind.Player, 5);
            Check(ids.Of(EntityKind.Player, 5, out isNew) == 1 && isNew, "a player who comes back keeps their id and appears again");
            ids.Gone(EntityKind.Player, 999);
            Check(ids.Of(EntityKind.Spawned, 1, out _) == 3, "forgetting what was never there does nothing");
        }

        // SegmentPump

        private const string Full = "Recording stopped: the disk is full.";
        private const string Unwritable = "Recording stopped: the replay file couldn't be written.";
        private const string Slow = "Recording stopped: the disk is too slow.";

        /// <summary>A real file whose writes can be made to fail or to hang.</summary>
        private sealed class TestFile : FileStream
        {
            private readonly Action<byte[], int, int> _before;

            internal TestFile(string path, Action<byte[], int, int> before)
                : base(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read)
            {
                _before = before;
            }

            public override void Write(byte[] array, int offset, int count)
            {
                _before?.Invoke(array, offset, count);
                base.Write(array, offset, count);
            }
        }

        private sealed class Messages
        {
            internal int Count;
            internal string Last;
            internal readonly ManualResetEventSlim Came = new ManualResetEventSlim();

            internal void Take(string message, Exception cause)
            {
                Last = message;
                Interlocked.Increment(ref Count);
                Came.Set();
            }
        }

        private static bool Until(Func<bool> done)
        {
            var clock = Stopwatch.StartNew();
            while (!done())
            {
                if (clock.Elapsed.TotalSeconds > 20)
                    return false;
                Thread.Sleep(2);
            }
            return true;
        }

        private static ReplayInfo Description(int holes = 1)
        {
            ReplayInfo info = Sample.Info("", holes);
            info.Partial = false;
            info.PartialReason = "";
            return info;
        }

        private static SegmentData FirstState(SegmentPump pump)
        {
            SegmentData data = pump.Rent();
            data.Entities.Add(new EntitySample { Id = 1, Kind = EntityKind.Player, Here = true, Key = "" });
            data.Poses.Add(new PoseSample { Id = 1, R = Quaternion.identity });
            return data;
        }

        private static SegmentData Seconds(SegmentPump pump, int index)
        {
            SegmentData data = pump.Rent();
            data.Start = index * Sample.SegmentTicks;
            data.End = data.Start + Sample.SegmentTicks;
            data.Poses.Add(new PoseSample { Id = 1, Time = data.Start + 100, P = new Vector3(index, 0, 0), R = Quaternion.identity });
            return data;
        }

        private static void Hole(SegmentPump pump, int hole, int segments)
        {
            pump.StartHole(hole, new HoleInfo { Name = "Hole " + (hole + 1) }, FirstState(pump), Description(hole + 1));
            for (int i = 0; i < segments; i++)
                pump.Send(hole, Seconds(pump, i));
            pump.EndHole(hole, segments * Sample.SegmentTicks, Description(hole + 1));
        }

        private static ReplayInfo InfoOf(string path)
        {
            using var reader = ReplayReader.Open(path);
            return reader.Info;
        }

        /// <summary>Whether a file holds one hole that loads whole, with this many segments.</summary>
        private static bool Readable(string path, int segments)
        {
            using var reader = ReplayReader.Open(path);
            HoleIndex hole = reader.ReadIndex(out _).Single();
            HoleTimeline loaded = HoleTimeline.Load(reader, hole);
            return hole.Chunks.Count(c => c.Type == ChunkType.Segment) == segments && loaded.LostBlocks == 0
                   && loaded.Entity(1).Pose.Count == segments + 1;
        }

        private static (int Messages, string Message, string File) PumpToDisk(int failsOnWrite, Exception with = null)
        {
            string path = Sample.TempPath("sbgreplay");
            var messages = new Messages();
            int segment = 0;
            bool failing = false;
            void Before(byte[] array, int offset, int count)
            {
                if (failing)
                    throw with ?? new IOException("There is not enough space on the disk.", unchecked((int)0x80070070));
                // The block's header goes through and its bytes don't, as on a disk that fills up.
                if (count == ReplayLimits.ChunkHeaderSize && array[offset] == (byte)ChunkType.Segment && ++segment == failsOnWrite)
                    failing = true;
            }
            using var pump = new SegmentPump(() => new TestFile(path, Before), Description(), messages.Take);
            Hole(pump, 0, 5);
            messages.Came.Wait(20000);
            pump.Send(0, Seconds(pump, 6));
            pump.Finish(Description());
            pump.Dispose();
            return (messages.Count, pump.Failed == messages.Last ? messages.Last : null, path);
        }

        private static string PumpKilledAfter(int holes)
        {
            string path = Sample.TempPath("sbgreplay");
            using (var pump = new SegmentPump(() => new TestFile(path, null), Description(0)))
                for (int i = 0; i < holes; i++)
                    Hole(pump, i, 2);
            return path;
        }

        /// <summary>The longest any call took, in milliseconds, while the disk was in the middle of a write.</summary>
        private static double LongestSend(int diskDelayMs)
        {
            double best = double.MaxValue;
            // A call that waited for the disk would be slow every time; the machine being busy is not.
            for (int attempt = 0; attempt < 5 && best >= 1; attempt++)
            {
                var writing = new ManualResetEventSlim();
                var release = new ManualResetEventSlim();
                string path = Sample.TempPath("sbgreplay");
                using var pump = new SegmentPump(() => new TestFile(path, (a, o, c) =>
                {
                    writing.Set();
                    release.Wait(diskDelayMs);
                }), Description());
                writing.Wait(20000);
                SegmentData state = FirstState(pump);
                SegmentData[] parts = Enumerable.Range(0, 20).Select(i => Seconds(pump, i)).ToArray();
                var info = new HoleInfo();
                ReplayInfo soFar = Description(), end = Description();
                double longest = 0;
                void Time(Action call)
                {
                    long from = Stopwatch.GetTimestamp();
                    call();
                    longest = Math.Max(longest, (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency);
                }
                Time(() => pump.StartHole(0, info, state, soFar));
                foreach (SegmentData part in parts)
                    Time(() => pump.Send(0, part));
                Time(() => pump.EndHole(0, 20 * Sample.SegmentTicks, end));
                best = Math.Min(best, longest);
                release.Set();
            }
            return best;
        }

        private static void PumpChecks()
        {
            Check(LongestSend(diskDelayMs: 500) < 1.0, "a slow disk never holds up the game");
            var full = PumpToDisk(failsOnWrite: 3);
            Check(full.Messages == 1 && Readable(full.File, segments: 2), "a full disk stops recording with one message and keeps what was saved");
            Check(full.Message == Full, "and the message says the disk is full");
            Check(InfoOf(full.File).PartialReason == "the disk was full", "and so does the replay: " + InfoOf(full.File).PartialReason);
            Check(InfoOf(PumpKilledAfter(holes: 1)).PartialReason == "the game closed", "a crash leaves a replay tagged Partial");

            var broken = PumpToDisk(2, new NullReferenceException());
            Check(broken.Messages == 1 && broken.Message == Unwritable && Readable(broken.File, 1), "any other error stops recording the same way");
            Check(InfoOf(broken.File).PartialReason == "the file couldn't be written", "its replay doesn't say that the game closed: " + InfoOf(broken.File).PartialReason);

            SameAsSent();
            OnDisk();
            FailedStarts();
            SlowDisks();
            Reuse();
        }

        /// <summary>A made-up match through the pump gives the blocks of the same match written directly.</summary>
        private static void SameAsSent()
        {
            const int Players = 4, Length = 20;
            var match = new SampleMatch(4, Players, Length);
            string path = Sample.TempPath("sbgreplay");
            var pump = new SegmentPump(() => new TestFile(path, null), Description());
            foreach (SegmentData part in match.Parts())
            {
                SegmentData copy = pump.Rent();
                copy.Start = part.Start;
                copy.End = part.End;
                copy.Entities.AddRange(part.Entities);
                copy.Poses.AddRange(part.Poses);
                copy.Anims.AddRange(part.Anims);
                copy.Numbers.AddRange(part.Numbers);
                copy.Steps.AddRange(part.Steps);
                copy.Nodes.AddRange(part.Nodes);
                copy.Shaders.AddRange(part.Shaders);
                copy.Lines.AddRange(part.Lines);
                copy.Calls.AddRange(part.Calls);
                copy.Camera.AddRange(part.Camera);
                copy.Screen.AddRange(part.Screen);
                copy.Events.AddRange(part.Events);
                copy.Players.AddRange(part.Players);
                if (part.End == 0)
                    pump.StartHole(0, match.Hole.Copy(), copy, Description());
                else
                    pump.Send(0, copy);
            }
            pump.EndHole(0, Ticks.From(Length), Description());
            pump.Finish(Description());
            Check(Until(() => pump.Waiting == 0 && pump.Blocks == Length / 2 + 2), "every block gets written");
            pump.Dispose();
            Check(pump.Failed == null && pump.Bytes == new FileInfo(path).Length, "the pump knows what it wrote");

            using var mine = ReplayReader.Open(path);
            using var direct = ReplayReader.Open(Sample.Match(Players, Length));
            HoleIndex a = mine.ReadIndex(out bool cutOff).Single(), b = direct.ReadIndex(out _).Single();
            bool same = !cutOff && a.Chunks.Count == b.Chunks.Count;
            for (int i = 0; same && i < a.Chunks.Count; i++)
                same = a.Chunks[i].Type == b.Chunks[i].Type && mine.Read(a.Chunks[i]).SequenceEqual(direct.Read(b.Chunks[i]));
            Check(same, "what is in the file is what was sent, openings included");
            HoleTimeline loaded = HoleTimeline.Load(mine, a);
            Check(loaded.LostBlocks == 0 && loaded.Length == Ticks.From(Length) && loaded.Entities.Count > Players, "and it loads with nothing lost");
        }

        private static void OnDisk()
        {
            string path = Sample.TempPath("sbgreplay");
            var pump = new SegmentPump(() => new TestFile(path, null), Description(0));
            pump.StartHole(0, new HoleInfo(), FirstState(pump), Description(1));
            Check(Until(() => pump.Blocks == 1), "a hole's start gets written");
            ReplayInfo during = InfoOf(path);
            Check(during.Holes.Count == 1 && during.Partial && during.PartialReason == "the game closed",
                "during the first hole the file names it and is partial");
            pump.EndHole(0, 100, Description(1));
            Hole(pump, 1, 1);
            ReplayInfo done = Description(2);
            done.Partial = true;
            done.PartialReason = "left after hole 2";
            pump.Finish(done);
            pump.Send(1, Seconds(pump, 9));
            pump.Dispose();
            pump.Dispose();
            ReplayInfo after = InfoOf(path);
            Check(after.PartialReason == "left after hole 2" && after.Holes.Count == 2, "finishing writes the caller's own description");
            using (var reader = ReplayReader.Open(path))
                Check(reader.ReadIndex(out bool cutOff).Count == 2 && !cutOff && pump.Blocks == 5, "two holes, and nothing after the finish");

            string next = Sample.TempPath("sbgreplay");
            var second = new SegmentPump(() => new TestFile(next, null), Description());
            Hole(second, 0, 2);
            second.Finish(Description());
            second.Dispose();
            Check(second.Failed == null && Readable(next, 2) && !InfoOf(next).Partial, "a second pump starts clean");
        }

        private static void FailedStarts()
        {
            var messages = new Messages();
            var pump = new SegmentPump(() => throw new InvalidOperationException(), Description(), messages.Take);
            messages.Came.Wait(20000);
            Hole(pump, 0, 3);
            pump.Finish(Description());
            SegmentData spare = pump.Rent();
            Check(pump.Failed == Unwritable && messages.Count == 1 && pump.Waiting == 0 && spare != null && spare.Count == 0,
                "a file that can't be opened stops recording and nothing else");
            pump.Dispose();

            string path = Sample.TempPath("sbgreplay");
            messages = new Messages();
            pump = new SegmentPump(
                () => new TestFile(path, (a, o, c) => throw new IOException("Disk full.", unchecked((int)0x80070027))),
                Description(), messages.Take);
            messages.Came.Wait(20000);
            pump.Dispose();
            Check(pump.Failed == Full && !File.Exists(path), "a file that never got its front is closed and removed");

            var threw = new ManualResetEventSlim();
            pump = new SegmentPump(() => throw new IOException(), Description(), (m, e) =>
            {
                threw.Set();
                throw new InvalidOperationException("from the report");
            });
            Check(threw.Wait(20000), "the message is passed on");
            pump.Dispose();
            Check(pump.Failed == Unwritable, "and a report that throws harms nothing");
        }

        private static void SlowDisks()
        {
            var release = new ManualResetEventSlim();
            var writing = new ManualResetEventSlim();
            void Stick(byte[] array, int offset, int count)
            {
                writing.Set();
                release.Wait(30000);
            }

            var messages = new Messages();
            string path = Sample.TempPath("sbgreplay");
            var pump = new SegmentPump(() => new TestFile(path, Stick), Description(), messages.Take);
            writing.Wait(20000);
            for (int i = 0; i < 120; i++)
                pump.Send(0, Seconds(pump, i));
            Check(pump.Failed == null && pump.Waiting == 120, "4 minutes may wait");
            pump.Send(0, Seconds(pump, 120));
            Check(pump.Failed == Slow && pump.Waiting == 0, "more than that stops recording");
            release.Set();
            messages.Came.Wait(20000);
            pump.Dispose();
            Check(messages.Count == 1 && messages.Last == Slow && pump.Blocks == 0, "with one message, and nothing that waited is written");
            Check(InfoOf(path).PartialReason == "the disk was too slow", "the replay says so as well: " + InfoOf(path).PartialReason);

            ReplayInfo info = Description();
            info.Partial = true;
            info.PartialReason = "the game closed, without balls";
            info.Pinned = true;
            path = Sample.TempPath("sbgreplay");
            using (new ReplayWriter(new FileStream(path, FileMode.CreateNew), info))
            {
            }
            ReplayReader.ChangeInfo(path, now => now.PartialReason = "changed");
            Check(InfoOf(path).Pinned && InfoOf(path).PartialReason == "changed", "a change leaves the rest of a description as it is");

            release.Reset();
            writing.Reset();
            pump = new SegmentPump(() => new TestFile(Sample.TempPath("sbgreplay"), Stick), Description());
            writing.Wait(20000);
            Hole(pump, 0, 2);
            var clock = Stopwatch.StartNew();
            pump.Dispose();
            double took = clock.Elapsed.TotalSeconds;
            Check(took > 1.5 && took < 5, $"closing waits about 2 seconds for a stuck disk, not {took:F1}");
            release.Set();
            Check(Until(() => pump.Blocks == 4), "and the writing goes on if the disk comes back");

            // Slow but working: closing lets it finish.
            string slow = Sample.TempPath("sbgreplay");
            pump = new SegmentPump(() => new TestFile(slow, (a, o, c) => Thread.Sleep(5)), Description());
            Hole(pump, 0, 4);
            pump.Dispose();
            Check(Readable(slow, 4) && InfoOf(slow).Partial, "closing without a finish writes what waits and leaves it partial");
        }

        private static void Reuse()
        {
            string path = Sample.TempPath("sbgreplay");
            using var pump = new SegmentPump(() => new TestFile(path, null), Description());
            SegmentData first = Seconds(pump, 0);
            pump.Send(0, first);
            Check(Until(() => pump.Waiting == 0 && pump.Blocks == 1), "a segment gets written");
            SegmentData again = pump.Rent();
            Check(ReferenceEquals(first, again) && again.Count == 0 && again.Opening == null && again.End == 0, "a packed segment is handed out again, empty");
        }
    }
}
