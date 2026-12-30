using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>Which sounds are saved, how, and what becomes of them when part of a file is lost.</summary>
    internal static partial class Tests
    {
        private static void SoundTests()
        {
            WhichSounds();
            SoundBlocks();
            BadSoundBlocks();
            SoundsOfAHole();
            SoundsBetweenSamples();
            SoundsAfterALoss();
            SoundsInAFile();
            TooManySounds();
            SoundsInTheReport();
        }

        private static void WhichSounds()
        {
            string[] kept =
            {
                "event:/SFX/Player/Footstep", "event:/SFX/UI/Game Match UI/Start Whistle", "event:/SFX/Announcer/In Game/Nice Shot", "event:/Music/Lava Theme", "event:/Ambience/Wind",
                "snapshot:/underwater", "event:/SFX/General/Hole Countdown Timer", "{0a1b2c3d-0000-0000-0000-000000000000}", "",
            };
            string[] left =
            {
                "event:/Voice Chat", "event:/Voice Chat/Whisper", "event:/SFX/UI/General UI/Select", "event:/SFX/UI/Pause Menu UI/Hover", "event:/SFX/UI/Game Match UI/Select", "event:/Music/Main Menu Music",
                "event:/SFX/Announcer/Main Menu/Super Battle Golf", "snapshot:/menu",
            };
            Check(kept.All(name => !SoundRules.IsLeftOut(name)), "the match's sounds are recorded: " + string.Join(", ", kept.Where(SoundRules.IsLeftOut)));
            Check(left.All(SoundRules.IsLeftOut), "voice chat and menus are not: " + string.Join(", ", left.Where(name => !SoundRules.IsLeftOut(name))));
            Check(SoundRules.IsOfCamera("event:/Ambience/Wind", "Panning") && SoundRules.IsOfCamera("event:/Ambience/City ambience", "Panning"), "which way the wind blows past the camera isn't saved");
            Check(!SoundRules.IsOfCamera("event:/Ambience/Wind", "Wind Speed") && !SoundRules.IsOfCamera("event:/SFX/Projectile/Homing Incoming", "Panning"), "but how strong it is, and where a rocket comes from");
        }

        // Shorthands for what happens to a sound.
        private static void Hears(this SegmentData to, int id, double at, SoundChange change, string key = null, double age = 0) =>
            to.Sounds.Add(new SoundSample { Id = id, Time = Ticks.From(at), Change = change, Key = key, Age = Ticks.From(age) });

        private static void HearsAt(this SegmentData to, int id, double at, float x, int on = 0) =>
            to.SoundPlaces.Add(new SoundPlaceSample { Id = id, Time = Ticks.From(at), P = new Vector3(x, 2, -3), On = on });

        private static void Sets(this SegmentData to, int id, double at, uint node, float value) =>
            to.SoundValues.Add(new SoundValueSample { Id = id, Time = Ticks.From(at), Node = node, Value = value });

        private static byte[] PackedSounds(SegmentData data)
        {
            var to = new ByteWriter();
            SegmentCodec.PackSounds(data, to);
            return to.Buffer.Take(to.Length).ToArray();
        }

        private static readonly uint _intensity = NodePath.Hash("intensity");

        private static SegmentData SomeSounds() => Part(2, 4, d =>
        {
            d.Hears(7, 2, SoundChange.GoesOn, "event:/SFX/Golf Cart/Engine", 1.5);
            d.Hears(8, 2.5, SoundChange.Starts, "event:/SFX/Player/Footstep");
            d.Hears(7, 3, SoundChange.Stops);
            d.Hears(8, 3.25, SoundChange.Over);
            d.Hears(9, 3.5, SoundChange.Starts, "event:/SFX/Player/Footstep");
            d.Hears(9, 3.5, SoundChange.IsCut);
            d.HearsAt(7, 2, .5f, 12);
            d.HearsAt(8, 2.5, -1234.5f);
            d.HearsAt(9, 3.5, 0, SoundPlaceSample.OnCamera);
            d.Sets(7, 2, _intensity, .25f);
            d.Sets(7, 2.1, _intensity, .5f);
            d.Sets(7, 2.1, SoundValueSample.Volume, .75f);
            d.SoundNames.Add(new SoundNameSample { Time = Ticks.From(2.5), Key = "event:/SFX/Player/Footstep", A = int.MinValue, B = -1, C = 0, D = int.MaxValue });
        });

        private static void SoundBlocks()
        {
            SegmentData data = SomeSounds(), back = new SegmentData();
            byte[] packed = PackedSounds(data);
            SegmentCodec.UnpackSounds(new ByteReader(packed), back);
            Check(back.Start == data.Start && back.End == data.End, "a block of sounds knows its time");
            Check(back.Sounds.Select(s => (s.Id, s.Time, s.Change, s.Key, s.Age)).SequenceEqual(data.Sounds.Select(s => (s.Id, s.Time, s.Change, s.Key ?? "", s.Age))), "what happens to sounds comes back");
            Check(back.SoundPlaces.Select(s => (s.Id, s.Time, s.P.x, s.P.y, s.P.z, s.On)).SequenceEqual(data.SoundPlaces.Select(s => (s.Id, s.Time, s.P.x, s.P.y, s.P.z, s.On))), "so do their places");
            Check(back.SoundValues.Select(s => (s.Id, s.Time, s.Node, s.Value)).SequenceEqual(data.SoundValues.Select(s => (s.Id, s.Time, s.Node, s.Value))), "their volume and settings");
            Check(back.SoundNames.Single() is { Key: "event:/SFX/Player/Footstep", A: int.MinValue, B: -1, C: 0, D: int.MaxValue }, "and the engine's number for a name");

            SegmentData odd = Part(2, 4, d =>
            {
                d.Hears(1, 9, SoundChange.Starts, "a", -5);
                d.HearsAt(1, 3, float.NaN);
                d.HearsAt(1, 3, 30_000);
                d.Sets(1, 1, 5, float.PositiveInfinity);
            });
            SegmentCodec.UnpackSounds(new ByteReader(PackedSounds(odd)), back);
            Check(back.Sounds.Single() is { Age: 0 } late && late.Time == Ticks.From(4) && back.SoundPlaces.Count == 0 && back.SoundValues.Single() is { Value: 0 } early && early.Time == Ticks.From(2),
                "what makes no sense is left out or moved to where it does");
            // With the same packer, so nothing of one kind of block may be left for the next.
            var segment = new ByteWriter();
            SegmentCodec.Pack(Part(0, 2, d => { d.Comes(1, 0); d.Is(1, 1, 5); }), segment);
            Check(PackedSounds(data).SequenceEqual(packed), "what is packed doesn't depend on what was before it");
        }

        private static void BadSoundBlocks()
        {
            byte[] packed = PackedSounds(SomeSounds());
            bool Survives(byte[] bytes)
            {
                try
                {
                    var to = new SegmentData();
                    SegmentCodec.UnpackSounds(new ByteReader(bytes), to);
                    // Damage that gives something sensible can't be told, and has to be harmless.
                    var book = new SoundBook();
                    book.Add(to, new MemoryBudget());
                    book.Add(to, new MemoryBudget());
                    book.End(to.End);
                    return to.Sounds.TrueForAll(s => s.Key != null && s.Age >= 0 && s.Time >= to.Start && s.Time <= to.End) && to.SoundPlaces.TrueForAll(s => SegmentCodec.CanSave(s.P * .999f))
                           && to.SoundValues.TrueForAll(s => float.IsFinite(s.Value)) && book.All.All(s => s.To >= s.From);
                }
                catch (ReplayFormatException)
                {
                    return true;
                }
            }
            Check(Enumerable.Range(0, packed.Length).All(length => Survives(packed.Take(length).ToArray())), "a block of sounds that is cut off is refused");
            Check(Enumerable.Range(0, 6000).All(i => Survives(Flip(packed, i))), "and one that is damaged, or it makes sense");
        }

        private static void SoundsOfAHole()
        {
            HoleTimeline hole = Build(new[]
            {
                Part(0, 0, d => { d.Hears(1, 0, SoundChange.Starts, "Wind", 30); d.Sets(1, 0, 5, .5f); }),
                Part(0, 2, d =>
                {
                    d.Hears(1, 0, SoundChange.GoesOn, "Wind", 30);
                    d.Sets(1, 0, 5, .5f);
                    d.Hears(2, 1, SoundChange.Starts, "Swing");
                    d.HearsAt(2, 1, 4);
                    d.Hears(2, 1.5, SoundChange.Over);
                    d.Hears(3, 1.75, SoundChange.Starts, "Engine");
                }),
                Part(2, 4, d =>
                {
                    d.Hears(1, 2, SoundChange.GoesOn, "Wind", 32);
                    d.Hears(3, 2, SoundChange.GoesOn, "Engine", .25);
                    d.Hears(3, 3, SoundChange.Stops);
                    d.Hears(3, 3.5, SoundChange.Over);
                }),
            });
            SoundBook book = hole.Sounds;
            Check(book.Count == 3 && book.All.Select(s => s.Key).SequenceEqual(new[] { "Wind", "Swing", "Engine" }), "a hole has each sound once, however many blocks name it: " + book.Count);
            Sound wind = book.All[0], swing = book.All[1], engine = book.All[2];
            Check(wind.From == Ticks.From(-30) && wind.To == hole.Length && wind.Stopped < 0 && wind.Value(5).At(0) == .5f && wind.Place == null, "one that was going already began before the hole and ends with it");
            Check(swing.From == Ticks.From(1) && swing.To == Ticks.From(1.5) && swing.Stopped < 0 && swing.Place.At(0, out int on).x == 4 && on == 0, "one that ends by itself was never stopped");
            Check(engine.Stopped == Ticks.From(3) && !engine.WasCut && engine.To == Ticks.From(3.5), "one that is stopped fades out until it is over");
            Check(Build(new[] { Part(0, 0), Part(0, 2, d => d.Is(1, 1, 1)) }).Sounds.Count == 0, "a replay from before has none");
        }

        private static void SoundsBetweenSamples()
        {
            HoleTimeline hole = Build(new[]
            {
                Part(0, 0),
                Part(0, 9, d =>
                {
                    d.Hears(1, 1, SoundChange.Starts, "Engine");
                    d.Sets(1, 1, 5, 0);
                    d.Sets(1, 5, 5, 1);
                    d.Sets(1, 5.1, 5, 0);
                    d.HearsAt(1, 1, 0);
                    d.HearsAt(1, 1.1, 10);
                    d.HearsAt(1, 3, 20, 7);
                }),
            });
            Sound engine = hole.Sounds.All[0];
            SoundValueTrack value = engine.Value(5);
            float At(double time) => value.At(Ticks.From(time));
            Check(At(0) == 0 && At(3) == 0 && At(4.8) == 0 && At(5) == 1 && At(9) == 0, "a value holds until just before the next");
            Check(At(4.95) > .4f && At(4.95) < .7f && Math.Abs(At(5.05) - .5f) < .01f, $"and gets there without a jump: {At(4.95)}, {At(5.05)}");
            Check(Math.Abs(engine.Place.At(Ticks.From(1.05), out _).x - 5) < .1f && engine.Place.At(Ticks.From(2.99), out int before).x == 10 && before == 0 && engine.Place.At(Ticks.From(3), out int after).x == 20 && after == 7,
                "a place does the same, but not from one thing to another");
            // Whichever way the time goes.
            int[] times = Enumerable.Range(0, 900).Select(i => i * Ticks.PerSecond / 100).ToArray();
            float[] forward = times.Select(value.At).ToArray();
            Check(times.Reverse().Select(value.At).Reverse().SequenceEqual(forward), "in reverse it is the same");
        }

        private static List<SegmentData> LosableSounds() => new List<SegmentData>
        {
            Part(0, 0, d => { d.Comes(1, 0); d.Hears(1, 0, SoundChange.Starts, "Wind", 5); }),
            Part(0, 2, d => { d.Is(1, 1, 1); d.Hears(1, 0, SoundChange.GoesOn, "Wind", 5); d.Hears(2, 1, SoundChange.Starts, "Engine"); d.Sets(2, 1, 5, .2f); }),
            Part(2, 4, d =>
            {
                d.Is(1, 3, 2);
                d.Hears(1, 2, SoundChange.GoesOn, "Wind", 7);
                d.Hears(2, 2, SoundChange.GoesOn, "Engine", 1);
                d.Sets(2, 2, 5, .2f);
                d.Sets(2, 3, 5, .8f);
                d.Hears(1, 3, SoundChange.Over);
                d.Hears(3, 3, SoundChange.Starts, "Charge");
            }),
            Part(4, 6, d =>
            {
                d.Is(1, 5, 3);
                d.Hears(2, 4, SoundChange.GoesOn, "Engine", 3);
                d.Sets(2, 4, 5, .8f);
                d.Hears(3, 4, SoundChange.GoesOn, "Charge", 1);
                d.Hears(2, 5, SoundChange.Over);
                d.Hears(3, 5, SoundChange.Over);
            }),
            Part(6, 8, d => d.Is(1, 7, 4)),
            Part(8, 10, d => d.Is(1, 9, 5)),
        };

        /// <summary>The hole of these parts as a file, with some of its blocks of sounds damaged.</summary>
        private static HoleTimeline WithLost(List<SegmentData> parts, params int[] lost)
        {
            HoleTimeline read = null;
            ReadBack(FileOf(parts.ToArray()), (reader, index) =>
            {
                int[] blocks = Enumerable.Range(0, index.Chunks.Count).Where(i => index.Chunks[i].Type == ChunkType.Sounds).ToArray();
                foreach (int one in lost)
                {
                    ChunkRef chunk = index.Chunks[blocks[one]];
                    chunk.Offset += 3;
                    index.Chunks[blocks[one]] = chunk;
                }
                read = HoleTimeline.Load(reader, index);
            });
            return read;
        }

        private static void SoundsAfterALoss()
        {
            string Told(HoleTimeline hole) => string.Join(", ", hole.Sounds.All.Select(s => FormattableString.Invariant($"{s.Key} {Ticks.ToSeconds(s.From)} to {Ticks.ToSeconds(s.To)}")));
            HoleTimeline whole = WithLost(LosableSounds()), second = WithLost(LosableSounds(), 2), last = WithLost(LosableSounds(), 3);
            Check(Told(whole) == "Wind -5 to 3, Engine 1 to 5, Charge 3 to 5" && whole.LostBlocks == 0, "a whole file: " + Told(whole));
            Check(Told(second) == "Wind -5 to 2, Engine 1 to 5, Charge 3 to 5" && second.LostBlocks == 1,
                "after a lost block one goes on, one that ended in it is over from there, and one that began in it is known again: " + Told(second));
            Sound engine = second.Sounds.All[1];
            Check(Math.Abs(engine.Value(5).At(Ticks.From(2)) - .2f) < .001f && Math.Abs(engine.Value(5).At(Ticks.From(4)) - .8f) < .001f, "with the values it has by then");
            Check(Told(last) == "Wind -5 to 3, Engine 1 to 4, Charge 3 to 4" && last.LostBlocks == 1, "when nothing is going after the lost block, nothing goes on: " + Told(last));
            HoleTimeline skipped = null;
            ReadBack(FileOf(LosableSounds().ToArray()), (reader, index) =>
            {
                index.Chunks.RemoveAt(index.Chunks.FindLastIndex(index.Chunks.FindLastIndex(c => c.Type == ChunkType.Sounds) - 1, c => c.Type == ChunkType.Sounds));
                skipped = HoleTimeline.Load(reader, index);
            });
            Check(Told(skipped) == "Wind -5 to 2, Engine 1 to 5, Charge 3 to 5", "a block that can't even be told to be one of sounds doesn't make two of one: " + Told(skipped));
            Check(Told(WithLost(LosableSounds(), 0, 1, 2, 3)) == "" && WithLost(LosableSounds(), 0, 1, 2, 3).Entity(1).Pose.Count == 5, "without any of them the rest of the hole is all there");
        }

        private static void SoundsInAFile()
        {
            ReadBack(FileOf(LosableSounds().ToArray()), (reader, index) =>
            {
                Check(index.Chunks.Count(c => c.Type == ChunkType.Sounds) == 4, "a segment in which nothing is heard has no block of sounds");
                Check(index.Chunks.Select((c, i) => (c.Type, Before: i == 0 ? c.Type : index.Chunks[i - 1].Type)).Where(c => c.Type == ChunkType.Sounds)
                    .All(c => c.Before == ChunkType.Segment || c.Before == ChunkType.HoleStart), "it comes right after its segment");
            });
            byte[] with = FileOf(LosableSounds().ToArray());
            List<SegmentData> silent = LosableSounds();
            silent.ForEach(part => part.ClearSounds());
            // What an older version makes of it: it knows no such block and goes on after it.
            ReadBack(with, (reader, index) =>
            {
                index.Chunks.RemoveAll(c => c.Type == ChunkType.Sounds);
                HoleTimeline old = HoleTimeline.Load(reader, index);
                ReadBack(FileOf(silent.ToArray()), (other, without) =>
                {
                    HoleTimeline none = HoleTimeline.Load(other, without);
                    Check(old.LostBlocks == 0 && old.Length == none.Length && old.Entity(1).Pose.Times.SequenceEqual(none.Entity(1).Pose.Times) && old.Sounds.Count == 0 && none.Sounds.Count == 0,
                        "a version that skips them shows the same hole");
                });
            });
        }

        private static void TooManySounds()
        {
            var book = new SoundBook();
            var budget = new MemoryBudget();
            for (int block = 0; block < 45; block++)
                book.Add(Part(block, block + 1, d =>
                {
                    for (int i = 0; i < 5000; i++)
                    {
                        d.Hears(block * 5000 + i, block, SoundChange.Starts, "A");
                        d.Hears(block * 5000 + i, block, SoundChange.Over);
                    }
                }), budget);
            Check(book.Count == SoundBook.Most && budget.Used >= 200L * SoundBook.Most, "no file can bring more sounds than so many, and they are counted: " + book.Count);
            // One block that names any number of sounds must not make each of the thousands after it slow.
            var crowd = new SoundBook();
            var counted = new MemoryBudget();
            crowd.Add(Part(0, 1, d =>
            {
                for (int i = 0; i < 300_000; i++)
                    d.Hears(i, 0, SoundChange.GoesOn, "A");
            }), counted);
            Check(crowd.Count == SoundBook.MostAtOnce, "nor have more than so many going at once: " + crowd.Count);
            var values = new SoundBook();
            values.Add(Part(0, 1, d =>
            {
                d.Hears(1, 0, SoundChange.Starts, "A");
                for (uint i = 0; i < 1000; i++)
                    d.Sets(1, 0, i, 1);
            }), budget);
            Check(values.All[0].Values.Count == 16, "nor give one any number of settings");
        }

        private static void SoundsInTheReport()
        {
            var stats = new HoleStats(3);
            Check(stats.Sounds() == "Sounds: 0 kinds, 0 in all, 0 of menus and voice chat left out. At most 0 were going at once, the listener moved at 0 m/s at most. "
                  + "They cost 0.000 ms a frame on average and 0.00 ms at worst after the first, at 0:00.", stats.Sounds());
            stats.CountSounds("event:/SFX/Golf Cart/Engine", 2);
            stats.CountSounds("event:/SFX/Player/Footstep", 1200);
            stats.CountSounds("snapshot:/underwater", 2);
            stats.CountSounds("event:/SFX/Player/Jump", 0);
            stats.SoundsLeftOut = 7;
            stats.SoundsMissed = 1;
            stats.SoundsAtOnce = 41;
            stats.CountEndless("event:/SFX/Player/Jump", 3);
            stats.CountEndless("event:/SFX/Player/Footstep", 0);
            stats.FastestEar = 12.34f;
            stats.CountGoing("event:/Ambience/Wind");
            stats.CountGoing("event:/SFX/Player/Jump");
            stats.CountGoing("event:/SFX/Player/Jump");
            stats.AddSounds(System.Diagnostics.Stopwatch.Frequency, 0);
            stats.AddSounds(System.Diagnostics.Stopwatch.Frequency / 500, Ticks.From(65));
            stats.AddSounds(System.Diagnostics.Stopwatch.Frequency / 1000, Ticks.From(66));
            string line = stats.Sounds();
            Check(line.StartsWith("Sounds: 3 kinds, 1,204 in all, 7 of menus and voice chat left out, 1 missed, as too many were going. At most 41 were going at once, the listener moved at 12 m/s at most. They cost ", StringComparison.Ordinal), line);
            Check(line.EndsWith("and 2.00 ms at worst after the first, at 1:05. SFX/Player/Footstep 1,200, SFX/Golf Cart/Engine 2, snapshot:/underwater 2. Still going at the end: SFX/Player/Jump 2, Ambience/Wind 1. Never told that they were over: SFX/Player/Jump 3.", StringComparison.Ordinal), line);
            var report = new MatchReport();
            report.Hole("Hole 3.", stats);
            Check(report.Text(new MatchDescription()).Contains("\n  " + line + "\n"), "and it is in the match's report");
        }
    }
}
