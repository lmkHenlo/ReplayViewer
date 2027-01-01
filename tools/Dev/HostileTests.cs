using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// Replays that somebody made to do harm. Unlike the tests of the reader, these also do with the hole what the viewer does:
    /// a file can unpack well and then keep the game busy for minutes.
    /// </summary>
    internal static partial class Tests
    {
        /// <summary>What any of it may take, in seconds. All of them take far less, and a busy computer is slow.</summary>
        private const double Patience = 4;

        private static void HostileTests()
        {
            LateSwings();
            Crowds();
            ManyShots();
            LongStays();
            TooLong();
            ChosenNames();
            SpelledDifferently();
            MadeUpNumbers();
            OddThings();
        }

        /// <summary>A player who is a ball, sizes without end and effects that the game can't have.</summary>
        private static void OddThings()
        {
            HoleTimeline hole = new HoleOf().Player(1, "Mossy").Here(1, EntityKind.Ball).Step(1, StepKind.Shown, 0, 1).Pose(1, 0, Somewhere).Size(2, 0, 2_000_000).Here(2, EntityKind.Spawned).Make(5);
            Check(Followed.Find(hole, new Watchables(hole).All.Last(), false, Ticks.From(1), out Followed ball) && ball.Aims == Stance.None && ball.P == Somewhere, "a camera can follow a player who is a ball");

            var part = new SegmentData { End = 10 };
            part.Entities.Add(new EntitySample { Id = 7, Kind = EntityKind.Spawned, Here = true, Key = "x" });
            part.Nodes.Add(new NodeSample { Id = 7, Node = 3, R = Quaternion.identity, S = new Vector3(2_000_000, -2_000_000, 1000) });
            part.Bursts.Add(new BurstSample { Key = "k", R = Quaternion.identity, S = Vector3.one * -1_500_000 });
            hole = HoleTimeline.Build(new HoleInfo(), new[] { part });
            hole.Entity(7).Node(3).At(0, out NodePose size);
            Check(size.S == new Vector3(10_000, -10_000, 1000) && hole.Bursts.All[0].S == Vector3.one * -10_000, "nothing is endlessly big, and the biggest of the game's own is as it was: " + size.S);
            Check(ModelSizes.LimitGolfer(new Vector3(2.2f, 300, -300)) == new Vector3(2.2f, 10, -10), "nor is a golfer");

            Check(Outfit.IsKey("261598e536d472d47952aa2feb91f695") && !Outfit.IsKey("261598e536d472d47952aa2feb91f69") && !Outfit.IsKey("../../some/other/thing/of/the/gam"), "a cosmetic has a number of the game's");
        }

        private static ChargeRules ChargesAs => new ChargeRules
        {
            SwingSeconds = 1, SwingRest = .05f, SwingOver = .15f, RocketLeast = .5f, RocketFull = 2, GiantLeast = .25f, GiantFull = 1.5f, RailgunSeconds = 1, FireballSeconds = 1.1667f
        };

        private static ScopeRules ScopesAs => new ScopeRules { Height = 1, FirstFov = 50, LastFov = 10, Seconds = .25f };

        /// <summary>Everything that the viewer does with a hole before it asks the engine for anything, then what a few frames ask.</summary>
        /// <returns>What took longest, in seconds.</returns>
        private static (double Seconds, string What) Play(HoleTimeline hole)
        {
            (double Seconds, string What) worst = (0, "");
            void Do(string what, Action work)
            {
                var watch = Stopwatch.StartNew();
                work();
                if (watch.Elapsed.TotalSeconds > worst.Seconds)
                    worst = (watch.Elapsed.TotalSeconds, what);
            }

            Watchables people = null;
            Do("who can be watched", () => people = new Watchables(hole));
            var events = new EventList(hole.Events, hole.Length);
            var known = new HoleEvents(events, hole.Info.Players, false);
            Do("the list of events", () =>
            {
                var lines = new EventLines(1, _ => true, _ => known) { Room = 500 };
                lines.Open(0);
                foreach (string name in known.Names.Take(3))
                    lines.Show(name, EventGroup.All);
                foreach (MatchEvent e in events.All)
                    EventWords.For(e, known.NameOf);
            });
            Standings standings = null;
            Do("the scores", () => standings = new Standings(hole, people.All));
            var screens = new RebuiltScreens(hole, ChargesAs);
            Do("everyone's display", screens.MakeAll);
            Do("lock-ons", () => new LockOns(hole));
            OverheadTexts texts = null;
            Do("the words over heads", () => texts = new OverheadTexts(hole, 20000, 30000));
            var aims = new RebuiltAims(hole, people, 15);
            Do("where everyone looks", aims.Work);
            Do("everyone's scopes", () =>
            {
                var scopes = new RebuiltScopes(hole, ScopesAs);
                for (int i = 1; i < people.All.Count; i++)
                    if (people.All[i].Track is EntityTrack player)
                        foreach (ScopeStay stay in scopes.Of(player))
                            if (aims.TryGet(i, out AimTrack aim) && aim != null)
                                scopes.View(player, stay, aim, Vector3.zero, stay.From);
            });
            Do("which sounds to make", () => SoundPlan.Of(hole.Sounds, hole.Length, (name, number) => new SoundAbout { Name = name, EndsItself = name.Length % 2 == 0, Farthest = 100 }));
            var viewer = new Viewer(hole);
            var shown = new List<OverheadText>();
            foreach (int time in new[] { 0, hole.Length / 2, hole.Length, int.MaxValue, -1 })
                Do("a frame", () =>
                {
                    foreach (EntityTrack thing in hole.Entities)
                    {
                        if (hole.PlaceOf(thing, time, out Vector3 p, out _) && !float.IsFinite(p.x + p.y + p.z))
                            throw new ArithmeticException("a place that is no number");
                        LastSeen.Of(thing, time, out _);
                    }
                    viewer.PlayerAt(time);
                    texts.At(time, shown);
                    for (int i = 0; i < people.All.Count; i++)
                    {
                        standings.At(i, time);
                        Followed.Find(hole, people.All[i], true, time, out _);
                    }
                    if (people.All[people.All.Count - 1].Track is EntityTrack last)
                        for (int slot = 0; slot < ScreenSlots.Count; slot++)
                            screens.Of(last).At(time, (byte)slot);
                });
            return worst;
        }

        private static void PlaysSoon(HoleTimeline hole, string what)
        {
            (double seconds, string slowest) = Play(hole);
            Check(seconds < Patience, $"{what}: nothing keeps the game waiting ({slowest} takes {seconds:F2} s)");
        }

        /// <summary>Players who stand beside each other, each with the same to do.</summary>
        private static HoleInfo Crowd(SegmentData first, SegmentData all, int players, Action<int> each = null)
        {
            var info = new HoleInfo();
            for (int i = 1; i <= players; i++)
            {
                if (info.Players.Count < ReplayLimits.MaxPlayers)
                    info.Players.Add(new PlayerRecord { Id = i, Name = "P" + i, Me = i == 1 });
                first.Entities.Add(new EntitySample { Id = i, Kind = EntityKind.Player, Here = true, Key = "" });
                all.Poses.Add(new PoseSample { Id = i, P = new Vector3(i, 0, 0), R = Quaternion.identity });
                all.Steps.Add(new StepSample { Id = i, Kind = StepKind.Look, Value = Visible, Text = "" });
                each?.Invoke(i);
            }
            return info;
        }

        private static string Saved(HoleInfo info, SegmentData first, params SegmentData[] parts) =>
            WithBlocks(new[] { Written(info).Concat(Packed(first)).ToArray() }.Concat(parts.Select(Packed)).ToArray());

        /// <summary>A swing that begins or ends at the last moment there can be.</summary>
        private static void LateSwings()
        {
            SegmentData Swing(int last)
            {
                var all = new SegmentData { End = last };
                all.Poses.Add(new PoseSample { Id = 2, R = Quaternion.identity });
                all.Steps.Add(new StepSample { Id = 2, Kind = StepKind.Look, Value = Visible, Text = "" });
                all.Anims.Add(new AnimSample { Id = 2, Layer = SwingStates.Arms, State = SwingStates.Charging[0] });
                all.Numbers.Add(new NumberSample { Id = 2, Slot = SwingStates.Charge });
                all.Numbers.Add(new NumberSample { Id = 2, Slot = SwingStates.Charge, Time = last - 1000, Value = .2f });
                all.Numbers.Add(new NumberSample { Id = 2, Slot = SwingStates.Charge, Time = last, Value = 1 });
                all.Poses.Add(new PoseSample { Id = 2, Time = last, R = Quaternion.identity });
                return all;
            }
            var info = new HoleInfo { Players = { new PlayerRecord { Id = 2, Name = "Other" } } };
            var first = new SegmentData { Entities = { new EntitySample { Id = 2, Kind = EntityKind.Player, Here = true, Key = "" } } };
            // Not from a file: this is how late a time can be at all.
            PlaysSoon(HoleTimeline.Build(info, new[] { first, Swing(int.MaxValue) }), "a swing up to the end of time");
            PlaysSoon(Load(Saved(info, first, Swing(ReplayLimits.MaxTicks))), "a swing that lasts a day");
            HoleTimeline late = Load(Saved(info, first, Swing(Second), Swing(ReplayLimits.MaxTicks + 1)));
            Check(late.Length == Second && late.LostBlocks == 1, "a time that no hole has is damage like any other");
            byte[] end = BitConverter.GetBytes(ReplayLimits.MaxTicks + 1);
            var file = new MemoryStream();
            using (var writer = new ReplayWriter(file, new ReplayInfo()))
            {
                byte[] start = Written(info).Concat(Packed(first)).ToArray(), part = Packed(Swing(Second));
                writer.Append(ChunkType.HoleStart, 0, start, start.Length);
                writer.Append(ChunkType.Segment, 0, part, part.Length);
                writer.Append(ChunkType.HoleEnd, 0, end, end.Length);
            }
            string path = Sample.TempPath("sbgreplay");
            File.WriteAllBytes(path, file.ToArray());
            Check(Load(path).Length == Second, "and so is an end that late");
        }

        private static void Crowds()
        {
            SegmentData first = new SegmentData(), all = new SegmentData { End = Second };
            HoleInfo info = Crowd(first, all, 3000, i => all.Anims.Add(new AnimSample { Id = i, Layer = SwingStates.Arms, State = SwingStates.Charging[0] }));
            HoleTimeline hole = Load(Saved(info, first, all));
            Check(hole.Entities.Count == ReplayLimits.MaxPlayers && hole.HasMore && hole.Info.Players.Count == ReplayLimits.MaxPlayers, $"no more players than a lobby can have: {hole.Entities.Count} of 3000");
            PlaysSoon(hole, "a thousand players");

            first = new SegmentData();
            all = new SegmentData { End = Second };
            info = Crowd(first, all, 500);
            for (int i = 0; i < 50_000; i++)
            {
                first.Entities.Add(new EntitySample { Id = 1000 + i, Kind = EntityKind.Ball, Here = true, Key = "", Owner = 1 + i % 500 });
                all.Poses.Add(new PoseSample { Id = 1000 + i, R = Quaternion.identity });
                all.Steps.Add(new StepSample { Id = 1000 + i, Kind = StepKind.Shown, Value = 1, Text = "" });
            }
            hole = Load(Saved(info, first, all));
            Check(hole.Entities.Count(one => one.Kind == EntityKind.Ball) == ReplayLimits.MaxBalls && hole.HasMore, "nor more balls than they could have");
            PlaysSoon(hole, "50,000 balls");
            Check(new Watchables(hole).All.All(one => one.HasBall), "and everyone still has theirs");

            info = new HoleInfo();
            for (int i = 0; i < 900; i++)
                info.Players.Add(new PlayerRecord { Id = 1, Name = "P" + i });
            hole = HoleTimeline.Build(info, new[] { new SegmentData() });
            Check(hole.Info.Players.Count == 1 && hole.Info.Players[0].Name == "P899" && info.Players.Count == 900, "a player who is listed over and over is one, and the last that is said holds");

            HoleTimeline real = Load(Sample.Match(16, 60));
            Check(!real.HasMore && !real.IsCut, "a real match has room");
        }

        /// <summary>Railgun shots that each come a little closer to when an aim ended, as they are saved from last to first.</summary>
        private static void ManyShots()
        {
            const int Players = 300, Shots = 1000;
            SegmentData first = new SegmentData(), all = new SegmentData { End = Ticks.From(20) };
            HoleInfo info = Crowd(first, all, Players, i => all.Steps.Add(new StepSample { Id = i, Kind = StepKind.RightHand, Value = (int)EquipmentType.Railgun, Text = "" }));
            int last = Ticks.From(10);
            for (int i = 0; i < 2 * Players; i++)
                all.Steps.Add(new StepSample { Id = 2, Kind = StepKind.Look, Time = last - 2 * Players + i, Value = i % 2 == 0 ? Aims : Visible, Text = "" });
            for (int i = 0; i < Shots; i++)
            {
                int id = 5000 + i, time = last + Shots - i;
                all.Entities.Add(new EntitySample { Id = id, Kind = EntityKind.Effect, Here = true, Time = time, Key = "RailgunShoot" });
                all.Poses.Add(new PoseSample { Id = id, Time = time, P = new Vector3(2, 1, 1), R = Quaternion.identity });
            }
            PlaysSoon(Load(Saved(info, first, all)), $"{Shots} railgun shots among {Players} players");
        }

        /// <summary>A small file of players who do nothing for hours.</summary>
        private static void LongStays()
        {
            SegmentData first = new SegmentData(), all = new SegmentData { End = ReplayLimits.MaxTicks };
            HoleInfo info = Crowd(first, all, 200);
            for (int i = 1; i <= 200; i++)
                all.Poses.Add(new PoseSample { Id = i, Time = ReplayLimits.MaxTicks, R = Quaternion.identity });
            HoleTimeline hole = Load(Saved(info, first, all));
            var people = new Watchables(hole);
            var counted = new List<int>();
            var aims = new RebuiltAims(hole, people, 15, (_, player, __) =>
            {
                counted.Add(RebuiltAim.CountFor(hole, player));
                return new AimTrack(1);
            });
            aims.Work();
            Check(counted.Count > 0 && counted.Sum() <= RebuiltAims.Most && counted.Sum() + counted[0] > RebuiltAims.Most, $"the aims of all together have a limit: {counted.Count} players with {counted[0]} moments each");
            Check(aims.IsDone && aims.Problem is ReplayFormatException && aims.TryGet(199, out AimTrack none) && none == null, "those over it count as not known, and nobody waits for them");
            Check(64 * 60 * 60 * 30 < RebuiltAims.Most, "64 players have room for an hour");
        }

        /// <summary>A hole that takes more memory than there is for one is shown as far as it goes.</summary>
        private static void TooLong()
        {
            const int Things = 2000, Each = 200;
            var first = new SegmentData();
            for (int i = 0; i < Things; i++)
                first.Comes(10 + i, 0);
            var info = new HoleInfo();
            var parts = new List<byte[]>();
            for (int part = 0; part < 30; part++)
            {
                var data = new SegmentData { Start = part * Second, End = (part + 1) * Second };
                for (int k = 0; k < Each; k++)
                    for (int i = 0; i < Things; i++)
                        data.Poses.Add(new PoseSample { Id = 10 + i, Time = part * Second + k * (Second / Each), P = new Vector3(k & 1, 0, 0), R = Quaternion.identity });
                data.Events.Add(new MatchEvent { Time = part * Second + 5, Kind = EventKind.Popup, Actor = part, Text = "" });
                parts.Add(Packed(data));
                data.Poses.Clear();
            }
            string path = WithBlocks(new[] { Written(info).Concat(Packed(first)).ToArray() }.Concat(parts).ToArray());
            HoleTimeline hole = null;
            long peak = PeakOf(() => hole = Load(path));
            Check(hole.IsCut && hole.LostBlocks == 0 && !hole.HasMore, "a hole that is too long is cut, not damaged");
            Check(hole.Length > 5 * Second && hole.Length < 30 * Second && hole.Length % Second == 0, $"it ends with the last part that had room: {hole.Length / Second} of 30 s");
            Check(hole.Entities.All(one => one.Pose.Find(hole.Length - 1) == hole.Length / Second * Each - 1), "all up to there is in it");
            Check(hole.Events.Count == hole.Length / Second && hole.Bytes > 300_000_000, $"with what happened ({hole.Bytes / 1e6:F0} MB)");
            Check(peak < 1_000_000_000, $"and it takes no more than others ({peak / 1e6:F0} MB at most)");

            // The list of events reads it in its own way, and has all of them until the hole is shown.
            using (ReplayReader reader = ReplayReader.Open(path))
            {
                var reading = new EventReading(reader, reader.ReadIndex(out _)[0], new MemoryBudget());
                HoleEvents all;
                while ((all = reading.Step()) == null)
                {
                }
                HoleEvents known = all;
                var lines = new EventLines(1, _ => true, _ => known) { Room = 500 };
                lines.Open(0);
                lines.Choose(0, 29);
                lines.Comes(0);
                Check(all.List.All.Count == 30 && lines.Chosen == (0, 29), "an event of the list can be chosen");
                known = new HoleEvents(new EventList(hole.Events, hole.Length), hole.Info.Players, false);
                lines.Comes(0);
                Check(lines.Chosen == null, "one that turns out to be past the end isn't chosen any more");
                lines.Choose(0, 2);
                lines.Comes(0);
                Check(lines.Chosen == (0, 2), "any other still is");
            }
        }

        /// <summary>Texts that all have the same place in the runtime's own dictionaries: two ways through each step that end alike.</summary>
        private static List<string> SamePlace(int count)
        {
            int ways = 1;
            while (1 << ways < count)
                ways++;
            var steps = new (char A, char B, char C, char D)[(ways + 1) / 2];
            int hash = 5381;
            for (int i = 0; i < steps.Length; i++)
                steps[i] = Next(ref hash);
            return Enumerable.Range(0, count).Select(k =>
            {
                var text = new char[steps.Length * 4];
                for (int i = 0; i < steps.Length * 2; i++)
                {
                    (char a, char b, char c, char d) = steps[i / 2];
                    bool other = (k >> i & 1) != 0;
                    text[i / 2 * 4 + i % 2] = other ? c : a;
                    text[i / 2 * 4 + 2 + i % 2] = other ? d : b;
                }
                return new string(text);
            }).ToList();

            static (char, char, char, char) Next(ref int hash)
            {
                for (int a = 'A'; a <= 'Z'; a++)
                    for (int b = 'A'; b <= 'z'; b++)
                    {
                        int end = unchecked((hash * 33 ^ a) * 33 ^ b), d = unchecked((hash * 33 ^ (a ^ 1)) * 33) ^ end;
                        if (d < '0' || d > 'z')
                            continue;
                        hash = end;
                        return ((char)a, (char)b, (char)(a ^ 1), (char)d);
                    }
                throw new InvalidOperationException();
            }
        }

        /// <summary>The runtime's own way, for a text of an even length.</summary>
        private static int UsualPlace(string text)
        {
            int a = 5381, b = 5381;
            for (int i = 0; i < text.Length; i += 2)
            {
                a = unchecked(a * 33 ^ text[i]);
                b = unchecked(b * 33 ^ text[i + 1]);
            }
            return unchecked(a + b * 1566083941);
        }

        private static void ChosenNames()
        {
            List<string> texts = SamePlace(40_000);
            Check(texts.Distinct().Count() == texts.Count && texts.Select(UsualPlace).Distinct().Count() == 1, "40,000 texts that are all in one place");
            Check(texts.Select(FileText.Keys.GetHashCode).Distinct().Count() > 39_000 && texts.Select(text => FileText.Keys.GetHashCode((EntityKind.Effect, text))).Distinct().Count() > 39_000
                  && texts.Select(text => FileText.Keys.GetHashCode((1, text))).Distinct().Count() > 39_000, "are apart for the mod");
            Check(FileText.Keys.GetHashCode("odd") == FileText.Keys.GetHashCode(new string("odd".ToCharArray())) && FileText.Keys.GetHashCode((string)null) == FileText.Keys.GetHashCode(""), "one text is always in the same place");
            Check(FileText.Keys.Equals((1, "a"), (1, "a")) && !FileText.Keys.Equals((1, "a"), (2, "a")) && !FileText.Keys.Equals((EntityKind.Ball, "a"), (EntityKind.Effect, "a")) && !FileText.Keys.Equals((1, "a"), (1, "b")), "and two are only the same when all of them is");

            SegmentData first = new SegmentData(), all = new SegmentData { End = 1 };
            for (int i = 0; i < texts.Count; i++)
                first.Entities.Add(new EntitySample { Id = 1 + i, Kind = EntityKind.Effect, Here = true, Key = texts[i] });
            string path = Saved(new HoleInfo(), first, all);
            var watch = Stopwatch.StartNew();
            HoleTimeline hole = Load(path);
            ModelNeeds.Of(hole.Entities);
            Check(hole.Entities.Count == texts.Count && watch.Elapsed.TotalSeconds < Patience, $"so a hole full of them loads at once ({watch.Elapsed.TotalSeconds:F2} s)");

            var sounds = new SegmentData { End = 1 };
            foreach (string text in texts)
                sounds.SoundNames.Add(new SoundNameSample { Key = text });
            var bursts = texts.Select(text => new BurstSample { Key = text, R = Quaternion.identity }).ToList();
            watch.Restart();
            new SoundBook().Add(sounds, new MemoryBudget());
            new BurstTrack().Add(bursts, new MemoryBudget());
            Check(watch.Elapsed.TotalSeconds < Patience, $"and so do sounds and effects with such names ({watch.Elapsed.TotalSeconds:F2} s)");
        }

        private static void SpelledDifferently()
        {
            Check(FileText.TryName("RightHand", out StepKind hand) && hand == StepKind.RightHand, "a name of the game's is read");
            string number = ((int)StepKind.RightHand).ToString();
            Check(new[] { number, "+" + number, "0" + number, " RightHand", "RightHand ", "RightHand,RightHand", "righthand", "", null }.All(name => !FileText.TryName(name, out StepKind _)), "but only as it is written");
            Check(FileText.TryName("250", out StepKind unnamed) && (int)unnamed == 250 && !FileText.TryName("0250", out StepKind _), "one that had no name when it was recorded is saved as its number");
        }

        /// <summary>Numbers anywhere in a file that nobody would save. What still loads has to play.</summary>
        private static void MadeUpNumbers()
        {
            string match = Sample.TempPath("sbgreplay");
            Sample.WriteBusyMatch(match, 5, 6);
            var blocks = new List<(ChunkType Type, byte[] Bytes)>();
            using (ReplayReader reader = ReplayReader.Open(match))
                foreach (ChunkRef chunk in reader.ReadIndex(out _)[0].Chunks)
                    blocks.Add((chunk.Type, reader.Read(chunk)));
            int played = 0;
            (double Seconds, string What) worst = (0, "");
            for (int seed = 0; seed < 120; seed++)
            {
                var random = new System.Random(seed);
                var file = new MemoryStream();
                using (var writer = new ReplayWriter(file, new ReplayInfo()))
                    foreach ((ChunkType type, byte[] bytes) in blocks)
                    {
                        byte[] now = (type == ChunkType.Segment || type == ChunkType.HoleStart) && random.Next(2) == 0 ? Odd(bytes, type == ChunkType.HoleStart, random) : bytes;
                        writer.Append(type, 0, now, now.Length);
                    }
                string path = Sample.TempPath("sbgreplay");
                File.WriteAllBytes(path, file.ToArray());
                try
                {
                    (double Seconds, string What) took = Play(Load(path));
                    played++;
                    if (took.Seconds > worst.Seconds)
                        worst = (took.Seconds, took.What + ", seed " + seed);
                }
                catch (ReplayFormatException)
                {
                }
                catch (Exception e)
                {
                    Check(false, $"made-up numbers, seed {seed}: {e}");
                }
                File.Delete(path);
            }
            Check(played > 60 && worst.Seconds < Patience, $"made-up numbers: {played} of 120 files play, and the slowest part of any is {worst.What} with {worst.Seconds:F2} s");
        }

        /// <summary>A block with a few of its values changed, packed again so that all else about it is right.</summary>
        private static byte[] Odd(byte[] block, bool isStart, System.Random random)
        {
            int[] whole = { 0, 1, -1, 2, 7, int.MaxValue, int.MaxValue - 1, int.MinValue, 1_000_000, ReplayLimits.MaxTicks };
            float[] floats = { 0, float.NaN, float.PositiveInfinity, 1e9f, -1e9f, 3e38f, 1e-40f };
            var bytes = new ByteReader(block);
            HoleInfo info = isStart ? HoleInfo.Read(bytes) : null;
            SegmentData data = new SegmentData();
            SegmentCodec.Unpack(bytes, data);

            int Any() => random.Next(4) == 0 ? random.Next(40) : whole[random.Next(whole.Length)];
            float Some() => floats[random.Next(floats.Length)];
            int Somebody() => data.Entities.Count > 0 && random.Next(2) == 0 ? data.Entities[random.Next(data.Entities.Count)].Id : Any();
            bool Maybe() => random.Next(3) == 0;
            void One<T>(List<T> all, Func<T, T> change)
            {
                if (all.Count > 0)
                {
                    int i = random.Next(all.Count);
                    all[i] = change(all[i]);
                }
            }

            for (int n = random.Next(1, 12); n > 0; n--)
            {
                // The last of a list can have any time that comes after the others.
                int late = random.Next(2) == 0 ? ReplayLimits.MaxTicks : data.End;
                switch (random.Next(11))
                {
                    case 0:
                        One(data.Entities, s => { s.Kind = Maybe() ? (EntityKind)random.Next(13) : s.Kind; s.Here ^= Maybe(); s.Owner = Somebody(); s.Key = Maybe() ? "RailgunShoot" : s.Key; return s; });
                        break;
                    case 1:
                        One(data.Poses, s => { s.Carrier = Maybe() ? Somebody() : s.Carrier; s.P.y = Some(); s.Mark = (Mark)random.Next(5); return s; });
                        break;
                    case 2:
                        One(data.Anims, s => { s.Phase = Some(); s.Blend = Some(); s.State = Maybe() ? SwingStates.Charging[0] : s.State; return s; });
                        break;
                    case 3:
                        One(data.Numbers, s => { s.Value = Some(); return s; });
                        break;
                    case 4:
                        One(data.Steps, s => { s.Value = Any(); return s; });
                        break;
                    case 5:
                        One(data.Nodes, s => { s.S.y = Some(); s.P.x = Some(); return s; });
                        break;
                    case 6:
                        One(data.Camera, s => { s.Fov = Some(); s.FirstPerson ^= true; return s; });
                        break;
                    case 7:
                        One(data.Screen, s => { s.Slot = (byte)random.Next(ScreenSlots.Count); s.Value = Maybe() ? Any() : Some(); return s; });
                        break;
                    case 8:
                        One(data.Events, s => { s.Kind = (EventKind)random.Next(20); s.Actor = Somebody(); s.Target = Somebody(); s.Icon = Any(); s.Number = Any(); return s; });
                        break;
                    case 9 when data.Entities.Count > 0:
                        // Something goes on for very long: a swing, a pose, an aim.
                        int id = Somebody();
                        data.End = late;
                        data.Anims.Add(new AnimSample { Id = id, Time = late, Layer = SwingStates.Arms, State = SwingStates.Charging[0] });
                        data.Numbers.Add(new NumberSample { Id = id, Time = late, Slot = SwingStates.Charge, Value = .5f });
                        data.Poses.Add(new PoseSample { Id = id, Time = late, R = Quaternion.identity });
                        break;
                    default:
                        if (info != null)
                            foreach (PlayerRecord player in info.Players)
                            {
                                player.Id = Maybe() ? Any() : player.Id;
                                player.Me = Maybe();
                                player.Team = Any();
                            }
                        break;
                }
            }
            var to = new ByteWriter();
            info?.Write(to);
            SegmentCodec.Pack(data, to);
            return to.Buffer.Take(to.Length).ToArray();
        }
    }
}
