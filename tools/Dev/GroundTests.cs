using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>What lies ahead of a swing, for players who didn't record the replay and for replays that miss it.</summary>
    internal static partial class Tests
    {
        private static readonly SwingReach Club = new SwingReach
        {
            Center = new Vector3(.86f, .45f, .2f), Size = new Vector3(.6f, 2.1f, 1.7f), GiantCenter = new Vector3(.8f, 1, 1.1f), GiantSize = new Vector3(1.8f, 4.1f, 3.6f), BallRadius = .13f,
        };
        /// <summary>The ball beside somebody who looks that way.</summary>
        private static Vector3 Beside(Vector3 player, float yaw = 0) => player + Rotation.FromAngles(yaw, 0) * new Vector3(.86f, 0, .2f);

        /// <summary>Their ball flies from a time on, as it is recorded: 30 places a second.</summary>
        private static HoleOf Flies(HoleOf hole, Vector3 from, double at, double degrees, double speed, double yaw = 0)
        {
            double up = speed * Math.Sin(degrees * Math.PI / 180), ahead = speed * Math.Cos(degrees * Math.PI / 180);
            hole.Pose(TheirBall, at, from);
            for (int i = 1; i <= 40; i++)
            {
                double t = i / 30.0;
                hole.Pose(TheirBall, at + t, from + new Vector3((float)(ahead * t * Math.Sin(yaw * Math.PI / 180)), (float)Math.Max(up * t - 9.81 * t * t / 2, degrees > 0 ? -50 : 0), (float)(ahead * t * Math.Cos(yaw * Math.PI / 180))));
            }
            return hole;
        }

        private static SwingAngles AnglesOf(HoleOf hole, double length = 20)
        {
            var views = new ScreensOf(hole.Make(length));
            return new SwingAngles(views.Hole, views.Hole.Entity(Other), views.Of(Other), _ => views.Hole.Entity(TheirBall));
        }

        private static void AnglesOfOthers()
        {
            float At(HoleOf hole, double time) => AnglesOf(hole).At(Ticks.From(time));
            foreach (int degrees in new[] { 10, 15, 30, 40, 45, 60 })
                foreach (int speed in new[] { 15, 70 })
                {
                    HoleOf hit = Flies(DrawsBack(Pair(), 2, 2.8, true), AtTheirBall, 2.95, degrees, speed);
                    Check(Near(At(hit, 1.8), degrees, .01) && Near(At(hit, 2.5), degrees, .01) && Near(At(hit, 2.9), degrees, .01), $"a ball says how steeply it was hit, from when they began to aim: {At(hit, 2.5)} for {degrees} at {speed} m/s");
                }
            float odd = At(Flies(DrawsBack(Pair(), 2, 2.8, true), AtTheirBall, 2.95, 52.3, 40), 2.5);
            Check(Near(odd, 52.3, 1) && odd == Mathf.Round(odd), "an angle between the steps of the keys stays one, in whole degrees: " + odd);
            Check(At(Flies(DrawsBack(Pair(), 2, 2.8, true, state: DrawsPutt), AtTheirBall, 2.95, 0, 6), 2.5) == 0, "the animation says that it is a putt");
            Check(At(DrawsBack(Pair(), 2, 2.8, false, state: DrawsPutt), 2.5) == 0, "also when it is given up");
            Check(At(Flies(DrawsBack(Pair(), 2, 2.8, true), AtTheirBall, 2.95, 3, 9), 2.5) == 10, "nothing else is flatter than 10 degrees");
            foreach (int degrees in new[] { 77, 80 })
                Check(At(Flies(DrawsBack(Pair(), 2, 2.8, true), AtTheirBall, 2.95, degrees, 40), 2.5) == 45, $"what goes nearly straight up was no swing: {degrees}");
            foreach (float down in new[] { .2f, 2 })
            {
                HoleOf falls = DrawsBack(Pair(), 2, 2.8, true);
                for (int i = 0; i <= 20; i++)
                    falls.Pose(TheirBall, 2.95 + i / 30.0, AtTheirBall + new Vector3(0, -down * i * .5f, i * .5f));
                Check(At(falls, 2.5) == 45, $"nor was what goes down: {down} m for each ahead");
            }

            Check(At(Pair(), 1) == 45 && At(DrawsBack(Pair(), 2, 2.8, true), 2.5) == 45, "without anything to go by it is what most swing at");
            HoleOf two = DrawsBack(Flies(DrawsBack(Pair(), 2, 2.8, true), AtTheirBall, 2.95, 60, 40), 8, 8.5, true);
            Check(At(two, 8.2) == 60 && At(two, 6) == 60 && At(two, 15) == 60, "a swing that misses has the angle of the one before");
            HoleOf putts = DrawsBack(DrawsBack(Flies(DrawsBack(Pair(), 2, 2.8, true), AtTheirBall, 2.95, 30, 30), 8, 8.5, true, state: DrawsPutt), 12, 12.5, false);
            Check(At(putts, 8.2) == 0 && At(putts, 12.2) == 30, "a putt says nothing about the next swing that is none");

            HoleOf again = DrawsBack(DrawsBack(Pair(), 2, 2.5, true, state: DrawsPutt), 2.9, 3.6, true);
            Check(At(again, 2.45) == 0 && At(again, 3) == 45, "a swing right after a putt that missed is a swing: " + At(again, 3));

            var many = new ScreenTrack();
            for (int i = 0; i < 400_000; i++)
                many.Add(new ScreenSample { Slot = ScreenSlots.MeterPhase, Time = i / 8, Value = i % 2 == 0 ? MeterState.Charging : MeterState.Released }, new MemoryBudget());
            var still = new ScreensOf(Pair().Make(20));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            new SwingAngles(still.Hole, still.Hole.Entity(Other), many, _ => still.Hole.Entity(TheirBall)).At(5);
            Check(clock.ElapsedMilliseconds < 1000, $"a file with more swings than anybody can make takes no time: {clock.ElapsedMilliseconds} ms");

            Check(At(Flies(DrawsBack(Pair(), 2, 2.8, true), AtTheirBall, 2.95, 30, 40, yaw: 100), 2.5) == 45, "a ball that goes another way was hit by something else");
            Check(At(Flies(DrawsBack(Pair().Pose(TheirBall, 0, AtThem + new Vector3(30, 0, 0)), 2, 2.8, true), AtThem + new Vector3(30, 0, 0), 2.95, 30, 40), 2.5) == 45, "and so was one that is far away");
            Check(At(Flies(DrawsBack(Pair(), 2, 2.8, true), AtTheirBall, 4.5, 30, 40), 2.5) == 45, "or that leaves much later");
            Check(Near(AnglesOf(Flies(DrawsBack(Pair(), 2, 2.8, true), AtTheirBall, 2.95, 30, 40), 2.97).At(Ticks.From(2.5)), 45, .01), "at the very end of a hole nothing is known, and nothing fails");
            var noBall = new ScreensOf(DrawsBack(Pair(), 2, 2.8, true).Make(20));
            Check(new SwingAngles(noBall.Hole, noBall.Hole.Entity(Other), noBall.Of(Other), _ => null).At(Ticks.From(2.5)) == 45, "nor without a ball");
            Check(new SwingAngles(noBall.Hole, noBall.Hole.Entity(You), new ScreenTrack(), _ => null).At(0) == 45, "nor for somebody who never aims");
        }

        private static void SwingsThatDiffer()
        {
            var swing = new SwingPlace { Player = 3, Ball = new Vector3(1, 2, 3), Yaw = 359.95f, Degrees = 45 };
            bool Other(Func<SwingPlace, SwingPlace> change) => change(swing).IsOther(swing);
            Check(!Other(s => s) && !Other(s => { s.Ball.x += .005f; return s; }) && !Other(s => { s.Yaw = .02f; return s; }), "what nobody could see on the meter isn't worked out again");
            Check(Other(s => { s.Ball.z += .02f; return s; }) && Other(s => { s.Yaw = .15f; return s; }) && Other(s => { s.Degrees = 50; return s; }) && Other(s => { s.Kind = SwingKind.Giant; return s; }) && Other(s => { s.Player = 4; return s; }), "what somebody could is");
        }

        /// <summary>The rule on how far swings go is a number of the file, and what the game works out with it goes on until the ball is down.</summary>
        private static void StrengthOfSwings()
        {
            float Of(params (string, float)[] rules) => GroundAhead.Strength(rules, "SwingPower");
            Check(Of() == 1 && Of(("Wind", 3)) == 1 && Of(("Wind", 3), ("SwingPower", 1.5f)) == 1.5f && Of(("SwingPower", .25f)) == .25f, "swings are as strong as the rule says");
            Check(Of(("SwingPower", 1e30f)) == 100 && Of(("SwingPower", -5)) == 0, "but never more than a match could have");
        }

        private static void BallInReach()
        {
            Quaternion north = Quaternion.identity, east = Rotation.FromAngles(90, 0);
            Check(Club.Has(Beside(AtThem), AtThem, north, false) && !Club.Has(AtThem, AtThem, north, false) && !Club.Has(AtThem + new Vector3(3, 0, 0), AtThem, north, false), "a club hits what is beside the player");
            Check(Club.Has(Beside(AtThem, 90), AtThem, east, false) && !Club.Has(Beside(AtThem), AtThem, east, false), "as they are turned");
            Check(Club.Has(AtThem + new Vector3(1.28f, .5f, 0), AtThem, north, false) && !Club.Has(AtThem + new Vector3(1.3f, .5f, 0), AtThem, north, false), "a ball that is touched counts");
            Check(Club.Has(AtThem + new Vector3(0, 0, 2.5f), AtThem, north, true) && !Club.Has(AtThem + new Vector3(0, 0, 2.5f), AtThem, north, false), "a giant reaches further");
        }

        /// <summary>Says what it is asked, and answers a frame later, like the real one.</summary>
        private sealed class MadeUpGround : IGroundGuess
        {
            internal readonly List<SwingPlace> Asked = new List<SwingPlace>();
            internal int Rested, Gone;
            internal float Flag = .5f;
            private Ground _next;

            public Ground At(in SwingPlace swing, int time)
            {
                Ground now = _next;
                Asked.Add(swing);
                _next = new Ground { FlagPower = Flag, Time = time };
                // Not in the order they are drawn.
                _next.Marks.Add(new GroundMark { Layer = -1, Hazard = -1, OutOfBounds = 0, Start = .5f, End = 1 });
                _next.Marks.Add(new GroundMark { Layer = 4, Hazard = -1, OutOfBounds = -1, Start = 0, End = .5f });
                return now;
            }

            public void Rest()
            {
                _next = null;
                Rested++;
            }

            public void LetGo() => Gone++;
        }

        private static HoleOf Ready(HoleOf hole) => hole.Pose(TheirBall, 0, Beside(AtThem)).Pose(YourBall, 0, Beside(AtYou));

        private static void GroundOfEveryone()
        {
            var cup = new Vector3(Beside(AtThem).x + 100, 0, 100.2f);
            var views = new ScreensOf(Flies(DrawsBack(Ready(Pair()), 2, 2.8, true), Beside(AtThem), 2.95, 30, 40).Make(20));
            var guess = new MadeUpGround();
            var ahead = new GroundAhead(views.Hole, cup, Club, guess);
            void Look(double time, int player = Other, ViewKind kind = ViewKind.Player) { WhoseScreen whose = views.At(kind, player, time); ahead.Look(Ticks.From(time), whose, whose.Meter); }

            Look(1);
            Check(guess.Asked.Count == 0 && ahead.Marks.Count == 0 && !ahead.HasFlag, "nothing is worked out while nobody aims");
            Look(1.8);
            Check(guess.Asked.Count == 1 && ahead.Marks.Count == 0 && !ahead.HasFlag, "nothing shows until it is known");
            Look(1.81);
            SwingPlace asked = guess.Asked[1];
            Check(asked.Player == Other && asked.Kind == SwingKind.Regular && asked.Degrees == 30 && Near(asked.Yaw, 0, .01) && (asked.Ball - Beside(AtThem)).magnitude < .001f, "it is asked for the swing that they made from there");
            Check(ahead.Marks.Count == 2 && ahead.Marks[0].Layer == 4 || ahead.Marks.Count == 2 && ahead.Marks[1].Layer == 4, "then the ground ahead shows for another player");
            Check(ahead.Marks.Select(m => m.Layer).SequenceEqual(InOrder(ahead.Marks).Select(m => m.Layer)), "in the order in which the game draws it");
            Check(ahead.HasFlag && Near(ahead.FlagYaw, 45, .1) && Near(ahead.FlagPower, .5, .001), "with the flag to the side where the hole is: " + ahead.FlagYaw);
            guess.Flag = -1;
            Look(1.82);
            Look(1.83);
            Check(!ahead.HasFlag && ahead.Marks.Count == 2, "no flag when no power reaches it");
            int before = guess.Asked.Count;
            Look(3.2);
            Check(guess.Asked.Count == before && ahead.Marks.Count == 0 && guess.Rested > 0, "once the ball has gone there is nothing ahead of the club");
            foreach (ViewKind kind in new[] { ViewKind.FirstPerson, ViewKind.ThirdPerson, ViewKind.Ball })
            {
                Look(1.8, kind: kind);
                Look(1.81, kind: kind);
                Check(ahead.Marks.Count == 2, $"it shows in {kind}, too");
            }

            // Given up: the meter fades with what it had.
            views = new ScreensOf(DrawsBack(Ready(Pair()), 2, 2.8, false).Make(20));
            ahead = new GroundAhead(views.Hole, cup, Club, guess = new MadeUpGround());
            NumberTrack opens = views.Of(Other).Slot(ScreenSlots.MeterOpen);
            double closes = opens.Times[opens.Count - 1] / (double)Ticks.PerSecond;
            Look(closes - .01);
            Look(closes + .05);
            Check(opens.Values[opens.Count - 1] == 0 && ahead.Marks.Count == 2 && ahead.HasFlag, "the ground stays while the meter goes");

            // A replay from before this: your own marks are missing, or stand there from another swing.
            HoleOf Mine() => Ready(Pair()).Screen(ScreenSlots.MeterOpen, 0, 1).Screen(ScreenSlots.Angle, 0, 40).Screen(ScreenSlots.MarkCount, 0, 1).Screen(ScreenSlots.Marks, 0, new GroundMark { Layer = 9, Hazard = -1, OutOfBounds = -1 }.Kind)
                .Screen(ScreenSlots.Marks + 1, 0, .1f).Screen(ScreenSlots.Marks + 2, 0, .9f).Screen(ScreenSlots.FlagShown, 0, 1).Screen(ScreenSlots.FlagPower, 0, .7f);
            views = new ScreensOf(Mine().Make(10));
            ahead = new GroundAhead(views.Hole, cup, Club, guess = new MadeUpGround());
            Look(1, You);
            Look(1.01, You);
            Check(guess.Asked.Last().Degrees == 40 && ahead.Marks.Count == 2 && ahead.Marks.All(m => m.Layer != 9) && !ahead.HasFlag, "OldMarksAreNotTrusted: they are worked out with the angle that you had, and the flag is the saved one");
            views = new ScreensOf(Mine().Screen(ScreenSlots.MarksAreSaved, 0, 1).Make(10));
            ahead = new GroundAhead(views.Hole, cup, Club, guess = new MadeUpGround());
            Look(1, You);
            Look(1.01, You);
            Check(guess.Asked.Count == 0 && ahead.Marks.Count == 1 && ahead.Marks[0].Layer == 9 && !ahead.HasFlag, "NewOwnMarksAreUsed: what this version saves counts as it is");
            views = new ScreensOf(Mine().Make(10));
            ahead = new GroundAhead(views.Hole, cup, Club, guess = new MadeUpGround());
            Look(1, You);
            ahead.GiveUp();
            Look(1.01, You);
            Check(guess.Gone == 1 && ahead.Marks.Count == 1 && ahead.Marks[0].Layer == 9, "when it can't be worked out, what is saved still shows");
            ahead.GiveUp();
            Check(guess.Gone == 1, "and it is let go of once");

            var report = new GroundReport();
            views = new ScreensOf(Mine().Screen(ScreenSlots.MarksAreSaved, 0, 1).Make(10));
            ahead = new GroundAhead(views.Hole, cup, Club, guess = new MadeUpGround(), report);
            Look(1, You);
            Look(1.01, You);
            Look(1.02, You);
            Check(ahead.Marks.Count == 1 && ahead.Marks[0].Layer == 9 && !ahead.HasFlag && report.Line().Contains("for 2 looks") && report.Line().Contains("20.0% of the meter off"), "for the report your own are worked out as well, and what shows stays the saved one: " + report.Line());
        }

        private static List<GroundMark> InOrder(List<GroundMark> marks)
        {
            var sorted = new List<GroundMark>(marks);
            GroundMark.PutInOrder(sorted);
            return sorted;
        }

        private static void GroundInTheReport()
        {
            GroundMark Mark(int layer, float from, float to) => new GroundMark { Layer = layer, Hazard = -1, OutOfBounds = -1, Start = from, End = to };
            var report = new GroundReport();
            Check(report.Line() == null, "nothing is said when nothing was compared");
            report.Add(new List<GroundMark>(), new List<GroundMark> { Mark(1, 0, 1) });
            Check(report.Line().Contains("none in 1 more, and 1 of those"), "what is made up where the game had none is said: " + report.Line());
            report.Add(new List<GroundMark> { Mark(1, 0, .5f), Mark(2, .5f, 1) }, new List<GroundMark> { Mark(1, 0, .6f), Mark(2, .6f, 1) });
            report.Add(new List<GroundMark> { Mark(1, 0, 1) }, new List<GroundMark> { Mark(1, 0, 1) });
            report.AddFlag(.5f, .52f);
            report.AddFlag(.5f, -1);
            report.AddFlag(-1, -1);
            Check(report.Line() == "The ground ahead, worked out for 2 looks at your own meter: 95% of it is as the game had it, and 1 are right as a whole. The game had none in 1 more, and 1 of those have some here. The flag is 2.0% of the meter off, and 1 of 2 times only one of them has it.", report.Line());
        }
    }
}
