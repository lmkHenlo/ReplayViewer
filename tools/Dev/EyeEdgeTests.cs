using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>First person at its edges: what hangs on the head, walls, and the way there and away.</summary>
    internal static partial class Tests
    {
        private static void EyeEdgeTests()
        {
            EffectsOfTheHead();
            EffectsOverAHead();
            EffectsNearby();
            NoWall();
            BehindAWall();
            OutOfAWall();
            WhereNoWallCounts();
            LyingOnASlope();
            HowNear();
            ThereAndAway();
            FromOneToAnother();
            BrokenOff();
            AboutWhereEyesAre();
        }

        private static void EffectsOfTheHead()
        {
            string[] unknown = HeadEffects.OnHead.Concat(HeadEffects.OverHead).Concat(HeadEffects.Around).Where(key => !Enum.IsDefined(typeof(VfxType), key)).ToArray();
            Check(HeadEffects.OnHead.Length == 5 && HeadEffects.OverHead.Length == 3 && HeadEffects.Around.Length == 10 && unknown.Length == 0, "the game has an effect by each of these names, but not " + string.Join(", ", unknown));
            Check(HeadEffects.OnHead.Concat(HeadEffects.OverHead).All(HeadEffects.Concerns) && !HeadEffects.Concerns("ElectromagnetShield") && !HeadEffects.Concerns("SmokeBombHiddenIdle") && !HeadEffects.Concerns(null), "which are all that go with a head");
            // On 1 until 3 s, then on 2. Another is on 1 but not on the head.
            HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Player(2, "Mossy").Here(1, EntityKind.Player).Here(2, EntityKind.Player).Here(8, EntityKind.Effect, key: "KnockedOut").Here(9, EntityKind.Effect, key: "KnockOutShield")
                .Pose(1, 0, Somewhere).Pose(2, 0, Somewhere + Vector3.right * .2f).Pose(8, 0, Vector3.up * .25f, carrier: 1).Pose(8, 3, Vector3.up * .25f, mark: Mark.Jump, carrier: 2).Pose(9, 0, Vector3.zero, carrier: 1).Make(10);
            bool Hides(int effect, int player, double time) => HeadEffects.Hides(hole, hole.Entity(effect), Ticks.From(time), player, Somewhere + Vector3.up * HeadNames.HeadHeight, 1);
            Check(Hides(8, 1, 1) && !Hides(8, 2, 1), "stars are in the way of the one whose they are, and of nobody else, however near");
            Check(!Hides(8, 1, 4) && Hides(8, 2, 4), "whoever has them at that time");
            Check(!Hides(9, 1, 1), "a shield is around all of a body, and stays");
            bool Around(int effect, int player, double time) => HeadEffects.IsAround(hole.Entity(effect), Ticks.From(time), player);
            Check(Around(9, 1, 1) && !Around(9, 2, 1) && !Around(8, 1, 1), "of one player alone, and a star isn't around anybody");
            Check(HeadEffects.IsAround(new HoleOf().Player(1, "Henlo", true).Here(1, EntityKind.Player).Here(5, EntityKind.PlayerExtras, owner: 1).Make(1).Entity(5), 0, 1), "what coffee and cold do goes with it");
        }

        private static void EffectsOverAHead()
        {
            Vector3 head = Somewhere + Vector3.up * HeadNames.HeadHeight;
            bool Hides(Vector3 at, float size = 1, int carrier = 0, string key = "FirstPlaceCrown")
            {
                HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Here(1, EntityKind.Player).Here(2, EntityKind.Spawned).Here(8, EntityKind.Effect, key: key).Pose(1, 0, Somewhere).Pose(2, 0, Vector3.zero).Pose(8, 0, at, carrier: carrier).Make(5);
                return HeadEffects.Hides(hole, hole.Entity(8), Ticks.From(1), 1, head, size);
            }
            Check(HeadEffects.OverHead.All(key => Hides(head + Vector3.up * .8f, key: key)), "a crown over the head is in its way, though nothing says whose it is");
            Check(!Hides(head + new Vector3(1, .8f, 0)), "that of somebody a metre beside stays");
            Check(Hides(head + new Vector3(.4f, .8f, 0)) && !Hides(head + new Vector3(.4f, .8f, .4f)), "within half a metre of where the head is");
            Check(!Hides(head + Vector3.up * 2) && Hides(head + Vector3.up * 1.6f) && !Hides(head + Vector3.down) && Hides(head + Vector3.down * .3f), "and not far over it or below");
            Check(Hides(head + new Vector3(1, 3, 0), 3) && !Hides(head + new Vector3(1, 3, 0)), "further around a giant");
            Check(!Hides(head + Vector3.up * .8f, carrier: 2), "one that hangs on something is nobody's crown");
            Check(!Hides(new Vector3(float.NaN, 0, 0)), "nor is one that is nowhere");
        }

        private static void EffectsNearby()
        {
            Vector3 eyes = Somewhere + Vector3.up * 1.5f;
            bool Near(Vector3 at, int carrier = 0, float size = 1)
            {
                HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Player(2, "Mossy").Here(1, EntityKind.Player).Here(2, EntityKind.Player).Here(8, EntityKind.Effect, key: "SmokeBombHiddenIdle").Pose(1, 0, Somewhere).Pose(2, 0, Somewhere).Pose(8, 0, at, carrier: carrier).Make(5);
                return HeadEffects.IsNear(hole, hole.Entity(8), Ticks.From(1), 1, eyes, size);
            }
            Check(Near(Vector3.up, 1) && !Near(Vector3.up, 2), "smoke of one's own is near one's eyes, that of somebody else isn't");
            Check(Near(eyes + Vector3.right * .9f) && !Near(eyes + Vector3.right * 1.1f) && Near(eyes + Vector3.right * 1.1f, size: 2), "and what is nobody's, within a metre");
        }

        private static EyeLook Among(Func<Vector3, Vector3, float, float> free) => new EyeLook(20, (_, __) => float.PositiveInfinity, free);

        /// <summary>A wall across the way ahead: how much of a way is free until something round touches it.</summary>
        private static float ToWall(Vector3 from, Vector3 to, float radius, float wall)
        {
            float reach = wall - radius;
            return to.z <= reach || from.z > reach ? 1 : (reach - from.z) / (to.z - from.z);
        }

        /// <summary>Somebody who dives ahead, from 1 s to 3 s: the head is low and ahead of the feet then.</summary>
        private static EyeSight Dives(double time, float size = 1)
        {
            bool isDown = time >= 1 && time < 3;
            return Stands(time, Somewhere, size: size, off: isDown ? new Vector3(0, -.9f, .8f) * size : (Vector3?)null);
        }

        private static void NoWall()
        {
            EyeLook with = Among((_, __, ___) => 1), without = Eyes();
            bool isSame = true;
            for (int i = 0; i <= 500; i++)
            {
                double time = i < 400 ? i * .01 : 4 - (i - 400) * .03;
                CameraPose a = with.Move(Dives(time), i == 0 || i == 250, .3f), b = without.Move(Dives(time), i == 0 || i == 250, .3f);
                isSame &= a.P.Equals(b.P) && a.R.Equals(b.R);
            }
            Check(isSame && with.Pulled == 0, "where nothing is in the way the eyes are exactly where they are without looking for it");
        }

        private static void BehindAWall()
        {
            Vector3 asked = default, to = default;
            float round = 0, wall = Somewhere.z + .6f;
            EyeLook eyes = Among((from, end, radius) => { asked = from; to = end; round = radius; return ToWall(from, end, radius, wall); });
            CameraPose view = eyes.Move(Dives(2), true);
            Check(Close(to, Somewhere + new Vector3(0, .6f, .8f)) && Close(asked, Somewhere + Vector3.up * .3f) && Near(round, .15, 1e-5), $"it is looked from half as high as the eyes, over the feet: {asked - Somewhere} to {to - Somewhere}, {round}");
            Check(Near(view.P.z, wall - .15f, 1e-3) && view.P.y < to.y && view.P.y > asked.y && Near(eyes.Pulled, (to - view.P).magnitude, 1e-3), $"in a dive against a wall the eyes stay before it: {view.P - Somewhere}, pulled {eyes.Pulled}");
            Check(Near(LooksTo(view).Yaw, 0, .01), "and look where they did");
            eyes.Move(Stands(0, Somewhere), true);
            Check(Close(asked, Somewhere + Vector3.up * .5f), "whoever stands, from half a metre up");
            eyes.Move(Stands(0, Somewhere, size: 4), true);
            Check(Close(asked, Somewhere + Vector3.up * 2) && Near(round, .3, 1e-5), "higher for a giant, and wider, but not much: " + round);
            view = Among((_, __, ___) => 0).Move(Stands(0, Somewhere), true);
            Check(Close(view.P, Somewhere + Vector3.up * .5f), "never nearer than from where it is looked");
            view = Among((from, end, radius) => (end.y - from.y) > 2 ? 2 / (end.y - from.y) : 1).Move(Stands(0, Somewhere, size: 4), true);
            Check(Close(view.P, Somewhere + Vector3.up * 4), "a giant under a roof looks from below it: " + (view.P - Somewhere));
        }

        private static void OutOfAWall()
        {
            // A dive without a wall until 2 s, with one until 2.5 s.
            float Pulled(EyeLook eyes) => eyes.Pulled;
            double clock = 0;
            EyeLook Looks() => Among((from, to, radius) => clock >= 2 && clock < 2.5 ? .25f : 1);
            void Goes(EyeLook eyes, double from, double to)
            {
                for (int i = 0; i <= (int)Math.Round(Math.Abs(to - from) * 100); i++)
                    eyes.Move(Dives(clock = from + (to > from ? i : -i) * .01), false);
            }
            EyeLook looks = Looks();
            looks.Move(Dives(clock = 1.5), true);
            Goes(looks, 1.5, 1.99);
            Check(Pulled(looks) == 0, "before the wall nothing");
            looks.Move(Dives(clock = 2), false);
            float all = Pulled(looks);
            Check(Near(all, .75 * new Vector3(0, .3f, .8f).magnitude, .02), "in at once: " + all);
            Goes(looks, 2.01, 2.49);
            looks.Move(Dives(clock = 2.65), false);
            float left = Pulled(looks), soon = left / all;
            Check(Near(soon, Math.Exp(-.16 / .15), .02), "out softly: " + soon);
            looks.Move(Dives(clock = 2.65), false);
            Check(Pulled(looks) == left, "in a pause it stands still");
            Goes(looks, 2.66, 2.95);
            Goes(looks, 3, 6);
            Check(Pulled(looks) == 0, "and is gone in the end");

            looks = Looks();
            looks.Move(Dives(clock = 2.9), true);
            Goes(looks, 2.9, 2.5);
            Check(Pulled(looks) == 0, "in reverse nothing before it");
            looks.Move(Dives(clock = 2.49), false);
            Check(Near(Pulled(looks), all, .02), "at once, too");
            Goes(looks, 2.48, 2);
            looks.Move(Dives(clock = 1.84), false);
            Check(Near(Pulled(looks) / all, Math.Exp(-.16 / .15), .02), "and as softly out");
            looks.Move(Dives(clock = 1.9), true);
            Check(Pulled(looks) == 0, "after a jump all of it at once");
            looks.Move(Dives(clock = 2.2), true);
            looks.Move(Dives(clock = 1.2), true);
            Check(Pulled(looks) == 0, "both ways");

            // Something that is in the way until the head sinks below the feet, where nothing is looked for.
            looks = Among((_, __, ___) => .25f);
            EyeSight Sinks(double time, float height) => Stands(time, Somewhere, off: new Vector3(0, height - 1.5f, .8f));
            Vector3 before = looks.Move(Sinks(0, .02f), true).P;
            float step = 0;
            for (int i = 1; i <= 200; i++)
            {
                Vector3 at = looks.Move(Sinks(i * .01, -.02f), false).P;
                step = Math.Max(step, (at - before).magnitude);
                before = at;
            }
            Check(step < .08f && Close(before, Somewhere + new Vector3(0, -.02f, .8f)), $"with a head that sinks below the feet it lets go as softly: at most {step} in a hundredth, to {before - Somewhere}");
        }

        /// <summary>
        /// The ground through somebody's feet, and what the engine says of it: something round that touches it from the start doesn't
        /// find it, so then it is asked for a line.
        /// </summary>
        private static float OnGround(Vector3 up, Vector3 from, Vector3 to, float radius, bool hasLine = true)
        {
            Vector3 way = to - from;
            float far = way.magnitude, over = Vector3.Dot(from - Somewhere, up), steepness = -Vector3.Dot(way, up) / far;
            if (steepness <= 0)
                return 1;
            if (over >= radius)
                return Math.Min((over - radius) / steepness / far, 1);
            float hit = over / steepness;
            return hasLine && hit <= EyeLook.Line(far, radius) ? EyeLook.Reach(hit, steepness, radius) / far : 1;
        }

        private static void LyingOnASlope()
        {
            // Somebody knocked out with their head uphill, which sways a little.
            (float Step, float Under) Lies(float degrees, bool hasLine)
            {
                var up = new Vector3(0, Mathf.Cos(degrees * Mathf.Deg2Rad), -Mathf.Sin(degrees * Mathf.Deg2Rad));
                EyeLook eyes = Among((from, to, radius) => OnGround(up, from, to, radius, hasLine));
                Vector3 before = default;
                float step = 0, under = 0;
                for (int i = 0; i < 600; i++)
                {
                    float height = .34f + .02f * Mathf.Sin(i / 60f * 1.3f * 2 * Mathf.PI);
                    Vector3 at = eyes.Move(Stands(i / 60.0, Somewhere, off: new Vector3(0, height - 1.5f, .8f)), i == 0).P;
                    if (i > 0)
                        step = Math.Max(step, (at - before).magnitude);
                    under = Math.Max(under, -Vector3.Dot(at - Somewhere, up));
                    before = at;
                }
                return (step, under);
            }
            for (int degrees = 0; degrees <= 60; degrees += 5)
            {
                (float step, float under) = Lies(degrees, true);
                Check(step < .05f && under <= 1e-4f, $"on a slope of {degrees} degrees the eyes neither jump nor are in the ground: {step} m in a frame, {under} m deep");
            }
            Check(Lies(28, false).Step > .3f && Lies(40, false).Under > .1f, "which they would without a line where something round finds nothing");
            Check(Near(EyeLook.Reach(2, 1, .15f), 1.85, 1e-5) && Near(EyeLook.Reach(2, .5f, .15f), 1.7, 1e-5) && Near(EyeLook.Reach(2, .01f, .15f), .5, 1e-5) && EyeLook.Reach(.1f, 1, .15f) == 0, "something round is stopped before its middle is there, and sooner on a flat way");
        }

        private static void WhereNoWallCounts()
        {
            int asked = 0;
            EyeLook eyes = Among((_, __, ___) => { asked++; return .1f; });
            EyeSight rides = Stands(0, Somewhere, off: Vector3.down * .5f);
            rides.Rides = true;
            Check(Close(eyes.Move(rides, true).P, Somewhere + Vector3.up) && asked == 0 && eyes.Pulled == 0, "in a cart nothing is looked for");
            CameraPose low = eyes.Move(Stands(0, Somewhere, off: Vector3.down * 2), true);
            Check(Close(low.P, Somewhere + Vector3.down * .5f) && asked == 0, "nor when the head is lower than the feet, as it would only go up: " + (low.P - Somewhere));
            foreach (float odd in new[] { float.NaN, float.PositiveInfinity, 7 })
                Check(Close(Among((_, __, ___) => odd).Move(Stands(0, Somewhere), true).P, Somewhere + Vector3.up * 1.5f), "a number that is none is no wall: " + odd);
            Check(Close(Among((_, __, ___) => -3).Move(Stands(0, Somewhere), true).P, Somewhere + Vector3.up * .5f), "and less than nothing is nothing");
            // What the crosshair was on is looked at from where the eyes really are.
            EyeSight aims = Stands(0, Somewhere);
            aims.AimsItem = true;
            CameraFrom(ref aims, 0, 0);
            Vector3 spot = aims.CameraAt + Vector3.forward * 12;
            CameraPose view = new EyeLook(20, (from, way) => Vector3.Dot(spot - from, way), (_, __, ___) => .5f).Move(aims, true);
            Check(Close(view.P, Somewhere + Vector3.up) && Close((spot - view.P).normalized, view.R * Vector3.forward), "and so is the spot under the crosshair: " + LooksTo(view));
        }

        private static void HowNear()
        {
            Check(NearEyes.At(0) == 1 && NearEyes.At(.4f) == 1 && NearEyes.At(.8f) == 0 && NearEyes.At(50) == 0 && Near(NearEyes.At(.6f), .5, 1e-4), "at the eyes from .4 m on, and away from them from .8 m on");
            float most = 0;
            bool falls = true;
            for (float at = 0; at < 1; at += .01f)
            {
                float step = NearEyes.At(at) - NearEyes.At(at + .01f);
                most = Math.Max(most, step);
                falls &= step >= 0;
            }
            Check(falls && most < .04f, "softly in between: " + most);
            Check(NearEyes.At(float.NaN) == 0 && NearEyes.At(float.PositiveInfinity) == 0, "nowhere is far away");
        }

        /// <summary>A glide of half a second at 60 frames a second, with who it is near to in each frame.</summary>
        private static List<(float ToFirst, float ToSecond, float First, float Second)> Glides(NearEyes near, Vector3 from, Vector3 to, Vector3? first, Vector3? second, Vector3 moves = default, int frames = 30)
        {
            var glide = new CameraGlide();
            glide.Begin(new CameraPose { P = from, R = Quaternion.identity }, .5f);
            near.Leave();
            var all = new List<(float, float, float, float)>();
            for (int i = 1; i <= frames; i++)
            {
                glide.Pass(1 / 60f);
                Vector3 moved = moves * (i / 60f);
                Vector3? one = first + moved, two = second + moved;
                Vector3 at = glide.Toward(new CameraPose { P = to + moved, R = Quaternion.identity }).P;
                if (!glide.IsOn)
                {
                    if (two != null)
                        near.Arrive(2, Vector3.zero);
                    else
                        near.Forget();
                }
                else
                    near.Pass(at, two == null ? 0 : 2, two ?? default, 1, Vector3.zero, near.Left.Player == 0 ? (Vector3?)null : one, 1);
                all.Add((one == null ? 9 : (at - one.Value).magnitude, two == null ? 9 : (at - two.Value).magnitude, near.ClosenessOf(1), near.ClosenessOf(2)));
            }
            return all;
        }

        private static void ThereAndAway()
        {
            var near = new NearEyes();
            Vector3 eyes = Somewhere + Vector3.up * 1.5f, behind = eyes + new Vector3(0, 1.5f, -6);
            var there = Glides(near, behind, eyes, null, eyes, Vector3.right * 6);
            Check(there.All(one => one.ToSecond >= .8f ? one.Second == 0 : one.ToSecond <= .4f ? one.Second == 1 : one.Second > 0 && one.Second < 1) && there[0].Second == 0 && there.Last().Second == 1, "on the way to somebody who runs it goes by how near the camera is: " + string.Join(" ", there.Select(one => $"{one.ToSecond:F2}:{one.Second:F2}")));
            Check(near.To.Player == 2 && near.Left.Player == 0, "and then it is there");
            // Away again, from the one who is first now.
            near.Arrive(1, Vector3.zero);
            var away = Glides(near, eyes, behind, eyes, null, Vector3.right * 2);
            Check(away.All(one => one.ToFirst >= .8f ? one.First == 0 : one.ToFirst <= .4f ? one.First == 1 : one.First > 0) && away[0].First == 1 && away.Last().First == 0, "and the same away: " + string.Join(" ", away.Select(one => $"{one.ToFirst:F2}:{one.First:F2}")));
            // Where the eyes belong isn't quite where they are: softened, or in front of a wall.
            near.Arrive(1, new Vector3(0, -.7f, 0));
            near.Leave();
            near.Pass(eyes + Vector3.down * .7f, 0, default, 1, default, eyes, 1);
            Check(near.ClosenessOf(1) == 1, "it begins where the eyes really were");
            near.Arrive(1, default);
            near.Leave();
            near.Pass(eyes + Vector3.back * 2, 0, default, 1, default, eyes, 5);
            Check(near.ClosenessOf(1) == 1, "two metres are near for a giant");
            near.Pass(eyes, 0, default, 1, default, null, 1);
            Check(near.ClosenessOf(1) == 0 && near.Left.Player == 0, "somebody who isn't anywhere any more is left at once");
        }

        private static void FromOneToAnother()
        {
            var near = new NearEyes();
            near.Arrive(1, Vector3.zero);
            Vector3 one = Somewhere + Vector3.up * 1.5f, two = one + Vector3.right * 5;
            var all = Glides(near, one, two, one, two);
            Check(all.All(x => x.First == NearEyes.At(x.ToFirst) && x.Second == NearEyes.At(x.ToSecond)) && all[0].First == 1 && all.Last().First == 0 && all.Last().Second == 1 && !all.Any(x => x.First > 0 && x.Second > 0), "from one's eyes to another's: first out of the one, then into the other");
            near.Arrive(1, Vector3.zero);
            all = Glides(near, one, one + Vector3.right * .9f, one, one + Vector3.right * .9f);
            Check(all.Any(x => x.First > 0 && x.Second > 0), "two who stand close can both be near");
            Check(near.ClosenessOf(3) == 0 && near.ClosenessOf(0) == 0, "and nobody else ever is");
        }

        private static void BrokenOff()
        {
            var near = new NearEyes();
            Vector3 one = Somewhere + Vector3.up * 1.5f, two = one + Vector3.right * 5;
            near.Arrive(1, Vector3.zero);
            Glides(near, one, two, one, two, frames: 2);
            near.Leave();
            Check(near.Left.Player == 1 && near.To.Player == 0, "another change just after the first: it is still the first one who is left");
            near.Leave();
            Check(near.Left.Player == 1, "also twice in a frame");
            near.Arrive(1, Vector3.zero);
            Glides(near, one, two, one, two, frames: 27);
            near.Leave();
            Check(near.Left.Player == 2, "and when it was nearly there, it is the second");
            near.Forget();
            Check(near.ClosenessOf(1) == 0 && near.ClosenessOf(2) == 0, "with a click all of it is over at once");
            near.Leave();
            Check(near.Left.Player == 0, "and nobody is left");
            // There and back to the same.
            near.Arrive(1, Vector3.zero);
            near.Leave();
            near.Pass(one + Vector3.right * .2f, 1, one, 1, default, one, 1);
            Check(near.ClosenessOf(1) == 1 && near.To.Player == 1 && near.Left.Player == 1, "back to the one who is just being left");
        }

        private static void AboutWhereEyesAre()
        {
            foreach (EyeSight now in new[] { Stands(0, Somewhere, 40), Stands(0, Somewhere, size: 3), Dives(2), Dives(2, 2), Stands(0, Somewhere, off: new Vector3(.2f, -.3f, 0)) })
                Check(Close(EyeLook.Usually(now, .3f), Eyes().Move(now, true, .3f).P), "without a wall and with time enough the eyes are there: " + (EyeLook.Usually(now, .3f) - Somewhere));
            EyeSight odd = Stands(0, Somewhere);
            odd.Head = null;
            Check(Close(EyeLook.Usually(odd, 1), Somewhere + Vector3.up * 1.5f), "without a head over the feet");
            odd.Head = new Vector3(float.NaN, 0, 0);
            Check(Close(EyeLook.Usually(odd, 1), Somewhere + Vector3.up * 1.5f), "or with one that is nowhere");
        }
    }
}
