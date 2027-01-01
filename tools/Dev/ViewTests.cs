using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>Whose view a replay shows, and where its cameras are.</summary>
    internal static partial class Tests
    {
        private static void ViewTests()
        {
            Choosing();
            ToAnotherKind();
            Leaving();
            WithoutABall();
            WhoIsWatched();
            LastPlaces();
            LookingAngles();
            AimWhileAiming();
            AimWhileGuessing();
            AimUpAndDown();
            AimOfBadFiles();
            HowClose();
            AskedByTwo();
            AimsInTheBackground();
            Gliding();
            Flying();
            Floating();
            Facing();
            FacingWhoMoves();
            FacingFromAbove();
            FacingWhoIsNear();
            Zooming();
            SmoothZooming();
            Spots();
            BadSpots();
            SpotsOfTwoGames();
            Following();
            Offsets();
        }

        private static ViewChoice Views(int players, int me = 0, Func<int, bool> here = null, Func<int, bool> left = null, Func<int, bool> ball = null) =>
            new ViewChoice(players, me, here ?? (_ => true), left ?? (_ => false), ball ?? (_ => true));

        private static bool Shows(ViewChoice v, ViewKind kind, int watched) => v.Kind == kind && v.Watched == watched;

        private static void Choosing()
        {
            ViewChoice v = Views(5, here: i => i != 2);
            Check(Shows(v, ViewKind.Player, 0) && v.IsOwn, "it opens on you");
            Check(v.ThirdPerson() && v.Cycle(+1) && Shows(v, ViewKind.ThirdPerson, 1) && !v.IsOwn, "switching players keeps the view");
            Check(v.Cycle(+1) && v.Watched == 3, "someone who isn't there is skipped");
            Check(v.Cycle(+1) && v.Cycle(+1) && v.Watched == 0, "and it loops");
            Check(v.Cycle(-1) && v.Watched == 4 && v.Kind == ViewKind.ThirdPerson, "the other way round, too");
            v.LetGo();
            Check(Shows(v, ViewKind.Free, 4), "a click lets go");
            Check(v.Cycle(+1) && Shows(v, ViewKind.Player, 4), "Z and X go back to a player's view, of the one watched last");
            Check(v.ThirdPerson() && v.ThirdPerson() && v.Kind == ViewKind.Player, "Space there and back");
            Check(v.Ball() && v.Kind == ViewKind.Ball && v.Ball() && v.Kind == ViewKind.Player, "B there and back");
            Check(v.ThirdPerson() && v.Ball() && v.Cycle(+1) && Shows(v, ViewKind.Ball, 0) && v.Ball() && Shows(v, ViewKind.ThirdPerson, 0), "B goes back to the view it came from, of the player who is watched by then");
            Check(v.Ball() && v.ThirdPerson() && v.Kind == ViewKind.ThirdPerson, "Space goes from the ball to third person");
            v.LetGo();
            Check(v.Ball() && v.Ball() && Shows(v, ViewKind.Player, 0), "B from the free camera, and to the player");
            v.LetGo();
            Check(v.ThirdPerson() && v.Kind == ViewKind.ThirdPerson, "Space from the free camera");

            Check(v.Watch(3) && Shows(v, ViewKind.ThirdPerson, 3) && !v.Watch(2) && Shows(v, ViewKind.ThirdPerson, 3), "a player's key keeps the view, and changes nothing for one who isn't there");
            Check(!v.Watch(5) && !v.Watch(-1) && v.Watched == 3, "nor for one there is none of");
            v.LetGo();
            Check(v.Watch(1) && Shows(v, ViewKind.Player, 1), "from the free camera it is a player's view");
            Check(v.Show(ViewKind.Free) && v.Show(ViewKind.Ball) && Shows(v, ViewKind.Ball, 1) && v.Show(ViewKind.Player) && Shows(v, ViewKind.Player, 1), "each view can be asked for by itself");

            // You are not on the hole: finished, or a spectator.
            v = Views(3, here: i => i != 0);
            Check(v.ThirdPerson() && v.Cycle(+1) && v.Cycle(+1) && v.Watched == 2 && v.Cycle(+1) && v.Watched == 1, "in third person you are skipped, too, while you aren't there");
            Check(v.Watch(0) && Shows(v, ViewKind.Player, 0), "but what you saw can always be watched");
            Check(v.Cycle(-1) && v.Cycle(+1) && v.IsOwn, "also by going through the players");
            v = Views(3, here: _ => false, left: _ => true);
            Check(!v.ThirdPerson() && !v.Ball() && v.IsOwn, "a spectator has no third person");
            v.LetGo();
            Check(v.Cycle(+1) && v.IsOwn, "and comes back to what they saw");
            v = Views(2, here: _ => false);
            Check(v.ThirdPerson() && v.Kind == ViewKind.ThirdPerson, "somebody who is hidden for a while is waited for");
            Check(!v.Cycle(+1) && Shows(v, ViewKind.ThirdPerson, 0), "with nobody to go to, nothing changes");
        }

        /// <summary>An event leads to who did it, in the kind of view that there was.</summary>
        private static void ToAnotherKind()
        {
            foreach (ViewKind kind in new[] { ViewKind.Player, ViewKind.FirstPerson, ViewKind.ThirdPerson, ViewKind.Ball })
            {
                ViewChoice v = Views(3);
                v.Show(kind);
                Check(v.Watch(2, v.Kind) && Shows(v, kind, 2), kind + " stays that");
                // The next hole can have begun with another view, as who was watched isn't there.
                v.Begin(ViewKind.Player, 0);
                Check(v.Watch(1, kind) && Shows(v, kind, 1), kind + " is what there was in the hole before");
            }
            ViewChoice free = Views(3, here: i => i != 2, ball: i => i != 1);
            free.LetGo();
            Check(free.Watch(1, ViewKind.Free) && Shows(free, ViewKind.Player, 1), "from the free camera it is their own view");
            free.LetGo();
            Check(!free.Watch(2, ViewKind.Free) && Shows(free, ViewKind.Free, 1), "and for who isn't there it stays free");
            Check(!free.Watch(1, ViewKind.Ball) && Shows(free, ViewKind.Free, 1), "nor is there a ball that they don't have");
            Check(free.Watch(0, ViewKind.Ball) && Shows(free, ViewKind.Ball, 0), "who has one shows it");
        }

        private static void Leaving()
        {
            bool gone = false;
            ViewChoice v = Views(3, here: i => i != 1 || !gone, left: i => i == 1 && gone);
            v.Watch(1);
            Check(!v.Refresh() && Shows(v, ViewKind.Player, 1), "while they are there, the view stays");
            gone = true;
            Check(v.Refresh() && Shows(v, ViewKind.Free, 1), "when they leave, it is the free camera");
            Check(!v.Refresh(), "which is said once");
            gone = false;
            Check(!v.Refresh() && v.Kind == ViewKind.Free, "going back in time doesn't bring the view back");
            gone = true;
            Check(!v.ThirdPerson() && !v.Ball() && v.Kind == ViewKind.Free, "somebody who has left has no view");
            Check(v.Cycle(+1) && Shows(v, ViewKind.Player, 2), "Z and X go on to the next one then");

            v = Views(2, left: _ => true);
            Check(!v.Refresh() && v.IsOwn, "what you saw is there after you have left");
            v.LetGo();
            Check(v.Show(ViewKind.Player) && v.IsOwn, "and can be asked for");
            v = Views(3, left: i => i == 2);
            v.Begin(ViewKind.Ball, 1);
            Check(Shows(v, ViewKind.Ball, 1) && v.Ball() && v.Kind == ViewKind.Player, "the next hole goes on with the same view");
            v.Begin(ViewKind.ThirdPerson, 2);
            Check(v.IsOwn, "or with what you saw when they aren't there");
            v.Begin(ViewKind.Free, 1);
            Check(Shows(v, ViewKind.Free, 1), "the free camera stays free");
        }

        private static void WithoutABall()
        {
            // Of you, 1, 2 and 3 only you and 2 ever have a ball.
            ViewChoice v = Views(4, ball: i => i == 0 || i == 2);
            Check(v.Watch(1) && v.ThirdPerson() && !v.Ball() && Shows(v, ViewKind.ThirdPerson, 1), "B does nothing for somebody who never has a ball");
            Check(!v.Show(ViewKind.Ball) && Shows(v, ViewKind.ThirdPerson, 1), "nor does the button");
            v.LetGo();
            Check(!v.Ball() && Shows(v, ViewKind.Free, 1), "nor B in the free camera");
            Check(v.Watch(2) && v.Ball() && !v.Watch(1) && !v.Watch(3) && Shows(v, ViewKind.Ball, 2), "looking at a ball, a player's key goes to nobody without one");
            Check(v.Cycle(+1) && Shows(v, ViewKind.Ball, 0) && v.Cycle(+1) && Shows(v, ViewKind.Ball, 2) && v.Cycle(-1) && Shows(v, ViewKind.Ball, 0), "and Z and X pass them over");
            Check(v.Ball() && v.Cycle(+1) && Shows(v, ViewKind.Player, 1), "in other views they are there as ever");
            v = Views(3, ball: i => i == 1);
            Check(v.Watch(1) && v.Ball() && !v.Cycle(+1) && Shows(v, ViewKind.Ball, 1), "with no other ball, nothing changes");
            Check(v.Watch(0) && v.IsOwn, "but what you saw can always be watched, ball or not");

            v.Begin(ViewKind.Ball, 2);
            Check(Shows(v, ViewKind.Player, 2), "in a hole where they have none, it goes on with the player");
            v = Views(3, left: i => i == 2, ball: i => i == 1);
            v.Begin(ViewKind.Ball, 2);
            Check(v.IsOwn, "or with what you saw when they aren't there either");
        }

        private static readonly Vector3 Somewhere = new Vector3(10, 0, 5);

        /// <summary>A made-up hole: what was there in it, all of it in one segment.</summary>
        private sealed class HoleOf
        {
            private readonly HoleInfo _info = new HoleInfo();
            private readonly SegmentData _first = new SegmentData(), _all = new SegmentData { Opening = null };

            internal HoleOf Player(int id, string name, bool me = false, bool spectator = false)
            {
                _info.Players.Add(new PlayerRecord { Id = id, Name = name, Me = me, Spectator = spectator });
                return this;
            }

            internal HoleOf InTeams()
            {
                _info.Mode = HoleInfo.Teams;
                return this;
            }

            internal HoleOf Here(int id, EntityKind kind, double from = 0, double? until = null, int owner = 0, string key = null)
            {
                key ??= kind.ToString();
                (from == 0 ? _first : _all).Entities.Add(new EntitySample { Id = id, Kind = kind, Time = Ticks.From(from), Here = true, Key = key, Owner = owner });
                if (until != null)
                    _all.Entities.Add(new EntitySample { Id = id, Kind = kind, Time = Ticks.From(until.Value), Key = key, Owner = owner });
                return this;
            }

            internal HoleOf Step(int id, StepKind kind, double time, int value, uint node = 0)
            {
                _all.Steps.Add(new StepSample { Id = id, Kind = kind, Node = node, Time = Ticks.From(time), Value = value, Text = "" });
                return this;
            }

            /// <summary>What was on the screen of the one who recorded it.</summary>
            internal HoleOf Screen(byte slot, double time, float value)
            {
                _all.Screen.Add(new ScreenSample { Slot = slot, Time = Ticks.From(time), Value = value });
                return this;
            }

            internal HoleOf Size(int id, double time, float size)
            {
                _all.Nodes.Add(new NodeSample { Id = id, Node = PlayerNodes.Bones, Time = Ticks.From(time), R = Quaternion.identity, S = Vector3.one * size });
                return this;
            }

            internal HoleOf Number(int id, int slot, double time, float value)
            {
                _all.Numbers.Add(new NumberSample { Id = id, Slot = (byte)slot, Time = Ticks.From(time), Value = value });
                return this;
            }

            internal HoleOf Plays(int id, byte layer, double time, int state)
            {
                _all.Anims.Add(new AnimSample { Id = id, Layer = layer, Time = Ticks.From(time), State = state, Weight = 1 });
                return this;
            }

            /// <param name="yaw">In degrees, clockwise from north.</param>
            internal HoleOf Pose(int id, double time, Vector3 at, double yaw = 0, Mark mark = Mark.None, int carrier = 0)
            {
                _all.Poses.Add(new PoseSample { Id = id, Time = Ticks.From(time), P = at, R = Rotation.FromAngles((float)yaw, 0), Mark = mark, Carrier = carrier });
                return this;
            }

            internal HoleOf Turned(int id, double time, Vector3 at, float yaw, float pitch)
            {
                _all.Poses.Add(new PoseSample { Id = id, Time = Ticks.From(time), P = at, R = Rotation.FromAngles(yaw, pitch) });
                return this;
            }

            internal HoleTimeline Make(double seconds)
            {
                _all.End = Ticks.From(seconds);
                // The packer asks for order, and so does a track.
                _all.Entities.Sort((a, b) => a.Time.CompareTo(b.Time));
                _all.Steps.Sort((a, b) => a.Time.CompareTo(b.Time));
                _all.Poses.Sort((a, b) => a.Time.CompareTo(b.Time));
                _all.Numbers.Sort((a, b) => a.Time.CompareTo(b.Time));
                _all.Anims.Sort((a, b) => a.Time.CompareTo(b.Time));
                _all.Screen.Sort((a, b) => a.Time.CompareTo(b.Time));
                return HoleTimeline.Build(_info, new[] { _first, _all });
            }
        }

        private static void WhoIsWatched()
        {
            HoleTimeline hole = new HoleOf().Player(3, "Pip").Player(7, "Henlo", me: true).Player(4, "Watcher", spectator: true).Player(5, "Nobody").Player(6, "Mossy")
                .Here(3, EntityKind.Player).Here(7, EntityKind.Player).Here(5, EntityKind.Player).Here(6, EntityKind.Player, 2)
                .Pose(3, 0, Somewhere).Pose(7, 0, Somewhere).Pose(6, 2, Somewhere).Make(5);
            var watched = new Watchables(hole);
            Check(string.Join(" ", watched.All.Select(one => one.Name)) == "Henlo Pip Mossy", "you first, then the others in their order, without those who only watch or never have a body");
            Check(watched.All[0].Track == hole.Entity(7) && watched.All[2].Track == hole.Entity(6), "each with what was recorded of them");
            Check(watched.Find("Mossy") == 2 && watched.Find("Watcher") == 0 && watched.Find("Zoe") == 0, "somebody of the hole before is found by their name, or it is you");

            watched = new Watchables(new HoleOf().Player(3, "Pip").Player(4, "Pip").Player(7, "Henlo", me: true, spectator: true)
                .Here(3, EntityKind.Player).Here(4, EntityKind.Player).Pose(3, 0, Somewhere).Pose(4, 0, Somewhere).Make(5));
            Check(watched.All.Count == 3 && watched.All[0].Name == "Henlo" && watched.All[0].Track == null, "you are the first one also when you only watched");
            Check(watched.Find("Pip") == 0, "a name that two have finds neither");
            watched = new Watchables(new HoleOf().Player(3, "Pip").Player(7, "Pip", me: true).Here(3, EntityKind.Player).Pose(3, 0, Somewhere).Make(5));
            Check(watched.Find("Pip") == 0, "nor when one of the two is you");

            watched = new Watchables(new HoleOf().Player(3, "Pip").Here(3, EntityKind.Player).Pose(3, 0, Somewhere).Make(5));
            Check(watched.All.Count == 2 && watched.All[0].Track == null && watched.All[1].Name == "Pip", "a replay that doesn't say who recorded it still has their view");
        }

        private static void LastPlaces()
        {
            const int Shown = (int)Look.Visible;
            HoleTimeline hole = new HoleOf().Player(1, "Mossy").Player(2, "Pip")
                .Here(1, EntityKind.Player, 1, 9).Here(2, EntityKind.Player).Here(3, EntityKind.Ball, owner: 1).Here(4, EntityKind.Ball, 5, owner: 1)
                .Pose(1, 1, Somewhere).Pose(2, 0, Somewhere).Pose(3, 0, Somewhere).Pose(4, 5, Somewhere)
                .Step(1, StepKind.Look, 1, 0).Step(1, StepKind.Look, 2, Shown).Step(1, StepKind.Look, 4, 0).Step(1, StepKind.Look, 6, Shown)
                .Step(3, StepKind.Shown, 0, 1).Step(3, StepKind.Shown, 3, 0).Step(4, StepKind.Shown, 5, 1).Step(4, StepKind.Shown, 7, 0).Make(10);
            EntityTrack player = hole.Entity(1);
            string Seen(EntityTrack one, double time) => LastSeen.Of(one, Ticks.From(time), out int seen) ? FormattableString.Invariant($"{seen / (double)Ticks.PerSecond:0.0}") : "never";
            Check(Seen(player, 3) == "3.0" && Seen(player, 7) == "7.0", "while somebody shows, the camera is with them as they are now");
            Check(Seen(player, 5) == "4.0" && Seen(player, 5.9) == "4.0", "while they are hidden, it stays where they last showed");
            Check(Seen(player, 9.5) == "9.0", "and so it does after they have left");
            Check(Seen(player, 0) == "2.0" && Seen(player, 1.5) == "2.0", "before they first show, it waits where they will");
            Check(Seen(hole.Entity(2), 3) == "never", "somebody who never shows has no place to wait at");
            Watchable mossy = new Watchables(hole).All.Find(one => one.Name == "Mossy");
            string Ball(double time) => mossy.BallAt(Ticks.From(time)) is EntityTrack ball ? ball.Id + " at " + Seen(ball, time) : "none";
            Check(Ball(2) == "3 at 2.0" && Ball(4) == "3 at 3.0" && Ball(6) == "4 at 6.0" && Ball(8) == "4 at 7.0", "of several balls it is the one that shows, or that showed last: " + Ball(4) + ", " + Ball(8));
            Check(new Watchables(hole).All.Find(one => one.Name == "Pip").BallAt(0) == null, "and none for somebody without");
            Check(Ball(0) == "3 at 0.0" && mossy.HasBall && !new Watchables(hole).All.Find(one => one.Name == "Pip").HasBall, "it is known who has one at all");
            hole = new HoleOf().Player(1, "Late").Player(2, "Never").Player(5, " ").Here(1, EntityKind.Player).Here(2, EntityKind.Player).Here(5, EntityKind.Player).Here(3, EntityKind.Ball, 4, owner: 1).Here(4, EntityKind.Ball, owner: 2)
                .Pose(1, 0, Somewhere).Pose(2, 0, Somewhere).Pose(5, 0, Somewhere).Pose(3, 4, Somewhere).Pose(4, 0, Somewhere).Step(3, StepKind.Shown, 4, 1).Step(4, StepKind.Shown, 0, 0).Make(10);
            Watchable[] all = new Watchables(hole).All.ToArray();
            Check(all[1].HasBall && !all[2].HasBall, "also one that comes later, but not one that never shows");
            Check(all[1].Gone == "Late isn't on the hole now." && all[2].NoBall == "Never has no ball in this hole.", "what is said of them");
            Check(all[3].NoBall == "That player has no ball in this hole." && all[3].Gone == "That player isn't on the hole now." && all[0].NoBall == "You have no ball in this hole." && all[0].Gone == "You aren't on the hole now.", "also when nobody knows their name");
        }

        private static void LookingAngles()
        {
            // Unity's own Euler(30, 90, 0) is (0.183, 0.683, -0.183, 0.683).
            Quaternion known = Rotation.FromAngles(90, 30);
            Check(Math.Abs(known.x - .1830127f) < 1e-6 && Math.Abs(known.y - .6830127f) < 1e-6 && Math.Abs(known.z + .1830127f) < 1e-6 && Math.Abs(known.w - .6830127f) < 1e-6, "angles make the turn that Unity makes of them");
            Vector3 ahead = Rotation.FromAngles(90, 0) * Vector3.forward, down = Rotation.FromAngles(0, 30) * Vector3.forward;
            Check(ahead.x > .9999f && down.y < -.4999f, "90 around is east, and up-down counts down");
            double worst = 0;
            foreach (float yaw in new[] { -179.5f, -90, -1, 0, 45, 135, 179.5f })
                foreach (float pitch in new[] { -89, -30, 0, 20, 88 })
                {
                    Rotation.Angles(Rotation.FromAngles(yaw, pitch), out float y, out float p);
                    worst = Math.Max(worst, Math.Max(Math.Abs(y - yaw), Math.Abs(p - pitch)));
                }
            Check(worst < .005, "and they come out of it again: " + worst);
            Check(Math.Abs(Rotation.Between(170, -170) - 20) < 1e-4 && Math.Abs(Rotation.Between(-170, 170) + 20) < 1e-4 && Rotation.Between(10, 730) == 0, "from one angle to another it is the short way round");
        }

        private const int Visible = (int)Look.Visible, Swings = Visible | (int)Look.AimingSwing, Aims = Visible | (int)Look.AimingItem;
        private const float Rest = 20;

        /// <summary>Somebody who is there from the start, with their body turned as asked, 30 times a second.</summary>
        private static HoleOf Turning(double seconds, Func<double, double> yaw, bool me = false)
        {
            HoleOf hole = new HoleOf().Player(1, "Mossy", me).Here(1, EntityKind.Player).Step(1, StepKind.Look, 0, Visible);
            for (int i = 0; i * Stretch.Interval < Ticks.From(seconds); i++)
                hole.Pose(1, i * Stretch.Interval / (double)Ticks.PerSecond, Somewhere, yaw(i * Stretch.Interval / (double)Ticks.PerSecond));
            return hole;
        }

        /// <summary>They run straight ahead between two times.</summary>
        private static HoleOf Runs(HoleOf hole, double from, double to) => hole.Number(1, 4, from, 1).Number(1, 15, from, 1).Number(1, 4, to, 1).Number(1, 4, to + .001, 0);

        private static AimTrack Aim(HoleOf hole, double seconds)
        {
            HoleTimeline made = hole.Make(seconds);
            return RebuiltAim.Build(made, made.Entity(1), Rest);
        }

        private static float YawAt(AimTrack aim, double time)
        {
            aim.At(Ticks.From(time), out float yaw, out _);
            return yaw;
        }

        private static float PitchAt(AimTrack aim, double time)
        {
            aim.At(Ticks.From(time), out _, out float pitch);
            return pitch;
        }

        /// <summary>The most it turns from one frame to the next at 60 a second, in degrees.</summary>
        private static float LargestStep(AimTrack aim, double from, double to)
        {
            float worst = 0;
            for (double time = from; time < to; time += 1 / 60.0)
                worst = Math.Max(worst, Math.Abs(Rotation.Between(YawAt(aim, time), YawAt(aim, time + 1 / 60.0))));
            return worst;
        }

        private static bool Faces(double a, double b, double off = .01) => Math.Abs(Rotation.Between((float)a, (float)b)) <= off;

        private static void AimWhileAiming()
        {
            AimTrack aim = Aim(Turning(10, t => t < 5 ? 0 : 90).Step(1, StepKind.Look, 5, Swings), 10);
            Check(Faces(YawAt(aim, 9.5), 90) && Faces(YawAt(aim, 5.04), 90), "right while they aim, from the first moment on");
            Check(Faces(YawAt(aim, 1), 0, 2), "and where they looked before that");
            Check(LargestStep(aim, 0, 10) < 6, "it turns there and never snaps: " + LargestStep(aim, 0, 10));
            float before = 0;
            bool goesOn = true;
            for (double t = 3; t < 5; t += .02)
            {
                goesOn &= YawAt(aim, t) >= before - .001f;
                before = YawAt(aim, t);
            }
            Check(goesOn && before > 45, "it begins to turn before they aim, and only ever toward it");

            // The body comes 0.13 seconds after the camera.
            aim = Aim(Turning(10, t => 30 * Math.Max(t - .1332, 0)).Step(1, StepKind.Look, 0, Swings), 10);
            Check(Faces(YawAt(aim, 4), 120, .1) && Faces(YawAt(aim, 7), -150, .1), "the body turns after the camera, which is made up for, also past south: " + YawAt(aim, 4) + ", " + YawAt(aim, 7));
            Check(Math.Abs(YawAt(aim, 4.0167) - YawAt(aim, 4) - .5f) < .02f, "without steps between samples");

            // They stop aiming and turn away at once.
            aim = Aim(Turning(10, t => t < 4.996 ? 0 : 120).Step(1, StepKind.Look, 0, Aims).Step(1, StepKind.Look, 4.995, Visible), 10);
            Check(Faces(YawAt(aim, 4.95), 0, .01), "where they turn after aiming isn't where they aimed");
        }

        private static void AimWhileGuessing()
        {
            AimTrack aim = Aim(Runs(Turning(10, _ => 60), 0, 10), 10);
            Check(Faces(YawAt(aim, 5), 60, .1), "it is where they run");
            aim = Aim(Runs(Turning(20, t => t > 9 && t < 9.4 ? 105 : 60), 0, 20), 20);
            Check(LargestStep(aim, 0, 20) < .01 && Faces(YawAt(aim, 9.2), 60, .1), "a short dodge to the side turns nothing");
            aim = Aim(Runs(Turning(20, t => t > 10 ? 105 : 60), 0, 20), 20);
            Check(Faces(YawAt(aim, 13), 105, .1) && Faces(YawAt(aim, 7), 60, .1) && LargestStep(aim, 0, 20) < 4, "a turn that lasts does, smoothly: " + LargestStep(aim, 0, 20));
            aim = Aim(Runs(Turning(20, t => t > 10 ? -170 : 170), 0, 20), 20);
            Check(LargestStep(aim, 0, 20) < 2 && Faces(YawAt(aim, 9.93), 180, 5), "past south it goes the short way round: " + YawAt(aim, 9.93));

            // Up in the air they can't turn, but the push shows where they want to go.
            HoleOf jump = Turning(10, _ => 0).Number(1, 15, 0, 0).Number(1, 4, 0, 0).Number(1, 5, 0, 1).Number(1, 5, 9.9, 1);
            Check(Faces(YawAt(Aim(jump, 10), 5), 90, .5), "in the air it is where they push");

            // Knocked out, the body tumbles.
            aim = Aim(Runs(Turning(20, t => t < 10.03 ? 30 : t * 400), 0, 20).Step(1, StepKind.Look, 10, Visible | (int)Look.KnockedOut), 20);
            Check(Faces(YawAt(aim, 14), 30, 1) && LargestStep(aim, 0, 19) < .5, "knocked out they still look where they did");
            aim = Aim(Turning(20, t => t < 10 ? 30 : t * 400).Step(1, StepKind.Look, 0, Visible | (int)Look.KnockedOut | (int)Look.AimingItem), 20);
            Check(LargestStep(aim, 11, 19) < .5, "whatever else is said of them");

            // In a cart they sit sideways, and the cart turns.
            HoleOf ride = new HoleOf().Player(1, "Mossy").Here(1, EntityKind.Player).Here(9, EntityKind.Spawned).Step(1, StepKind.Look, 0, Visible);
            for (double t = 0; t < 20; t += .1)
                ride.Pose(9, t, Somewhere, 40).Pose(1, t, Vector3.zero, 90, carrier: 9);
            Check(Faces(YawAt(Aim(ride, 20), 10), 40, 1), "in a cart it is where that goes, not where the seat faces");

            // They come back somewhere else, and the game turns the camera there.
            aim = Aim(Turning(20, t => t < 10 ? 0 : 150).Step(1, StepKind.Look, 8, 0).Step(1, StepKind.Look, 10.5, Visible), 20);
            Check(Faces(YawAt(aim, 8), 0, .5) && Faces(YawAt(aim, 10.6), 150, 1), "after coming back they look where they stand");
            aim = Aim(Turning(20, t => t < 10 ? 0 : 150).Step(1, StepKind.Look, 8, 0).Step(1, StepKind.Look, 10.51, Visible), 20);
            Check(Faces(YawAt(aim, 10.511), 150, 1) && Faces(YawAt(aim, 10.533), 150, 1), "from the first moment on, also between two samples: " + YawAt(aim, 10.511));
        }

        /// <summary>A track remembers what was asked last, and several threads that ask it mustn't get each other's answers.</summary>
        private static void AskedByTwo()
        {
            var track = new HereTrack();
            var room = new MemoryBudget();
            for (int i = 0; i < 40; i++)
                track.Add(i * 10, true, room);
            int Wrong(int seed)
            {
                var any = new System.Random(seed);
                int wrong = 0;
                for (int i = 0; i < 3000000; i++)
                {
                    int time = any.Next(400);
                    if (track.Find(time) != time / 10)
                        wrong++;
                }
                return wrong;
            }
            System.Threading.Tasks.Task<int> other = System.Threading.Tasks.Task.Run(() => Wrong(1));
            int wrong = Wrong(2) + other.Result;
            Check(wrong == 0, "two threads can ask a track at once: wrong " + wrong);
        }

        /// <summary>Several who run about, each their own way.</summary>
        private static HoleTimeline Crowd(int players, double seconds)
        {
            var hole = new HoleOf();
            for (int id = 1; id <= players; id++)
            {
                hole.Player(id, "Player " + id).Here(id, EntityKind.Player).Step(id, StepKind.Look, 0, Visible);
                for (int i = 0; i * Stretch.Interval < Ticks.From(seconds); i++)
                {
                    double time = i * Stretch.Interval / (double)Ticks.PerSecond;
                    hole.Pose(id, time, Somewhere, 90 * Math.Sin(time * (1 + id * .1)));
                    if (i % 30 == 0)
                        hole.Number(id, 4, time, i / 30 % 3 == 0 ? 0 : 1);
                }
            }
            return hole.Make(seconds);
        }

        private static bool SameAim(AimTrack a, AimTrack b) => a != null && a.Yaw.SequenceEqual(b.Yaw) && a.Pitch.SequenceEqual(b.Pitch);

        private static void AimsInTheBackground()
        {
            HoleTimeline hole = Crowd(8, 20);
            var people = new Watchables(hole);
            AimTrack[] alone = people.All.Select(one => one.Track == null ? null : RebuiltAim.Build(hole, one.Track, Rest)).ToArray();

            var aims = new RebuiltAims(hole, people, Rest);
            Check(!aims.TryGet(3, out _), "before it has begun nobody's is there");
            aims.Begin();
            // The game goes on asking the same tracks where everybody is.
            var any = new System.Random(5);
            int wrong = 0;
            EntityTrack[] tracks = people.All.Where(one => one.Track != null).Select(one => one.Track).ToArray();
            for (int i = 0; i < 300000 || !aims.IsDone; i++)
            {
                NumberTrack pushes = tracks[i % tracks.Length].Number(4);
                int time = any.Next(hole.Length), at = pushes.Find(time);
                if (at < 0 || at >= pushes.Count || pushes.Times[at] > time || at + 1 < pushes.Count && pushes.Times[at + 1] <= time)
                    wrong++;
            }
            Check(wrong == 0, "while they are worked out, the tracks answer as ever: wrong " + wrong);
            Check(Enumerable.Range(1, 8).All(i => aims.TryGet(i, out AimTrack aim) && SameAim(aim, alone[i])), "and each is as if it had been worked out alone");
            Check(aims.Problem == null && aims.Count == 8 && aims.Milliseconds > 0, "how many, and what they took");

            // One thread at a time takes them in turn, so what it has done is known.
            var order = new List<int>();
            aims = new RebuiltAims(hole, people, Rest, (h, player, pitch) =>
            {
                order.Add(player.Id);
                if (order.Count == 1)
                    aims.TryGet(6, out _);
                if (order.Count == 4)
                    throw new InvalidOperationException("made up");
                return alone[1];
            });
            aims.Work();
            Check(string.Join(" ", order) == "1 6 2 3 4 5 7 8", "the one that is asked for comes next: " + string.Join(" ", order));
            Check(aims.TryGet(3, out AimTrack none) && none == null && aims.Problem is InvalidOperationException && aims.TryGet(8, out none) && none != null, "one that fails is known, and costs the others nothing");
            order.Clear();
            aims = new RebuiltAims(hole, people, Rest, (h, player, pitch) =>
            {
                order.Add(player.Id);
                aims.Stop();
                return alone[1];
            });
            aims.Work();
            Check(order.Count == 1, "when the hole goes, it stops after the one it is at");
        }

        private static void AimUpAndDown()
        {
            HoleOf Holding(EquipmentType item, float arms) => Turning(10, _ => 0).Step(1, StepKind.RightHand, 0, (int)item).Number(1, 0, 0, arms)
                .Step(1, StepKind.Look, 3, Aims).Step(1, StepKind.Look, 6, Visible);
            AimTrack aim = Aim(Holding(EquipmentType.Railgun, -10), 10);
            Check(PitchAt(aim, 4) == -10 && Math.Abs(PitchAt(aim, 1) - Rest) < .1 && Math.Abs(PitchAt(aim, 9) - Rest) < .1, "up and down is as the arms point while an item is aimed, and at rest otherwise");
            Check(Math.Abs(PitchAt(aim, 6.1) - PitchAt(aim, 5.9)) < 15 && PitchAt(aim, 6.3) > PitchAt(aim, 6.1), "with a smooth way between");
            Check(PitchAt(Aim(Holding(EquipmentType.FlashCamera, -10), 10), 4) == 0, "a flash camera is held higher than it is looked over");
            Check(Math.Abs(PitchAt(Aim(Holding(EquipmentType.Wall, -10), 10), 4) - Rest) < .01, "with some items the arms say nothing");
            Check(Math.Abs(PitchAt(Aim(Turning(10, _ => 0).Number(1, 0, 0, -10).Step(1, StepKind.Look, 3, Swings), 10), 4) - Rest) < .01, "nor do they while a swing is aimed");
        }

        private static void AimOfBadFiles()
        {
            HoleTimeline hole = Turning(1, _ => 5).Make(1);
            hole.Length = int.MaxValue;
            AimTrack aim = RebuiltAim.Build(hole, hole.Entity(1), Rest);
            Check(aim.Yaw.Length < 40 && Faces(YawAt(aim, 1000), 5, .1) && Faces(YawAt(aim, -5), 5, .1), "a hole that says it is endless takes no more room, and any time has an answer");
            hole = Turning(1, _ => 5).Pose(1, 200000, Somewhere).Make(200001);
            Check(RebuiltAim.Build(hole, hole.Entity(1), Rest).Yaw.Length == 2 * 60 * 60 * 30, "nor does a sample from days later");
            hole = new HoleOf().Player(1, "Mossy").Here(1, EntityKind.Player).Pose(1, 0, Somewhere).Make(1);
            aim = RebuiltAim.Build(hole, hole.Entity(1), Rest);
            Check(aim.Yaw.All(float.IsFinite) && aim.Pitch.All(float.IsFinite), "nothing but one place is enough");
            hole = Turning(3, _ => 0).Number(1, 4, 0, float.MaxValue).Number(1, 5, 0, float.MaxValue).Number(1, 0, 0, float.MaxValue).Step(1, StepKind.Look, 1, Aims).Make(3);
            aim = RebuiltAim.Build(hole, hole.Entity(1), Rest);
            Check(aim.Yaw.All(float.IsFinite) && aim.Pitch.All(pitch => Math.Abs(pitch) <= 90), "and no number in a file makes it look anywhere but around and up and down");
        }

        private static void HowClose()
        {
            HoleTimeline hole = Runs(Turning(20, _ => 0, me: true), 0, 10).Number(1, 6, 0, 8).Number(1, 6, 9.99, 8).Number(1, 6, 10, 0).Step(1, StepKind.Look, 15, Swings).Make(20);
            Film(hole, t => t < 15 ? 10 : 3);
            EntityTrack me = hole.Entity(1);
            string Kind(double time) => ViewAccuracy.Of(hole, me, Ticks.From(time))?.ToString() ?? "none";
            Check(Kind(5) == "Running" && Kind(12) == "Else" && Kind(16) == "AimingSwing", "what they are doing: " + Kind(5) + ", " + Kind(12) + ", " + Kind(16));
            Accuracy[] found = ViewAccuracy.Measure(new[] { (hole, me, RebuiltAim.Build(hole, me, Rest)) });
            Check(Faces(found[(int)Situation.Running].Yaw, 10, .1) && Faces(found[(int)Situation.AimingSwing].Yaw, 3, .1) && found[(int)Situation.AimingItem] == null, "how far the real camera was off to the side, for each");
            Check(Faces(found[(int)Situation.Running].Pitch, 5, .1) && Math.Abs(found[(int)Situation.Running].Seconds - 10) < .2, "and up or down, and for how long");

            foreach (int time in new[] { 0, 6 })
                hole.Screen.Add(new ScreenSample { Time = Ticks.From(time), Slot = ScreenSlots.Watched, Value = time == 0 ? 0 : 4 }, new MemoryBudget());
            Check(Kind(5) == "Running" && Kind(7) == "none", "while they watched somebody else it wasn't their camera");
        }

        /// <summary>Gives a hole a real camera: beside its player, turned as asked, and 5 degrees less down than at rest.</summary>
        private static void Film(HoleTimeline hole, Func<double, float> yaw)
        {
            var budget = new MemoryBudget();
            for (int time = 0; time < hole.Length; time += Stretch.CameraInterval)
                hole.Camera.Add(time, new CameraSample { Time = time, P = Somewhere, R = Rotation.FromAngles(yaw(time / (double)Ticks.PerSecond), Rest - 5), Fov = 60 }, budget);
        }

        private static CameraPose Pose(Vector3 at, float yaw = 0, float pitch = 0, float fov = 60) => new CameraPose { P = at, R = Rotation.FromAngles(yaw, pitch), Fov = fov };

        private static bool Same(CameraPose a, CameraPose b, double off = 1e-4) =>
            IsUnit(a.R) && IsUnit(b.R) && (a.P - b.P).magnitude < off && Rotation.Angle(a.R, b.R) < off * 100 && Math.Abs(a.Fov - b.Fov) < off * 10;

        private static void Gliding()
        {
            CameraPose from = Pose(Somewhere, 170, 10), to = Pose(new Vector3(20, 4, 5), -170, 30, 40);
            CameraPose Glide(float seconds, params float[] frames)
            {
                var glide = new CameraGlide();
                glide.Begin(from, seconds);
                foreach (float frame in frames)
                    glide.Pass(frame);
                return glide.Toward(to);
            }
            Check(Same(Glide(.35f, 0), from) && Same(Glide(.35f, .35f), to) && Same(Glide(0, 0), to), "it glides, or cuts at 0");
            CameraPose half = Glide(.35f, .1f, .075f);
            Rotation.Angles(half.R, out float yaw, out _);
            Check(Math.Abs(half.P.x - 15) < .01f && Math.Abs(half.Fov - 50) < .1f && Math.Abs(Rotation.Between(yaw, 180)) < 1, "halfway it is in the middle, the short way round: " + yaw);
            Check(Glide(.35f, .03f).P.x - 10 < .3f && 20 - Glide(.35f, .32f).P.x < .3f, "it starts and stops softly");

            var moving = new CameraGlide();
            moving.Begin(from, .35f);
            moving.Pass(.34f);
            to.P += Vector3.up * 50;
            Check(moving.IsOn && (moving.Toward(to).P - to.P).magnitude < .2f, "it arrives where the new view is by then");
            moving.Pass(.01f);
            Check(!moving.IsOn && Same(moving.Toward(to), to), "and then it is that view");
            moving.Begin(from, .35f);
            moving.Stop();
            Check(Same(moving.Toward(to), to), "or at once, when it is stopped");
            moving.Begin(from, float.NaN);
            Check(Same(moving.Toward(to), to), "a time that is no number is none");
        }

        private static void Flying()
        {
            var fly = new FreeFly(Vector3.zero);
            // A camera that shakes is a little askew.
            CameraPose from = Pose(Somewhere, 50, 15, 33);
            from.R = Rotation.Normalized(from.R * new Quaternion(0, 0, .05f, 1));
            fly.Start(from);
            Check(Same(fly.Pose(from.Fov), from), "letting go doesn't move the camera");
            fly.Move(Vector3.zero, .01f);
            double askew = Rotation.Angle(fly.Pose(33).R, from.R);
            for (int i = 0; i < 100; i++)
                fly.Move(Vector3.zero, .01f);
            Check(askew > .1 && askew < 1.5 && (fly.Pose(33).P - Somewhere).magnitude == 0, "nor does it later");
            Check(Rotation.Angle(fly.Pose(33).R, Rotation.FromAngles(50, 15)) < .01, "but its horizon gets level, smoothly");

            fly.Start(Pose(Vector3.zero));
            fly.Move(new Vector3(0, 0, 2), 1);
            Check((fly.Pose(60).P - new Vector3(0, 0, 2)).magnitude < 1e-4, "it flies where it looks");
            fly.Start(Pose(Vector3.zero, 90, 45));
            fly.Move(new Vector3(0, 0, 1), 1);
            Vector3 at = fly.Pose(60).P;
            Check(Math.Abs(at.x - .7071f) < 1e-3 && Math.Abs(at.y + .7071f) < 1e-3, "down as well");
            fly.Start(Pose(Vector3.zero, 90, 45));
            fly.Move(new Vector3(1, 2, 0), 1);
            at = fly.Pose(60).P;
            Check(Math.Abs(at.z + 1) < 1e-3 && Math.Abs(at.y - 2) < 1e-3 && Math.Abs(at.x) < 1e-3, "aside and up are level, wherever it looks: " + at.x + " " + at.y + " " + at.z);

            fly.Start(Pose(Vector3.zero));
            fly.Turn(370, 500);
            fly.Move(Vector3.zero, .01f);
            Rotation.Angles(fly.Pose(60).R, out float yaw, out float pitch);
            Check(Math.Abs(yaw - 10) < .01 && Math.Abs(pitch - 88) < .1, "it turns all around, but not over its head");

            fly = new FreeFly(new Vector3(100, 0, 0));
            fly.Start(Pose(new Vector3(100, 0, 0)));
            fly.Move(new Vector3(0, 0, 1e9f), 1);
            Check(Math.Abs((fly.Pose(60).P - new Vector3(100, 0, 0)).magnitude - 5000) < 1, "it can't leave the hole behind");
            fly.Move(new Vector3(float.NaN, 0, 0), 1);
            fly.Turn(float.NaN, float.PositiveInfinity);
            fly.Start(new CameraPose { P = new Vector3(float.NaN, 0, 0), R = new Quaternion(0, float.PositiveInfinity, 0, 0) });
            CameraPose now = fly.Pose(60);
            Check(float.IsFinite(now.P.x) && Rotation.IsFinite(now.R), "and nothing that is no number gets in");
        }

        /// <summary>Flies for so many seconds, with this softness.</summary>
        private static Vector3 Fly(FreeFly fly, Vector3 speed, float seconds, float softness = 1, int fps = 100)
        {
            for (int i = 0; i < Math.Round(seconds * fps); i++)
                fly.Move(speed, 1f / fps, softness);
            return fly.Pose(60).P;
        }

        private static void Floating()
        {
            Vector3 ahead = new Vector3(0, 0, 10);
            var fly = new FreeFly(Vector3.zero);
            fly.Start(Pose(Vector3.zero));
            float first = Fly(fly, ahead, .1f).z, second = Fly(fly, ahead, .1f).z - first;
            Check(first > 0 && first < .2 && second > 2 * first, "it gathers speed softly: " + first + " " + second);
            float before = Fly(fly, ahead, 2).z, full = Fly(fly, ahead, 1).z - before;
            Check(Math.Abs(full - 10) < .05, "up to all of it: " + full);
            float let = fly.Pose(60).P.z, soon = Fly(fly, Vector3.zero, .1f).z - let, rest = Fly(fly, Vector3.zero, 3).z;
            Check(soon > .8 && rest - let > 3 && rest - let < 7 && Fly(fly, Vector3.zero, 1).z - rest < .01, "and floats on for a while once the keys are let go: " + soon + " " + (rest - let));

            fly.Start(Pose(Vector3.zero));
            Fly(fly, ahead, 3);
            Vector3 corner = fly.Pose(60).P;
            fly.Turn(90, 0);
            Vector3 after = Fly(fly, ahead, .1f) - corner;
            Check(after.z > .8 && after.x > 0 && after.x < after.z / 2, "it goes on the way it went, and only then the way it is turned to: " + after.x + " " + after.z);

            Vector3 Path(int fps)
            {
                var one = new FreeFly(Vector3.zero);
                one.Start(Pose(Vector3.zero));
                Fly(one, ahead, .5f, 1, fps);
                return Fly(one, new Vector3(10, 0, 0), .5f, 1, fps);
            }
            Check((Path(30) - Path(240)).magnitude < .001, "the same at every frame rate");

            fly.Start(Pose(Vector3.zero));
            fly.Turn(60, 40);
            float last = 0;
            bool onward = true;
            for (int i = 0; i < 300; i++)
            {
                fly.Move(Vector3.zero, .01f, 1);
                Rotation.Angles(fly.Pose(60).R, out float now, out _);
                onward &= now >= last - .001f && now <= 60.001f && now - last < 6;
                last = now;
            }
            Rotation.Angles(fly.Pose(60).R, out float yaw, out float pitch);
            Check(onward && Math.Abs(yaw - 60) < .01 && Math.Abs(pitch - 40) < .01, "it turns softly too, and exactly as far as the mouse: " + yaw + " " + pitch);
            fly.Turn(0, 500);
            Fly(fly, Vector3.zero, 3);
            fly.Turn(0, -10);
            Fly(fly, Vector3.zero, 3);
            Rotation.Angles(fly.Pose(60).R, out _, out pitch);
            Check(Math.Abs(pitch - 78) < .1, "what the mouse did beyond straight down isn't kept: " + pitch);

            Fly(fly, ahead, 1);
            fly.Turn(50, 0);
            fly.Start(Pose(Vector3.one, 10, 5));
            Check((Fly(fly, Vector3.zero, 1) - Vector3.one).magnitude == 0 && Rotation.Angle(fly.Pose(60).R, Rotation.FromAngles(10, 5)) < .01, "it begins at rest wherever it is put");

            Fly(fly, ahead, 1);
            Vector3 stop = Fly(fly, Vector3.zero, .1f, 0);
            Check((Fly(fly, Vector3.zero, .5f, 0) - stop).magnitude == 0 && (Fly(fly, new Vector3(0, 10, 0), .1f, 0) - stop - Vector3.up).magnitude < .001, "with no softness it follows the keys exactly");
            Fly(fly, new Vector3(float.NaN, 0, 0), .1f);
            Fly(fly, ahead, 1, float.NaN);
            Vector3 there = Fly(fly, ahead, 1);
            Check(float.IsFinite(there.x) && (there - stop).magnitude > 5, "and it gets over what is no number");
        }

        /// <summary>How far a camera is from looking at a place, in degrees.</summary>
        private static double Off(FreeFly fly, Vector3 target)
        {
            CameraPose now = fly.Pose(60);
            return Vector3.Angle(now.R * Vector3.forward, target - now.P);
        }

        /// <summary>The same as how far it is still to be turned, sideways and up.</summary>
        private static double ToTurn(FreeFly fly, Vector3 target)
        {
            CameraPose now = fly.Pose(60);
            Rotation.Angles(now.R, out float yaw, out float pitch);
            Vector3 way = target - now.P;
            Rotation.Angles(Rotation.FromAngles(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg), out float yawTo, out float pitchTo);
            return Math.Abs(Rotation.Between(yaw, yawTo)) + Math.Abs(pitchTo - pitch);
        }

        private static void Facing()
        {
            Vector3 target = new Vector3(0, 3, -20);
            foreach (float yaw in new float[] { 1, 90, -90, 179, 180, -179 })
            {
                var paths = new Dictionary<int, List<float>>();
                foreach (int fps in new[] { 30, 60, 240 })
                {
                    var fly = new FreeFly(Vector3.zero);
                    fly.Start(Pose(Vector3.zero, 180 + yaw, 60));
                    fly.FaceAnew();
                    var path = paths[fps] = new List<float>();
                    double first = ToTurn(fly, target), before = first, most = 0;
                    bool nearer = true;
                    for (int i = 1; i <= fps; i++)
                    {
                        fly.Move(Vector3.zero, 1f / fps, .8f);
                        fly.Face(target, 1f / fps);
                        double off = ToTurn(fly, target);
                        nearer &= off <= before + .01;
                        most = Math.Max(most, (before - off) * fps);
                        before = off;
                        if (i * 30 % fps == 0)
                            path.Add((float)off);
                        if (i == fps * 3 / 10)
                            Check(off < first * .3, $"most of the way takes 0.3 s, from {yaw} at {fps}: {off:F1} of {first:F1} are left");
                    }
                    Check(nearer && before < .02, $"it turns there and stays, from {yaw} at {fps}: {before}");
                    Check(most < first * 6, $"with no jerk: {most:F0} degrees a second for {first:F0}");
                }
                Check(Enumerable.Range(0, 30).All(i => Math.Abs(paths[30][i] - paths[240][i]) < .5 && Math.Abs(paths[60][i] - paths[240][i]) < .5), "the same at every frame rate");
            }
            var camera = new FreeFly(Vector3.zero);
            camera.Start(Pose(Vector3.zero));
            camera.FaceAnew();
            camera.Face(target, .01f, true);
            Check(Off(camera, target) < .01, "after a jump in time it looks there at once");
            camera.Face(new Vector3(float.NaN, 0, 0), .01f);
            camera.Face(new Vector3(float.PositiveInfinity, 0, 0), .01f);
            Check(Off(camera, target) < .01, "and what is no place is none");
            camera.Move(new Vector3(0, 0, 10), .5f);
            Check(camera.Pose(60).P.z < -4.5f, "it flies toward who it looks at");
        }

        private static void FacingWhoMoves()
        {
            // A cart that goes by 10 m away at 20 m/s, and the camera flying itself.
            foreach (int fps in new[] { 30, 60, 240 })
            {
                var fly = new FreeFly(Vector3.zero);
                fly.Start(Pose(Vector3.zero, 200, 20));
                fly.FaceAnew();
                double worst = 0;
                for (int i = 1; i <= 4 * fps; i++)
                {
                    float at = (float)i / fps;
                    Vector3 cart = new Vector3(-40 + 20 * at, 1, 10);
                    fly.Move(new Vector3(3, 0, 0), 1f / fps, .8f);
                    fly.Face(cart, 1f / fps);
                    if (at > .6f)
                        worst = Math.Max(worst, Off(fly, cart));
                }
                Check(worst < 1, $"it stays on a cart at {fps}: {worst:F2} degrees off");
            }
            // They are put somewhere else: it swings there, as at first.
            var camera = new FreeFly(Vector3.zero);
            Vector3 here = new Vector3(0, 0, 20), there = new Vector3(20, 0, 0);
            camera.Start(Pose(Vector3.zero));
            camera.FaceAnew();
            camera.Face(here, 1);
            camera.FaceAnew();
            camera.Face(there, .05f);
            double soon = Off(camera, there);
            camera.Face(there, 1);
            Check(soon > 80 && Off(camera, there) < .01, $"who is put somewhere else is swung to: {soon:F0}");
            // Let go of, it stays as it is.
            Quaternion last = camera.Pose(60).R;
            camera.Move(Vector3.zero, 1, .8f);
            Check(Rotation.Angle(last, camera.Pose(60).R) < .01, "let go of, it keeps looking there");
        }

        private static void FacingFromAbove()
        {
            var fly = new FreeFly(Vector3.zero);
            fly.Start(Pose(new Vector3(0, 20, 0)));
            fly.FaceAnew();
            Vector3 who = new Vector3(0, 0, 30);
            fly.Face(who, 1);
            double most = 0;
            bool isSteep = false;
            CameraPose before = fly.Pose(60);
            // They go by right under it, and on.
            for (int i = 0; i < 400; i++)
            {
                who.z = 30 - i * .15f;
                fly.Face(who, 1 / 60f);
                CameraPose now = fly.Pose(60);
                most = Math.Max(most, Rotation.Angle(before.R, now.R));
                Rotation.Angles(now.R, out _, out float pitch);
                isSteep |= pitch > 87;
                Check(pitch < 88.01f, "never over its head: " + pitch);
                before = now;
            }
            Check(isSteep && most < 15 && Off(fly, who) < .1, $"over them it turns round without a jump: {most:F1} degrees in a frame");
            // So near under it that one frame takes them from before it to behind it.
            foreach (float side in new[] { 0, .02f, .05f, .3f })
                for (float phase = 0; phase < .2f; phase += .02f)
                {
                    fly.Start(Pose(new Vector3(side, 2, 0)));
                    fly.FaceAnew();
                    fly.Face(new Vector3(0, 0, 4 + phase), 1);
                    most = 0;
                    before = fly.Pose(60);
                    for (int i = 1; i < 60; i++)
                    {
                        fly.Face(new Vector3(0, 0, 4 + phase - i * .2f), 1 / 60f);
                        most = Math.Max(most, Rotation.Angle(before.R, fly.Pose(60).R));
                        before = fly.Pose(60);
                    }
                    Check(most < 45, $"nor right under it, {side} to the side from {phase:F2}: {most:F1}");
                }
            // They come under it while it still swings to them from looking down.
            foreach (float fast in new[] { 7, 20, 40 })
                for (float from = 1; from < 12; from += .5f)
                {
                    fly.Start(Pose(new Vector3(0, 3, 0), 20, 88));
                    fly.FaceAnew();
                    for (int i = 0; i < 40; i++)
                    {
                        fly.Face(new Vector3(.3f, 0, from - i * fast / 60), 1 / 60f);
                        Quaternion now = fly.Pose(60).R;
                        Check((now * Vector3.up).y > .02f, $"nor while it swings there, at {fast} m/s from {from}");
                    }
                }
            fly.Start(Pose(Vector3.zero, 40, 10));
            fly.FaceAnew();
            fly.Face(new Vector3(.2f, .3f, 0), 1);
            fly.Face(Vector3.zero, 1);
            Check(Rotation.Angle(fly.Pose(60).R, Rotation.FromAngles(40, 10)) < .01, "nearer than half a metre it keeps looking where it does");
        }

        /// <summary>Flying ahead goes up to them, and not through them and round again.</summary>
        private static void FacingWhoIsNear()
        {
            foreach (int fps in new[] { 30, 60, 240 })
                foreach (float softness in new[] { 0, .8f, 3 })
                    foreach (Vector3 ways in new[] { new Vector3(0, 0, 12), new Vector3(0, 0, 200), new Vector3(0, 0, -48) })
                    {
                        string how = $"at {ways.z} m/s, {fps} frames and softness {softness}";
                        var fly = new FreeFly(Vector3.zero);
                        Vector3 who = new Vector3(3, 1, 20);
                        // The last one looks away from them, and flies back into them while it turns.
                        fly.Start(Pose(ways.z > 0 ? Vector3.zero : new Vector3(3, 1, 27), ways.z > 0 ? 30 : 0, 5));
                        fly.FaceAnew();
                        float nearest = float.MaxValue, last = 0, fastest = 0;
                        double most = 0;
                        for (int i = 1; i <= 8 * fps; i++)
                        {
                            CameraPose before = fly.Pose(60);
                            fly.Move(ways, 1f / fps, softness);
                            fly.Face(who, 1f / fps);
                            CameraPose now = fly.Pose(60);
                            last = (now.P - who).magnitude;
                            nearest = Mathf.Min(nearest, last);
                            if (i > fps / 2)
                                most = Math.Max(most, Rotation.Angle(before.R, now.R) * fps);
                            if (i > 4 * fps && ways.z > 0)
                                fastest = Mathf.Max(fastest, (now.P - before.P).magnitude * fps);
                        }
                        Check(nearest > 2.99f && most < Math.Max(60, ways.z * .6), $"it doesn't fly through them {how}: {nearest:F2} m, {most:F0} degrees a second");
                        if (ways.z > 0)
                            Check(last < 3.1f && fastest < .2f, $"it comes to rest in front of them {how}: {last:F2} m, {fastest:F2} m/s");
                    }
            // Away again it flies at once, without the speed it had toward them.
            var camera = new FreeFly(Vector3.zero);
            Vector3 there = new Vector3(0, 0, 20);
            camera.Start(Pose(Vector3.zero));
            camera.FaceAnew();
            void Fly(Vector3 speed, int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    camera.Move(speed, 1 / 60f, .8f);
                    camera.Face(there, 1 / 60f);
                }
            }
            Fly(new Vector3(0, 0, 12), 300);
            float rest = (camera.Pose(60).P - there).magnitude;
            Fly(new Vector3(0, 0, -12), 30);
            Check((camera.Pose(60).P - there).magnitude > rest + 2, "back away from them goes at once");
            // Nearer already, such as where T was pressed: it stays as near, and they can come nearer themselves.
            camera.Start(Pose(new Vector3(0, 0, 18)));
            camera.FaceAnew();
            Fly(new Vector3(0, 0, 12), 60);
            Check(Math.Abs((camera.Pose(60).P - there).magnitude - 2) < .01, "who is nearer already stays as near");
            there.z = 19;
            Fly(Vector3.zero, 60);
            Check(Math.Abs((camera.Pose(60).P - there).magnitude - 1) < .01, "and can come nearer");
            // One who runs away is followed.
            camera.Start(Pose(Vector3.zero));
            camera.FaceAnew();
            there.z = 10;
            for (int i = 0; i < 300; i++)
            {
                there.z += 8 / 60f;
                Fly(new Vector3(0, 0, 12), 1);
            }
            float behind = (camera.Pose(60).P - there).magnitude;
            Check(behind > 3 && behind < 7, $"who runs away is followed: {behind:F1} m");
            // Let go of, nothing holds it.
            for (int i = 0; i < 120; i++)
                camera.Move(new Vector3(0, 0, 12), 1 / 60f, .8f);
            Check(camera.Pose(60).P.z > there.z + 5, "let go of, it flies on through them");
        }

        private static void Zooming()
        {
            var zoom = new Zoom();
            // As in the viewer, where a frame passes before anything is seen.
            bool Twice(double at)
            {
                bool twice = zoom.Tap(at, 60);
                zoom.Pass(.01f, 0);
                return twice && zoom.Of(60) == 60 && !zoom.IsOn;
            }
            void Scroll(float notches, float widest = Zoom.Widest)
            {
                zoom.Scroll(notches, zoom.Of(60), widest);
                zoom.Pass(.01f, 0);
            }
            Check(zoom.Of(60) == 60 && !zoom.IsOn, "at first it is the view's own");
            Scroll(1);
            float once = zoom.Of(60);
            Check(once < 60 && once > 50 && zoom.IsOn && zoom.Of(70) == once, "the wheel goes closer, and stays there");
            Scroll(-1);
            Check(Math.Abs(zoom.Of(60) - 60) < .01, "and back");
            Scroll(100);
            Check(zoom.Of(60) == 10, "down to 10 degrees");
            Scroll(-100);
            Check(zoom.Of(60) == 100, "and up to 100");
            Check(!zoom.Tap(5, 60) && zoom.Of(60) == 100 && Twice(5.25), "two taps go back to the view's own");
            Scroll(1);
            Check(!zoom.Tap(5.4, 60) && zoom.IsOn, "a third tap begins anew");
            Check(!zoom.Tap(5.75, 60) && zoom.Tap(6, 60), "taps that are further apart than 0.3 seconds are single ones");
            zoom.Keep(33);
            Check(zoom.Of(60) == 33, "letting go keeps the zoom there was");
            zoom.Keep(120);
            Check(zoom.Of(60) == 120, "also one that the wheel wouldn't go to");
            Scroll(-1);
            Check(zoom.Of(60) == 120, "from which a notch outwards leads nowhere, least of all inwards");
            Scroll(1);
            Check(Math.Abs(zoom.Of(60) - 108) < .001, "and one inwards goes as far as any");
            Scroll(float.NaN);
            Check(Math.Abs(zoom.Of(60) - 108) < .001, "and nothing that is no number");
            zoom.Reset();
            Check(zoom.Of(60) == 60, "a change of view ends it");

            Scroll(-100, 150);
            Check(zoom.Of(60) == 150, "it can be told to go further out");
            zoom.Limit(170);
            zoom.Limit(120);
            zoom.Pass(.01f, 0);
            Check(zoom.Of(60) == 120, "and comes in when that is less than before");
            zoom.Reset();
            zoom.Limit(50);
            Check(zoom.Of(60) == 60 && !zoom.IsOn, "the view's own always stays");
            Scroll(3);
            zoom.Tap(20, 60);
            Check(zoom.Tap(20.1, 60) && zoom.Of(60) < 50, "two taps begin at what is seen");
            zoom.Reset();
            Scroll(2);
            float two = zoom.Of(60);
            zoom.Reset();
            Scroll(1);
            Scroll(1);
            Check(Math.Abs(zoom.Of(60) - two) < .001, "a step of 2 is as far as two of 1");
        }

        /// <summary>With some softness it takes a while, the same at every frame rate.</summary>
        private static void SmoothZooming()
        {
            float After(float seconds, int frames, float smoothness)
            {
                var one = new Zoom();
                one.Scroll(5, 60);
                for (int i = 0; i < frames; i++)
                    one.Pass(seconds / frames, smoothness);
                return one.Of(60);
            }
            var zoom = new Zoom();
            zoom.Scroll(5, 60);
            float to = After(1, 1, 0);
            Check(Math.Abs(to - 60 * Math.Pow(.9, 5)) < .001 && Math.Abs(zoom.Of(60) - 60) < .001, "it begins at what is seen, and without softness is there in one frame");
            Check(After(.1f, 1, 1) < 60 && After(.3f, 3, 1) < After(.1f, 1, 1) && After(1, 60, 1) < to + .6 && After(1, 60, 1) > to && After(3, 60, 1) == to, "in about a second it is nearly there, and in the end exactly");
            Check(Math.Abs(After(.5f, 5, 1) - After(.5f, 500, 1)) < .001, "at any frame rate");
            zoom.Pass(.2f, 1);
            float on = zoom.Of(60);
            zoom.Scroll(-5, on);
            Check(Math.Abs(zoom.Of(60) - on) < .001, "turned the other way meanwhile it goes on from there");
            for (int i = 0; i < 300; i++)
                zoom.Pass(.01f, 1);
            Check(Math.Abs(zoom.Of(60) - 60) < .001, "to where all notches together lead");
            zoom.Scroll(5, 60);
            zoom.Pass(5, 1);
            zoom.Tap(1, 70);
            Check(zoom.Tap(1.1, 70) && Math.Abs(zoom.Of(70) - to) < .001 && !zoom.IsOn, "two taps lead back from what is seen");
            zoom.Pass(.3f, 1);
            Check(zoom.Of(70) > to + 5 && zoom.Of(70) < 70, "softly");
            zoom.Scroll(1, zoom.Of(70));
            Check(zoom.IsOn && zoom.Of(70) > to + 5 && zoom.Of(70) < 70, "the wheel can stop that");
            zoom.Pass(0, 0);
            zoom.Tap(2, 70);
            zoom.Tap(2.1, 70);
            zoom.Pass(5, 1);
            Check(zoom.Of(70) == 70 && zoom.Of(80) == 80, "then it is the view's own, whatever that is by then");
            zoom.Scroll(5, 60);
            zoom.Keep(45);
            Check(zoom.Of(60) == 45, "letting go of the player stops it where it is");
            zoom.Scroll(5, 45);
            zoom.Reset();
            Check(zoom.Of(60) == 60, "and another view begins without it");
            zoom.Scroll(5, 60);
            zoom.Pass(float.NaN, 1);
            zoom.Pass(.1f, float.NaN);
            Check(float.IsFinite(zoom.Of(60)), "nothing that is no number gets in");
        }

        private const string Cliff = "a0000000000000000000000000000001", Bridge = "b0000000000000000000000000000002";

        private static void Spots()
        {
            string file = Sample.TempPath("txt");
            var spots = new SavedSpots(file);
            Check(!spots.TryGet(Cliff, 1, out _), "at first nothing is saved");
            CameraPose first = Pose(new Vector3(12.5f, -3.25f, 1000.125f), 91.5f, -12.25f, 42.5f), second = Pose(Vector3.one);
            spots.Save(Cliff, "Seaside Cliff", 1, first);
            spots.Save(Cliff, "Seaside Cliff", 9, second);
            spots.Save(Bridge, "A # in its\nname", 1, second);
            Check(spots.TryGet(Cliff, 1, out CameraPose got) && Same(got, first, .002) && !spots.TryGet(Cliff, 2, out _), "a spot is there again as it was");
            Check(spots.Flush(5000) && spots.Problem == null, "it is written");
            var again = new SavedSpots(file);
            Check(again.TryGet(Cliff, 1, out got) && Same(got, first, .002) && again.TryGet(Cliff, 9, out got) && Same(got, second, .002) && again.TryGet(Bridge, 1, out _), "also the next time, each on its own hole");
            string text = System.IO.File.ReadAllText(file);
            Check(text.Contains("Seaside Cliff") && text.Contains("12.5") && text.Split('\n').Length < 8, "and a person can read it: " + text);
            again.Save(Cliff, "Seaside Cliff", 1, second);
            Check(again.Flush(5000) && new SavedSpots(file).TryGet(Cliff, 1, out got) && Same(got, second, .002) && System.IO.File.ReadAllLines(file).Length == text.TrimEnd().Split('\n').Length, "a spot that is saved again takes the place of the old one");
            Check(System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(file), System.IO.Path.GetFileName(file) + "*").Length == 1, "nothing else is left behind");
        }

        private static void BadSpots()
        {
            string file = Sample.TempPath("txt");
            System.IO.File.WriteAllText(file, string.Join("\r\n", "my best ones", "", Cliff + " 1 1 2 3 90 10 60", Cliff + " 2 1 2", Cliff + " x 1 2 3 90 10 60", Cliff + " 3 NaN 2 3 90 10 60", Cliff + " 4 1 2 3 90 10 1e9",
                Cliff + " 5 1e30 2 3 90 10 60", Cliff + " 12 1 2 3 90 10 60", "\0\0\0\u0001", Cliff + " 6 1 2 3 90 10 60 # with words"));
            var spots = new SavedSpots(file);
            string there = string.Join(" ", Enumerable.Range(0, 14).Where(i => spots.TryGet(Cliff, i, out _)));
            Check(there == "1 4 6", "damaged lines cost only themselves: " + there);
            Check(spots.TryGet(Cliff, 4, out CameraPose pose) && pose.Fov == 179, "and a zoom is kept to what a camera can see");
            spots.Save(Cliff, "Cliff", 7, Pose(Vector3.zero));
            spots.Flush(5000);
            Check(System.IO.File.ReadAllText(file).StartsWith("my best ones") && new SavedSpots(file).TryGet(Cliff, 1, out _), "what somebody wrote there stays");

            string folder = Sample.TempPath("folder");
            spots = new SavedSpots(System.IO.Path.Combine(folder, "new", "spots.txt"));
            spots.Save(Cliff, "Cliff", 1, Pose(Vector3.zero));
            Check(spots.Flush(5000) && spots.Problem == null && System.IO.File.Exists(System.IO.Path.Combine(folder, "new", "spots.txt")), "its folder is made when there is none");
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "file"), "");
            spots = new SavedSpots(System.IO.Path.Combine(folder, "file", "spots.txt"));
            spots.Save(Cliff, "Cliff", 1, Pose(Vector3.zero));
            Check(spots.Flush(5000) && spots.Problem != null && spots.TryGet(Cliff, 1, out _), "when it can't be written that is told, and the spot is there until the game closes");
            System.IO.File.WriteAllText(file, new string('x', 3_000_000));
            spots = new SavedSpots(file);
            Check(!spots.TryGet(Cliff, 1, out _), "a file that is far too big isn't read");
            spots.Save(Cliff, "Cliff", 1, Pose(Vector3.zero));
            Check(spots.TryGet(Cliff, 1, out _) && spots.Flush(5000) && spots.Problem != null && new System.IO.FileInfo(file).Length == 3_000_000, "nor written over");
        }

        private static void SpotsOfTwoGames()
        {
            string file = Sample.TempPath("txt");
            CameraPose here = Pose(Vector3.one), there = Pose(new Vector3(5, 6, 7));
            SavedSpots ours = new SavedSpots(file), theirs = new SavedSpots(file);
            var patient = new SavedSpots(file);
            Check(!patient.TryGet("late", 5, out _), "a spot that nobody has saved isn't there");
            var elsewhere = new SavedSpots(file);
            elsewhere.Save("late", "Late", 5, new CameraPose { P = new Vector3(1, 2, 3), R = Quaternion.identity, Fov = 50 });
            Check(elsewhere.Flush(5000) && !patient.TryGet("late", 5, out _), "what is written meanwhile isn't looked for in the middle of a replay");
            patient.ReadAgain();
            Check(patient.TryGet("late", 5, out _), "but the next replay has it");
            patient.Save("late", "Late", 6, new CameraPose { P = new Vector3(1, 2, 3), R = Quaternion.identity, Fov = 50 });
            patient.ReadAgain();
            Check(patient.TryGet("late", 6, out _) && patient.Flush(5000), "and one that may not be written yet isn't lost by it");
            Check(!ours.TryGet(Cliff, 1, out _) && !theirs.TryGet(Cliff, 1, out _), "two copies of the game have read the file");
            ours.Save(Cliff, "Cliff", 1, here);
            ours.Flush(5000);
            theirs.Save(Cliff, "Cliff", 2, there);
            theirs.Flush(5000);
            System.IO.File.AppendAllText(file, "a note of mine\n");
            ours.Save(Bridge, "Bridge", 1, there);
            ours.Flush(5000);
            var after = new SavedSpots(file);
            Check(after.TryGet(Cliff, 1, out _) && after.TryGet(Cliff, 2, out _) && after.TryGet(Bridge, 1, out _), "what one of them saves the other leaves there");
            Check(System.IO.File.ReadAllText(file).Contains("a note of mine") && System.IO.File.ReadAllLines(file).Count(line => line.StartsWith("#")) == 1, "and what somebody wrote meanwhile, too");
            theirs.Save(Cliff, "Cliff", 1, there);
            theirs.Flush(5000);
            Check(new SavedSpots(file).TryGet(Cliff, 1, out CameraPose got) && Same(got, there, .002), "of the same spot the last one counts");

            // It can't be written for a while.
            string folder = Sample.TempPath("folder"), blocked = System.IO.Path.Combine(folder, "spots.txt");
            System.IO.Directory.CreateDirectory(blocked);
            ours = new SavedSpots(blocked);
            ours.Save(Cliff, "Cliff", 1, here);
            ours.Save(Cliff, "Cliff", 2, here);
            Check(ours.Flush(5000) && ours.Problem != null, "a spot that can't be written");
            System.IO.Directory.Delete(blocked);
            ours.Save(Cliff, "Cliff", 1, there);
            after = new SavedSpots(blocked);
            Check(ours.Flush(5000) && ours.Problem == null && after.TryGet(Cliff, 2, out _) && after.TryGet(Cliff, 1, out got) && Same(got, there, .002), "is written along with the next one");
        }

        private static void Following()
        {
            Vector3 cart = new Vector3(0, 0, 100), ball = new Vector3(7, 1, 7);
            HoleTimeline hole = new HoleOf().Player(1, "Mossy").Player(2, "Ghost")
                .Here(1, EntityKind.Player).Here(2, EntityKind.Player).Here(9, EntityKind.Spawned).Here(3, EntityKind.Ball, owner: 1)
                .Pose(1, 0, Somewhere, 30).Pose(1, 2, Somewhere + Vector3.right * 200, 30, Mark.Jump).Pose(1, 4, Vector3.up, 90, carrier: 9).Pose(1, 6, Somewhere, 0, Mark.Jump)
                .Pose(2, 0, Somewhere).Pose(9, 0, cart, 45).Pose(3, 0, ball)
                .Step(1, StepKind.Look, 0, Visible).Step(1, StepKind.Look, 7, Swings).Step(1, StepKind.Look, 8, Aims).Step(1, StepKind.RightHand, 8, (int)EquipmentType.FreezeBomb).Step(1, StepKind.RightHand, 8.5, (int)EquipmentType.Railgun)
                .Step(1, StepKind.RightHand, 9, (int)EquipmentType.Wall).Step(1, StepKind.RightHand, 9.5, (int)EquipmentType.ThunderstormWhole).Number(1, 16, 7, .5f).Plays(1, 1, 7, 5).Plays(1, 1, 7.2, -1529445479).Plays(1, 1, 7.8, 5)
                .Step(3, StepKind.Shown, 0, 1).Step(3, StepKind.Shown, 5, 0).Make(10);
            Watchables all = new Watchables(hole);
            Watchable mossy = all.All.Find(one => one.Name == "Mossy"), ghost = all.All.Find(one => one.Name == "Ghost");
            Followed At(double time, bool itsBall = false) => Followed.Find(hole, mossy, itsBall, Ticks.From(time), out Followed found) ? found : default;
            Check(At(1).P == Somewhere && At(1).Kind == FollowedKind.Player && At(1).Size == 1, "a player is followed where they are");
            Followed riding = At(5);
            Check(riding.P == cart && riding.Kind == FollowedKind.Cart && riding.Thing.Id == 9, "in a cart it is the cart, as in the game");
            Check(At(3, true).P == ball && At(3, true).Kind == FollowedKind.Ball && At(9, true).Seen < Ticks.From(5) && At(9, true).P == ball, "their ball, or where it was last");
            var hidden = new HoleOf().Player(1, "Mossy").Here(1, EntityKind.Player).Here(3, EntityKind.Ball, owner: 1).Pose(1, 0, Somewhere).Pose(3, 0, ball).Step(1, StepKind.Look, 0, Visible).Step(3, StepKind.Shown, 0, 1);
            for (int i = 1; i < 3000; i++)
                hidden.Step(3, StepKind.Shown, i * .01, 0);
            HoleTimeline flicker = hidden.Make(40);
            Check(Followed.Find(flicker, new Watchables(flicker).All[1], true, Ticks.From(20), out Followed instead) && instead.Kind == FollowedKind.Player && instead.P == Somewhere, "when nobody can tell where it was, it is the player");
            Check(!Followed.Find(hole, ghost, false, 0, out _) && !Followed.Find(hole, ghost, true, 0, out _) && !Followed.Find(hole, all.All[0], false, 0, out _), "nothing of somebody who never shows, has no ball or no body");

            bool Cut(double from, double to) => Followed.IsCut(At(from), At(to));
            Check(!Cut(.5, 1.5) && Cut(1.9, 2.1) && Cut(2.1, 1.9) && !Cut(2.1, 3), "somebody who is suddenly elsewhere isn't followed there, in either direction");
            Check(Cut(3.9, 4.1) && Cut(5.9, 6.1) && !Cut(4.1, 5) && !Cut(5, 5), "nor on getting into a cart, or out of it");

            Check(At(1).Aims == Stance.None && At(7.5).Aims == Stance.Swing && At(7.5).Charge == .5f, "what they aim, and how far they have drawn back");
            Check(At(7.1).Charge == 0 && At(7.9).Charge == 0, "but not how far they did for the swing before");
            Check(At(8.2).Aims == Stance.FreezeBomb && At(8.7).Aims == Stance.Swing && At(9.2).Aims == Stance.Wall && At(9.7).Aims == Stance.Thunderstorm, "with some items the game's camera goes somewhere else");
            hole = new HoleOf().Player(1, "Big").Here(1, EntityKind.Player).Pose(1, 0, Somewhere).Step(1, StepKind.Look, 0, Visible).Make(1);
            Check(Followed.Find(hole, new Watchables(hole).All[1], false, 0, out Followed big) && big.Size == 1, "without a saved size they have their own");
        }

        private static void Offsets()
        {
            var aside = new Offset { Way = new Vector3(1, -1, 0), Distance = -2 };
            var move = new OffsetMove();
            Check(move.Now.Distance == 0 && move.Now.Way == Vector3.zero, "at first the camera is where it is");
            move.Begin(aside, .2f, false);
            move.Step(.1f);
            Check(Math.Abs(move.Now.Distance + 1.5f) < 1e-4 && Math.Abs(move.Now.Way.x - .75f) < 1e-4 && move.IsOn, "it goes aside for aiming, first quickly: " + move.Now.Distance);
            move.Step(.2f);
            Check(move.Now.Distance == -2 && !move.IsOn, "and stays there");
            move.Begin(default, .2f, true);
            move.Step(.1f);
            Check(Math.Abs(move.Now.Distance + 1.5f) < 1e-4, "back it goes slowly first: " + move.Now.Distance);
            move.Begin(aside, 0, false);
            move.Step(0);
            Check(move.Now.Distance == -2, "in no time it is there at once");
        }
    }
}
