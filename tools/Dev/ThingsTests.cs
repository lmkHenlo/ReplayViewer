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
            TracksByPart();
            CountedThings();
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

        /// <summary>A part as a shape has it. None of the engine runs here, so what is on it is never asked anything.</summary>
        private static RigPart Has(string path, int end, bool isAnimated = false, Type renderer = null, bool animator = false)
        {
            T Bare<T>(Type type) where T : class => type == null ? null : (T)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
            var drawn = Bare<Renderer>(renderer);
            return new RigPart
            {
                Node = NodePath.Hash(path), End = end, IsAnimated = isAnimated, Renderer = drawn, Line = drawn as LineRenderer,
                Animator = animator ? Bare<Animator>(typeof(Animator)) : null,
            };
        }

        private static void TracksByPart()
        {
            RigPart[] shape =
            {
                Has("", 6), Has("Still", 2, renderer: typeof(MeshRenderer)), Has("Box", 5, animator: true), Has("Box/Lid", 4, isAnimated: true), Has("Box/Line", 5, isAnimated: true, renderer: typeof(LineRenderer)),
                Has("Wheel", 6, renderer: typeof(MeshRenderer)),
            };
            uint N(string path) => NodePath.Hash(path);
            EntityTrack thing = Someone(d =>
            {
                d.Steps.Add(new StepSample { Id = 1, Kind = StepKind.Shown, Node = N("Wheel"), Value = 0 });
                d.Steps.Add(new StepSample { Id = 1, Kind = StepKind.Particles, Node = N("Still"), Value = 5 });
                d.Steps.Add(new StepSample { Id = 1, Kind = StepKind.Drawn, Node = N("Horn"), Value = 0 });
                d.Nodes.Add(new NodeSample { Id = 1, Node = N("Wheel"), R = Quaternion.identity, S = Vector3.one });
                d.Nodes.Add(new NodeSample { Id = 1, Node = N("Horn"), R = Quaternion.identity, S = Vector3.one });
                d.Nodes.Add(new NodeSample { Id = 1, Node = N("Antenna"), R = Quaternion.identity, S = Vector3.one });
                foreach (byte property in new byte[] { 5, 6, 1, 15, 0, 200 })
                    d.Shaders.Add(new ShaderSample { Id = 1, Node = N("Wheel"), Property = property });
                d.Shaders.Add(new ShaderSample { Id = 1, Node = N("Box"), Property = 5 });
                foreach (string line in new[] { "Box/Line", "Still" })
                    d.Lines.Add(new LineSample { Id = 1, Node = N(line) });
                foreach (byte layer in new byte[] { 2, 0, 200 })
                    d.Anims.Add(new AnimSample { Id = 1, Node = N("Box"), Layer = layer, State = 1 });
                d.Anims.Add(new AnimSample { Id = 1, Node = N("Wheel"), State = 1 });
            }, EntityKind.Spawned);
            var tracks = new RigTracks(thing, shape, RigTracks.PlacesOf(shape), null);
            Check(tracks.Parts.Select(part => part.At).SequenceEqual(new[] { 2, 3, 4, 5 }), "only parts with something to show, or that an animation can change, from the top down: " + string.Join(",", tracks.Parts.Select(part => part.At)));
            RigTracks.Part box = tracks.Parts[0], line4 = tracks.Parts[2], wheel = tracks.Parts[3];
            Check(wheel.Shown != null && wheel.Drawn == null && wheel.Place != null && wheel.Layers == null && line4.Line != null, "each part has its own tracks");
            Check(wheel.Shaders.Select(track => (int)track.Property).SequenceEqual(new[] { 5, 6 }) && box.Shaders == null, "of the shader values those that a renderer has");
            Check(box.Layers.Length == 3 && box.Layers[0] != null && box.Layers[1] == null && box.Layers[2] != null, "an animator's layers are where they belong, as many as a real one could have");
            Check(tracks.NotFound == 2, "two parts were recorded that the model doesn't have: " + tracks.NotFound);
        }

        private static void CountedThings()
        {
            var counts = new ThingCounts();
            string Text() => string.Join("\n", counts.Lines());
            Check(Text() == "Things: none.", "a hole from before there were any: " + Text());
            counts.LostParts("R:Railgun", 1, 0);
            Check(Text() == "Things: none.\n0 unknown. Parts not found: R:Railgun 1. Materials not found: 0.", "one where only an item in hand lacks something: " + Text());
            counts = new ThingCounts();
            for (int i = 0; i < 3; i++)
                counts.Count(EntityKind.Spawned);
            counts.Count(EntityKind.Level);
            counts.Matched = 20;
            counts.MatchedNear = 1;
            counts.Unmentioned = 2;
            counts.Models = 1;
            counts.Building = 41.6;
            Check(Text() == "Things: Spawned 3, Level 1. 1 model, 42 ms.\nLevel objects: 20 matched, 1 by where they are, 0 not matched; 2 of this version aren't in the recording.\n0 unknown. Parts not found: none. Materials not found: 0.",
                "what a hole that was found whole says: " + Text());
            counts.NotMatched.AddRange(Enumerable.Range(1, 22).Select(i => "n:" + i + " Pad"));
            counts.Unknown.Add("Hover board#00000001");
            counts.LostParts("Golf Cart#f7fa6e50", 2, 1);
            counts.LostParts("Golf Cart#f7fa6e50", 1, 1);
            counts.LostParts("Rocket#00000002", 0, 0);
            counts.MaterialsNotFound = 3;
            Check(Text().Contains("22 not matched (n:1 Pad, ") && Text().Contains("n:20 Pad and 2 more); 2 of this") && Text().Contains("1 unknown (Hover board#00000001). Parts not found: Golf Cart#f7fa6e50 2 (1 with particles). Materials not found: 3."),
                "and one that was not, but not without end: " + Text());
        }
    }
}
