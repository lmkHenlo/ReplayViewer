using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>The scope of another player's railgun: when they look through it, and what they see there.</summary>
    internal static partial class Tests
    {
        /// <summary>As the game's settings have them in build 1.5.1-868.</summary>
        private static readonly ScopeRules ScopeAs = new ScopeRules { Height = 1, FirstFov = 50, LastFov = 10, Seconds = .25f };

        private static void ScopeTests()
        {
            WhenThroughAScope();
            WhenThroughNone();
            HowAScopeZooms();
            WhereAScopeLooks();
            AtTheEndsOfAnAim();
            WhereTheShotWent();
            WhomTheShotWentThrough();
            ShotsOfOthers();
            ShotsSideBySide();
            ScopesOfBadFiles();
            WhoseScopeShows();
            ScopesInTheReport();
        }

        /// <summary>Another player with a railgun in their hands, who aims it from 2 s to 5 s.</summary>
        private static HoleOf Gunner() => Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.Railgun).Step(Other, StepKind.Look, 2, Aims).Step(Other, StepKind.Look, 5, Visible);

        /// <summary>What a beam leaves behind.</summary>
        private static HoleOf Fires(HoleOf hole, double time, Vector3 from, Vector3 to, bool isStopped = true, int id = 50)
        {
            Vector3 way = to - from;
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(way.y, Mathf.Sqrt(way.x * way.x + way.z * way.z)) * Mathf.Rad2Deg;
            hole.Here(id, EntityKind.Effect, time, key: "RailgunShoot").Turned(id, time, from, yaw, pitch);
            return isStopped ? hole.Here(id + 1, EntityKind.Effect, time, key: "RailgunShootEnd").Pose(id + 1, time, to) : hole;
        }

        /// <summary>A camera that looks the same way all the time, but where it is told otherwise.</summary>
        private static AimTrack Looking(float yaw, float pitch, Func<int, (float Yaw, float Pitch)> at = null)
        {
            var aim = new AimTrack(400);
            for (int i = 0; i < aim.Yaw.Length; i++)
                (aim.Yaw[i], aim.Pitch[i]) = at?.Invoke(i) ?? (yaw, pitch);
            return aim;
        }

        private static string SeenThrough(HoleTimeline hole, params double[] times)
        {
            var scopes = new RebuiltScopes(hole, ScopeAs);
            return string.Concat(times.Select(time => scopes.At(hole.Entity(Other), Ticks.From(time)) == null ? "-" : "o"));
        }

        private static void WhenThroughAScope()
        {
            string seen = SeenThrough(Gunner().Make(20), 0, 1.99, 2, 3, 4.99, 5, 9);
            Check(seen == "--ooo--", "whoever aims a railgun looks through its scope, from the first moment to the last: " + seen);
            seen = SeenThrough(Gunner().Here(9, EntityKind.Effect, 3, 4.9, key: RebuiltCrosshair.Railgun).Pose(9, 3, Vector3.up, carrier: Other).Make(20), 2.5, 3.5, 4.95);
            Check(seen == "ooo", "also while it charges");
            seen = SeenThrough(Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.RocketLauncher).Step(Other, StepKind.Look, 2, Aims).Step(Other, StepKind.RightHand, 3, (int)EquipmentType.Railgun).Step(Other, StepKind.RightHand, 4, (int)EquipmentType.DuelingPistol).Make(20), 2.5, 3, 3.9, 4);
            Check(seen == "-oo-", "when they change what they aim, for as long as it is the railgun: " + seen);
            HoleTimeline hole = Gunner().Step(Other, StepKind.Look, 7, Aims).Make(20);
            List<ScopeStay> all = new RebuiltScopes(hole, ScopeAs).Of(hole.Entity(Other));
            Check(all.Count == 2 && all[0].From == Ticks.From(2) && all[0].To == Ticks.From(5) && all[1].From == Ticks.From(7) && all[1].To == int.MaxValue, "each aim is one of its own, and the last can go on until the hole ends");
        }

        private static void WhenThroughNone()
        {
            Check(SeenThrough(Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.Railgun).Make(20), 1, 3) == "--", "not while they only carry it");
            Check(SeenThrough(Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.ElephantGun).Step(Other, StepKind.Look, 2, Aims).Make(20), 3) == "-", "nor with anything else");
            Check(SeenThrough(Gunner().Step(Other, StepKind.Look, 3, Aims | (int)Look.KnockedOut).Step(Other, StepKind.Look, 4, Aims).Make(20), 2.5, 3.5, 4.5) == "o-o", "nor while they are knocked out");
            Check(SeenThrough(Gunner().Step(Other, StepKind.Look, 3, (int)Look.AimingItem).Step(Other, StepKind.Look, 4, Aims).Make(20), 2.5, 3.5, 4.5) == "o-o", "nor while they don't show");
            Check(SeenThrough(Gunner().Here(9, EntityKind.Spawned).Pose(9, 0, Vector3.zero).Pose(Other, 3, Vector3.up, mark: Mark.Jump, carrier: 9).Pose(Other, 4, AtThem, mark: Mark.Jump).Make(20), 2.5, 3.5, 4.5) == "o-o", "nor in a cart, where it isn't known where they look");
            Check(SeenThrough(Pair().Make(20), 1) == "-" && new RebuiltScopes(Pair().Make(20), ScopeAs).Of(Pair().Make(20).Entity(Other)).Count == 0, "and nobody without a railgun");
        }

        private static CameraPose Through(HoleTimeline hole, double time, AimTrack aim, Vector3? place = null)
        {
            var scopes = new RebuiltScopes(hole, ScopeAs);
            EntityTrack them = hole.Entity(Other);
            int at = Ticks.From(time);
            return scopes.View(them, scopes.At(them, at), aim, place ?? AtThem, at);
        }

        private static void HowAScopeZooms()
        {
            HoleTimeline hole = Gunner().Size(Other, 0, 3).Make(20);
            AimTrack aim = Looking(30, 5);
            float Fov(double time) => Through(hole, time, aim).Fov;
            Check(Near(Fov(2), 50, .01) && Near(Fov(2.125), 20, .1) && Near(Fov(2.25), 10, .01) && Near(Fov(4), 10, .01), $"it comes up wide and closes in at once, more slowly at the end: {Fov(2)}, {Fov(2.125)}, {Fov(2.25)}");
            CameraPose view = Through(hole, 3, aim, Somewhere);
            Check(Close(view.P, Somewhere + Vector3.up), "from a metre over the feet, also for a giant");
            Check(Near(LooksTo(view).Yaw, 30, .01) && Near(LooksTo(view).Pitch, 5, .01), "exactly the way that they aim: " + LooksTo(view));
            Check(Near((view.R * Vector3.right).y, 0, 1e-5), "with a level horizon");
            var odd = new ScopeRules { Height = 1, FirstFov = 500, LastFov = -3, Seconds = 0 };
            var scopes = new RebuiltScopes(hole, odd);
            float odder = scopes.View(hole.Entity(Other), scopes.At(hole.Entity(Other), Ticks.From(3)), aim, AtThem, Ticks.From(3)).Fov;
            Check(odder >= Zoom.Least && odder <= Zoom.Most, "whatever the game's settings say, a camera can show it");
        }

        private static void WhereAScopeLooks()
        {
            HoleTimeline hole = Gunner().Make(20);
            // Little steps to and fro, over 360 degrees.
            AimTrack shakes = Looking(0, 0, i => (359.9f + (i % 2) * .2f + 360, i % 2 * .2f));
            float most = 0;
            for (double time = 2.5; time < 4.5; time += .01)
                most = Mathf.Max(most, Mathf.Abs(Rotation.Between(0, LooksTo(Through(hole, time, shakes)).Yaw)));
            Check(most < .03, "what shakes from one moment to the next is steadied, also where a turn begins anew: " + most);
            AimTrack turns = Looking(0, 0, i => (i * 2, i * .5f));
            float beside = 0, below = 0;
            for (double time = 2.5; time < 4.5; time += .0123)
            {
                (float yaw, float pitch) = LooksTo(Through(hole, time, turns));
                beside = Mathf.Max(beside, Mathf.Abs(Rotation.Between(Ticks.From(time) * 2f / AimTrack.Interval, yaw)));
                below = Mathf.Max(below, Mathf.Abs(pitch - Ticks.From(time) * .5f / AimTrack.Interval));
            }
            Check(beside < .02 && below < .02, $"an even turn is as it was, and neither late nor early: {beside}, {below}");
            Check(LooksTo(Through(hole, 3.3, turns)).Equals(LooksTo(Through(hole, 3.3, turns))), "and it depends on the time alone");
        }

        private static void AtTheEndsOfAnAim()
        {
            HoleTimeline hole = Gunner().Make(20);
            int from = Ticks.From(2) / AimTrack.Interval, to = Ticks.From(5) / AimTrack.Interval;
            AimTrack aim = Looking(0, 0, i => i < from + 2 ? (-90, 10) : i >= to ? (40, -60) : (20, 3));
            Check(new[] { 2, 2.02, 2.05, 2.1, 2.2 }.All(time => Near(LooksTo(Through(hole, time, aim)).Yaw, 20, .01) && Near(LooksTo(Through(hole, time, aim)).Pitch, 3, .01)), "while it isn't known yet where they look, they look there already");
            Check(new[] { 4.8, 4.9, 4.95, 4.97, 4.999 }.All(time => Near(LooksTo(Through(hole, time, aim)).Yaw, 20, .01) && Near(LooksTo(Through(hole, time, aim)).Pitch, 3, .01)), "and what comes after the shot moves nothing before it");
            hole = Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.Railgun).Step(Other, StepKind.Look, 2, Aims).Step(Other, StepKind.Look, 2.02, Visible).Make(20);
            Check(float.IsFinite(LooksTo(Through(hole, 2.01, aim)).Yaw), "a very short aim has a view, too");
        }

        private static void WhereTheShotWent()
        {
            // Straight ahead by what they seemed to do, but the beam went 3 degrees to the right and 2 up.
            Vector3 eyes = AtThem + Vector3.up, hit = eyes + Rotation.FromAngles(3, -2) * Vector3.forward * 80, barrel = AtThem + new Vector3(.4f, 1.4f, 1);
            HoleTimeline hole = Fires(Gunner(), 5, barrel, hit).Make(20);
            AimTrack aim = Looking(0, 0);
            (float Yaw, float Pitch) At(double time) => LooksTo(Through(hole, time, aim));
            Check(Near(At(4.99).Yaw, 3, .02) && Near(At(4.99).Pitch, -2, .02), "at the shot the crosshair is on what it hit: " + At(4.99));
            Check(Near(At(4.4).Yaw, 0, .01) && Near(At(4.4).Pitch, 0, .01), "half a second before that they look where they seemed to");
            bool isSoft = true;
            for (double time = 4.4; time < 4.97; time += .01)
                isSoft &= At(time + .01).Yaw >= At(time).Yaw - 1e-3 && At(time + .01).Yaw - At(time).Yaw < .12;
            Check(isSoft, "and it goes over softly");
            hole = Fires(Gunner(), 5, barrel, barrel + Rotation.FromAngles(3, -2) * Vector3.forward * 10, false).Make(20);
            Check(Near(At(4.99).Yaw, 3, .1) && Near(At(4.99).Pitch, -2, .1), "a beam that nothing stopped says it as well: " + At(4.99));
            hole = Fires(Gunner(), 5, barrel, eyes + Rotation.FromAngles(25, 0) * Vector3.forward * 80).Make(20);
            Check(Near(At(4.99).Yaw, 0, .01), "one that went far beside isn't believed");
        }

        /// <summary>The beam begins beside the scope, so of what is on it only one place can be under the crosshair.</summary>
        private static void WhomTheShotWentThrough()
        {
            Vector3 eyes = AtThem + Vector3.up, barrel = AtThem + new Vector3(.5f, 1.4f, 1);
            foreach (float far in new[] { 5f, 10, 30 })
            {
                // They looked right at somebody, and the beam ended on the ground far behind.
                Vector3 feet = AtThem + new Vector3(0, .1f, far), chest = feet + Vector3.up * .9f, end = barrel + (chest - barrel).normalized * 100;
                HoleTimeline hole = Fires(Gunner(), 5, barrel, end).Here(8, EntityKind.Player).Pose(8, 0, feet).Step(8, StepKind.Look, 0, Visible).Make(20);
                (float Yaw, float Pitch) At(double time, AimTrack aim) => LooksTo(Through(hole, time, aim));
                Check(Near(At(4.99, Looking(0, 0)).Yaw, 0, .1) && Near(At(4.99, Looking(0, 0)).Pitch, 0, .1), $"at the shot the crosshair is on somebody {far} m away whom it went through: {At(4.99, Looking(0, 0))}");
                Check(Near(At(4.99, Looking(2, 0)).Yaw, 0, .1), "also when they seemed to look a little beside them: " + At(4.99, Looking(2, 0)));
                Vector3 way = end - eyes;
                float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(way.y, way.z) * Mathf.Rad2Deg;
                Check(Near(At(4.99, Looking(yaw - .1f, pitch)).Yaw, yaw, .1), "and on its end when that is where they looked");
            }
            Vector3 hit = barrel + Vector3.forward * 100;
            List<Vector3> Passed(Vector3 feet, int look = Visible, float size = 1)
            {
                HoleTimeline hole = Fires(Gunner(), 5, barrel, hit).Here(8, EntityKind.Player).Pose(8, 0, feet).Step(8, StepKind.Look, 0, look).Size(8, 0, size).Make(20);
                return new RebuiltScopes(hole, ScopeAs).Of(hole.Entity(Other)).Single().Passed;
            }
            Vector3 there = new Vector3(barrel.x, barrel.y - .9f, 20);
            Check(Passed(there)?.Count == 1 && Close(Passed(there)[0], new Vector3(barrel.x, barrel.y, 20)), "where it went through them");
            Check(Passed(there + Vector3.right * 1.5f) == null && Passed(there + Vector3.up * 2) == null && Passed(there + Vector3.right * 1.5f, size: 3)?.Count == 1, "who stands beside it or over it isn't hit, unless they are that big");
            Check(Passed(there + Vector3.back * 30) == null && Passed(there + Vector3.forward * 100) == null, "nor who is behind the barrel or behind its end");
            Check(Passed(there, 0) == null, "nor who isn't there");
        }

        /// <summary>Two stand next to each other with their railguns.</summary>
        private static void ShotsSideBySide()
        {
            Vector3 beside = Vector3.right * 1.5f, hit = AtThem + new Vector3(0, 1, 60);
            HoleOf Two() => Gunner().Here(8, EntityKind.Player).Pose(8, 0, AtThem + beside).Step(8, StepKind.RightHand, 0, (int)EquipmentType.Railgun).Step(8, StepKind.Look, 2, Aims).Step(8, StepKind.Look, 5.1, Visible);
            Vector3 Barrel(Vector3 of) => AtThem + of + new Vector3(.4f, 1.4f, 1);
            Vector3?[] Hits(HoleOf hole)
            {
                HoleTimeline made = hole.Make(20);
                var scopes = new RebuiltScopes(made, ScopeAs);
                return new[] { Other, 8 }.Select(id => scopes.Of(made.Entity(id)).Single().Hit).ToArray();
            }
            foreach (bool turned in new[] { false, true })
            {
                HoleOf hole = Two();
                Fires(hole, 5, Barrel(turned ? beside : default), hit + (turned ? beside * 2 : default), id: 50);
                Fires(hole, 5, Barrel(turned ? default : beside), hit + (turned ? default : beside * 2), id: 60);
                Vector3?[] hits = Hits(hole);
                Check(hits[0] is Vector3 one && Close(one, hit) && hits[1] is Vector3 two && Close(two, hit + beside * 2), "when both shoot at once each has their own: " + string.Join(" ", hits));
            }
            Vector3?[] alone = Hits(Fires(Two(), 5.1, Barrel(beside), hit));
            Check(alone[0] == null && alone[1] != null, "and who gives up doesn't get the other's");
        }

        private static void ShotsOfOthers()
        {
            Vector3 hit = AtThem + new Vector3(3, 1, 60);
            ScopeStay Stay(HoleOf hole)
            {
                HoleTimeline made = hole.Make(20);
                return new RebuiltScopes(made, ScopeAs).Of(made.Entity(Other)).Single();
            }
            Check(Stay(Gunner()).Hit == null, "an aim that is given up has no shot");
            ScopeStay stay = Stay(Fires(Fires(Gunner(), 5, AtThem + Vector3.up, hit), 5, AtThem + Vector3.right * 20, hit + Vector3.right * 20, id: 60));
            Check(stay.Hit is Vector3 at && Close(at, hit) && stay.Fired == Ticks.From(5), "of two at once it is the one that began at them: " + stay.Hit);
            Check(Stay(Fires(Gunner(), 5, AtThem + Vector3.right * 20, hit)).Hit == null, "that of somebody else is none of theirs");
            Check(Stay(Fires(Gunner(), 5.1, AtThem + Vector3.up, hit)).Hit != null && Stay(Fires(Gunner(), 5.4, AtThem + Vector3.up, hit)).Hit == null && Stay(Fires(Gunner(), 3, AtThem + Vector3.up, hit)).Hit == null, "it has to be when they stopped aiming");
            stay = Stay(Fires(Gunner(), 5, AtThem + Vector3.up, hit).Here(70, EntityKind.Effect, 5, key: "RailgunShootEnd").Pose(70, 5, hit + Vector3.left * 9));
            Check(stay.Hit is Vector3 its && Close(its, hit), "and what it hit is on its line");
        }

        private static void ScopesOfBadFiles()
        {
            var nowhere = new Vector3(float.NaN, float.PositiveInfinity, 0);
            HoleTimeline hole = Fires(Gunner(), 5, AtThem + Vector3.up, nowhere).Make(20);
            CameraPose view = Through(hole, 4.9, Looking(40, 0));
            Check(Near(LooksTo(view).Yaw, 40, .01) && Near(LooksTo(view).Pitch, 0, .01), "a shot that went nowhere changes nothing: " + LooksTo(view));
            HoleOf many = Gunner();
            for (int i = 0; i < 3000; i++)
                Fires(many, 5, AtThem + Vector3.up, AtThem + new Vector3(0, 1, 50), id: 1000 + 2 * i);
            for (int i = 0; i < 5000; i++)
                many.Step(Other, StepKind.Look, 6 + i * .002, i % 2 == 0 ? Aims : Visible);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int count = new RebuiltScopes(hole = many.Make(20), ScopeAs).Of(hole.Entity(Other)).Count;
            Check(count == 1000 && watch.Elapsed.TotalSeconds < 2, $"a file that says it over and over doesn't take long: {count} in {watch.Elapsed.TotalSeconds:F2} s");
        }

        private static void WhoseScopeShows()
        {
            HoleTimeline hole = Gunner().Make(20);
            var others = new RebuiltScreens(hole, Rules);
            var viewer = new Viewer(hole);
            Watchable them = new Watchables(hole).All.Find(one => one.Id == Other);
            WhoseScreen Whose(bool hasScope, bool glides = false) => new WhoseScreen(viewer, others, them, false, ViewKind.FirstPerson, glides, Ticks.From(3), hasScope);
            Check(Whose(true).HasScope && !Whose(false).HasScope && !default(WhoseScreen).HasScope, "the crosshair is told when it is a scope's");
            Check(CrosshairState.At(Whose(true).Crosshair, false, Ticks.From(3)).Type == CrosshairState.Railgun && Whose(true, true).Crosshair == null, "which takes the place of the one that is worked out, once the camera is there");
            int Type(ScreenTrack screen, bool hasScope) => CrosshairState.OfOther(screen, hasScope, Ticks.From(3)).Type;
            Check(Type(Whose(true).Crosshair, true) == CrosshairState.Scope && Type(Whose(false).Crosshair, false) == CrosshairState.Railgun, "through the scope there is the scope's picture, and nowhere else");
            ScreenTrack ScreenOf(HoleTimeline made) => new RebuiltScreens(made, Rules).Of(made.Entity(Other));
            ScreenTrack pistol = ScreenOf(Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.DuelingPistol).Step(Other, StepKind.Look, 2, Aims).Make(20)), nothing = ScreenOf(Pair().Make(20));
            Check(Type(pistol, false) != 0 && Type(pistol, true) == Type(pistol, false) && Type(nothing, true) == 0, "no other crosshair turns into it");
            Check(CrosshairState.Railgun == (int)ReticleType.RailgunNonZoom && CrosshairState.Scope == (int)ReticleType.RailgunZoom, "both have the game's numbers");
            Check(Enum.IsDefined(typeof(VfxType), "RailgunShoot") && Enum.IsDefined(typeof(VfxType), "RailgunShootEnd") && Enum.IsDefined(typeof(VfxType), RebuiltCrosshair.Railgun), "and the game has the effects by their names");
        }

        private static void ScopesInTheReport()
        {
            var report = new EyesReport();
            Check(!report.Lines().Any(), "a report without any says nothing");
            var with = new ScopeStay { Hit = Vector3.one };
            var without = new ScopeStay();
            foreach (ScopeStay stay in new[] { with, with, without, with })
                report.Scope(stay, .5);
            Check(report.Lines().Single() == "through another player's scope 3 times, 2.0 s, of these 2 with a shot", "how often, how long and how many shots: " + string.Join("|", report.Lines()));
        }
    }
}
