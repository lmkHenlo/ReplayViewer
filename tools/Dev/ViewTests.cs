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
            Leaving();
            WhoIsWatched();
            LastPlaces();
            LookingAngles();
        }

        private static ViewChoice Views(int players, int me = 0, Func<int, bool> here = null, Func<int, bool> left = null) =>
            new ViewChoice(players, me, here ?? (_ => true), left ?? (_ => false));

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
            v.Show(ViewKind.Player);
            Check(v.IsOwn, "and can be asked for");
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

            internal HoleOf Here(int id, EntityKind kind, double from = 0, double? until = null, int owner = 0)
            {
                (from == 0 ? _first : _all).Entities.Add(new EntitySample { Id = id, Kind = kind, Time = Ticks.From(from), Here = true, Key = kind.ToString(), Owner = owner });
                if (until != null)
                    _all.Entities.Add(new EntitySample { Id = id, Kind = kind, Time = Ticks.From(until.Value), Key = kind.ToString(), Owner = owner });
                return this;
            }

            internal HoleOf Step(int id, StepKind kind, double time, int value)
            {
                _all.Steps.Add(new StepSample { Id = id, Kind = kind, Time = Ticks.From(time), Value = value, Text = "" });
                return this;
            }

            internal HoleOf Number(int id, int slot, double time, float value)
            {
                _all.Numbers.Add(new NumberSample { Id = id, Slot = (byte)slot, Time = Ticks.From(time), Value = value });
                return this;
            }

            /// <param name="yaw">In degrees, clockwise from north.</param>
            internal HoleOf Pose(int id, double time, Vector3 at, double yaw = 0, Mark mark = Mark.None, int carrier = 0)
            {
                _all.Poses.Add(new PoseSample { Id = id, Time = Ticks.From(time), P = at, R = Rotation.FromAngles((float)yaw, 0), Mark = mark, Carrier = carrier });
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
            string Seen(EntityTrack one, double time) => LastSeen.Of(one, Ticks.From(time), out int seen) ? $"{seen / (double)Ticks.PerSecond:0.0}" : "never";
            Check(Seen(player, 3) == "3.0" && Seen(player, 7) == "7.0", "while somebody shows, the camera is with them as they are now");
            Check(Seen(player, 5) == "4.0" && Seen(player, 5.9) == "4.0", "while they are hidden, it stays where they last showed");
            Check(Seen(player, 9.5) == "9.0", "and so it does after they have left");
            Check(Seen(player, 0) == "2.0" && Seen(player, 1.5) == "2.0", "before they first show, it waits where they will");
            Check(Seen(hole.Entity(2), 3) == "never", "somebody who never shows has no place to wait at");
            Watchable mossy = new Watchables(hole).All.Find(one => one.Name == "Mossy");
            string Ball(double time) => mossy.BallAt(Ticks.From(time)) is EntityTrack ball ? ball.Id + " at " + Seen(ball, time) : "none";
            Check(Ball(2) == "3 at 2.0" && Ball(4) == "3 at 3.0" && Ball(6) == "4 at 6.0" && Ball(8) == "4 at 7.0", "of several balls it is the one that shows, or that showed last: " + Ball(4) + ", " + Ball(8));
            Check(new Watchables(hole).All.Find(one => one.Name == "Pip").BallAt(0) == null, "and none for somebody without");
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
    }
}
