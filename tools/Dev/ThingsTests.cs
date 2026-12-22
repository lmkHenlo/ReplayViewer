using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>What a replay shows of carts, items and hazards, as far as it can be told from the recording alone.</summary>
    internal static partial class Tests
    {
        private static void ThingsTests()
        {
            CarriersThatLeft();
            PlacesOnCarriers();
            CarriersThatLeadNowhere();
            BeforeTheFirstSample();
            Switches();
            ModelsAtOnce();
            NearObjects();
        }

        private static void Rides(this SegmentData to, int id, double at, int carrier, Vector3 p, Quaternion? r = null) =>
            to.Poses.Add(new PoseSample { Id = id, Time = Ticks.From(at), P = p, R = r ?? Quaternion.identity, Mark = Mark.Jump, Carrier = carrier });

        private static void CarriersThatLeft()
        {
            HoleTimeline hole = Build(new[]
            {
                Part(0, 0, d => d.Comes(1, 0, EntityKind.Spawned)),
                Part(0, 6, d => { d.Goes(1, 2, EntityKind.Spawned); d.Comes(2, 3, EntityKind.Spawned); d.Goes(2, 4, EntityKind.Spawned); d.Comes(2, 5, EntityKind.Spawned); }),
            });
            double At(int carrier, double time) => Ticks.ToSeconds(hole.CarrierTime(carrier, Ticks.From(time)));
            Check(At(1, 1) == 1 && At(1, 2) == 2 && At(1, 3) == 2 && At(1, 6) == 2, "a cart that left at 0:02 is asked where it was then");
            Check(At(2, 1) == 3 && At(2, 3.5) == 3.5 && At(2, 4.5) == 4 && At(2, 5.5) == 5.5, "one that comes later is where it came, and one that comes back is there again");
            Check(At(99, 3) == 3, "for one that never was the time stays");
        }

        private static bool Same(Vector3 a, Vector3 b) => (a - b).magnitude < 1e-4f;

        private static void PlacesOnCarriers()
        {
            // A cart that is turned a quarter and drives along x, a rider in it, and ice around the rider.
            HoleTimeline hole = Build(new[]
            {
                Part(0, 0, d => { d.Comes(1, 0, EntityKind.Spawned); d.Comes(2, 0, EntityKind.Player); d.Comes(3, 0, EntityKind.Ice); d.Comes(4, 0, EntityKind.Thrown); }),
                Part(0, 6, d =>
                {
                    for (int i = 0; i <= 90; i++)
                        d.Poses.Add(new PoseSample { Id = 1, Time = Ticks.From(i / 30.0), P = new Vector3(i / 30f, 0, 0), R = QuarterTurn });
                    d.Goes(1, 4, EntityKind.Spawned);
                    d.Is(2, 0, 50);
                    d.Rides(2, 1, 1, new Vector3(0, 1, 2), QuarterTurn);
                    d.Rides(3, 0, 2, new Vector3(0, 0, 1));
                }),
            });
            Vector3 p;
            Quaternion r;
            bool At(int id, double time) => hole.PlaceOf(hole.Entity(id), Ticks.From(time), out p, out r);
            Check(At(1, 2) && Same(p, new Vector3(2, 0, 0)), "what is on nothing is where it was recorded: " + p);
            Check(At(2, .5) && Same(p, new Vector3(50, 0, 0)), "so is a rider who isn't in yet: " + p);
            Check(At(2, 2) && Same(p, new Vector3(4, 1, 0)) && Rotation.Angle(r, new Quaternion(0, 1, 0, 0)) < .01, "in the cart they go where it goes, turned with it: " + p);
            Check(At(3, 2) && Same(p, new Vector3(4, 1, -1)), "and so does the ice around them: " + p);
            Check(At(2, 5) && Same(p, new Vector3(5, 1, 0)), "a cart that is gone leaves them where it was last: " + p);
            Check(!At(4, 1), "something without a place is nowhere");
        }

        private static void CarriersThatLeadNowhere()
        {
            HoleTimeline hole = Build(new[]
            {
                Part(0, 0, d => { for (int id = 1; id <= 12; id++) d.Comes(id, 0, EntityKind.Spawned); }),
                Part(0, 6, d =>
                {
                    d.Rides(1, 0, 1, Vector3.one);
                    d.Rides(2, 0, 3, Vector3.one);
                    d.Rides(3, 0, 2, Vector3.one);
                    d.Rides(4, 0, 99, Vector3.one);
                    d.Rides(5, 0, 6, Vector3.one);
                    // From 12 down to 7, which stands on the ground.
                    d.Is(7, 0, 0);
                    for (int id = 8; id <= 12; id++)
                        d.Rides(id, 0, id - 1, new Vector3(1, 0, 0));
                }),
            });
            bool Is(int id, out Vector3 p) => hole.PlaceOf(hole.Entity(id), 0, out p, out _);
            Check(!Is(1, out _) && !Is(2, out _) && !Is(3, out _), "going round in circles leads nowhere");
            Check(!Is(4, out _) && !Is(5, out _), "neither does something unknown, or something without a place");
            Check(Is(11, out Vector3 four) && Same(four, new Vector3(4, 0, 0)) && !Is(12, out _), "four on top of each other are enough: " + four);
        }

        /// <summary>The recorder saves only what isn't standard, and when it first isn't.</summary>
        private static void BeforeTheFirstSample()
        {
            EntityTrack flag = Someone(d =>
            {
                d.Steps(1, 4, StepKind.Shown, 0);
                d.Steps(1, 5, StepKind.Shown, 1);
                d.Steps(1, 4, StepKind.Particles, 5);
                d.Nodes.Add(new NodeSample { Id = 1, Time = Ticks.From(4), Node = 77, P = Vector3.up, R = QuarterTurn, S = Vector3.one * 2 });
                d.Steps.Add(new StepSample { Id = 1, Time = Ticks.From(4), Kind = StepKind.Material, Node = 77, Text = "Red" });
            }, EntityKind.Level);
            StepTrack shown = flag.Step(StepKind.Shown, 0);
            int Is(StepKind kind, StepTrack track, double at) => Standard.Step(kind, track, Ticks.From(at));
            Check(Is(StepKind.Shown, shown, 3.9) == 1 && Is(StepKind.Shown, shown, 4) == 0 && Is(StepKind.Shown, shown, 5) == 1, "a part is on until it is first said to be off");
            Check(Is(StepKind.Shown, null, 1) == 1 && Is(StepKind.Drawn, null, 1) == 1 && Is(StepKind.Trail, null, 1) == 0 && Is(StepKind.Particles, null, 1) == 0, "with nothing saved it is on and drawn, and nothing flies");
            Check(Is(StepKind.Particles, flag.Step(StepKind.Particles, 0), 3) == 0 && Is(StepKind.Particles, flag.Step(StepKind.Particles, 0), 4) == 5, "nor does anything before it starts");

            Standard.Place(flag.Node(77), Ticks.From(3), out NodePose before);
            Standard.Place(flag.Node(77), Ticks.From(4), out NodePose then);
            Standard.Place(null, 0, out NodePose never);
            Check(before.P == Vector3.zero && before.R.Equals(Quaternion.identity) && before.S == Vector3.one && never.S == Vector3.one && never.R.Equals(Quaternion.identity), "a flag that is raised at 0:04 is down until then");
            Check(then.P == Vector3.up && then.S.x == 2 && Rotation.Angle(then.R, QuarterTurn) < .02, "and up from then on");
            Check(Standard.Materials(flag.Step(StepKind.Material, 77), 0) == "Red" && Standard.Materials(null, 0) == null, "materials have no standard: the first ones count from the start");
        }

        private static void Switches()
        {
            var track = new ShaderTrack();
            track.Add(1000, new Vector4(0, 0, 0, 0), new MemoryBudget());
            track.Add(1333, new Vector4(1, 0, 0, 0), new MemoryBudget());
            Check(track.At(1166).x > .4f && track.At(1166).x < .6f, "a value goes from one sample to the next");
            Check(track.SetAt(1166).x == 0 && track.SetAt(1333).x == 1 && track.SetAt(0).x == 0 && new ShaderTrack().SetAt(5) == Vector4.zero, "a switch is off until it is on");
        }

        private static void ModelsAtOnce()
        {
            HoleTimeline hole = Build(new[]
            {
                Part(0, 0, d => { d.Named(1, 0, EntityKind.Spawned, "Car"); d.Named(2, 0, EntityKind.Level, "Car"); }),
                Part(0, 9, d =>
                {
                    // The second comes in the moment the first leaves; two more overlap; the first comes back alone.
                    d.Goes(1, 2, EntityKind.Spawned);
                    d.Named(3, 2, EntityKind.Spawned, "Car");
                    d.Goes(3, 4, EntityKind.Spawned);
                    d.Named(4, 3, EntityKind.Spawned, "Car");
                    d.Goes(4, 5, EntityKind.Spawned);
                    d.Named(1, 6, EntityKind.Spawned, "Car");
                    d.Named(5, 7, EntityKind.Spawned, "Rocket");
                    // It says twice that it is here, and again that it left.
                    d.Named(5, 7.5, EntityKind.Spawned, "Rocket");
                    d.Goes(5, 8, EntityKind.Spawned);
                    d.Goes(5, 8.5, EntityKind.Spawned);
                }),
            });
            Dictionary<(EntityKind, string), int> most = ModelNeeds.Of(hole.Entities);
            Check(most.Count == 3 && most[(EntityKind.Spawned, "Car")] == 2 && most[(EntityKind.Level, "Car")] == 1 && most[(EntityKind.Spawned, "Rocket")] == 1,
                "as many models as there are things at once: " + string.Join(", ", most.Select(one => one.Key + " " + one.Value)));
            Check(ModelNeeds.Of(new List<EntityTrack>()).Count == 0, "none for nothing");
        }

        private static void Named(this SegmentData to, int id, double at, EntityKind kind, string key) =>
            to.Entities.Add(new EntitySample { Id = id, Time = Ticks.From(at), Kind = kind, Here = true, Key = key });

        private static void NearObjects()
        {
            (string, Vector3) At(string name, float x) => (name, new Vector3(x, 0, 0));
            int[] found = NearObject.Find(
                new[] { At("Box", 0), At("Box", 10), At("Pad", 20), At("Box", 30.2f), At("Box", 30.6f), At("Box", float.NaN) },
                new[] { At("Box", .5f), At("Box", 11.5f), At("Box", 20), At("Box", 30.5f), At("Box", 30) });
            Check(found[0] == 0, "one half a metre away is it");
            Check(found[1] == -1, "one a metre and a half away isn't");
            Check(found[2] == -1, "nor is one of another name");
            Check(found[3] == 4 && found[4] == 3, "each goes to the nearest, and no two to the same: " + string.Join(",", found));
            Check(found[5] == -1, "nonsense is near nothing");
            Check(NearObject.Find(new[] { At("Box", 0), At("Box", .4f) }, new[] { At("Box", .3f) }).SequenceEqual(new[] { -1, 0 }), "the nearer one gets it, whoever is asked first");
            Check(NearObject.Find(new (string, Vector3)[0], new[] { At("Box", 0) }).Length == 0, "nothing is looked for");
        }
    }
}
