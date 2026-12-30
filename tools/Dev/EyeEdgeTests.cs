using System;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>First person at its edges: what hangs on the head, and walls.</summary>
    internal static partial class Tests
    {
        private static void EyeEdgeTests()
        {
            EffectsOfTheHead();
            EffectsOverAHead();
            NoWall();
            BehindAWall();
            OutOfAWall();
            WhereNoWallCounts();
        }

        private static void EffectsOfTheHead()
        {
            string[] unknown = HeadEffects.OnHead.Concat(HeadEffects.OverHead).Where(key => !Enum.IsDefined(typeof(VfxType), key)).ToArray();
            Check(HeadEffects.OnHead.Length == 5 && HeadEffects.OverHead.Length == 3 && unknown.Length == 0, "the game has an effect by each of these names, but not " + string.Join(", ", unknown));
            Check(HeadEffects.OnHead.Concat(HeadEffects.OverHead).All(HeadEffects.Concerns) && !HeadEffects.Concerns("ElectromagnetShield") && !HeadEffects.Concerns("SmokeBombHiddenIdle") && !HeadEffects.Concerns(null), "which are all that go with a head");
            // On 1 until 3 s, then on 2. Another is on 1 but not on the head.
            HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Player(2, "Mossy").Here(1, EntityKind.Player).Here(2, EntityKind.Player).Here(8, EntityKind.Effect, key: "KnockedOut").Here(9, EntityKind.Effect, key: "KnockOutShield")
                .Pose(1, 0, Somewhere).Pose(2, 0, Somewhere + Vector3.right * .2f).Pose(8, 0, Vector3.up * .25f, carrier: 1).Pose(8, 3, Vector3.up * .25f, mark: Mark.Jump, carrier: 2).Pose(9, 0, Vector3.zero, carrier: 1).Make(10);
            bool Hides(int effect, int player, double time) => HeadEffects.Hides(hole, hole.Entity(effect), Ticks.From(time), player, Somewhere + Vector3.up * HeadNames.HeadHeight, 1);
            Check(Hides(8, 1, 1) && !Hides(8, 2, 1), "stars are in the way of the one whose they are, and of nobody else, however near");
            Check(!Hides(8, 1, 4) && Hides(8, 2, 4), "whoever has them at that time");
            Check(!Hides(9, 1, 1), "a shield is around all of a body, and stays");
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
            Check(!Hides(head + Vector3.up * 2) && Hides(head + Vector3.up * 1.6f) && !Hides(head + Vector3.down), "and not far over it or below");
            Check(Hides(head + new Vector3(1, 3, 0), 3) && !Hides(head + new Vector3(1, 3, 0)), "further around a giant");
            Check(!Hides(head + Vector3.up * .8f, carrier: 2), "one that hangs on something is nobody's crown");
            Check(!Hides(new Vector3(float.NaN, 0, 0)), "nor is one that is nowhere");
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
    }
}
