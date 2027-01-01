using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using BepInEx.Logging;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>What the recorder does without the game: ticks, names, words, statistics, the description, a match's file and its report.</summary>
    internal static partial class Tests
    {
        private static void RecordingTests()
        {
            TickChecks();
            NameChecks();
            ResultChecks();
            StatsChecks();
            DescriptionChecks();
            MessageChecks();
            PumpEnds();
            NumbersAndSlots();
            SeenToTheEnd();
            FileOfAMatch();
            FailedFile();
            InMemory();
            ReportFiles();
        }

        // Ticks

        /// <summary>How many of the frames, one every <paramref name="ms"/>, are ticks.</summary>
        private static int TicksOf(int perSecond, double ms, double seconds)
        {
            var clock = new TickClock(perSecond);
            int count = 0;
            for (int i = 0; i * ms <= seconds * 1000; i++)
                if (clock.Step(Ticks.From(i * ms / 1000)))
                    count++;
            return count;
        }

        private static void TickChecks()
        {
            Check(TicksOf(30, 1000.0 / 144, 10) == 301, "30 ticks a second at 144 frames, the first at once");
            Check(TicksOf(60, 1000.0 / 144, 10) == 601, "and 60");
            Check(TicksOf(30, 1000.0 / 20, 10) == 201, "a slow game ticks once a frame");
            Check(Math.Abs(TicksOf(60, 1000.0 / 60, 60) - 3600) <= 2, "at 60 frames a second every frame is a camera tick");

            var clock = new TickClock(30);
            clock.Step(0);
            Check(clock.Step(30000) && !clock.Step(30100) && !clock.Step(30200) && clock.Step(30334), "after a long frame it goes on from there");
            Check(!clock.Step(30334) && !clock.Step(20000), "the same time again is no tick");
            Check(Math.Abs(TicksOf(60, 1000.0 / 59.94, 60) - 3597) <= 2 && Math.Abs(TicksOf(60, 1000.0 / 75, 60) - 3600) <= 2, "nor do other screens lose any");
            clock = new TickClock(60);
            var random = new System.Random(1);
            int ticks = 0;
            for (int i = 0; i < 3600; i++)
                if (clock.Step(Ticks.From(i / 60.0 + random.NextDouble() * .003)))
                    ticks++;
            Check(ticks >= 3595, $"frames that come 3 ms late now and then don't lose ticks: {ticks} of 3600");

            // What of the screen is saved as often as players are goes by a clock that only steps in the frames of the screen.
            foreach (int frames in new[] { 60, 75, 120, 144, 165, 240, 400 })
            {
                TickClock screen = new TickClock(60), slow = new TickClock(30), players = new TickClock(30);
                int own = 0, together = 0;
                for (int i = 0; i < 10 * frames; i++)
                {
                    int now = Ticks.From((double)i / frames);
                    bool isScreen = screen.Step(now), isPlayers = players.Step(now);
                    own += isScreen && slow.Step(now) ? 1 : 0;
                    together += isScreen && isPlayers ? 1 : 0;
                }
                Check(own >= 297 && own <= 301, $"at {frames} frames a second it is saved 30 times a second: {own} in 10 s");
                Check(frames < 144 || together < own * 2 / 3, $"by the clock of the players much of it would be missing, as the two often step in other frames: {together} at {frames}");
            }
        }

        // Names

        private static void NameChecks()
        {
            var time = new DateTime(2026, 12, 21, 18, 31, 59);
            Check(ReplayNames.For(time, "Coast") == "2026-12-21 18.31 Coast.sbgreplay", "a file is named after its time and course");
            Check(ReplayNames.For(time, "") == "2026-12-21 18.31.sbgreplay" && ReplayNames.For(time, null) == "2026-12-21 18.31.sbgreplay", "or its time alone");
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
                Check(ReplayNames.For(time, "Coast") == "2026-12-21 18.31 Coast.sbgreplay", "whatever calendar the computer uses");
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }

            Check(ReplayNames.Clean("a<b>c:d\"e/f\\g|h?i*j") == "a b c d e f g h i j", "characters Windows refuses are left out");
            Check(ReplayNames.Clean("  Two\t\n  words . .") == "Two words", "so are line breaks, double spaces and dots at the end");
            Check(ReplayNames.Clean("...") == "" && ReplayNames.Clean(null) == "" && ReplayNames.Clean("???") == "", "nothing may be left");
            foreach (string name in new[] { "CON", "nul", "Com1", "LPT9", "aux.txt", "COM\u00b2" })
                Check(ReplayNames.Clean(name) == "_" + name, $"{name} is a device to Windows");
            Check(ReplayNames.Clean("Console") == "Console" && ReplayNames.Clean("COM10") == "COM10", "names that only start like one are fine");
            Check(ReplayNames.Clean("Küste 海岸 ⛳") == "Küste 海岸 ⛳", "other languages stay");
            Check(ReplayNames.Clean("a\ud800b") == "ab", "half a character is left out");

            string longest = ReplayNames.For(time, new string('x', 200));
            Check(longest.Length == 80 && longest.EndsWith("x.sbgreplay"), "a name has at most 80 characters");
            string split = ReplayNames.For(time, new string('x', 52) + "\U0001F3CC tail");
            Check(split.Length <= 80 && !split.Any(char.IsSurrogate), "and isn't cut inside a character");

            string folder = Path.Combine(Path.GetDirectoryName(Sample.TempPath("x")), "made", "here");
            string Make(string name)
            {
                using (ReplayNames.Create(folder, name, out string file))
                    return file;
            }
            Check(Make("a.sbgreplay") == "a.sbgreplay" && Directory.Exists(folder), "the folder is made when needed");
            Check(Make("a.sbgreplay") == "a (2).sbgreplay" && Make("a.sbgreplay") == "a (3).sbgreplay", "a name that is taken gets a number");
            Make(longest);
            string second = Make(longest);
            Check(second.Length == 80 && second.EndsWith(" (2).sbgreplay"), "and stays within 80 characters");
            using (FileStream stream = ReplayNames.Create(folder, "rw.sbgreplay", out _))
                Check(stream.CanRead && stream.CanWrite && stream.CanSeek && stream.Length == 0, "the file is empty, for reading and writing");
            string blocked = Sample.TempPath("txt");
            File.WriteAllText(blocked, "");
            bool threw = false;
            try { ReplayNames.Create(blocked, "a.sbgreplay", out _).Dispose(); }
            catch (IOException) { threw = true; }
            Check(threw, "a folder that can't be made is an error, not an endless search");
        }

        // Results

        private static void ResultChecks()
        {
            var words = new Dictionary<int, string>
            {
                { 1, "1st" }, { 2, "2nd" }, { 3, "3rd" }, { 4, "4th" }, { 10, "10th" }, { 11, "11th" }, { 12, "12th" }, { 13, "13th" }, { 14, "14th" },
                { 21, "21st" }, { 22, "22nd" }, { 23, "23rd" }, { 64, "64th" }, { 101, "101st" }, { 111, "111th" },
            };
            Check(words.All(w => ResultWords.Place(w.Key) == w.Value), "places in words");
            Check(ResultWords.Place(0) == "" && ResultWords.Place(-1) == "", "no place, no word");
            Check(ResultWords.Teams(5, 3) == "Won" && ResultWords.Teams(3, 5) == "Lost" && ResultWords.Teams(0, 0) == "Tied", "teams in words");
        }

        // Statistics

        private static long Clock(double ms) => (long)Math.Round(ms * System.Diagnostics.Stopwatch.Frequency / 1000);

        private static HoleStats Stats(int number = 3)
        {
            var stats = new HoleStats(number) { Length = Ticks.From(161), Players = 16 };
            for (int i = 0; i < 18; i++)
                stats.CountThing(i < 16 ? EntityKind.Ball : EntityKind.Spawned);
            stats.Add(Clock(3.5), 0);
            for (int i = 1; i < 1000; i++)
                stats.Add(Clock(i == 500 ? .61 : .08), Ticks.From(i * .161));
            return stats;
        }

        private static void StatsChecks()
        {
            HoleStats stats = Stats();
            Check(stats.Line(1_100_000) == "Hole 3 recorded: 2:41, 1.1 MB, 0.08 ms a frame on average, 3.50 ms at worst, 16 players, 18 things.", "the line at a hole's end: " + stats.Line(1_100_000));
            string details = stats.Details();
            Check(details.Contains("1,000 frames") && details.Contains("The first took 3.50 ms") && details.Contains("0.61 ms at 1:20"), "and what the report adds: " + details);
            stats.AddFirst(FirstFrame.Reading, Clock(.5));
            stats.AddFirst(FirstFrame.Reading, Clock(.25));
            stats.AddFirst(FirstFrame.Thread, Clock(.4));
            stats.AddFirst(FirstFrame.Captures, Clock(2));
            Check(stats.First() == "The first frame: reading the hole 0.75 ms, preparing the file 0.00 ms, starting its thread 0.40 ms, the captures 2.00 ms, the rest 0.35 ms.", "where the first frame's time went: " + stats.First());
            Check(HoleStats.Practice(Clock(41.3), "Driving range") == "Practice run: 41 ms on entering Driving range.", "what a practice run cost: " + HoleStats.Practice(Clock(41.3), "Driving range"));
            Check(HoleStats.Practice(Clock(41.3), null) == "Practice run: 41 ms at the game's start.", "and the one of the first frame: " + HoleStats.Practice(Clock(41.3), null));
            MatchFile practice = MatchFile.Practise();
            practice.Close(5000);
            Check(!practice.Failed, "the practice match is written without trouble");
            stats.AddThings(Clock(1.25), 0);
            stats.AddThings(Clock(.05), 100);
            stats.AddThings(Clock(.4), Ticks.From(33));
            stats.AddThings(Clock(.1), Ticks.From(40));
            Check(stats.Things() == "Things: Ball 16, Spawned 2. All but balls cost 0.450 ms a frame on average, 1.25 ms in the first and 0.40 ms at worst after it, at 0:33.", "which things there were and what they cost: " + stats.Things());
            var small = new HoleStats(1) { Players = 1 };
            Check(small.Things().StartsWith("Things: none."), "or that there were none: " + small.Things());
            small.CountThing(EntityKind.Ball);
            Check(small.Line(35_400) == "Hole 1 recorded: 0:00, 35 KB, 0.00 ms a frame on average, 0.00 ms at worst, 1 player, 1 thing.", "a hole that hardly was: " + small.Line(35_400));
            Check(small.Details().Length > 0, "has details too");

            var data = new SegmentData();
            data.Poses.Add(new PoseSample { Mark = Mark.Corner });
            data.Poses.Add(new PoseSample { Mark = Mark.Jump });
            data.Players.Add(new PlayerRecord());
            small.Count(data);
            small.Count(data);
            Check(small.Samples().Contains("Poses 4") && small.Samples().Contains("Records 2") && small.Samples().Contains("Camera 0"), "samples are counted by type: " + small.Samples());
            Check(small.Samples().Contains("Corner marks 2, Jump marks 2"), "and the marks on places: " + small.Samples());
        }

        // The description

        private static void DescriptionChecks()
        {
            var match = new MatchDescription { GameVersion = "1.5.1", ModVersion = "0.1.0", Course = "Coast", Mode = "Teams", CourseHoles = 9, WasHost = true, StartedUtc = new DateTime(2026, 12, 21, 18, 0, 0, DateTimeKind.Utc) };
            match.Met(7, "Ann", played: true);
            match.Met(9, null, played: false);
            match.Met(8, "Bob", played: false);
            match.StartHole(new HoleInfo { Guid = "abc", Name = "Twin Beach", Number = 2, Par = 4 });
            ReplayInfo first = match.Make();
            Check(first.Holes.Count == 1 && first.Holes[0].Name == "Twin Beach" && first.Holes[0].Number == 2 && first.Holes[0].Par == 4 && first.Holes[0].Guid == "abc", "a hole is listed from its start");
            Check(first.Players.SequenceEqual(new[] { "Ann", "Bob" }) && first.PlayerCount == 1, "a player with no name yet isn't listed, a spectator didn't play");
            match.EndHole(Ticks.From(61.6));
            match.Met(9, "Cat", played: true);
            match.Met(7, "Anna", played: false);
            match.Met(7, "", played: false);
            match.StartHole(new HoleInfo { Name = "Second", Number = 3 });
            match.EndHole(Ticks.From(30.2));
            match.Result = "Won";
            ReplayInfo second = match.Make("left after hole 3");
            Check(second.Players.SequenceEqual(new[] { "Anna", "Cat", "Bob" }) && second.PlayerCount == 2, "each person once, in the order they were met, by their last name");
            Check(second.Holes.Select(h => h.Seconds).SequenceEqual(new[] { 62, 30 }) && second.Seconds == 92 && match.Holes == 2, "the length is the holes' together");
            Check(second.Partial && second.PartialReason == "left after hole 3" && second.Result == "Won" && !first.Partial && first.PartialReason == "", "partial only with a reason");
            Check(second.Course == "Coast" && second.Mode == "Teams" && second.CourseHoles == 9 && second.WasHost && second.GameVersion == "1.5.1" && second.ModVersion == "0.1.0" && second.StartedUtc == match.StartedUtc, "and the rest as given");
            Check(first.Holes.Count == 1 && first.Holes[0].Seconds == 0 && first.Players.Count == 2, "a description handed out earlier doesn't change");
        }

        // Messages

        private static void MessageChecks()
        {
            var tally = new MessageTally();
            for (int i = 0; i < 3; i++)
                tally.Add("Broken", "at A.B ()\nat C.D ()");
            tally.Add("Player 76561198012345678 left", "");
            tally.Add("Player 76561198099999999 left", null);
            string text = string.Join("\n", tally.Lines());
            Check(text.Contains("3x Broken") && text.Contains("at A.B ()") && !text.Contains("C.D"), "the same message is counted, with where it came from: " + text);
            Check(text.Contains("2x Player # left") && !text.Contains("7656"), "ids are taken out");
            Check(MessageTally.WithoutIds("id 0002a1b2c3d4e5f60718293a4b5c6d7e, 6f9619ff-8b86-d011-b42d-00cf4fc964ff.") == "id #, #.", "of every kind");
            foreach ((string from, string clean) in new[]
                     {
                         ("Player_76561198012345678 left", "Player_# left"), ("at 0x0110000105e1a2b3.", "at 0x#."),
                         ("xy76561198012345678zz", "xy#zz"), ("user765611980123456789_", "user#_"),
                     })
                Check(MessageTally.WithoutIds(from) == clean, $"an id stuck to a word goes too: {MessageTally.WithoutIds(from)}");
            Check(MessageTally.WithoutIds("2026-12-21 ---------------- 1234567 facade") == "2026-12-21 ---------------- 1234567 facade", "and nothing else");
            for (int i = 0; i < 100; i++)
                tally.Add("Number " + (char)('A' + i % 26) + i, "");
            Check(tally.Lines().Count() == 51 && tally.Lines().Last().Contains("52 more"), "50 are kept, the rest counted: " + tally.Lines().Last());
            Check(!new MessageTally().Lines().Any(), "none, no lines");

            var chain = new InvalidOperationException("not loaded", new TypeLoadException("no type", new Exception("player 0002a1b2c3d4e5f60718293a4b5c6d7e")));
            Check(MessageTally.Causes(chain) == "InvalidOperationException: not loaded, caused by TypeLoadException: no type, caused by Exception: player #",
                  $"an error is told with its causes, without ids: {MessageTally.Causes(chain)}");
        }

        // The pump's end

        private static void PumpEnds()
        {
            string path = Sample.TempPath("sbgreplay");
            var pump = new SegmentPump(() => new TestFile(path, null), Description());
            Hole(pump, 0, 1);
            Check(!pump.Done, "a pump isn't done while more may come");
            pump.Finish(Description());
            Check(Until(() => pump.Done) && pump.Failed == null && pump.Cause == null, "it says when the file is closed");
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Check(true, "and then it is");

            var why = new IOException("no");
            pump = new SegmentPump(() => throw why, Description());
            Check(Until(() => pump.Done) && pump.Failed == Unwritable && pump.Cause == why, "or that it failed, and over what");
        }

        private static void NumbersAndSlots()
        {
            Check(PlayerNumbers.Slots.Length == 17 && PlayerNumbers.Slots.Select(s => s.Name).Distinct().Count() == 17, "17 numbers of the player's animator");
            Check(PlayerNumbers.Slots[0].Name == "Item aim pitch" && PlayerNumbers.Slots[16].Name == "Swing charge", "in the order the files use");
            Check(PlayerNumbers.Slots.Where(s => s.HalfTurn != 0).SequenceEqual(new[] { ("Movement local yaw", 180f), ("Knockout roll normalized yaw", 1f) }), "two are angles, in degrees and as a share of 180");
            Check(PlayerNodes.Spine != PlayerNodes.Bones && PlayerNodes.Spine != 0 && PlayerNodes.Bones != 0, "two parts of a player");
            Check(ScreenSlots.FlashOn == 0 && ScreenSlots.FlashOffset == 3 && ScreenSlots.StealthOn == 4 && ScreenSlots.ImpactOn == 6 && ScreenSlots.CrtOn == 9, "the screen's slots");
            Check(SegmentCodec.InSteps(1.0004f, 1024, 100) == 1024 && SegmentCodec.InSteps(1.0006f, 1024, 100) == 1025, "numbers are compared as they are saved");
            Check(SegmentCodec.InSteps(float.NaN, 1024, 100) == 0 && SegmentCodec.InSteps(500, 1024, 100) == 102400, "bad ones too");
        }

        /// <summary>A match has a result for you when you were there at its end, whenever you joined.</summary>
        private static void SeenToTheEnd()
        {
            bool Seen(int state, bool leaving)
            {
                var phase = new MatchPhase();
                var now = new MatchInputs { InCourse = true, Connected = true, CourseHole = 3, State = MatchPhase.Ongoing };
                phase.Step(now);
                now.State = state;
                phase.Step(now);
                now.Leaving = leaving;
                now.ChangingScene = !leaving;
                phase.Step(now);
                if (!leaving)
                    now = new MatchInputs { InCourse = true, Connected = true, DrivingRange = true };
                Check(phase.Step(now) == Signal.EndMatch && phase.Partial, "someone who joined late has a partial replay");
                return phase.SeenToTheEnd;
            }
            Check(Seen(MatchPhase.Ended, false), "going back to the range after the end is seeing it all");
            Check(!Seen(MatchPhase.Ended, true) && !Seen(MatchPhase.Ongoing, false) && !Seen(MatchPhase.Ongoing, true), "leaving before it is over isn't");
        }

        // A match's file

        private static string NewFolder() => Path.Combine(Path.GetDirectoryName(Sample.TempPath("x")), Guid.NewGuid().ToString("N"));

        private static List<string> _lines;

        /// <summary>Runs something with a log, and gives its lines.</summary>
        private static List<string> Logged(Action body)
        {
            _lines = new List<string>();
            Plugin.Log = new ManualLogSource("test");
            Plugin.Log.LogEvent += (_, e) => { lock (_lines) _lines.Add(e.Level + ": " + e.Data); };
            try { body(); }
            finally { Plugin.Log = null; }
            return _lines;
        }

        private static MatchDescription Coast() => new MatchDescription { Course = "Coast", CourseHoles = 2, StartedUtc = new DateTime(2026, 12, 21, 18, 31, 0, DateTimeKind.Utc) };

        private static void OneHole(MatchFile file, int number)
        {
            HoleStats stats = Stats(number);
            SegmentData state = file.Rent();
            state.Entities.Add(new EntitySample { Id = 1, Kind = EntityKind.Player, Here = true, Key = "Player" });
            file.StartHole(new HoleInfo { Name = "Hole " + number, Number = number }, state);
            for (int i = 0; i < 2; i++)
            {
                SegmentData part = file.Rent();
                part.Start = i * Sample.SegmentTicks;
                part.End = part.Start + Sample.SegmentTicks;
                part.Poses.Add(new PoseSample { Id = 1, Time = part.End, R = Quaternion.identity });
                stats.Count(part);
                file.Send(part);
            }
            // It counts as a block, or what is said once the last one is written would never come.
            file.Send(new PictureSample { Id = 1, Number = 0, Picture = number == 1 ? new byte[SmallPicture.Bytes] : null });
            stats.Length = 2 * Sample.SegmentTicks;
            file.EndHole(stats);
        }

        private static void FileOfAMatch()
        {
            string folder = NewFolder(), name = ReplayNames.For(Coast().StartedUtc.ToLocalTime(), "Coast");
            MatchFile whole = null, partial = null;
            bool waited = true;
            List<string> lines = Logged(() =>
            {
                whole = new MatchFile(folder, Coast(), null);
                OneHole(whole, 1);
                waited &= Until(() => { whole.Look(); lock (_lines) return _lines.Count == 1; });
                OneHole(whole, 2);
                whole.Finish(null);
                waited &= Until(() => !whole.Look());
                partial = new MatchFile(folder, Coast(), null);
                OneHole(partial, 1);
                partial.Finish("left on hole 1");
                partial.Close();
            });
            Check(waited && lines.Count == 5, "each hole and each match gets one line: " + string.Join(" | ", lines));
            Check(lines[0].StartsWith("Info: Hole 1 recorded: 0:04, ") && lines[1].StartsWith("Info: Hole 2 recorded: 0:04, "), "a hole's when it is written");
            Check(lines[2].StartsWith($"Info: Replay saved: {name}, 2 holes, 0:08, ") && whole.Name == name, "a match's when its file is closed: " + lines[2]);
            Check(lines[4].StartsWith("Info: Partial replay saved: ") && lines[4].Contains(" (2).sbgreplay, 1 hole, 0:04, ") && lines[4].EndsWith("(left on hole 1)."), "with why it isn't whole: " + lines[4]);
            Check(!whole.Look() && !partial.Look() && lines.Count == 5, "and nothing twice");

            using (var reader = ReplayReader.Open(Path.Combine(folder, name)))
            {
                List<HoleIndex> holes = reader.ReadIndex(out bool cutOff);
                Check(!cutOff && holes.Count == 2 && holes[1].Hole == 1 && !reader.Info.Partial && reader.Info.Holes.Count == 2, "the file holds both holes, counted from 0");
                Check(holes.All(h => HoleTimeline.Load(reader, h).LostBlocks == 0) && HoleTimeline.Load(reader, holes[1]).Info.Number == 2, "with nothing lost");
            }
            Check(InfoOf(Path.Combine(folder, partial.Name)).PartialReason == "left on hole 1", "the second says it is partial");
            Check(File.ReadAllLines(Path.Combine(folder, RecordedHere.FileName)).SequenceEqual(new[] { name, partial.Name }.Select(n => RecordedHere.Line(n, Coast().StartedUtc))), "both are listed as recorded here");
        }

        private static void FailedFile()
        {
            string folder = Sample.TempPath("txt");
            File.WriteAllText(folder, "in the way");
            var shown = new List<string>();
            List<string> lines = Logged(() =>
            {
                var file = new MatchFile(folder, Coast(), null);
                Until(() => file.Failed);
                OneHole(file, 1);
                file.Finish(null);
                for (int i = 0; i < 3; i++)
                    file.Look(shown.Add);
                file.Close();
                Check(!file.Look(shown.Add), "a file that failed needs no more looking after");
            });
            Check(shown.SequenceEqual(new[] { "Recording stopped: the replay file couldn't be written." }), "whoever looks is told once, without the cause: " + string.Join(" | ", shown));
            Check(lines.Count == 1 && lines[0].StartsWith("Error: Recording stopped: the replay file couldn't be written."), "a file that can't be made gives one line: " + string.Join(" | ", lines));

            // The list can't be written, the replay can.
            string open = NewFolder();
            Directory.CreateDirectory(Path.Combine(open, RecordedHere.FileName));
            lines = Logged(() =>
            {
                var file = new MatchFile(open, Coast(), null);
                OneHole(file, 1);
                file.Finish(null);
                file.Close();
            });
            Check(lines.Count == 3 && lines.Any(l => l.StartsWith("Warning: ") && l.Contains(RecordedHere.FileName)) && lines.Any(l => l.Contains("Replay saved")), "a list that can't be written costs a line, not the replay: " + string.Join(" | ", lines));

            lines = Logged(() =>
            {
                var file = new MatchFile(NewFolder(), Coast(), null);
                OneHole(file, 1);
                file.Close();
                Check(InfoOf(Path.Combine(file.Folder, file.Name)).PartialReason == "the game closed", "closed in the middle of a match it is kept as partial");
            });
        }

        private static void InMemory()
        {
            var memory = new MemoryStream();
            MatchFile file = null;
            Logged(() =>
            {
                file = new MatchFile("", Coast(), null, () => memory);
                OneHole(file, 1);
                file.Finish(null);
                file.Close();
            });
            Check(!file.Failed && file.Name == null && memory.ToArray().Length > ReplayLimits.FrontSize, "a match can be written to memory, with no file");
        }

        private static void ReportFiles()
        {
            string folder = NewFolder(), reports = Path.Combine(folder, "reports");
            var writer = new Reports(reports);
            MatchFile file = null;
            Logged(() =>
            {
                file = new MatchFile(folder, Coast(), writer);
                file.Report.Note("The scenery's random number is 0.");
                file.Report.Note("The scenery's random number is 0.");
                file.Report.Errors.Add("Broken", "at A.B ()");
                file.Report.Say("Practice run: 41 ms on entering Driving range.");
                file.Report.TurnedOff = () => new[] { "recording outfits" };
                OneHole(file, 1);
                Until(() => { file.Look(); return File.Exists(Path.Combine(reports, file.Name + ".txt")); });
                OneHole(file, 2);
                file.Finish("left after hole 2");
                file.Close();
            });
            Check(writer.Flush(20000), "reports are written behind the game");
            string text = File.ReadAllText(Path.Combine(reports, file.Name + ".txt"));
            Check(text.IndexOf("Practice run: 41 ms") is int practice && practice > 0 && practice < text.IndexOf("Hole 1 recorded") && text.Contains("The first frame: "), "the practice run comes before the hole, and the first frame's parts with it");
            Check(text.Contains("Hole 1 recorded") && text.Contains("Hole 2 recorded") && text.Contains("Poses 2") && text.Contains("1,000 frames"), "the report has every hole with its samples: " + text);
            Check(text.Contains("Turned off: recording outfits") && text.Contains("random number is 0") && text.Contains("1x Broken"), "what was turned off, what was noted and Unity's errors");
            Check(text.IndexOf("random number") == text.LastIndexOf("random number"), "a note is said once");
            Check(text.Contains("left after hole 2"), "and how it ended");

            for (int i = 0; i < 200; i++)
                writer.Write("many.txt", "version " + i);
            Check(writer.Flush(20000) && File.ReadAllText(Path.Combine(reports, "many.txt")) == "version 199", "the last version of a report wins");
            writer.Write("many.txt", () => null);
            writer.Write("never.txt", () => null);
            Check(writer.Flush(20000) && !File.Exists(Path.Combine(reports, "many.txt")) && !File.Exists(Path.Combine(reports, "never.txt")), "with nothing to say the one of an earlier time goes");

            string blocked = Sample.TempPath("txt");
            File.WriteAllText(blocked, "");
            List<string> lines = Logged(() =>
            {
                var bad = new Reports(blocked);
                bad.Write("a.txt", "a");
                bad.Flush(20000);
                bad.Write("b.txt", "b");
                bad.Flush(20000);
                bad.Look();
                bad.Look();
            });
            Check(lines.Count == 1 && lines[0].StartsWith("Warning: "), "reports that can't be written give one line: " + string.Join(" | ", lines));
        }
    }
}
