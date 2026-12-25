using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>What the game tells the scripts on an effect, from the table to the value that counts at a moment.</summary>
    internal static partial class Tests
    {
        private static void RigCallTests()
        {
            CallNumbers();
            CallValues();
            CallsThatCount();
            LastTold();
            CallsFromBadFiles();
            StarNumbers();
            CallsInTheReport();
            WhatModelsAreTold();
        }

        private static void CallNumbers()
        {
            Check(RigTables.Calls.Select(call => (int)call.Number).SequenceEqual(new[] { 1, 2, 5, 13, 14, 15 }), "each call has its own number, and numbers never change once released");
            Check(RigTables.Calls.Select(call => call.Script + "." + call.Method).SequenceEqual(new[]
            {
                "TeamColorVfxHandler.SetTeam", "SwingSlashVfx.SetDataInternal", "KnockOutVfxVisuals.SetColor", "FireballVfx.SetProgress", "BurningIdleVfx.SetProgress",
                "ThunderstormLightningSizeAdjustment.SetDistanceFromCloud",
            }), "and keeps its method");
            foreach (RigTables.Call call in RigTables.Calls)
                Check(GameAccess.Needs.Any(need => need.Type == call.Script && need.Member == call.Method && need.Feature == call.Recording), $"check covers recording {call.Script}");
            Check(RigTables.Calls.Select(call => call.Recording).Distinct().Count() == RigTables.Calls.Length, "without one the others go on");
            Check(RigTables.Rows.Select((row, i) => row.Number == i + 1).All(right => right) && RigTables.Rows.Length < 32, "shader rows are in order and fit into the bits of a number");
        }

        private static Vector3 Cleaned(int number, float x, float y = 0, float z = 0) => RigTables.Clean((byte)number, new Vector3(x, y, z));

        private static void CallValues()
        {
            Check(Cleaned(RigTables.Team, 1) == Vector3.right && Cleaned(RigTables.Team, 2).x == 2 && Cleaned(RigTables.Team, 0).x == 0, "a team is what it was");
            Check(new[] { -1f, 3, 1.5f, 1e30f, float.NaN, float.PositiveInfinity }.All(x => Cleaned(RigTables.Team, x).x == 0), "and none when there is no such team");
            Check(Cleaned(RigTables.KnockoutColour, 3).x == 3 && Cleaned(RigTables.KnockoutColour, 4).x == 0, "so is a colour");
            Check(Cleaned(RigTables.Slash, .7f, 1, 0) == new Vector3(.7f, 1, 0) && Cleaned(RigTables.Slash, 99, 5, -3) == new Vector3(10, 1, 1), "a swing has a power, and is good or too strong or not");
            Check(Cleaned(RigTables.FireballProgress, 2).x == 1 && Cleaned(RigTables.BurningProgress, -1).x == 0 && Cleaned(RigTables.BurningProgress, .4f).x == .4f, "progress stays between 0 and 1");
            Check(Cleaned(RigTables.LightningLength, 5000).x == 1000 && Cleaned(RigTables.LightningLength, -5).x == 0 && Cleaned(RigTables.LightningLength, float.NaN).x == 0, "and lightning isn't without end");
            Check(Cleaned(200, 7, 7, 7) == Vector3.zero, "one that this version doesn't know is nothing");
        }

        private static void CallsThatCount()
        {
            var calls = new CallTrack();
            Check(calls.Told(5) == Vector3.zero, "nothing was told in an empty track");
            calls.Add(100, new CallSample { Time = 100, X = 1 }, new MemoryBudget());
            calls.Add(400, new CallSample { Time = 400, X = 2 }, new MemoryBudget());
            Check(calls.Told(99).x == 1 && calls.Told(100).x == 1 && calls.Told(399).x == 1, "before the first call the first one counts: it is seen a moment late");
            Check(calls.Told(400).x == 2 && calls.Told(int.MaxValue).x == 2, "after that the last one by then");

            var gate = new ValueGate();
            Check(gate.Visit(Vector4.zero, RigTables.Enough), "what was told is saved the first time");
            Check(!gate.Visit(new Vector4(.003f, 0, 0, 0), RigTables.Enough) && gate.Visit(new Vector4(.005f, 0, 0, 0), RigTables.Enough), "and when it has changed enough to be seen");
        }

        private sealed class ToldThings : LastValues<Pooled>
        {
            internal static int Asked;

            protected override bool IsGone(Pooled thing)
            {
                Asked++;
                return thing.IsGone;
            }
        }

        private static void LastTold()
        {
            Pooled a = new Pooled(), b = new Pooled();
            var told = new ToldThings();
            Check(!told.TryGet(a, out Vector3 value) && value == Vector3.zero, "nothing was told yet");
            told.Tell(a, Vector3.up);
            told.Tell(b, Vector3.one);
            told.Tell(a, Vector3.right);
            Check(told.TryGet(a, out value) && value == Vector3.right && told.TryGet(b, out value) && value == Vector3.one, "the last value of each is kept");
            told.Tell(null, Vector3.one);
            for (int i = 0; i < 10_000; i++)
            {
                var one = new Pooled();
                told.Tell(one, Vector3.up);
                one.IsGone = true;
            }
            Check(told.Count < 1000 && told.TryGet(a, out value) && value == Vector3.right && told.TryGet(b, out _), "those that were destroyed leave nothing behind for long: " + told.Count);
            var many = new List<Pooled>();
            for (int i = 0; i < 3000; i++)
            {
                many.Add(new Pooled());
                told.Tell(many[i], new Vector3(i, 0, 0));
            }
            Check(many.Select((one, i) => told.TryGet(one, out Vector3 its) && its.x == i).All(right => right), "however many there are");
            Check(ToldThings.Asked < 50_000, "those that were destroyed are looked for seldom: " + ToldThings.Asked);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                told.Tell(a, new Vector3(i, 0, 0));
            Check(GC.GetAllocatedBytesForCurrentThread() == before, "being told again leaves no garbage");
        }

        private static void CallsFromBadFiles()
        {
            HoleTimeline hole = Build(Recorded(
                Part(0, 0, d => d.Comes(1, 0, EntityKind.Effect)),
                Part(0, 2, d =>
                {
                    d.Calls.Add(new CallSample { Id = 1, Time = 10, Call = RigTables.Team, X = 77 });
                    d.Calls.Add(new CallSample { Id = 1, Time = 20, Call = RigTables.LightningLength, X = float.MaxValue });
                    d.Calls.Add(new CallSample { Id = 1, Time = 30, Call = 250, X = 3 });
                    d.Calls.Add(new CallSample { Id = 99, Time = 40, Call = RigTables.Team, X = 1 });
                })));
            EntityTrack thing = hole.Entity(1);
            Vector3 Told(int call) => RigTables.Clean((byte)call, thing.Call((byte)call).Told(1000));
            Check(Told(RigTables.Team) == Vector3.zero && Told(RigTables.LightningLength).x == 1000 && Told(250) == Vector3.zero, "whatever a file says, nothing impossible is told");
            Check(hole.Entity(99) == null, "nor to what isn't there");
        }

        private static void CallsInTheReport()
        {
            var stats = new HoleStats(1);
            var data = new SegmentData();
            stats.Count(data);
            Check(stats.Samples().EndsWith("Jump marks 0"), "without calls nothing is said of them: " + stats.Samples());
            for (int i = 0; i < 1200; i++)
                data.Calls.Add(new CallSample { Call = i < 3 ? RigTables.Team : RigTables.BurningProgress });
            stats.Count(data);
            Check(stats.Samples().EndsWith("Jump marks 0, calls by number: 1 x 3, 14 x 1,197"), "calls are counted by number: " + stats.Samples());
        }

        private static void WhatModelsAreTold()
        {
            RigPart[] shape = { Has("", 3), Has("Beam", 2, renderer: typeof(ParticleSystemRenderer)), Has("Specks", 3, renderer: typeof(ParticleSystemRenderer)) };
            var by = new[] { new ToldBy(RigTables.Team, 0), new ToldBy(0, 1), new ToldBy(0, 2), new ToldBy(RigTables.BurningProgress, 0) };
            EntityTrack thing = Someone(d =>
            {
                d.Calls.Add(new CallSample { Id = 1, Time = 700, Call = RigTables.Team, X = 1 });
                d.Calls.Add(new CallSample { Id = 1, Time = 1400, Call = RigTables.Team, X = 2 });
                d.Nodes.Add(new NodeSample { Id = 1, Node = NodePath.Hash("Beam"), R = Quaternion.identity, S = new Vector3(1, 1, 748.5f) });
            }, EntityKind.Effect);
            ToldTrack[] told = new RigTracks(thing, shape, RigTracks.PlacesOf(shape), null, by).Told;
            Check(told[0].At(0).x == 1 && told[0].At(1399).x == 1 && told[0].At(1400).x == 2, "a team is what was last said by then, or first");
            Check(told[1].At(0).z == 748.5f && !told[1].IsUnknown, "how far a shot went is the size of its beam, in older recordings as well");
            Check(told[2].At(0) == Vector3.one && !told[2].IsUnknown, "a size that wasn't saved is the standard one");
            Check(told[3].IsUnknown && !told[0].IsUnknown, "what was never told is unknown");
            Check(new RigTracks(thing, shape, RigTracks.PlacesOf(shape), null).Told == null, "and nothing is told to a model without such scripts");

            var report = new EffectReport { Kinds = 1 };
            report.Told(RigTables.Team);
            report.Told(0);
            report.Told(0);
            Check(report.Lines().Contains("Told to models, by number: 0 x 2, 1 x 1."), "the check report counts what models are told: " + string.Join("|", report.Lines()));
        }

        private static void StarNumbers()
        {
            // As they are in recordings of the game: "Star" is what the others are copied from.
            Check(NodePath.Hash(NodePath.Below("Pivot", NodePath.Plain("Star(Clone)"), 1)) == 0xFA7DBA20, "the first star over someone has the number it always had");
        }
    }
}
