using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>What the display shows in each view, and what is worked out for players who didn't record the replay.</summary>
    internal static partial class Tests
    {
        private static void OthersTests()
        {
            WhatShowsWhere();
            WhileYouWatched();
            OnTheWayThere();
            WhereDistancesAreFrom();
            ItemsOfEveryone();
            ItemsInAFile();
            ItemsOfOldFiles();
            ItemsOfBadFiles();
            SwingsOfOthers();
            SwingsThatComeUnevenly();
            SwingsLetGoAndGivenUp();
            StrongSwings();
            SwingsOfBadFiles();
            NoFileTakesLong();
            OneThatFails();
            AimsOfOthers();
            ChargesOfOthers();
            OthersHoweverReached();
            AnglesOfOthers();
            BallInReach();
            SwingsThatDiffer();
            StrengthOfSwings();
            GroundOfEveryone();
            GroundInTheReport();
        }

        /// <summary>As the game's settings have them in build 1.5.1-868.</summary>
        private static readonly ChargeRules Rules = new ChargeRules
        {
            SwingSeconds = 1, SwingRest = .05f, SwingOver = .15f, RocketLeast = .5f, RocketFull = 2, GiantLeast = .25f, GiantFull = 1.5f, RailgunSeconds = 1, FireballSeconds = 1.1667f,
        };

        private const int You = 1, Other = 2, YourBall = 3, TheirBall = 4;
        private static readonly Vector3 AtYou = new Vector3(1, 0, 0), AtThem = new Vector3(2, 0, 0), AtYourBall = new Vector3(3, 0, 0), AtTheirBall = new Vector3(4, 0, 0), AtCamera = new Vector3(9, 9, 9);

        /// <summary>You and another, each with a ball. From 5 s to 7 s you watched the other.</summary>
        private static HoleOf Pair() => new HoleOf().InTeams().Player(You, "Henlo", true).Player(Other, "Mossy").Here(You, EntityKind.Player).Here(Other, EntityKind.Player)
            .Here(YourBall, EntityKind.Ball, owner: You).Here(TheirBall, EntityKind.Ball, owner: Other).Pose(You, 0, AtYou).Pose(Other, 0, AtThem).Pose(YourBall, 0, AtYourBall).Pose(TheirBall, 0, AtTheirBall)
            .Step(You, StepKind.Look, 0, Visible).Step(Other, StepKind.Look, 0, Visible).Step(YourBall, StepKind.Shown, 0, 1).Step(TheirBall, StepKind.Shown, 0, 1).Step(You, StepKind.Team, 0, 1).Step(Other, StepKind.Team, 0, 2)
            .Screen(ScreenSlots.Watched, 0, 0).Screen(ScreenSlots.Watched, 5, Other).Screen(ScreenSlots.Watched, 7, 0);

        /// <summary>One hole with all that a view needs to say whose display it has.</summary>
        private sealed class ScreensOf
        {
            internal readonly HoleTimeline Hole;
            internal readonly RebuiltScreens Others;
            private readonly Viewer _viewer;
            private readonly Watchables _people;

            internal ScreensOf(HoleTimeline hole)
            {
                Hole = hole;
                Others = new RebuiltScreens(hole, Rules);
                _viewer = new Viewer(hole);
                _people = new Watchables(hole);
            }

            internal WhoseScreen At(ViewKind kind, int player, double time = 1, bool glides = false) =>
                new WhoseScreen(_viewer, Others, _people.All.Find(one => one.Id == player), player == You, kind, glides, Ticks.From(time));

            internal ScreenTrack Of(int player) => Others.Of(Hole.Entity(player));
        }

        private static readonly ViewKind[] Outside = { ViewKind.ThirdPerson, ViewKind.Ball };

        private static void WhatShowsWhere()
        {
            var views = new ScreensOf(Pair().Make(10));
            ScreenTrack saved = views.Hole.Screen, theirs = views.Of(Other);

            WhoseScreen now = views.At(ViewKind.Player, You);
            Check(now.IsOn && now.IsExact && now.Slots == saved && now.Meter == saved && now.Crosshair == saved && now.Saved == saved && now.Player.Id == You && now.Team == 1 && now.HasBall, "your own view has everything as it was saved");
            now = views.At(ViewKind.Player, Other);
            Check(now.IsOn && !now.IsExact && now.Slots == theirs && now.Meter == theirs && now.Crosshair == theirs && now.Saved == null && now.Player.Id == Other && now.Team == 2 && now.HasBall, "another player's has their slots, meter and crosshair, and nothing that was over your screen");
            foreach (ViewKind kind in Outside)
            {
                now = views.At(kind, You);
                Check(now.IsOn && !now.IsExact && now.Slots == saved && now.Meter == saved && now.Crosshair == null && now.Saved == saved && now.Player.Id == You && now.HasBall == (kind != ViewKind.Ball), $"{kind} of you has your slots, meter and marks, but no crosshair");
                now = views.At(kind, Other);
                Check(now.IsOn && !now.IsExact && now.Slots == theirs && now.Meter == theirs && now.Crosshair == null && now.Saved == null && now.Player.Id == Other && now.HasBall == (kind != ViewKind.Ball), $"{kind} of another has their slots and meter");
            }
            now = views.At(ViewKind.FirstPerson, You);
            Check(now.IsOn && now.IsExact && now.Slots == saved && now.Meter == saved && now.Crosshair == saved && now.Saved == saved && now.Player.Id == You && now.Team == 1 && now.HasBall, "through your eyes there is all that was on your screen");
            now = views.At(ViewKind.FirstPerson, Other);
            Check(now.IsOn && !now.IsExact && now.Slots == theirs && now.Meter == theirs && now.Crosshair == theirs && now.Saved == null && now.Player.Id == Other && now.Team == 2 && now.HasBall, "through another's the same as in their view");
            foreach (int player in new[] { You, Other })
            {
                now = views.At(ViewKind.Free, player);
                Check(now.IsOn && !now.IsExact && now.Slots == null && now.Meter == null && now.Crosshair == null && now.Saved == null && now.Player == null && !now.HasBall && !now.LacksItems, "the free camera follows nobody");
            }
            now = default;
            Check(!now.IsOn && !now.IsExact && now.Slots == null && now.Meter == null && now.Crosshair == null && now.Saved == null && now.Player == null && !now.HasBall && !now.LacksItems, "and while a hole loads, nothing shows");
        }

        private static void WhileYouWatched()
        {
            var views = new ScreensOf(Pair().Make(10));
            ScreenTrack saved = views.Hole.Screen;
            WhoseScreen now = views.At(ViewKind.Player, You, 6);
            Check(now.IsExact && now.Slots == saved && now.Meter == saved && now.Crosshair == saved && now.Player.Id == Other && now.Team == 1, "while you watched somebody, your own view is about them, as it was");
            foreach (ViewKind kind in Outside)
            {
                now = views.At(kind, You, 6);
                Check(now.Slots == views.Of(You) && now.Meter == null && now.Saved == null && now.Player.Id == You, $"but {kind} of you has your own slots, and no meter or marks");
                Check(views.At(kind, You, 4.999).Slots == saved && views.At(kind, You, 7).Meter == saved, "before and after that, all as it was saved");
                Check(views.At(kind, Other, 6).Meter == views.Of(Other), "and the one you watched has theirs as ever");
            }
            now = views.At(ViewKind.FirstPerson, You, 6);
            Check(!now.IsExact && now.Slots == views.Of(You) && now.Meter == null && now.Saved == null && now.Player.Id == You, "nor through your eyes, where what was over your screen then isn't either");
            Check(views.At(ViewKind.FirstPerson, You, 4.999).IsExact && views.At(ViewKind.FirstPerson, You, 7).IsExact, "but before and after that it is");
        }

        private static void OnTheWayThere()
        {
            var views = new ScreensOf(Pair().Make(10));
            ScreenTrack saved = views.Hole.Screen;
            foreach (double time in new[] { 1, 6 })
            {
                WhoseScreen own = views.At(ViewKind.Player, You, time, glides: true);
                Check(!own.IsExact && own.Crosshair == null && own.Slots == saved && own.Meter == saved, "while the camera glides to your view your slots and meter are there, and what belongs to the exact view waits");
            }
            WhoseScreen eyes = views.At(ViewKind.FirstPerson, You, glides: true);
            Check(!eyes.IsExact && eyes.Crosshair == null && eyes.Slots == saved, "so they do on the way to your eyes");
            WhoseScreen other = views.At(ViewKind.Player, Other, glides: true);
            Check(other.Crosshair == null && other.Slots == views.Of(Other) && other.Meter == views.Of(Other) && other.Player.Id == Other, "gliding to another it is the same, with theirs");
            Check(views.At(ViewKind.ThirdPerson, Other, glides: true).Slots == views.Of(Other) && views.At(ViewKind.Free, Other, glides: true).Slots == null, "and in every other view");
        }

        private static void WhereDistancesAreFrom()
        {
            var views = new ScreensOf(Pair().Step(TheirBall, StepKind.Shown, 8, 0).Make(10));
            Vector3? From(ViewKind kind, int player, double time = 1) => views.At(kind, player, time).MeasuresFrom(Ticks.From(time), AtCamera, out Vector3 from) ? from : (Vector3?)null;
            Check(From(ViewKind.Player, You) == AtYou && From(ViewKind.Player, You, 6) == AtThem, "distances are from you, or from whom you watched");
            Check(From(ViewKind.Player, Other) == AtThem && From(ViewKind.ThirdPerson, Other) == AtThem && From(ViewKind.ThirdPerson, You, 6) == AtYou, "or from the player who is followed");
            Check(From(ViewKind.FirstPerson, Other) == AtThem && From(ViewKind.FirstPerson, You, 6) == AtYou, "or whose eyes it is through");
            Check(From(ViewKind.Ball, You) == AtYourBall && From(ViewKind.Ball, Other) == AtTheirBall && From(ViewKind.Ball, Other, 9) == AtTheirBall, "from the ball, also where it was last");
            Check(From(ViewKind.Free, Other) == AtCamera, "and from the free camera itself");
            var alone = new ScreensOf(new HoleOf().Player(You, "Henlo", true, true).Make(10));
            Check(!alone.At(ViewKind.Player, You).MeasuresFrom(0, AtCamera, out _), "somebody who only joined to watch has no place");
        }

        private static int Holds(ItemType item, int uses = 1, int most = 1, bool grey = false) => new ItemSlot { Kind = SlotKind.Item, Item = (int)item, Uses = uses, MaxUses = most, IsGrey = grey }.Number;

        private static readonly int NoItem = new ItemSlot { Kind = SlotKind.Empty }.Number;

        /// <summary>Other has a railgun and a coffee, takes the coffee in hand at 2 s and drinks it at 3 s.</summary>
        private static HoleOf WithItems(HoleOf hole) => hole
            .Step(Other, StepKind.Slot, 0, Holds(ItemType.Railgun, 2, 3, true), 1).Step(Other, StepKind.Slot, 0, Holds(ItemType.Coffee), 2).Step(Other, StepKind.Slot, 0, NoItem, 3).Step(Other, StepKind.Selected, 0, 0)
            .Step(Other, StepKind.Selected, 2, 2).Step(Other, StepKind.Slot, 3, NoItem, 2).Step(Other, StepKind.Selected, 3, 0);

        private static HotbarState Bar(ScreenTrack screen, double time) => HotbarState.At(screen, Ticks.From(time), .1f, .1f);

        private static string Bars(ScreenTrack screen, double time) =>
            string.Join(", ", Enumerable.Range(0, 5).Select(i => HotbarState.Slot(screen, Ticks.From(time), i)).Select(s => s.Kind == SlotKind.Item ? $"{(ItemType)s.Item} {s.Uses}/{s.MaxUses}{(s.IsGrey ? " grey" : "")}" : s.Kind.ToString()));

        private static void ItemsOfEveryone()
        {
            var views = new ScreensOf(WithItems(Pair()).Make(10));
            ScreenTrack screen = views.Of(Other);
            Check(Bars(screen, 1) == "Club, Railgun 2/3, Coffee 1/1, Empty, None", "the club first, and then what they have: " + Bars(screen, 1));
            Check(Bars(screen, 3) == "Club, Railgun 2/3, Empty, Empty, None", "until it is used: " + Bars(screen, 3));
            Check(!HotbarState.Slot(screen, Ticks.From(1), 1).IsGrey && ItemSlot.Of(views.Hole.Entity(Other).Step(StepKind.Slot, 1).At(0)).IsGrey, "at full strength, as they are there to be read, though it is saved that nobody else could use them");
            Check(Bar(screen, 1).IsThere && Bar(screen, 1).HasNames && Bar(screen, 1).Selected == 0 && Bar(screen, 2.5).Selected == 2 && Bar(screen, 4).Selected == 0, "what is in their hands");
            Check(Bar(screen, 1).AngleAlpha == 0 && Bar(screen, 1).SwingAlpha == 0 && HotbarState.SmallSlot(screen, Ticks.From(1), 0).Kind == SlotKind.None, "no angle, and no small slots");
            Check(HotbarState.Grown(screen, 0, 0) == 1 && HotbarState.Grown(screen, Ticks.From(2.2), 2) == 1 && HotbarState.Grown(screen, Ticks.From(2.05), 2) is > 0 and < 1, "it grows as yours do");
            Check(!views.At(ViewKind.Player, Other).LacksItems && ReferenceEquals(screen, views.Of(Other)), "all of it is worked out once");
            Check(!Bar(views.Of(You), 1).IsThere, "somebody of whom nothing is saved has no slots");
        }

        private static void ItemsInAFile()
        {
            HoleTimeline Again(params SegmentData[] parts) => HoleTimeline.Build(new HoleInfo(), Recorded(parts));
            void Has(SegmentData d, double at, StepKind kind, int value, uint node = 0) => d.Steps.Add(new StepSample { Id = Other, Time = Ticks.From(at), Kind = kind, Node = node, Value = value, Text = "" });
            HoleTimeline hole = Again(
                Part(0, 0, d => { d.Comes(Other, 0, EntityKind.Player); Has(d, 0, StepKind.Slot, Holds(ItemType.Wall, 3, 3, true), 1); Has(d, 0, StepKind.Slot, NoItem, 2); Has(d, 0, StepKind.Selected, 1); }),
                Part(0, 2, d => Has(d, 1, StepKind.Slot, Holds(ItemType.Wall, 2, 3, true), 1)), Part(2, 4, d => { Has(d, 3, StepKind.Slot, NoItem, 1); Has(d, 3, StepKind.Selected, 0); }));
            ScreenTrack screen = new RebuiltScreens(hole, Rules).Of(hole.Entity(Other));
            Check(Bars(screen, .5) == "Club, Wall 3/3, Empty, None, None" && Bars(screen, 2.5) == "Club, Wall 2/3, Empty, None, None" && Bars(screen, 3.5) == "Club, Empty, Empty, None, None", "slots come back from a file as they were");
            Check(Bar(screen, 2.5).Selected == 1 && Bar(screen, 3.5).Selected == 0, "and so does which one is selected");
            Check((int)StepKind.Animations == 13 && (int)StepKind.Slot == 14 && (int)StepKind.Selected == 15, "the numbers of these in the files");
        }

        private static void ItemsOfOldFiles()
        {
            var views = new ScreensOf(Pair().Make(10));
            Check(!views.Others.HasItems && !Bar(views.Of(Other), 1).IsThere, "an older replay has no slots of others");
            Check(views.At(ViewKind.Player, Other).LacksItems && views.At(ViewKind.Ball, Other).LacksItems && !views.At(ViewKind.Player, You).LacksItems && !views.At(ViewKind.ThirdPerson, You, 6).LacksItems, "which is said when somebody else is followed");
        }

        private static void ItemsOfBadFiles()
        {
            HoleOf hole = Pair();
            foreach (int value in new[] { int.MinValue, -1, int.MaxValue, new ItemSlot { Kind = SlotKind.Seat }.Number, new ItemSlot { Kind = SlotKind.Unknown }.Number, new ItemSlot { Kind = SlotKind.Club }.Number, Holds(0), 6, 7 })
                hole.Step(Other, StepKind.Slot, 1 + .1 * Math.Abs((long)value % 7), value, 1);
            hole.Step(Other, StepKind.Slot, 1, Holds(ItemType.Wall), 0).Step(Other, StepKind.Slot, 1, Holds(ItemType.Wall), 8).Step(Other, StepKind.Slot, 1, Holds(ItemType.Wall), uint.MaxValue);
            foreach ((double time, int value) in new[] { (1, int.MinValue), (2, int.MaxValue), (3, 8), (4, -2) })
                hole.Step(Other, StepKind.Selected, time, value);
            ScreenTrack screen = new ScreensOf(hole.Make(10)).Of(Other);
            for (double time = 0; time < 5; time += .05)
            {
                HotbarState bar = Bar(screen, time);
                Check(bar.Selected >= -1 && bar.Selected < ScreenSlots.MostHotkeys, "nothing is selected that there is no slot for");
                ItemSlot first = HotbarState.Slot(screen, Ticks.From(time), 1);
                Check(first.Kind is SlotKind.None or SlotKind.Empty or SlotKind.Item && (first.Kind != SlotKind.Item || first.Item > 0), "what no player can have in a slot is an empty one");
                Check(HotbarState.Slot(screen, Ticks.From(time), 0).Kind is SlotKind.Club or SlotKind.None && screen.Slots.All(s => s.Slot < ScreenSlots.SmallHotkeys), "and there are never more of them");
            }
        }

        private static readonly int Draws = SwingStates.Charging[0], DrawsPutt = SwingStates.Charging[2], Swung = SwingStates.Swinging[0];
        private const int Rests = 5;

        /// <summary>How far a swing is drawn back after so many seconds, as PlayerGolfer has it.</summary>
        private static double Drawn(double seconds)
        {
            double full = Math.Sqrt(1 / 1.15), counted = seconds < full ? seconds : seconds < full + .05 ? full : seconds - .05;
            return 1.15 * Math.Pow(Math.Min(counted, 1), 2);
        }

        private static double EasedThrice(double charge)
        {
            double eased = 1 - Math.Pow(1 - Math.Min(charge, 1), 8);
            return eased >= .98 || charge > 1 ? 1.15 : eased;
        }

        /// <summary>Somebody draws back from one time to another, and lets go or gives up.</summary>
        private static HoleOf DrawsBack(HoleOf hole, double from, double to, bool letsGo, Func<double, double> number = null, int state = 0)
        {
            hole.Step(Other, StepKind.Look, from - .5, Swings).Step(Other, StepKind.Look, to + .6, Visible).Plays(Other, 1, from, state == 0 ? Draws : state).Plays(Other, 1, to, Rests);
            hole.Plays(Other, 0, from - .5, 6);
            if (letsGo)
                hole.Plays(Other, 0, to, Swung);
            hole.Plays(Other, 0, to + .6, 6);
            for (double at = from; at <= to + 1e-6; at += 1 / 30.0)
                hole.Number(Other, 16, at, (float)(number ?? AsItIs)(Drawn(at - from)));
            return hole;
        }

        private static double AsItIs(double charge) => charge;

        private static MeterState MeterOf(HoleOf hole, double time) => MeterState.At(new ScreensOf(hole.Make(20)).Of(Other), Ticks.From(time), Style);

        private static void SwingsOfOthers()
        {
            // The number still says how the swing before ended.
            HoleTimeline hole = DrawsBack(Pair().Number(Other, 16, 0, .8f).Plays(Other, 1, 0, Rests), 2, 2.5, true).Make(20);
            ScreenTrack screen = new ScreensOf(hole).Of(Other);
            MeterState At(double time) => MeterState.At(screen, Ticks.From(time), Style);
            Check(At(1).IsThere && At(1).Alpha == 0 && At(1.6).Alpha is > 0 and < 1 && At(1.9).Alpha == 1 && At(3.05).Alpha == 1 && At(3.4).Alpha == 0, "their meter comes while they aim, and goes");
            Check(At(1.9).LevelAlpha == 0 && At(2.01).LevelAlpha == 1 && At(2).Power < .01f, "without a level until they draw back, which begins at nothing");
            double worst = 0, step = 0;
            for (double time = 2; time < 2.5; time += .002)
            {
                worst = Math.Max(worst, Math.Abs(At(time).Power - Drawn(time - 2)));
                step = Math.Max(step, At(time + .002).Power - At(time).Power);
            }
            Check(worst < .01 && step < .006, $"it fills as they draw back, evenly: {worst:F4} off, {step:F4} at a time");
            Check(Near(At(2.4).Percent, 100 * Drawn(.4), 2) && At(2.4).Percent == Mathf.Round(At(2.4).Percent) && !At(2.4).IsOver && At(2.4).FlagAlpha == 0, "with what it is worth in percent, and no flag");
            Check(Near(MeterOf(DrawsBack(Pair(), 2, 2.5, true, state: DrawsPutt), 2.4).Power, Drawn(.4), .01), "a putt, too");
            var marks = new List<GroundMark>();
            GroundMark.At(screen, Ticks.From(2.3), marks);
            Check(marks.Count == 0, "and no marks of the ground");
        }

        /// <summary>Their number is sampled 30 times a second and comes over the network, so each says how far it was up to 30 ms before or after.</summary>
        private static void SwingsThatComeUnevenly()
        {
            double[] late = { 4, -12, 20, -3, -21, 9, 0, 26, -8, 15, -18, 2, 22, -6, -14, 11, 30, -2, 7, -25 };
            HoleOf Swing(double to, double lets, double size = 1)
            {
                HoleOf hole = Pair().Step(Other, StepKind.Look, 1.5, Swings).Step(Other, StepKind.Look, to + .6, Visible).Plays(Other, 1, 2, Draws).Plays(Other, 1, to, Rests).Plays(Other, 0, 0, 6).Plays(Other, 0, to, Swung)
                    .Size(Other, 0, (float)size).Number(Other, 16, 2, 0);
                for (int i = 1; 2 + i / 30.0 < to; i++)
                    hole.Number(Other, 16, 2 + i / 30.0, (float)Drawn(Math.Min(Math.Max(i / 30.0 + late[i % late.Length] / 1000, 0), lets)));
                return hole.Number(Other, 16, to + .03, (float)Drawn(lets));
            }
            foreach (double size in new[] { 1, 3 })
            {
                ScreenTrack screen = new ScreensOf(Swing(2.8, .8, size).Make(20)).Of(Other);
                float Power(double time) => MeterState.At(screen, Ticks.From(time), Style).Power;
                double worst = 0, uneven = 0;
                for (double time = 2.05; time < 2.77; time += .01)
                {
                    worst = Math.Max(worst, Math.Abs(Power(time) - Drawn(time - 2)));
                    uneven = Math.Max(uneven, Math.Abs(Power(time + .02) - 2 * Power(time + .01) + Power(time)));
                }
                Check(worst < .025 && uneven < .002, $"a swing that comes unevenly fills as evenly as it was, at size {size}: {worst:F4} off, {uneven:F4} uneven");
                Check(Near(Power(2.8), Drawn(.8), .002) && Near(Power(3), Drawn(.8), .002), $"and ends where theirs did: {Power(2.8)}, {Drawn(.8)}");
            }
            // They let go later, or earlier, than what came says.
            foreach (double lets in new[] { .7, .84 })
            {
                MeterState At(double time) => MeterOf(Swing(2.8, lets), time);
                Check(Near(At(2.81).Power, Drawn(lets), .002) && At(2.81).Percent == Math.Round(100 * Drawn(lets)) && At(3).Percent == At(2.81).Percent, $"what it was worth is what they say, {Drawn(lets):F3}: {At(2.81).Power}");
            }
            MeterState Full(double time) => MeterOf(Swing(3, 1), time);
            Check(Full(3.01).Percent == 104 && Full(3.01).IsOver, "over full, too: " + Full(3.01).Power);
            MeterState JustFull(double time) => MeterOf(Swing(2.96, .95), time);
            Check(JustFull(2.97).Percent == 100 && !JustFull(2.97).IsOver, "and just full is just full: " + JustFull(2.97).Power);
            // Somebody who is made to fumble has all of it at once. That is no swing like the others, so it goes by what came.
            MeterState Fumbled(double time) => MeterOf(DrawsBack(Pair(), 2, 2.5, true, c => c > 0 ? 1.15 : 0), time);
            Check(Fumbled(2.1).IsOver && Near(Fumbled(2.1).Power, 1.15, .001) && Near(Fumbled(2.6).Power, 1.15, .001), "one that is too strong from the beginning is");
            // An airhorn can do that to somebody who is drawing back: what came before stays as it was.
            foreach (double blown in new[] { .3, .55, .6, .7, .8 })
            {
                HoleOf startled = Pair().Step(Other, StepKind.Look, 1.5, Swings).Step(Other, StepKind.Look, 4, Visible).Plays(Other, 1, 2, Draws).Plays(Other, 1, 2 + blown, Rests).Plays(Other, 0, 0, 6).Plays(Other, 0, 2 + blown, Swung).Number(Other, 16, 2, 0);
                for (int i = 1; i / 30.0 < blown; i++)
                    startled.Number(Other, 16, 2 + i / 30.0, (float)Drawn(i / 30.0));
                startled.Number(Other, 16, 2 + blown, 1.15f);
                ScreenTrack screen = new ScreensOf(startled.Make(20)).Of(Other);
                MeterState At(double time) => MeterState.At(screen, Ticks.From(time), Style);
                double worst = Enumerable.Range(1, (int)((blown - .05) * 100)).Max(i => Math.Abs(At(2 + i * .01).Power - Drawn(i * .01)));
                Check(worst < .01 && !At(2 + blown - .04).IsOver && Near(At(2 + blown + .1).Power, 1.15, .001), $"somebody who is startled after {blown} s drew back as usual before: {worst:F4} off");
            }
            // Nothing follows: the recording ends while they draw back.
            HoleOf open = Pair().Step(Other, StepKind.Look, 1.5, Swings).Plays(Other, 1, 2, Draws).Number(Other, 16, 2, 0);
            for (int i = 1; i < 15; i++)
                open.Number(Other, 16, 2 + i / 30.0, (float)Drawn(i / 30.0 + late[i] / 1000));
            Check(Near(MeterOf(open, 2.4).Power, Drawn(.4), .025) && MeterOf(open, 9).Power < Drawn(.55), "one that the recording ends in goes no further than it came");
            // The next one begins right after: what it says isn't what this one was worth.
            HoleOf next = DrawsBack(DrawsBack(Pair(), 2, 2.5, true), 2.6, 3.1, true);
            Check(Near(MeterOf(next, 2.55).Power, Drawn(.5), .01) && Near(MeterOf(next, 3).Power, Drawn(.4), .01), "nor is the next swing's beginning this one's end");
        }

        private static void SwingsLetGoAndGivenUp()
        {
            MeterState LetGo(double time) => MeterOf(DrawsBack(Pair(), 2, 2.8, true), time);
            MeterState GivenUp(double time) => MeterOf(DrawsBack(Pair(), 2, 2.8, false), time);
            Check(LetGo(2.81).Scale > 1.2f && LetGo(3.1).Scale == 1 && LetGo(3).LevelAlpha is > .5f and < 1 && LetGo(3.35).LevelAlpha == 0, "a swing that is let go pops up, and its level fades");
            Check(Near(LetGo(3).Power, Drawn(.8), .02) && LetGo(3).Percent == LetGo(2.82).Percent, "standing where it was");
            Check(GivenUp(2.81).Scale == 1 && GivenUp(3).LevelAlpha is > .5f and < 1, "one that is given up only fades");
            MeterState Held(double time) => MeterOf(DrawsBack(Pair(), 2, 3.5, true), time);
            Check(!Held(2.96).IsOver && Held(3.1).IsOver && Near(Held(3.4).Power, 1.15, .005) && Held(3.4).Percent == 115 && Math.Abs(Held(3.25).Tilt) + Math.Abs(Held(3.3).Tilt) > 0, "one that is held for too long goes over, and shakes: " + string.Join(", ", new[] { 2.96, 3.1, 3.25, 3.3, 3.4 }.Select(t => Held(t).Power + " " + Held(t).Tilt)));
            // Theirs comes over the network: the swing can begin a little before the arms let go, or after.
            foreach (double off in new[] { -.05, .05 })
            {
                HoleOf late = Pair().Step(Other, StepKind.Look, 1.5, Swings).Plays(Other, 1, 2, Draws).Plays(Other, 1, 2.8, Rests).Plays(Other, 0, 0, 6).Plays(Other, 0, 2.8 + off, Swung).Number(Other, 16, 2, 0).Number(Other, 16, 2.8, .7f);
                Check(MeterOf(late, 2.81).Scale > 1.2f, "a swing that shows a little too early or too late is that swing");
            }
            HoleOf twice = DrawsBack(DrawsBack(Pair(), 2, 2.5, true), 4, 4.5, false);
            Check(MeterOf(twice, 2.51).Scale > 1 && MeterOf(twice, 4.51).Scale == 1 && MeterOf(twice, 4).Power < .01f, "each swing is its own");
        }

        private static void StrongSwings()
        {
            HoleOf rocket = DrawsBack(Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.RocketDriver).Step(Other, StepKind.RightHand, 3.75, 0), 2, 3.5, true, EasedThrice);
            ScreenTrack screen = new ScreensOf(rocket.Make(20)).Of(Other);
            MeterState At(double time) => MeterState.At(screen, Ticks.From(time), Style);
            double worst = Enumerable.Range(0, 140).Max(i => Math.Abs(At(2 + i * .01).Power - Drawn(i * .01)));
            Check(worst < .02, $"the rocket driver's number is eased three times and soon says no more, so it goes on by the time: {worst:F4} off");
            Check(At(2.01).Percent == 50 && Near(At(2.5).Percent, 100 * (.5 + 1.5 * Drawn(.5)), 4) && At(3.4).Percent == 215 && At(3.4).IsOver, "it is worth up to twice as much: " + At(2.5).Percent + ", " + At(3.4).Percent);
            Check(At(3.6).Percent == 215 && At(3.9).Percent == 215, "also once it has been thrown away");
            HoleOf giant = DrawsBack(Pair().Size(Other, 0, 1).Size(Other, 1, 3), 2, 2.8, true);
            Check(Near(MeterOf(giant, 2.6).Percent, 100 * (.25 + 1.25 * Drawn(.6)), 3) && Near(MeterOf(giant, 2.6).Power, Drawn(.6), .01), "a giant's is worth something else");
            var none = new RebuiltScreens(DrawsBack(Pair(), 2, 2.5, true).Make(20), null);
            Check(!MeterState.At(none.Of(new ScreensOf(Pair().Make(1)).Hole.Entity(Other)), Ticks.From(2.2), Style).IsThere, "without the game's own numbers there is no meter");
        }

        private static void SwingsOfBadFiles()
        {
            var random = new System.Random(11);
            HoleOf hole = Pair();
            int[] states = { Draws, DrawsPutt, Swung, Rests, 0, int.MinValue };
            foreach (float value in new[] { float.MaxValue, -float.MaxValue, 1e9f, -5, 2, .5f })
                for (int i = 0; i < 40; i++)
                {
                    double time = random.NextDouble() * 200;
                    hole.Number(Other, 16, time, value).Plays(Other, 1, random.NextDouble() * 200, states[random.Next(6)]).Plays(Other, 0, random.NextDouble() * 200, states[random.Next(6)])
                        .Step(Other, StepKind.Look, random.NextDouble() * 200, random.Next()).Step(Other, StepKind.RightHand, random.NextDouble() * 200, random.Next(-3, 40)).Size(Other, random.NextDouble(), value);
                }
            ScreenTrack screen = new ScreensOf(hole.Make(200)).Of(Other);
            bool whole = true;
            for (double time = -1; time < 210; time += .11)
            {
                MeterState now = MeterState.At(screen, Ticks.From(time), Style);
                CrosshairState cross = CrosshairState.At(screen, false, Ticks.From(time));
                whole &= now.Alpha >= 0 && now.Alpha <= 1 && now.Power >= 0 && now.Power <= 2 && now.Percent >= 0 && now.Percent <= 999 && now.LevelAlpha >= 0 && now.LevelAlpha <= 1 && cross.Type >= 0 && cross.Type <= CrosshairState.Last && cross.Charge >= 0 && cross.Charge <= 1;
            }
            Check(whole, "whatever a file says of a swing, the meter stays whole");
            HoleOf endless = Pair().Plays(Other, 1, 0, Draws).Step(Other, StepKind.RightHand, 0, (int)EquipmentType.RocketDriver).Number(Other, 16, 0, 0).Number(Other, 16, 200_000, .5f);
            Check(new ScreensOf(endless.Make(200_000)).Of(Other).Slots.All(s => s.Count < 1000), "nor does one that never ends take much");
            var nothing = new ScreensOf(new HoleOf().Player(You, "Henlo", true).Player(Other, "Mossy").Here(Other, EntityKind.Player).Pose(Other, 0, AtThem).Make(5));
            Check(CrosshairState.At(nothing.Of(Other), false, 100).Type == 0 && MeterState.At(nothing.Of(Other), 100, Style).Alpha == 0, "somebody of whom nothing is known aims at nothing");
        }

        /// <summary>Files that were made up to keep the loading screen up. Each would take minutes if a step cost more than it holds.</summary>
        private static void NoFileTakesLong()
        {
            void Quick(string what, int players, double seconds, Action<HoleOf, int> fill)
            {
                HoleOf hole = new HoleOf().Player(You, "Henlo", true);
                for (int id = 10; id < 10 + players; id++)
                {
                    hole.Player(id, "Player " + id).Here(id, EntityKind.Player).Pose(id, 0, AtThem).Step(id, StepKind.Look, 0, Aims);
                    fill(hole, id);
                }
                HoleTimeline made = hole.Make(seconds);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                new RebuiltScreens(made, Rules).MakeAll();
                Check(watch.ElapsedMilliseconds < 1000, $"{what} is worked out quickly: {watch.ElapsedMilliseconds} ms");
            }

            // The number that says how far it was comes at the very end.
            Quick("a swing that is held for days", 200, 200_000, (hole, id) =>
                hole.Step(id, StepKind.RightHand, 0, (int)EquipmentType.RocketDriver).Plays(id, 1, 0, Draws).Number(id, 16, 0, 0).Number(id, 16, 199_999, .5f));
            Quick("arms that begin and end all the time beside a body that never rests", 1, 20, (hole, id) =>
            {
                hole.Number(id, 16, 0, 0);
                for (int i = 0; i < 200_000; i++)
                    hole.Plays(id, 1, i / 1e4, i % 2 == 0 ? Draws : Rests).Plays(id, 0, i / 1e4, Rests);
            });
            Quick("a crowd among many charges", 1000, 20, (hole, id) =>
            {
                for (int i = 0; i < 20; i++)
                    hole.Here(id * 100 + i, EntityKind.Effect, 1 + i * .5, 1.2 + i * .5, key: "RailgunChargeUp").Pose(id * 100 + i, 1 + i * .5, Vector3.up, carrier: id);
            });
        }

        /// <summary>What goes wrong with one player costs nobody else theirs.</summary>
        private static void OneThatFails()
        {
            HoleTimeline hole = WithItems(Pair()).Make(10);
            int asked = 0;
            var others = new RebuiltScreens(hole, Rules, player =>
            {
                asked++;
                return player.Id == Other ? throw new InvalidOperationException("made up") : Screen((ScreenSlots.Crosshair, 0, 5));
            });
            others.MakeAll();
            Check(others.Of(hole.Entity(Other)).Slots.Count == 0 && others.Of(hole.Entity(You)).Slot(ScreenSlots.Crosshair) != null, "one whose display can't be worked out has none, and the others have theirs");
            Check(asked == 2, "and it isn't tried again in every frame");
        }

        private static void AimsOfOthers()
        {
            HoleOf hole = Pair();
            (EquipmentType Right, EquipmentType Left, ReticleType Shows)[] all =
            {
                (EquipmentType.None, EquipmentType.DuelingPistol, ReticleType.DuelingPistol), (EquipmentType.ElephantGun, 0, ReticleType.ElephantGun), (EquipmentType.RocketLauncher, 0, ReticleType.RocketLauncher), (EquipmentType.FreezeBomb, 0, ReticleType.FreezeBomb),
                (EquipmentType.FlashCamera, 0, ReticleType.FlashCamera), (EquipmentType.ThunderstormWhole, 0, ReticleType.Thunderstorm), (EquipmentType.ThunderstormBottle, EquipmentType.ThunderstormCap, ReticleType.Thunderstorm),
                (EquipmentType.Railgun, 0, ReticleType.RailgunNonZoom), (EquipmentType.FireballRight, EquipmentType.FireballLeft, ReticleType.Fireball), (EquipmentType.SwitcherooWand, EquipmentType.SwitcherooGrimoire, ReticleType.Switcheroo),
                (EquipmentType.Wall, 0, ReticleType.Wall), (EquipmentType.Airhorn, 0, ReticleType.None), (EquipmentType.GolfClub, 0, ReticleType.None), ((EquipmentType)99, 0, ReticleType.None),
            };
            for (int i = 0; i < all.Length; i++)
                hole.Step(Other, StepKind.RightHand, i, (int)all[i].Right).Step(Other, StepKind.LeftHand, i, (int)all[i].Left).Step(Other, StepKind.Look, i + .3, Aims).Step(Other, StepKind.Look, i + .6, Visible);
            ScreenTrack screen = new ScreensOf(hole.Make(20)).Of(Other);
            int At(double time) => CrosshairState.At(screen, false, Ticks.From(time)).Type;
            for (int i = 0; i < all.Length; i++)
                Check(At(i + .29) == 0 && At(i + .3) == (int)all[i].Shows && At(i + .59) == (int)all[i].Shows && At(i + .6) == 0, $"the crosshair of {all[i].Right}, while they aim it: {(ReticleType)At(i + .4)}");
            // What is thrown leaves the hands before they stop aiming.
            screen = new ScreensOf(Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.FireballRight).Step(Other, StepKind.Look, 1, Aims).Step(Other, StepKind.RightHand, 1.5, 0).Step(Other, StepKind.Look, 2, Visible)
                .Step(Other, StepKind.Look, 3, Aims).Step(Other, StepKind.RightHand, 4, (int)EquipmentType.Wall).Step(Other, StepKind.RightHand, 4.99, 0).Step(Other, StepKind.Look, 5, Visible | Aims).Make(20)).Of(Other);
            Check(At(1.8) == (int)ReticleType.Fireball && At(2) == 0 && At(3.5) == 0 && At(4.5) == (int)ReticleType.Wall && At(6) == (int)ReticleType.Wall, "it stays until they stop aiming, and with empty hands there is none");
            screen = new ScreensOf(Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.FireballRight).Step(Other, StepKind.RightHand, 1, 0).Step(Other, StepKind.Look, 1, Aims).Step(Other, StepKind.Look, 2, Visible).Make(20)).Of(Other);
            Check(At(1) == (int)ReticleType.Fireball && At(1.9) == (int)ReticleType.Fireball, "also when it left them in the very moment they began");
        }

        private static void ChargesOfOthers()
        {
            HoleOf Gun() => Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.Railgun).Step(Other, StepKind.Look, 1, Aims).Step(Other, StepKind.Look, 6, Visible)
                .Here(9, EntityKind.Effect, 2, 4, key: "RailgunChargeUp").Pose(9, 2, Vector3.up, carrier: Other).Here(8, EntityKind.Effect, 4.5, 5, key: "RailgunChargeUp").Pose(8, 4.5, Vector3.up, carrier: You);
            ScreenTrack screen = new ScreensOf(Gun().Make(20)).Of(Other);
            CrosshairState At(double time) => CrosshairState.At(screen, false, Ticks.From(time));
            Check(At(1.9).Charge == 0 && Near(At(2.25).Charge, .25, .01) && Near(At(2.7).Charge, .7, .01) && At(3.1).Charge == 1 && Near(At(3.2).SinceFull, .2, .01), "a railgun charges for as long as its effect is there: " + At(2.25).Charge);
            Check(At(4).Charge == 0 && At(4.8).Charge == 0, "and is let go with it; somebody else's doesn't matter");
            screen = new ScreensOf(Gun().Here(7, EntityKind.Effect, 5, key: "RailgunChargeUp").Pose(7, 5, Vector3.up, carrier: 77).Here(6, EntityKind.Effect, 3, key: "RailgunChargeUp").Make(20)).Of(Other);
            Check(At(5.5).Charge == 0 && Near(At(2.25).Charge, .25, .01), "nor does one that is on nobody or has no place");
            screen = new RebuiltScreens(Gun().Make(20), null).Of(new ScreensOf(Gun().Make(20)).Hole.Entity(Other));
            Check(At(3.1).Type == (int)ReticleType.RailgunNonZoom && At(3.1).Charge == 0, "without the game's own numbers it stays uncharged");
            screen = new ScreensOf(Pair().Step(Other, StepKind.RightHand, 0, (int)EquipmentType.FireballRight).Step(Other, StepKind.Look, 1, Aims).Here(9, EntityKind.Effect, 2, 3.8, key: "FireballActivation").Pose(9, 2, Vector3.up, carrier: Other).Make(20)).Of(Other);
            bool Fires(double time) => screen.At(Ticks.From(time), ScreenSlots.FireballCharging) > 0;
            Check(!Fires(1.9) && Fires(2) && Fires(3.1) && !Fires(3.2), "a fireball charges from its effect's beginning for as long as the game takes");
        }

        private static void OthersHoweverReached()
        {
            HoleTimeline hole = DrawsBack(DrawsBack(WithItems(Pair()), 2, 3.2, true), 5, 5.6, false).Make(8);
            string Shown(ScreensOf views, int time)
            {
                WhoseScreen whose = views.At(ViewKind.Player, Other, time / (double)Ticks.PerSecond);
                MeterState m = MeterState.At(whose.Meter, time, Style);
                HotbarState b = HotbarState.At(whose.Slots, time, .1f, .1f);
                return $"{m.Alpha} {m.LevelAlpha} {m.Power} {m.Percent} {m.Scale} {m.Tilt} {b.Selected} {HotbarState.Grown(whose.Slots, time, 2)} {HotbarState.Slot(whose.Slots, time, 2).Number}";
            }
            int[] times = Enumerable.Range(0, 800).Select(i => i * 100).ToArray();
            string[] forward = Watch(times), reverse = Watch(times.Reverse());
            Check(forward.SequenceEqual(reverse.Reverse()), "what others have is the same forward and in reverse");
            var random = new System.Random(6);
            int[] jumps = Enumerable.Range(0, 300).Select(_ => random.Next(times.Length)).ToArray();
            Check(Watch(jumps.Select(i => times[i])).SequenceEqual(jumps.Select(i => forward[i])), "and after any jump");

            string[] Watch(IEnumerable<int> moments)
            {
                var views = new ScreensOf(hole);
                return moments.Select(time => Shown(views, time)).ToArray();
            }
        }
    }
}
