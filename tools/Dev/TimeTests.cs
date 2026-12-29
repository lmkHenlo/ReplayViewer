using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace ReplayViewer.Dev
{
    /// <summary>Where everything was at a time between two samples, whatever order times are asked in, and the replay's clock.</summary>
    internal static partial class Tests
    {
        private static void TimeTests()
        {
            Finding();
            Edges();
            QuietStretches();
            SmoothPaths();
            BrokenPaths();
            HeldStretches();
            StraightValues();
            Angles();
            TurningBack();
            Hostile();
            ScreenValues();
            SteadyAnimations();
            ChangingAnimations();
            CutAnimations();
            AnyOrder();
            ClockChecks();
            HoleOrders();
        }

        // Making tracks

        private const int A = 11, B = 22, C = 33;
        private static readonly Quaternion QuarterTurn = new Quaternion(0, .70710678f, 0, .70710678f), EighthTurn = new Quaternion(0, .38268343f, 0, .92387953f);

        private static PoseSample Pose(int time, float x, float y = 0, Mark mark = Mark.None, int carrier = 0, uint node = 0, Quaternion? r = null) =>
            new PoseSample { Id = 1, Time = time, P = new Vector3(x, y, 0), R = r ?? Quaternion.identity, Mark = mark, Carrier = carrier, CarrierNode = node };

        private static PoseTrack Poses(params PoseSample[] samples)
        {
            var track = new PoseTrack();
            foreach (PoseSample s in samples)
                track.Add(s.Time, s, new MemoryBudget());
            return track;
        }

        private static CameraTrack Views(params CameraSample[] samples)
        {
            var track = new CameraTrack();
            foreach (CameraSample s in samples)
                track.Add(s.Time, s, new MemoryBudget());
            return track;
        }

        private static AnimSample Anim(int time, int state, float phase, int next = 0, float nextPhase = 0, float blend = 0, float weight = 1) =>
            new AnimSample { Id = 1, Time = time, State = state, Phase = phase, Next = next, NextPhase = nextPhase, Blend = blend, Weight = weight };

        private static AnimTrack Anims(params AnimSample[] samples)
        {
            var track = new AnimTrack();
            foreach (AnimSample s in samples)
                track.Add(s.Time, s, new MemoryBudget());
            return track;
        }

        private static NumberTrack Values(params (int Time, float Value)[] samples)
        {
            var track = new NumberTrack();
            foreach ((int time, float value) in samples)
                track.Add(time, value, new MemoryBudget());
            return track;
        }

        private static Vector3 Place(PoseTrack track, int time)
        {
            track.At(time, out Vector3 p, out _, out _, out _);
            return p;
        }

        private static float X(PoseTrack track, int time) => Place(track, time).x;

        private static AnimPose Playing(AnimTrack track, int time)
        {
            track.At(time, out AnimPose pose);
            return pose;
        }

        /// <summary>Whether an animation shows this. Phases and shares are compared to a hundred thousandth.</summary>
        private static bool Shows(AnimPose p, int state, double phase, int next = 0, double nextPhase = 0, double blend = 0, double weight = 1) =>
            p.State == state && Near(p.Phase, phase, 1e-5) && p.Next == next && Near(p.NextPhase, nextPhase, 1e-5) && Near(p.Blend, blend, 1e-5) && Near(p.Weight, weight, 1e-5);

        private static string Said(AnimPose p) => $"state {p.State} at {p.Phase:F4}, next {p.Next} at {p.NextPhase:F4}, blend {p.Blend:F4}, weight {p.Weight:F4}";

        private static void CheckShows(AnimPose p, string what, int state, double phase, int next = 0, double nextPhase = 0, double blend = 0, double weight = 1) =>
            Check(Shows(p, state, phase, next, nextPhase, blend, weight), $"{what}: {Said(p)}");

        /// <summary>Whether two paths are the same from one time to another.</summary>
        private static bool SamePath(PoseTrack a, PoseTrack b, int from, int to) =>
            Enumerable.Range(from, to - from + 1).All(time => Place(a, time) == Place(b, time) && Near(X(a, time), X(b, time), 1e-6));

        // Finding

        private static void Finding()
        {
            var random = new Random(5);
            var times = new List<int>();
            var track = new NumberTrack();
            bool right = true;
            for (int i = 0; i < 400; i++)
            {
                times.Add((times.Count == 0 ? 50 : times[times.Count - 1]) + 1 + random.Next(900));
                track.Add(times[i], i, new MemoryBudget());
                for (int j = 0; j < 20; j++)
                {
                    // Near the last one, far away, before the first and after the last.
                    int time = j % 2 == 0 ? random.Next(times[i] + 500) : times[random.Next(times.Count)] + random.Next(-1, 2);
                    right &= track.Find(time) == times.FindLastIndex(t => t <= time);
                }
            }
            Check(right, "the sample for a time is found from anywhere, also while the track grows");
            Check(new NumberTrack().Find(0) == -1 && new NumberTrack().Find(int.MaxValue) == -1, "an empty track has none");
        }

        // On, before and after the samples

        private static void Edges()
        {
            Quaternion odd = new Quaternion(.1f, .2f, .3f, .9273618f);
            PoseTrack path = Poses(Pose(100, 1.1f, r: odd), Pose(433, 2.3f), Pose(766, 7.7f, carrier: 5, node: 9), Pose(4000, 3.3f, carrier: 5, node: 9));
            bool exact = true;
            foreach (PoseSample s in path.Values.Take(path.Count))
            {
                path.At(s.Time, out Vector3 p, out Quaternion r, out int carrier, out uint node);
                exact &= p.Equals(s.P) && r.Equals(s.R) && carrier == s.Carrier && node == s.CarrierNode;
            }
            Check(exact, "on a sample's time the answer is that sample exactly");
            Check(X(path, 0) == 1.1f && X(path, int.MinValue) == 1.1f && X(path, 4001) == 3.3f && X(path, int.MaxValue) == 3.3f, "before the first sample it is the first, after the last the last");

            new PoseTrack().At(5, out Vector3 noP, out Quaternion noR, out int noCarrier, out uint noNode);
            Check(noP == Vector3.zero && noR.Equals(Quaternion.identity) && noCarrier == 0 && noNode == 0, "an empty path is at the origin, not turned");
            new CameraTrack().At(5, out CameraPose view);
            Check(view.P == Vector3.zero && view.R.Equals(Quaternion.identity) && view.Fov == 0 && !view.FirstPerson, "so is an empty view");
            new NodeTrack().At(5, out NodePose part);
            Check(part.P == Vector3.zero && part.R.Equals(Quaternion.identity) && part.S == Vector3.one, "an empty part is where it was built, at its own size");
            CheckShows(Playing(new AnimTrack(), 5), "an empty animation plays nothing", 0, 0, weight: 0);
            var points = new List<Vector3> { Vector3.one };
            Check(new NumberTrack().At(5) == 0 && new ShaderTrack().At(5) == Vector4.zero && new ScreenTrack().At(5, ScreenSlots.FlashBright) == 0, "empty numbers are 0");
            Check(new LineTrack().At(5, points) == 0 && points.Count == 0, "a line without points clears the list");

            var steps = new StepTrack();
            Check(steps.At(5) == 0 && steps.TextAt(5) == "", "an empty step is 0 with no text");
            steps.Add(100, new StepSample { Value = 3, Text = "three" }, new MemoryBudget());
            steps.Add(5000, new StepSample { Value = 8, Text = "" }, new MemoryBudget());
            Check(steps.At(99) == 0 && steps.TextAt(99) == "", "a step is 0 with no text before its first sample");
            Check(steps.At(100) == 3 && steps.At(4999) == 3 && steps.TextAt(4999) == "three" && steps.At(5000) == 8 && steps.TextAt(9000) == "", "and changes at once");

            var calls = new CallTrack();
            Check(!calls.At(5, out CallSample call) && call.X == 0, "no call was made in an empty track");
            calls.Add(100, new CallSample { Time = 100, X = 1 }, new MemoryBudget());
            calls.Add(400, new CallSample { Time = 400, X = 2 }, new MemoryBudget());
            Check(!calls.At(99, out call) && call.X == 0 && calls.At(100, out call) && call.X == 1, "nor before the first call");
            Check(calls.At(399, out call) && call.X == 1 && calls.At(90000, out call) && call.X == 2 && call.Time == 400, "the last call made by then");
        }

        // The quiet rule

        private static void QuietStretches()
        {
            Check(Stretch.Fraction(1000, 1833, 1400, 333) == 400 / 833f, "up to a twelfth of a second a value moves over the whole stretch");
            Check(Stretch.Fraction(1000, 1834, 1501, 333) == 0 && Stretch.Fraction(1000, 1834, 1502, 333) == 1 / 333f, "over a longer one only in its last sampling interval");
            Check(Stretch.Fraction(1000, 9000, 8833, 167) == 0 && Stretch.Fraction(1000, 9000, 8900, 167) == 67 / 167f, "which is shorter for the camera");
            Check(Stretch.Fraction(0, int.MaxValue, 5, 333) == 0, "however long it is");

            PoseTrack path = Poses(Pose(0, 0), Pose(3000, 1, r: QuarterTurn));
            path.At(2667, out Vector3 p, out Quaternion r, out _, out _);
            Check(p.x == 0 && r.Equals(Quaternion.identity), "something that rested is still there one tick before it moved");
            path.At(2800, out p, out r, out _, out _);
            Check(Near(p.x, 133 / 333.0, 1e-6) && Near(Rotation.Angle(r, Quaternion.identity), 90 * 133 / 333.0, 1e-3), "and then goes straight to where it is seen next");
            CameraTrack view = Views(new CameraSample { Time = 0, R = Quaternion.identity, Fov = 60 }, new CameraSample { Time = 3000, P = Vector3.right, R = Quaternion.identity, Fov = 40 });
            view.At(2833, out CameraPose before);
            view.At(2900, out CameraPose after);
            Check(before.P.x == 0 && before.Fov == 60 && Near(after.P.x, 67 / 167.0, 1e-6) && Near(after.Fov, 60 - 20 * 67 / 167.0, 1e-4), "the camera moves in its own last tick");
            NumberTrack number = Values((0, 2), (3000, 4));
            Check(number.At(2667) == 2 && Near(number.At(2800), 2 + 2 * 133 / 333.0, 1e-6), "numbers wait too");
        }

        // Paths

        private static void SmoothPaths()
        {
            PoseTrack path = Poses(Pose(0, 0), Pose(300, 1), Pose(900, 5), Pose(1200, 6));
            Check(Near(X(path, 450), 1.875, 1e-6) && Near(X(path, 600), 3, 1e-6) && Near(X(path, 750), 4.125, 1e-6), "between samples the speeds before and after are mixed by time");
            Check(Near(X(path, 150), .5 - 1 / 24.0, 1e-6) && Near(X(path, 1050), 5.5 + 1 / 24.0, 1e-6), "the first and last sample know one side only");
            PoseTrack line = Poses(Pose(0, 0), Pose(300, 3), Pose(500, 5), Pose(1000, 10), Pose(1200, 12));
            Check(Enumerable.Range(0, 1201).All(t => Near(X(line, t), t / 100.0, 1e-5)), "an even speed stays even, however uneven the samples");
            PoseTrack burst = Poses(Pose(0, 0), Pose(300, .1f), Pose(600, 10));
            Check(Near(X(burst, 450), 3.85, 1e-5), "the speed at a sample is at most three times the slower side's");

            // On a circle of 10 m, once round in 2 seconds.
            PoseSample OnCircle(int time) => Pose(time, 10 * (float)Math.Cos(time * Math.PI / 10000), 10 * (float)Math.Sin(time * Math.PI / 10000));
            PoseTrack circle = Poses(Enumerable.Range(0, 60).Select(i => OnCircle(i * 333)).ToArray());
            double worst = Enumerable.Range(333, 19000).Max(t => Math.Abs(Place(circle, t).magnitude - 10));
            Check(worst < .001, $"a curve stays round ({worst * 1000:F2} mm off; straight would be 14)");

            var random = new Random(8);
            var there = new List<PoseSample>();
            float x = 0;
            for (int time = 0; there.Count < 300; time += 100 + random.Next(600))
                there.Add(Pose(time, x += random.Next(4) == 0 ? 0 : (float)Math.Pow(random.NextDouble(), 3) * 4));
            PoseTrack going = Poses(there.ToArray());
            int end = there[there.Count - 1].Time;
            Check(Enumerable.Range(1, end).All(t => X(going, t) >= X(going, t - 1) - 1e-5f), "what only goes forward never backs up");
            PoseTrack back = Poses(there.AsEnumerable().Reverse().Select(s => Pose(end - s.Time, s.P.x)).ToArray());
            Check(Enumerable.Range(0, end).All(t => Near(X(going, t), X(back, end - t), 1e-4)), "the same path walked backwards is the same path");
            PoseTrack start = Poses(Pose(0, 0), Pose(300, 0), Pose(600, 0), Pose(900, 2), Pose(1200, 6));
            Check(Enumerable.Range(0, 601).All(t => X(start, t) == 0) && Enumerable.Range(600, 300).All(t => X(start, t) >= 0), "a thing at rest doesn't back up before it starts");
            Quaternion turned = default;
            Poses(Pose(0, 0), Pose(300, 0, r: QuarterTurn)).At(150, out _, out turned, out _, out _);
            Check(Rotation.Angle(turned, EighthTurn) < 1e-3, "a turn is even");
        }

        private static void BrokenPaths()
        {
            PoseSample[] whole = { Pose(0, 0, 9), Pose(300, 1, 7), Pose(600, 2, 4), Pose(900, 3, 0), Pose(1200, 4, 3), Pose(1500, 5, 5), Pose(1800, 6, 6) };
            PoseTrack before = Poses(whole.Take(4).ToArray()), after = Poses(whole.Skip(3).ToArray());
            Check(!SamePath(Poses(whole), before, 600, 900) && !SamePath(Poses(whole), after, 900, 1200), "without a mark the path is smooth on both sides");

            whole[3].Mark = Mark.Corner;
            PoseTrack bounce = Poses(whole);
            Check(SamePath(bounce, before, 0, 900) && SamePath(bounce, after, 900, 1800), "each side of a bounce is as if the other weren't there");
            Check(Enumerable.Range(0, 1801).Min(t => Place(bounce, t).y) == 0 && Place(bounce, 900).y == 0, "a bounce never dips below the ground");

            // A jump ends one path and begins another, and so do a new carrier and a rest.
            whole[3].Mark = Mark.None;
            PoseSample[] first = whole.Take(3).ToArray();
            PoseTrack till = Poses(first), from = after;
            void CheckEnds(string what, params PoseSample[] rest)
            {
                PoseTrack all = Poses(first.Concat(rest).ToArray());
                Check(SamePath(all, till, 0, 600) && rest.Length == 4 && SamePath(all, Poses(rest), rest[0].Time, rest[3].Time), what);
            }
            PoseSample[] Rest(Func<PoseSample, int, PoseSample> change) => whole.Skip(3).Select(change).ToArray();
            CheckEnds("the path next to a jump is as if it ended there", Rest((s, i) => { s.Mark = i == 0 ? Mark.Jump : Mark.None; return s; }));
            CheckEnds("next to a new carrier too", Rest((s, i) => { s.Carrier = 4; return s; }));
            CheckEnds("next to another part of the carrier too", Rest((s, i) => { s.CarrierNode = 4; return s; }));
            CheckEnds("next to a rest too", Rest((s, i) => { s.Time += 4000; return s; }));
            PoseTrack rest = Poses(Pose(0, 0), Pose(300, 3), Pose(4300, 4), Pose(4600, 9));
            Check(X(rest, 3967) == 3 && Near(X(rest, 4050), 3 + 83 / 333.0, 1e-5) && Near(X(rest, 4200), 3 + 233 / 333.0, 1e-5), "the end of a rest is straight, whatever comes before and after");
        }

        private static void HeldStretches()
        {
            PoseSample seen = Pose(333, 1), jumped = Pose(667, 50, mark: Mark.Jump, r: QuarterTurn);
            PoseTrack jump = Poses(Pose(0, 0), seen, jumped, Pose(1000, 51));
            jump.At(666, out Vector3 p, out Quaternion r, out _, out _);
            Check(p.Equals(seen.P) && r.Equals(seen.R) && Place(jump, 667).Equals(jumped.P), "a teleport snaps");
            Check(X(Poses(Pose(0, 0), Pose(300, 9, mark: Mark.Jump | Mark.Corner)), 299) == 0, "also one that is a corner");

            const int Cart = 7;
            PoseTrack rider = Poses(Pose(333, 90), Pose(667, .5f, carrier: Cart, node: 2), Pose(1000, .6f, carrier: Cart, node: 2), Pose(1333, .7f, carrier: Cart, node: 3), Pose(1667, 95));
            (int, uint, float) On(int time)
            {
                rider.At(time, out Vector3 at, out _, out int carrier, out uint node);
                return (carrier, node, at.x);
            }
            Check(On(666) == (0, 0, 90) && On(667) == (Cart, 2, .5f), "getting into a cart switches at that moment");
            Check(On(833).Item1 == Cart && Near(On(833).Item3, .55, 1e-3), "a ride goes on smoothly");
            Check(On(1332) == (Cart, 2, .6f) && On(1333) == (Cart, 3, .7f) && On(1666) == (Cart, 3, .7f) && On(1667) == (0, 0, 95), "so do changing seats and getting out");

            CameraTrack cut = Views(new CameraSample { Time = 0, R = Quaternion.identity, Fov = 60, FirstPerson = true },
                new CameraSample { Time = 167, P = Vector3.one, R = QuarterTurn, Fov = 30, Mark = Mark.Jump });
            cut.At(166, out CameraPose view);
            Check(view.P == Vector3.zero && view.R.Equals(Quaternion.identity) && view.Fov == 60 && view.FirstPerson, "a cut of the camera cuts its zoom too");
            cut.At(167, out view);
            Check(view.P == Vector3.one && view.Fov == 30 && !view.FirstPerson, "to what comes next");
        }

        // What goes straight

        private static void StraightValues()
        {
            Check(Near(Values((0, 1), (300, 3), (600, 9)).At(150), 2, 1e-6) && Near(Values((0, 1), (300, 3), (600, 9)).At(450), 6, 1e-6), "numbers go straight");

            var node = new NodeTrack();
            node.Add(0, new NodeSample { P = Vector3.zero, R = Quaternion.identity, S = Vector3.one }, new MemoryBudget());
            node.Add(300, new NodeSample { P = new Vector3(2, 4, 6), R = QuarterTurn, S = Vector3.one * 3 }, new MemoryBudget());
            node.At(150, out NodePose part);
            Check(part.P == new Vector3(1, 2, 3) && Rotation.Angle(part.R, EighthTurn) < 1e-3 && part.S == Vector3.one * 2, "a part moves, turns and grows straight");

            var shader = new ShaderTrack();
            shader.Add(0, new Vector4(0, 1, 0, 1), new MemoryBudget());
            shader.Add(300, new Vector4(1, 1, -1, 3), new MemoryBudget());
            Check(shader.At(75) == new Vector4(.25f, 1, -.25f, 1.5f), "so does a value of a material");

            CameraTrack view = Views(new CameraSample { Time = 0, R = Quaternion.identity, Fov = 60 },
                new CameraSample { Time = 160, P = Vector3.right, R = QuarterTurn, Fov = 40, FirstPerson = true },
                new CameraSample { Time = 320, P = Vector3.right * 3, R = QuarterTurn, Fov = 40 });
            view.At(80, out CameraPose half);
            Check(Near(half.Fov, 50, 1e-5) && !half.FirstPerson && Rotation.Angle(half.R, EighthTurn) < 1e-3, "zoom goes straight, first person changes at its sample");
            view.At(240, out half);
            Check(half.FirstPerson && Near(half.P.x, 2 - .0625, 1e-6), "the camera's path is smooth");

            // The points came in the other order.
            var hole = HoleTimeline.Build(new HoleInfo(), new[] { LineParts() });
            LineTrack line = hole.Entity(1).Line(9);
            var points = new List<Vector3> { Vector3.one, Vector3.one, Vector3.one };
            float width = line.At(150, points);
            Check(points.Count == 2 && points[0] == new Vector3(0, .5f, 0) && points[1] == new Vector3(5, 0, 0), "a line's points are filled in, in its order");
            Check(Near(width, .3, 1e-6) && line.Points[0].Point == 0, "with the first point's width");
        }

        private static SegmentData LineParts()
        {
            var part = new SegmentData { End = 1000 };
            part.Entities.Add(new EntitySample { Id = 1, Kind = EntityKind.Effect, Here = true, Key = "Beam" });
            part.Lines.Add(new LineSample { Id = 1, Node = 9, Point = 1, P = new Vector3(5, 0, 0), Width = 7 });
            part.Lines.Add(new LineSample { Id = 1, Node = 9, Point = 0, Width = .2f });
            part.Lines.Add(new LineSample { Id = 1, Time = 300, Node = 9, Point = 0, P = Vector3.up, Width = .4f });
            return part;
        }

        private static void Angles()
        {
            NumberTrack Angle(float half, float from, float to)
            {
                NumberTrack track = Values((0, from), (300, to));
                track.HalfTurn = half;
                return track;
            }
            NumberTrack yaw = Angle(180, -176.4f, 172);
            Check(Near(yaw.At(150), 177.8, 1e-4), $"an angle goes the short way round: {yaw.At(150)}");
            Check(Near(yaw.At(75), -179.3, 1e-4) && Near(Angle(180, 172, -176.4f).At(225), -179.3, 1e-4), "either way, and stays within half a turn of 0");
            Check(yaw.At(0) == -176.4f && yaw.At(300) == 172 && yaw.At(-5) == -176.4f, "on a sample it is the sample");
            Check(Near(Angle(1, -.98f, .96f).At(150), .99, 1e-6) && Near(Angle(1, .96f, -.98f).At(150), .99, 1e-6), "a share of half a turn too");
            Check(Near(Angle(0, -176.4f, 172).At(150), -2.2, 1e-4), "a plain number goes straight");
            Check(Near(Angle(180, 10, 30).At(150), 20, 1e-5) && Near(Angle(180, -90, 80).At(150), -5, 1e-5), "so does an angle that needn't go round");

            NumberTrack opposite = Angle(180, -90, 90);
            float[] forward = Enumerable.Range(0, 301).Select(t => opposite.At(t)).ToArray();
            float[] back = Enumerable.Range(0, 301).Reverse().Select(t => opposite.At(t)).Reverse().ToArray();
            Check(forward.SequenceEqual(back) && Math.Abs(forward[150]) is 0 or 180, "between opposite angles it goes one way, in any order of asking");

            var part = new SegmentData { End = 1000 };
            part.Entities.Add(new EntitySample { Id = 1, Kind = EntityKind.Player, Here = true, Key = "" });
            foreach (byte slot in new byte[] { 0, 7, 13, 200 })
                part.Numbers.Add(new NumberSample { Id = 1, Slot = slot });
            EntityTrack player = HoleTimeline.Build(new HoleInfo(), new[] { part }).Entity(1);
            Check(player.Number(0).HalfTurn == 0 && player.Number(7).HalfTurn == 180 && player.Number(13).HalfTurn == 1 && player.Number(200).HalfTurn == 0, "a hole's numbers know which are angles");
        }

        private static void TurningBack()
        {
            Check(Near(X(Poses(Pose(0, 0), Pose(300, 3), Pose(600, 2)), 150), 1.875, 1e-6), "where a path turns back it has no speed");
            PoseSample[] Bent(double degrees) => new[] { Pose(0, 0), Pose(300, 1), Pose(600, 1 + (float)Math.Cos(degrees * Math.PI / 180), (float)Math.Sin(degrees * Math.PI / 180)) };
            Check(Near(Place(Poses(Bent(100)), 150).y, 0, 1e-6) && Near(X(Poses(Bent(100)), 150), .625, 1e-6), "also at a little over a right angle");
            Check(Place(Poses(Bent(80)), 150).y < -.05f, "and under one it keeps it");

            HoleTimeline hole = Load(Sample.Match(8, 30));
            double worst = 0;
            void Look(Vector3 p, Vector3 from, Vector3 to)
            {
                Vector3 way = to - from;
                if (way.magnitude < .001f)
                    return;
                float along = Mathf.Clamp01(Vector3.Dot(p - from, way) / way.sqrMagnitude);
                worst = Math.Max(worst, (p - from - way * along).magnitude / way.magnitude);
            }
            for (int time = 0; time < hole.Length; time += 41)
            {
                foreach (EntityTrack e in hole.Entities)
                {
                    int i = e.Pose == null ? -1 : e.Pose.Find(time);
                    if (i < 0 || i + 1 >= e.Pose.Count)
                        continue;
                    e.Pose.At(time, out Vector3 p, out _, out _, out _);
                    Look(p, e.Pose.Values[i].P, e.Pose.Values[i + 1].P);
                }
                int c = hole.Camera.Find(time);
                if (c < 0 || c + 1 >= hole.Camera.Count)
                    continue;
                hole.Camera.At(time, out CameraPose view);
                Look(view.P, hole.Camera.Values[c].P, hole.Camera.Values[c + 1].P);
            }
            Check(worst <= .5, $"no place of the sample match is further from the straight line than half the way ({worst:F3})");
        }

        // Values a hostile file could hold

        private static void Hostile()
        {
            bool finite = true, same = true;
            string threw = null;
            try
            {
                for (int seed = 0; seed < 40; seed++)
                    HostileTracks(seed, ref finite, ref same);
            }
            catch (Exception e)
            {
                threw = e.ToString();
            }
            Check(threw == null, "hostile values throw nothing: " + threw);
            Check(finite, "and give only numbers");
            Check(same, "the same in any order");
        }

        private static void HostileTracks(int seed, ref bool finite, ref bool same)
        {
            var random = new Random(seed);
            float Huge() => random.Next(4) switch { 0 => float.MaxValue, 1 => -float.MaxValue, 2 => 0, _ => (float)(random.NextDouble() * 2 - 1) };
            float Up(float most) => random.Next(3) == 0 ? (random.Next(2) == 0 ? most : -most) : (float)(random.NextDouble() * 2 - 1) * most;
            int State() => random.Next(3) * 11;

            // From the start of a hole, or up to the last tick there is.
            var times = new int[30];
            int time = seed % 2 == 0 ? 0 : int.MaxValue - 30_000;
            for (int i = 0; i < times.Length; i++)
                times[i] = time += random.Next(3) == 0 ? 1 : random.Next(1, 1000);

            var budget = new MemoryBudget();
            var anims = new AnimTrack();
            var yaw = new NumberTrack { HalfTurn = seed % 3 == 0 ? 0 : seed % 3 == 1 ? 1 : 180 };
            var shader = new ShaderTrack();
            var path = new PoseTrack();
            foreach (int at in times)
            {
                anims.Add(at, Anim(at, State(), Up(200_000), State(), Up(200_000), Up(3), Up(3)), budget);
                yaw.Add(at, Up(2_000_000), budget);
                shader.Add(at, new Vector4(Huge(), Huge(), Huge(), Huge()), budget);
                path.Add(at, Pose(at, Up(20_000), Up(20_000), random.Next(5) == 0 ? Mark.Corner : Mark.None), budget);
            }

            int[] asked = times.SelectMany(t => new[] { t - 1, t, t > int.MaxValue - 1 ? t : t + 1, t - 167, t - random.Next(900) }).Concat(new[] { 0, int.MaxValue, int.MinValue }).ToArray();
            ulong Ask(int at)
            {
                var all = new Mix { Sum = 14695981039346656037, Finite = true };
                anims.At(at, out AnimPose pose);
                all.Add(pose.State);
                all.Add(pose.Phase);
                all.Add(pose.Next);
                all.Add(pose.NextPhase);
                all.Add(pose.Blend);
                all.Add(pose.Weight);
                all.Add(yaw.At(at));
                Vector4 v = shader.At(at);
                all.Add(new Quaternion(v.x, v.y, v.z, v.w));
                path.At(at, out Vector3 p, out _, out _, out _);
                all.Add(p);
                return all.Finite ? all.Sum | 1 : NotFinite;
            }
            ulong[] forward = asked.Select(Ask).ToArray();
            ulong[] back = asked.Reverse().Select(Ask).Reverse().ToArray();
            int[] order = Enumerable.Range(0, asked.Length).OrderBy(_ => random.Next()).ToArray();
            finite &= !forward.Contains(NotFinite);
            same &= forward.SequenceEqual(back) && order.All(i => Ask(asked[i]) == forward[i]);
        }

        private static void ScreenValues()
        {
            var screen = new ScreenTrack();
            for (int slot = 0; slot < ScreenSlots.Count; slot++)
            {
                screen.Add(new ScreenSample { Time = 0, Slot = (byte)slot, Value = 0 }, new MemoryBudget());
                screen.Add(new ScreenSample { Time = 100, Slot = (byte)slot, Value = 1 }, new MemoryBudget());
                screen.Add(new ScreenSample { Time = 5000, Slot = (byte)slot, Value = 2 }, new MemoryBudget());
            }
            foreach (byte slot in new[] { ScreenSlots.FlashOn, ScreenSlots.StealthOn, ScreenSlots.ImpactOn, ScreenSlots.CrtOn, ScreenSlots.ImpactX, ScreenSlots.ImpactY })
                Check(screen.At(99, slot) == 0 && screen.At(100, slot) == 1 && screen.At(4999, slot) == 1 && screen.At(5000, slot) == 2, $"screen slot {slot} switches at its sample");
            foreach (byte slot in new[] { ScreenSlots.FlashBright, ScreenSlots.FlashDuplicate, ScreenSlots.FlashOffset, ScreenSlots.StealthBlend })
                Check(Near(screen.At(50, slot), .5, 1e-6) && screen.At(4833, slot) == 1 && Near(screen.At(4900, slot), 1 + 67 / 167.0, 1e-6), $"screen slot {slot} goes straight, in the camera's ticks");
            Check(screen.At(50, 200) == 0, "a slot that was never saved is 0");
        }

        // Animations

        private static void SteadyAnimations()
        {
            CheckShows(Playing(Anims(Anim(0, A, 1.9f, weight: 0), Anim(300, A, 2.1f)), 150), "an animation goes on into its next round", A, 2, weight: .5);
            CheckShows(Playing(Anims(Anim(0, A, .5f, B, .1f, .2f), Anim(300, A, .6f, B, .3f, .6f)), 150), "a change goes on", A, .55, B, .2, .4);
            CheckShows(Playing(Anims(Anim(0, A, .5f, B, .1f, .2f), Anim(300, A, .6f, B, .3f, .6f), Anim(600, A, .7f, B, .1f, .8f)), 450), "what it changes to began again", A, .65, B, .4, .7);
            CheckShows(Playing(Anims(Anim(0, A, .5f), Anim(3000, A, .6f)), 2667), "an animation that stood still still does", A, .5);
            CheckShows(Playing(Anims(Anim(0, A, .5f), Anim(3000, A, .6f)), 2800), "until its last tick", A, .5 + .1 * 133 / 333);
            CheckShows(Playing(Anims(Anim(299, A, 0), Anim(300, A, 1), Anim(600, B, 0)), 450), "it plays on at 4 rounds a sampling interval at most", A, 1 + 4 * 150 / 333.0);
            CheckShows(Playing(Anims(Anim(0, A, .5f, B, .1f, 1.25f, -.5f)), 0), "shares stay within 0 and 1", A, .5, B, .1, 1, 0);
        }

        private static void ChangingAnimations()
        {
            // A change to B begins between 0 and 300. B goes .1 in 300 ticks afterwards.
            AnimSample from = Anim(0, A, .5f), begun = Anim(300, A, .6f, B, .3f, .4f);
            CheckShows(Playing(Anims(from, begun, Anim(600, A, .7f, B, .4f, .9f)), 150), "a change that began in between", A, .55, B, .25, .2);
            CheckShows(Playing(Anims(from, begun, Anim(600, B, .4f)), 150), "also when it is over by the next sample", A, .55, B, .25, .2);
            CheckShows(Playing(Anims(from, begun), 150), "without a next sample its phase stays", A, .55, B, .3, .2);
            begun.NextPhase = .02f;
            CheckShows(Playing(Anims(from, begun, Anim(600, A, .7f, B, .12f, .9f)), 150), "its phase starts at 0 at the earliest", A, .55, B, 0, .2);
            begun.NextPhase = -.1f;
            CheckShows(Playing(Anims(from, begun, Anim(600, A, .7f, B, 0, .9f)), 150), "unless it was below", A, .55, B, -.15, .2);

            AnimSample early = Anim(0, A, .4f, B, .1f, .2f), late = Anim(300, A, .5f, B, .2f, .4f);
            CheckShows(Playing(Anims(early, late, Anim(600, A, .6f)), 450), "a change that was dropped fades away", A, .55, B, .25, .2);
            CheckShows(Playing(Anims(early, late, Anim(600, A, .6f, C, .7f, .1f)), 450), "and so does one that gave way to another", A, .55, B, .25, .2);
            CheckShows(Playing(Anims(late, Anim(600, A, .6f)), 450), "at an unknown speed its phase stays", A, .55, B, .2, .2);

            CheckShows(Playing(Anims(early, late, Anim(600, B, .3f)), 450), "a change that finished in between", A, .55, B, .25, .7);
            CheckShows(Playing(Anims(early, late, Anim(600, B, .05f), Anim(900, B, .15f)), 450), "and began again", A, .55, B, .25, .7);
            CheckShows(Playing(Anims(late, Anim(600, B, .05f), Anim(900, B, .25f)), 450), "its speed is known from later on", A, .5, B, .3, .7);
            CheckShows(Playing(Anims(late, Anim(600, B, .3f)), 599), "it is over at the sample and not before", A, .5, B, .2 + .1 * 299 / 300, .4 + .6 * 299 / 300);
            // An animation that changes to itself, started over.
            CheckShows(Playing(Anims(Anim(0, A, .8f, A, .1f, .2f), Anim(300, A, .9f, A, .2f, .4f), Anim(600, A, .3f)), 450), "a change to the same animation", A, .95, A, .25, .7);
            CheckShows(Playing(Anims(Anim(0, A, .1f, A, .0f, .2f), Anim(300, A, .2f, A, .1f, .4f), Anim(600, A, .3f)), 450), "also when it started a moment ago", A, .25, A, .15, .7);
        }

        private static void CutAnimations()
        {
            AnimTrack swap = Anims(Anim(0, A, .8f), Anim(300, A, .9f), Anim(600, B, .02f));
            CheckShows(Playing(swap, 450), "an animation plays on until the sample that changes it", A, .95);
            CheckShows(Playing(swap, 599), "to the last moment", A, .9 + .1 * 299 / 300);
            CheckShows(Playing(swap, 600), "and is gone then", B, .02);
            CheckShows(Playing(Anims(Anim(0, A, .8f), Anim(300, A, .9f), Anim(600, A, .1f)), 450), "one that began again plays on until then", A, .95);
            CheckShows(Playing(Anims(Anim(0, A, .8f, B, .1f, .2f), Anim(300, A, .9f, B, .2f, .4f), Anim(600, C, .5f)), 450), "so does what it was changing to", A, .95, B, .25, .4);
            CheckShows(Playing(Anims(Anim(0, B, .8f, A, .3f, .9f), Anim(300, A, .4f), Anim(600, C, .5f)), 450), "at the speed it had while it faded in", A, .45);

            CheckShows(Playing(Anims(Anim(300, A, .9f), Anim(600, A, .1f), Anim(900, A, .3f)), 450), "else at the speed it has afterwards", A, 1);
            CheckShows(Playing(Anims(Anim(0, A, .95f), Anim(300, A, .9f), Anim(600, A, .1f), Anim(900, A, .3f)), 450), "also when it had just begun again", A, 1);
            CheckShows(Playing(Anims(Anim(300, A, .9f), Anim(600, B, 0, A, .1f, .5f), Anim(900, B, .1f, A, .2f, 1)), 450), "or as the next one", A, .95);
            CheckShows(Playing(Anims(Anim(300, A, .9f), Anim(600, B, 0, A, .1f, .5f), Anim(900, A, .2f)), 450), "or as the next one that arrived", A, .95);
            CheckShows(Playing(Anims(Anim(300, A, .9f), Anim(600, B, 0), Anim(900, B, .1f)), 450), "else not at all", A, .9);
            CheckShows(Playing(Anims(Anim(0, C, .8f), Anim(300, A, .9f), Anim(600, A, .1f)), 450), "another animation's speed says nothing", A, .9);

            AnimTrack quiet = Anims(Anim(0, A, .8f), Anim(300, A, .9f), Anim(3300, B, .02f));
            CheckShows(Playing(quiet, 2967), "nothing goes on while all was quiet", A, .9);
            CheckShows(Playing(quiet, 3117), "only in the last tick", A, .95);
            CheckShows(Playing(Anims(Anim(0, A, .8f), Anim(3000, A, .9f), Anim(3300, B, .02f)), 3150), "a speed is measured over the time it moved", A, .9 + .1 * 150 / 333);
        }

        // Any order, no garbage

        private static void AnyOrder()
        {
            HoleTimeline hole = Load(Sample.Match(8, 30));
            int[] times = Enumerable.Range(0, hole.Length / 41 + 20).Select(i => i * 41 - 200).ToArray();
            var random = new Random(2);
            int[] shuffled = times.OrderBy(_ => random.Next()).ToArray();
            var points = new List<Vector3>(16);
            Dictionary<int, ulong> Ask(IEnumerable<int> order) => order.ToDictionary(t => t, t => Picture(hole, t, points));

            Dictionary<int, ulong> forward = Ask(times), back = Ask(times.Reverse()), mixed = Ask(shuffled);
            Check(times.All(t => forward[t] == back[t]), "backward gives the same answers as forward");
            Check(times.All(t => forward[t] == mixed[t]), "and so does any order");
            Check(forward.Values.Distinct().Count() > times.Length * 9 / 10, "which are different from moment to moment");
            Check(!forward.ContainsValue(NotFinite), "every number is one");

            Picture(hole, 5000, points);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int time = 0; time < 100000; time += 41)
                Picture(hole, time, points);
            Check(GC.GetAllocatedBytesForCurrentThread() == before, "asking makes no garbage");
        }

        private const ulong NotFinite = 0;

        /// <summary>Everything in a hole at a time as one number, or <see cref="NotFinite"/> when something in it isn't.</summary>
        private static ulong Picture(HoleTimeline hole, int time, List<Vector3> points)
        {
            var all = new Mix { Sum = 14695981039346656037, Finite = true };
            for (int i = 0; i < hole.Entities.Count; i++)
            {
                EntityTrack e = hole.Entities[i];
                all.Add(e.Here(time) ? 1 : 0);
                if (e.Pose != null)
                {
                    e.Pose.At(time, out Vector3 p, out Quaternion r, out int carrier, out uint node);
                    all.Add(p);
                    all.Add(r);
                    all.Add(carrier);
                    all.Add(node);
                }
                foreach (AnimTrack track in e.Anims)
                {
                    track.At(time, out AnimPose pose);
                    all.Add(pose.State);
                    all.Add(pose.Phase);
                    all.Add(pose.Next);
                    all.Add(pose.NextPhase);
                    all.Add(pose.Blend);
                    all.Add(pose.Weight);
                }
                foreach (NumberTrack track in e.Numbers)
                    all.Add(track.At(time));
                foreach (StepTrack track in e.Steps)
                    all.Add(track.At(time) + track.TextAt(time).Length);
                foreach (NodeTrack track in e.Nodes)
                {
                    track.At(time, out NodePose pose);
                    all.Add(pose.P);
                    all.Add(pose.R);
                    all.Add(pose.S);
                }
                foreach (ShaderTrack track in e.Shaders)
                {
                    Vector4 v = track.At(time);
                    all.Add(new Quaternion(v.x, v.y, v.z, v.w));
                }
                foreach (LineTrack track in e.Lines)
                {
                    all.Add(track.At(time, points));
                    foreach (Vector3 p in points)
                        all.Add(p);
                }
                foreach (CallTrack track in e.Calls)
                    all.Add(track.At(time, out CallSample call) ? call.X + call.A.x : -1);
            }
            hole.Camera.At(time, out CameraPose view);
            all.Add(view.P);
            all.Add(view.R);
            all.Add(view.Fov);
            all.Add(view.FirstPerson ? 1 : 0);
            for (byte slot = 0; slot < ScreenSlots.Count; slot++)
                all.Add(hole.Screen.At(time, slot));
            return all.Finite ? all.Sum | 1 : NotFinite;
        }

        private struct Mix
        {
            internal ulong Sum;
            internal bool Finite;

            internal void Add(float value)
            {
                Finite &= float.IsFinite(value);
                Sum = (Sum ^ (uint)BitConverter.SingleToInt32Bits(value)) * 1099511628211;
            }

            internal void Add(Vector3 v)
            {
                Add(v.x);
                Add(v.y);
                Add(v.z);
            }

            internal void Add(Quaternion q)
            {
                Add(q.x);
                Add(q.y);
                Add(q.z);
                Add(q.w);
            }
        }

        // The replay's clock

        private static Transport Clock(double length, double at = 0, float speed = 1, bool reverse = false)
        {
            var clock = new Transport { Length = Ticks.From(length), Speed = speed, Reverse = reverse };
            clock.Seek(at * Ticks.PerSecond);
            return clock;
        }

        private static void ClockChecks()
        {
            var t = new Transport();
            Check(t.Playing && !t.Reverse && t.Speed == 1 && t.Time == 0, "a replay begins playing, forward, at its own speed");

            t = Clock(length: 60, at: 0, speed: .25f);
            Check(t.Advance(4) == Edge.None && t.Time == Ticks.From(1), "0.25x");
            t = Clock(60, at: .5, speed: 1, reverse: true);
            Check(t.Advance(1) == Edge.Start && t.Time == 0 && t.Speed == 1 && t.Reverse && t.Playing, "reverse stops at the start and keeps its speed");
            Check(t.Advance(.1) == Edge.Start && t.Advance(0) == Edge.Start, "and says so each time");
            t.ToggleReverse();
            Check(!t.Reverse && t.Advance(0) == Edge.None && t.Advance(1) == Edge.None && t.Time == Ticks.From(1), "forward from there it plays on");
            t = Clock(60, at: 59, speed: 4);
            Check(t.Advance(1) == Edge.End && t.Time == Ticks.From(60) && t.Playing && t.Advance(1) == Edge.End, "it stops at the end and goes on playing there");

            t = Clock(60, at: 5);
            t.TogglePlay();
            Check(!t.Playing && t.Advance(1) == Edge.None && t.Time == Ticks.From(5), "paused, time stands still");
            t.Seek(Ticks.From(60));
            Check(!t.Playing && t.Advance(1) == Edge.None && t.Time == Ticks.From(60), "also at the end");
            t.TogglePlay();
            Check(t.Playing && t.Advance(0) == Edge.End, "until it plays again");

            t = Clock(60, at: 3);
            t.Skip(-5);
            Check(t.Time == 0, "a skip back stops at the start");
            t = Clock(60, at: 58);
            t.Skip(20);
            Check(t.Time == Ticks.From(60), "a skip ahead stops at the end");
            t = Clock(60, at: 30, speed: .25f, reverse: true);
            t.Skip(5);
            Check(t.Time == Ticks.From(35) && t.Playing, "a skip is in the replay's seconds, whatever the speed and direction");
            t.Seek(12.5);
            Check(t.Time == 12.5, "a place can be between two ticks");
            t.Seek(-3);
            Check(t.Time == 0, "seeking stops at the start");
            t.Seek(1e18);
            Check(t.Time == Ticks.From(60), "and at the end");

            t = Clock(60, at: 30);
            foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                t.Seek(bad);
                t.Skip(bad);
                t.Speed = (float)bad;
                Check(t.Advance(bad) == Edge.None && t.Time == Ticks.From(30) && t.Speed == 1, $"{bad} changes nothing");
            }

            t = Clock(60, 0, speed: 4);
            t.Faster();
            Check(t.Speed == 4 && t.Speeds.SequenceEqual(new[] { .25f, .5f, .75f, 1, 1.5f, 2, 4 }), "4x is the fastest");
            var speeds = new List<float> { t.Speed };
            for (int i = 0; i < 7; i++)
            {
                t.Slower();
                speeds.Add(t.Speed);
            }
            Check(speeds.SequenceEqual(new[] { 4, 2, 1.5f, 1, .75f, .5f, .25f, .25f }), "slower goes one step at a time, down to 0.25x");
            t.Faster();
            Check(t.Speed == .5f, "and faster one step up");
            foreach ((float asked, float got) in new[] { (3.5f, 4f), (.1f, .25f), (-2, .25f), (1.1f, 1), (100, 4), (1.4f, 1.5f) })
            {
                t.Speed = asked;
                Check(t.Speed == got, $"{asked}x becomes {got}x");
            }

            foreach ((float asked, float got) in new[] { (1e30f, 4f), (float.MaxValue, 4f), (-float.MaxValue, .25f) })
            {
                t.Speed = 1;
                t.Speed = asked;
                Check(t.Speed == got, $"{asked}x becomes {got}x");
            }

            var finer = new[] { .25f, .5f, .75f, 1, 1.25f, 1.5f, 1.75f, 2, 4 };
            foreach (float speed in finer)
            {
                t = Clock(60, 0, speed, reverse: true);
                bool isUsual = t.Speed == speed;
                t.HasFinerSpeeds = true;
                Check(t.Speeds.SequenceEqual(finer) && (!isUsual || t.Speed == speed), $"with finer speeds {speed}x stays: {t.Speed}");
                t.Speed = speed;
                t.HasFinerSpeeds = true;
                Check(t.Speed == speed, $"and there is {speed}x");
                t.HasFinerSpeeds = false;
                float left = speed == 1.25f ? 1 : speed == 1.75f ? 1.5f : speed;
                Check(t.Speeds.Length == 7 && t.Speed == left && t.Reverse, $"without them {speed}x becomes {left}x: {t.Speed}");
            }
            t.HasFinerSpeeds = true;
            t.Speed = 1;
            t.Faster();
            Check(t.Speed == 1.25f, "faster goes to the next of them");
            t.Speed = 2;
            t.Slower();
            Check(t.Speed == 1.75f, "and slower too");

            t = Clock(0, at: 0);
            Check(t.Advance(1) == Edge.End && t.Time == 0 && t.Advance(0) == Edge.End, "a hole of no length is at its end");
            t.ToggleReverse();
            Check(t.Advance(1) == Edge.Start && t.Time == 0, "and at its start");
            t = Clock(60, at: 50);
            t.Length = Ticks.From(20);
            Check(t.Time == Ticks.From(20), "in a shorter hole the time is within it");
        }

        private static void HoleOrders()
        {
            bool[] all = { true, true, true };
            Check(HoleOrder.Next(0, false, all) == 1 && HoleOrder.Next(2, true, all) == 1, "holes follow each other, both ways");
            Check(HoleOrder.Next(2, reverse: true, new[] { true, false, true }) == 0 && HoleOrder.Next(0, false, new[] { true, false, false, true }) == 3, "missing holes are passed over");
            Check(HoleOrder.Next(0, true, all) == null && HoleOrder.Next(2, false, all) == null, "nothing comes before the first or after the last");
            Check(HoleOrder.Next(0, false, new[] { true, false }) == null && HoleOrder.Next(0, false, Array.Empty<bool>()) == null, "nor when none can be shown");
        }
    }
}
