using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>What was on the player's screen, from the saved numbers to what shows at a moment.</summary>
    internal static partial class Tests
    {
        private static void ScreenTests()
        {
            SlotNumbers();
            Eases();
            Turns();
            MeterFades();
            MeterMoves();
            MeterFlag();
            Marks();
            Slots();
            Hotbars();
            Tints();
            Crosshairs();
            Previews();
            Countdowns();
            Teams();
            Targets();
            BarPlaces();
            Markers();
            ScreensFromBadFiles();
            ScreensOfOldFiles();
            SameHoweverReached();
            ScreenInTheReport();
            WhatItTakes();
        }

        /// <summary>A hole's screen with these samples: slot, time in seconds, value.</summary>
        private static ScreenTrack Screen(params (byte Slot, double Time, float Value)[] samples)
        {
            var screen = new ScreenTrack();
            foreach ((byte slot, double time, float value) in samples)
                screen.Add(new ScreenSample { Slot = slot, Time = Ticks.From(time), Value = value }, new MemoryBudget());
            return screen;
        }

        private static readonly MeterStyle Style = new MeterStyle
        {
            OverPop = .25f, OverPopSeconds = .15f, ReleasePop = .3f, ReleasePopSeconds = .2f, LevelFadeSeconds = .5f, FlagMaxYaw = 30, FlagMaxX = 50,
        };

        private static void SlotNumbers()
        {
            var numbers = new (byte Slot, int Number)[]
            {
                (ScreenSlots.FlashOn, 0), (ScreenSlots.FlashBright, 1), (ScreenSlots.FlashDuplicate, 2), (ScreenSlots.FlashOffset, 3), (ScreenSlots.StealthOn, 4), (ScreenSlots.StealthBlend, 5),
                (ScreenSlots.ImpactOn, 6), (ScreenSlots.ImpactX, 7), (ScreenSlots.ImpactY, 8), (ScreenSlots.CrtOn, 9), (ScreenSlots.ImpactTeam, 10), (ScreenSlots.Crosshair, 11),
                (ScreenSlots.RailgunCharge, 12), (ScreenSlots.FireballCharging, 13), (ScreenSlots.MeterOpen, 14), (ScreenSlots.MeterPhase, 15), (ScreenSlots.MeterPower, 16), (ScreenSlots.MeterPercent, 17),
                (ScreenSlots.FlagShown, 18), (ScreenSlots.FlagYaw, 19), (ScreenSlots.FlagPower, 20), (ScreenSlots.MarkCount, 21), (ScreenSlots.HotbarMode, 22), (ScreenSlots.Selected, 23),
                (ScreenSlots.Angle, 24), (ScreenSlots.AngleShown, 25), (ScreenSlots.Watched, 26), (ScreenSlots.PreviewShown, 27), (ScreenSlots.PreviewX, 28), (ScreenSlots.PreviewY, 29),
                (ScreenSlots.PreviewZ, 30), (ScreenSlots.PreviewYaw, 31), (ScreenSlots.PreviewPitch, 32), (ScreenSlots.Countdown, 33), (ScreenSlots.CountdownTime, 34), (ScreenSlots.MarksAreSaved, 35), (ScreenSlots.Hotkeys, 40), (ScreenSlots.SmallHotkeys, 48), (ScreenSlots.Marks, 64),
            };
            Check(numbers.All(one => one.Slot == one.Number), "the screen's slots keep their numbers: " + string.Join(", ", numbers.Where(one => one.Slot != one.Number)));
            Check(ScreenSlots.MostHotkeys == 8 && ScreenSlots.MostSmallHotkeys == 4 && ScreenSlots.MostMarks == 24 && ScreenSlots.Count == 136, "and so do those there are many of");
            Check(RigTables.LockedOn == 26 && RigTables.Calls.All(call => call.Number != 26), "what was locked on has a number that no script's call has");
        }

        private static void Countdowns()
        {
            ScreenTrack match = Screen((33, 0, 0), (34, 10, 12), (33, 10, 1), (34, 11, 11), (34, 12, 10), (34, 13, 9), (34, 14, 0), (33, 14.5, 2), (34, 14.5, 30), (34, 15.5, 29), (33, 20, 0));
            EndCountdown At(double seconds) => EndCountdown.At(match, Ticks.From(seconds), 10);
            Check(!At(0).IsShown && !At(9.99).IsShown && At(10).IsShown && At(10).Seconds == 12 && At(11.5).Seconds == 11, "the countdown comes once it runs, and says what it said then");
            Check(!At(11.9).IsUrgent && At(12).IsUrgent && At(14.2).IsUrgent && At(14.2).Seconds == 0, "its last seconds stand out");
            Check(At(14.5).IsOvertime && At(14.5).Seconds == 30 && At(15.6).Seconds == 29 && !At(15.6).IsUrgent && !At(13).IsOvertime, "then comes the overtime, which doesn't");
            Check(EndCountdown.At(Screen((33, 0, 2), (34, 0, 3)), 50, 10) is var late && late.IsOvertime && !late.IsUrgent, "not even its last seconds, as in the game");
            Check(!At(20).IsShown && !At(99).IsShown, "and it goes with the hole");
            var back = new List<int>();
            for (double at = 15.9; at > 10; at--)
                back.Add(At(at).Seconds);
            Check(back.SequenceEqual(new[] { 29, 30, 9, 10, 11, 12 }), "in reverse it counts up: " + string.Join(", ", back));
            var pop = new Ease(.5f, EaseKind.In);
            Check(At(12).Pop(1.5f, pop) == 1.5f && Near(At(12.25).Pop(1.5f, pop), 1.375, 1e-3) && At(12.5).Pop(1.5f, pop) == 1 && At(11).Pop(1.5f, pop) == 1 && At(14.5).Pop(1.5f, pop) == 1, "each of its last seconds begins larger");
            Check(EndCountdown.At(Screen((33, 0, 1), (34, 0, 5)), 20, 10).Pop(1.5f, pop) == 1, "but not one that a hole begins with");

            Check(!EndCountdown.At(new ScreenTrack(), 50, 10).IsShown && !EndCountdown.IsIn(new ScreenTrack()) && !EndCountdown.IsIn(Screen((33, 0, 0))) && EndCountdown.IsIn(match), "a replay from before it was saved has none");
            Check(!EndCountdown.At(Screen((33, 0, 1)), 50, 10).IsShown, "nor does one whose seconds are lost");
            foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -5, 1e30f })
            {
                EndCountdown odd = EndCountdown.At(Screen((33, 0, 1), (34, 0, bad)), 50, 10);
                Check(odd.Seconds >= 0 && odd.Seconds <= 9999, $"no other number than one that can be shown comes from {bad}: {odd.Seconds}");
                EndCountdown.At(Screen((33, 0, bad), (34, 0, 5)), 50, 10);
            }
        }

        private static void Eases()
        {
            var up = new Ease(.2f, EaseKind.Out);
            var down = new Ease(.4f, EaseKind.In);
            NumberTrack track = Screen((14, 0, 0), (14, 1, 1), (14, 2, 0)).Slot(14);
            float At(double seconds) => Eased.Switch(track, Ticks.From(seconds), Eased.On, up, down);
            Check(At(0) == 0 && At(.9999) == 0 && At(1) == 0, "off until it is switched on");
            Check(Near(At(1.1), .75, 1e-4) && At(1.2) == 1 && At(1.9) == 1 && At(2) == 1, "it comes in, slowing down");
            Check(Near(At(2.1), 1 - .0625, 1e-4) && At(2.4) == 0 && At(9) == 0, "and goes, speeding up");
            track = Screen((14, 0, 1), (14, 1, 0), (14, 1.1, 1)).Slot(14);
            Check(At(0) == 1 && At(.05) == 1, "what was there from the start doesn't come in");
            Check(Near(At(1.1), 1 - .0625, 1e-4) && Near(At(1.2), .9375 + .0625 * .75, 1e-4), "one that is switched on again goes on from where it was");
            track = Screen((23, 0, 0), (23, 1, 2), (23, 1.01, 3), (23, 5, 2)).Slot(23);
            Check(Eased.Switch(track, Ticks.From(1.1), 3, up, down) > .6f && Eased.Switch(track, Ticks.From(4), 2, up, down) == 0 && Eased.Switch(track, Ticks.From(4), 0, up, down) == 0, "a number can be asked for");
            var many = new ScreenTrack();
            for (int i = 0; i < 100_000; i++)
                many.Add(new ScreenSample { Slot = 14, Time = i, Value = i % 2 }, new MemoryBudget());
            float last = Eased.Switch(many.Slot(14), 100_000, Eased.On, up, down);
            Check(last >= 0 && last <= 1, "one that never stops changing has an end too");
            Check(Eased.Switch(null, 5, Eased.On, up, down) == 0 && Eased.Since(null, 5) == float.PositiveInfinity, "nothing saved is off, and no change");
            track = Screen((24, 0, 0), (24, 1, 10), (24, 1.05, 20)).Slot(24);
            Check(Eased.Follow(track, Ticks.From(1), 16) == 0 && Near(Eased.Follow(track, Ticks.From(1.05), 16), 10 * (1 - Math.Exp(-.8)), 1e-3), "a pointer follows its number");
            Check(Near(Eased.Follow(track, Ticks.From(1.15), 16), 20 + (10 * (1 - Math.Exp(-.8)) - 20) * Math.Exp(-1.6), 1e-3) && Near(Eased.Follow(track, Ticks.From(3), 16), 20, 1e-3), "from wherever it is");
        }

        private static void Turns()
        {
            NumberTrack charge = Screen((12, 0, 0), (12, 1, 0), (12, 2, 1)).Slot(12);
            Check(Near(Eased.AreaOfSquares(charge, Ticks.From(0), Ticks.From(1.5)), 0, 1e-3), "a ring turns no faster without charge");
            Check(Near(Eased.AreaOfSquares(charge, Ticks.From(0), Ticks.From(5)), 3, .02), "and by a full charge's time with one");
            Check(Eased.AreaOfSquares(charge, Ticks.From(5), Ticks.From(5)) == 0 && Eased.AreaOfSquares(null, 0, 5) == 0, "none in no time");
            float before = Eased.AreaOfSquares(charge, 0, Ticks.From(1.99)), after = Eased.AreaOfSquares(charge, 0, Ticks.From(2.01));
            Check(after >= before && after - before < .03, "it never jumps");
            NumberTrack on = Screen((13, 0, 0), (13, 1, 1), (13, 3, 0)).Slot(13);
            Check(Eased.AreaOfRamp(on, 0, Ticks.From(1), .25f) == 0 && Near(Eased.AreaOfRamp(on, 0, Ticks.From(1.125), .25f), .03125, 1e-4), "a ramp starts slowly");
            Check(Near(Eased.AreaOfRamp(on, 0, Ticks.From(2), .25f), .875, 1e-4) && Near(Eased.AreaOfRamp(on, 0, Ticks.From(9), .25f), 2, 1e-4), "is up for as long as it is, and runs out");
        }

        private static MeterState Meter(double seconds, params (byte Slot, double Time, float Value)[] samples) => MeterState.At(Screen(samples), Ticks.From(seconds), Style);

        private static void MeterFades()
        {
            var open = new (byte, double, float)[] { (14, 0, 0), (15, 0, 0), (14, 1, 1), (14, 3, 0) };
            Check(Meter(.5, open).Alpha == 0 && Meter(1, open).Alpha == 0 && Near(Meter(1.1, open).Alpha, .75, 1e-4) && Meter(1.2, open).Alpha == 1, "the meter fades in over 0.2 s");
            Check(Meter(3, open).Alpha == 1 && Near(Meter(3.1, open).Alpha, .75, 1e-4) && Meter(3.2, open).Alpha == 0, "and out");
            Check(Meter(2, open).LevelAlpha == 0, "without a swing there is no level");
        }

        private static readonly (byte, double, float)[] Swing =
        {
            (14, 0, 0), (15, 0, MeterState.Idle), (16, 0, 0), (17, 0, 0), (14, 1, 1), (15, 2, MeterState.Charging), (16, 3, 1), (17, 3, 100), (15, 3.02, MeterState.Over), (16, 3.02, 1.1f), (17, 3.02, 110),
            (15, 4, MeterState.Released),
        };

        private static void MeterMoves()
        {
            MeterState At(double seconds) => Meter(seconds, Swing);
            Check(At(1.9).LevelAlpha == 0 && At(2).LevelAlpha == 1 && At(3.9).LevelAlpha == 1, "the level is there while a swing charges");
            Check(!At(3).IsOver && At(3).Power == 1 && At(3).Percent == 100 && At(3.02).IsOver && Near(At(3.02).Power, 1.1, 1e-6) && At(3.02).Percent == 110, "past 100 it is overcharged");
            Check(At(3.01).Scale == 1 && Near(At(3.02).Scale, 1.25, 1e-4) && Near(At(3.095).Scale, 1.0625, 1e-3) && At(3.17).Scale == 1, "it pops up then");
            Check(At(3).Tilt == 0 && Enumerable.Range(0, 60).All(i => Math.Abs(At(3.02 + i / 100.0).Tilt) <= 3) && Enumerable.Range(0, 60).Any(i => Math.Abs(At(3.02 + i / 100.0).Tilt) > 1), "and shakes, by 3 degrees at most");
            Check(Near(At(4).Scale, 1.3, 1e-4) && Near(At(4.1).Scale, 1 + .3 * .75, 1e-3) && At(4.2).Scale == 1, "it pops up when it is let go");
            Check(Math.Abs(At(4.05).Tilt) <= Math.Abs(At(4).Tilt) + 1e-6 && At(4.1).Tilt == 0 && At(9).Tilt == 0, "and comes to rest");
            Check(At(4).LevelAlpha == 1 && Near(At(4.25).LevelAlpha, .75, 1e-4) && At(4.5).LevelAlpha == 0, "the level fades after that");
            var cancelled = Swing.Take(Swing.Length - 1).Append(((byte)15, 4d, (float)MeterState.Cancelled)).ToArray();
            Check(Meter(4, cancelled).Scale == 1 && Near(Meter(4.25, cancelled).LevelAlpha, .75, 1e-4), "one that is given up only fades");
            Check(Near(At(2.5).Power, 0, 1e-6) && At(2.995).Power is > 0 and < 1, "in slow motion the level goes on between two samples");
        }

        private static void MeterFlag()
        {
            MeterState At(double seconds) => Meter(seconds, (14, 0, 1), (18, 0, 0), (19, 0, 0), (20, 0, 0), (18, 1, 1), (19, 1, -15), (20, 1, .5f), (19, 2, 45), (18, 3, 0));
            Check(At(.5).FlagAlpha == 0 && Near(At(1).FlagAlpha, .5, 1e-4) && Near(At(1).FlagX, -25, 1e-3) && Near(At(1).FlagHeight, .5, 1e-4), "the flag is to the left of the meter for a hole on the left, and fainter");
            Check(At(2).FlagAlpha == 0 && Near(At(2).FlagX, 50, 1e-3) && At(3).FlagAlpha == 0, "far to the side it is gone");
        }

        private static void Marks()
        {
            var all = new[]
            {
                new GroundMark { Layer = 4, Hazard = -1, OutOfBounds = -1, Start = .1f, End = .2f },
                new GroundMark { Layer = -1, Hazard = -1, OutOfBounds = 0, Start = .2f, End = .3f },
                new GroundMark { Layer = 32, Hazard = -1, OutOfBounds = -1, IsMaybeHazard = true, Start = .3f, End = .4f },
                new GroundMark { Layer = 0, Hazard = -1, OutOfBounds = -1, IsOutside = true, Start = .4f, End = .5f },
                new GroundMark { Layer = -1, Hazard = 0, OutOfBounds = -1, Start = .5f, End = .6f },
            };
            foreach (GroundMark mark in all)
            {
                GroundMark back = GroundMark.Of(mark.Kind);
                Check(back.Layer == mark.Layer && back.Hazard == mark.Hazard && back.OutOfBounds == mark.OutOfBounds && back.IsOutside == mark.IsOutside && back.IsMaybeHazard == mark.IsMaybeHazard, "a mark's kind is one number: " + mark.Kind);
            }
            var samples = new List<(byte, double, float)> { (ScreenSlots.MarkCount, 0, 0), (ScreenSlots.MarkCount, 1, all.Length) };
            for (int i = 0; i < all.Length; i++)
                foreach ((int part, float value) in new[] { (0, all[i].Kind), (1, all[i].Start), (2, all[i].End) })
                    samples.Add(((byte)(ScreenSlots.Marks + 3 * i + part), 1, value));
            samples.Add((ScreenSlots.MarkCount, 2, 1));
            samples.Add((ScreenSlots.Marks + 1, 2, .7f));
            samples.Add((ScreenSlots.Marks + 2, 2, .8f));
            ScreenTrack screen = Screen(samples.ToArray());
            var marks = new List<GroundMark>();
            GroundMark.At(screen, Ticks.From(.99), marks);
            Check(marks.Count == 0, "no marks before the first");
            GroundMark.At(screen, Ticks.From(1), marks);
            Check(marks.Select(m => m.Start).SequenceEqual(new[] { .1f, .5f, .2f, .3f, .4f }) , "drawn in the game's order, the edge of the course last: " + string.Join(" ", marks.Select(m => m.Start)));
            GroundMark.At(screen, Ticks.From(1.995), marks);
            Check(marks.Count == 5 && marks[0].Start == .1f, "a mark never slides to where another one will be");
            GroundMark.At(screen, Ticks.From(2), marks);
            Check(marks.Count == 1 && marks[0].Start == .7f && marks[0].End == .8f, "all of a mark changes at once");
        }

        private static void Slots()
        {
            foreach (ItemSlot slot in new[]
                     {
                         new ItemSlot(), new ItemSlot { Kind = SlotKind.Club }, new ItemSlot { Kind = SlotKind.Item, Item = 20, Uses = 2, MaxUses = 3, IsGrey = true }, new ItemSlot { Kind = SlotKind.Unknown },
                         new ItemSlot { Kind = SlotKind.Item, Item = 255, Uses = 15, MaxUses = 15 }, new ItemSlot { Kind = SlotKind.Seat, IsGrey = true }, new ItemSlot { Kind = SlotKind.Empty },
                     })
            {
                ItemSlot back = ItemSlot.Of(slot.Number);
                Check(back.Equals(slot) && slot.Number <= SegmentCodec.MaxNumber && (int)(float)slot.Number == slot.Number, $"a slot is one number: {slot.Kind} {slot.Item}");
            }
            Check(new ItemSlot { Kind = SlotKind.Item, Item = 5, Uses = 40, MaxUses = 99 }.Number == new ItemSlot { Kind = SlotKind.Item, Item = 5, Uses = 15, MaxUses = 15 }.Number, "more uses than there is room for are as many as there is room for");
            foreach (float bad in new[] { -1, float.MaxValue, 1e9f, .5f, SegmentCodec.MaxNumber })
            {
                ItemSlot slot = ItemSlot.Of(bad);
                Check(slot.Kind <= SlotKind.Item && slot.Uses >= 0 && slot.Uses <= 15 && slot.MaxUses <= 15 && slot.Item >= 0, "any number is a slot: " + bad);
            }
        }

        private static void Hotbars()
        {
            ScreenTrack screen = Screen((22, 0, HotbarState.Items), (23, 0, 0), (24, 0, 30), (25, 0, 1), (40, 0, new ItemSlot { Kind = SlotKind.Club }.Number), (41, 0, new ItemSlot { Kind = SlotKind.Item, Item = 7 }.Number),
                (23, 1, 1), (25, 1, 0), (22, 2, HotbarState.Swing), (24, 2.5, 60), (22, 3, HotbarState.Cart), (23, 3, 0));
            HotbarState At(double seconds) => HotbarState.At(screen, Ticks.From(seconds), .1f, .1f);
            float Grown(double seconds, int slot) => HotbarState.Grown(screen, Ticks.From(seconds), slot);
            Check(At(0).IsThere && !HotbarState.At(new ScreenTrack(), 5, .1f, .1f).IsThere, "old replays have no slots");
            Check(At(.5).Mode == HotbarState.Items && At(.5).Selected == 0 && At(.5).HasNames && At(3).Mode == HotbarState.Cart && !At(3).HasNames, "the mode and what is selected; seats have no names");
            Check(Grown(.5, 0) == 1 && Grown(.5, 1) == 0 && Grown(1, 0) == 1 && Near(Grown(1.05, 1), .75, 1e-3) && Near(Grown(1.05, 0), .25, 1e-3) && Grown(1.1, 1) == 1 && Grown(1.1, 0) == 0, "a slot grows while the last one shrinks");
            Check(Grown(3, 0) == 1 && Grown(3, 1) == 0, "all at once when the slots are others");
            Check(At(1.9).SwingAlpha == 0 && Near(At(2.05).SwingAlpha, 1 - Math.Exp(-1.2), 1e-3) && Near(At(2.9).SwingAlpha, 1, 1e-3), "the angle takes the slots' place");
            ScreenTrack brief = Screen((22, 0, HotbarState.Items), (22, 1, HotbarState.Swing), (22, 1.05, HotbarState.Items), (22, 1.1, HotbarState.Watching));
            float Crossed(double seconds) => HotbarState.At(brief, Ticks.From(seconds), .1f, .1f).SwingAlpha;
            double top = 1 - Math.Exp(-1.2);
            Check(Near(Crossed(1.05), top, 1e-3) && Near(Crossed(1.09), top * Math.Exp(-.96), 1e-3) && Near(Crossed(1.12), top * Math.Exp(-1.68), 1e-3) && Crossed(3) < 1e-4, "after a brief aim they go back from where they were");
            Check(Near(At(1).AngleFill, .375, 1e-3) && Near(At(2.55).AngleFill, .75 - .375 * Math.Exp(-.8), 1e-3) && At(2.9).Angle == 60, "its ring follows");
            Check(At(.5).AngleAlpha == 1 && At(1).AngleAlpha == 1 && At(1.1).AngleAlpha == 0, "the angle beside the slots is there with the club");
            Check(HotbarState.Slot(screen, 0, 1).Item == 7 && HotbarState.Slot(screen, 0, 5).Kind == SlotKind.None && HotbarState.Slot(screen, 0, 99).Kind == SlotKind.None && HotbarState.SmallSlot(screen, 0, 0).Kind == SlotKind.None, "slots that were never saved aren't there");
        }

        private static void Tints()
        {
            ScreenTrack screen = Screen((4, 0, 0), (5, 0, 0), (0, 0, 0), (6, 0, 0), (9, 0, 0), (4, 1, 1), (5, 1, .5f), (4, 2, 0), (0, 3, 1), (1, 3, .8f), (2, 3, .2f), (3, 3, 1.5f), (6, 4, 1), (7, 4, .3f), (8, 4, .6f), (10, 4, 2), (6, 4.12, 0), (9, 5, 1));
            ScreenTints At(double seconds) => ScreenTints.At(screen, Ticks.From(seconds));
            Check(!At(.99).Stealth && At(1).Stealth && Near(At(1).StealthBlend, .5, 1e-6) && !At(2).Stealth, "the smoke's tint");
            Check(!At(2.9).Flash && At(3).Flash && Near(At(3).FlashBright, .8, 1e-6) && Near(At(3).FlashDuplicate, .2, 1e-6) && Near(At(3).FlashOffset, 1.5, 1e-6), "a camera's flash");
            Check(!At(3.9).Impact && At(4.1).Impact && At(4.1).ImpactAt == new Vector2(.3f, .6f) && At(4.1).ImpactTeam == 2 && !At(4.12).Impact, "an explosion's flash");
            Check(!At(4.9).Crt && At(5).Crt, "and the old television");
            Check(At(2.9).FlashSince == 0 && At(3).FlashSince == 0 && Near(At(3.5).FlashSince, .5, 1e-4), "and since when a camera's flash is on");
            Check(Near(ScreenTints.At(Screen((0, 0, 1)), 5_000).FlashSince, .5, 1e-4), "from the hole's start if it was on by then");
            Check(At(2.9).Display == 1 && Near(At(3).Display, .2, 1e-6), "and the display goes as far as it is bright");
            Check(ScreenTints.At(Screen((0, 0, 1), (1, 0, 5)), 100).Display == 0 && ScreenTints.At(Screen((0, 0, 0), (1, 0, 1)), 100).Display == 1, "never beyond nothing, and only while it is on");
            Check(At(3).ImpactTeam == 0, "without a team until one is known");
        }

        private static void Crosshairs()
        {
            ScreenTrack screen = Screen((11, 0, 0), (12, 0, 0), (13, 0, 0), (11, 1, 9), (12, 2, .5f), (12, 3, 1), (11, 4, 0), (11, 5, 9), (11, 6, 99));
            CrosshairState At(double seconds) => CrosshairState.At(screen, false, Ticks.From(seconds));
            Check(At(.5).Type == 0 && At(1).Type == 9 && At(1).Since == 0 && Near(At(1.25).Since, .25, 1e-4), "a crosshair, and for how long it is there");
            Check(At(3).Charge == 1 && At(2.99).SinceFull == float.PositiveInfinity && At(3).SinceFull == 0 && Near(At(3.1).SinceFull, .1, 1e-4), "its charge, and since when it is full");
            Check(At(4).Type == 0 && Near(At(5.1).Since, .1, 1e-4) && At(5.1).SinceFull == float.PositiveInfinity, "a pulse from the last time doesn't come again");
            Check(At(6).Type == 0, "one that the game doesn't have is none");
            CrosshairState old = CrosshairState.At(new ScreenTrack(), true, 50);
            Check(old.Type == CrosshairState.Scope && old.Since == float.PositiveInfinity && old.Charge == 0 && CrosshairState.At(new ScreenTrack(), false, 50).Type == 0, "old replays have only the scope, in first person");
            Check(CrosshairState.At(screen, true, Ticks.From(.5)).Type == 0, "new ones go by what was saved");
        }

        private static void Previews()
        {
            ScreenTrack screen = Screen((27, 0, 0), (27, 1, 1), (28, 1, 10), (29, 1, 2), (30, 1, -5), (31, 1, 90), (32, 1, 30), (31, 1.0167, -179), (27, 2, 0));
            Check(!PreviewState.At(screen, 0).IsShown && !PreviewState.At(screen, Ticks.From(2)).IsShown && !PreviewState.At(new ScreenTrack(), 5).IsShown, "no line without a swing being aimed");
            PreviewState now = PreviewState.At(screen, Ticks.From(1));
            Check(now.IsShown && now.From == new Vector3(10, 2, -5) && (now.Direction - new Vector3(.8660254f, .5f, 0)).magnitude < 1e-5, "where it starts and goes to");
            ScreenTrack round = Screen((27, 0, 1), (31, 0, 179), (31, .0167, -179));
            Check(PreviewState.At(round, 83).Direction.z < -.999f, "it turns the short way round");
        }

        private static HoleTimeline ScreenHole(string mode, params (int Id, bool Me, bool Spectator)[] players)
        {
            var info = new HoleInfo { Mode = mode };
            var first = new SegmentData();
            foreach ((int id, bool me, bool spectator) in players)
            {
                info.Players.Add(new PlayerRecord { Id = id, Me = me, Spectator = spectator, Team = 1 });
                first.Entities.Add(new EntitySample { Id = id, Kind = EntityKind.Player, Here = true, Key = "Player" });
                first.Poses.Add(new PoseSample { Id = id, P = new Vector3(id, 0, 0), R = Quaternion.identity });
                first.Steps.Add(new StepSample { Id = id, Kind = StepKind.Team, Value = id });
            }
            var second = new SegmentData { Start = 0, End = 20_000 };
            second.Steps.Add(new StepSample { Id = 1, Time = 10_000, Kind = StepKind.Team, Value = 2 });
            second.Steps.Add(new StepSample { Id = 1, Time = 15_000, Kind = StepKind.Team, Value = 77 });
            second.Screen.Add(new ScreenSample { Time = 5_000, Slot = ScreenSlots.Watched, Value = 2 });
            second.Screen.Add(new ScreenSample { Time = 6_000, Slot = ScreenSlots.Watched, Value = 0 });
            second.Screen.Add(new ScreenSample { Time = 7_000, Slot = ScreenSlots.Watched, Value = 50 });
            second.Calls.Add(new CallSample { Id = 2, Time = 3_000, Call = RigTables.LockedOn, X = 1, Y = 1 });
            second.Calls.Add(new CallSample { Id = 2, Time = 4_000, Call = RigTables.LockedOn });
            second.Calls.Add(new CallSample { Id = 2, Time = 5_000, Call = RigTables.LockedOn, X = 1 });
            second.Calls.Add(new CallSample { Id = 2, Time = 6_000, Call = RigTables.LockedOn, X = 1, A = new Vector3(0, 1, 0) });
            second.Calls.Add(new CallSample { Id = 1, Time = 3_500, Call = RigTables.LockedOn, X = 1, A = new Vector3(0, 1.5f, 0) });
            second.Calls.Add(new CallSample { Id = 1, Time = 8_000, Call = RigTables.LockedOn, X = 1, A = new Vector3(0, 1e30f, 0) });
            second.Entities.Add(new EntitySample { Id = 1, Time = 9_000, Kind = EntityKind.Player, Key = "" });
            return HoleTimeline.Build(info, new[] { first, second });
        }

        private static void Teams()
        {
            var teams = new Viewer(ScreenHole(HoleInfo.Teams, (1, true, false), (2, false, false)));
            Check(teams.TeamAt(0) == 1 && teams.TeamAt(9_999) == 1 && teams.TeamAt(10_000) == 2 && teams.TeamAt(15_000) == 0, "your team at the time, and none when the file's number is none");
            Check(new Viewer(ScreenHole("Stroke play", (1, true, false))).TeamAt(0) == 0 && new Viewer(ScreenHole(HoleInfo.Teams, (1, true, true))).TeamAt(0) == 0, "none without teams, and none for someone who only watches");
            Check(new Viewer(ScreenHole(HoleInfo.Teams, (2, false, false))).TeamAt(0) == 0 && new Viewer(ScreenHole(HoleInfo.Teams, (2, false, false))).PlayerAt(0) == null, "nor when nobody is you");
            Check(teams.PlayerAt(0).Id == 1 && teams.PlayerAt(5_000).Id == 2 && teams.PlayerAt(6_000).Id == 1 && teams.PlayerAt(7_000).Id == 1, "it shows you, or whom you watched");
        }

        private static void Targets()
        {
            HoleTimeline hole = ScreenHole("", (1, true, false), (2, false, false));
            var targets = new LockOns(hole);
            Check(targets.All.Count == 2, "two were locked on");
            LockOns.Target one = targets.All.Single(t => t.Thing.Id == 2), other = targets.All.Single(t => t.Thing.Id == 1);
            Check(!one.At(2_999, hole, out _, out _, out _) && one.At(3_000, hole, out bool chest, out Vector3 at, out float since) && chest && at == new Vector3(2, 0, 0) && since == 0 && !one.At(4_000, hole, out _, out _, out _), "from when it was until it wasn't any more");
            Check(other.At(4_500, hole, out chest, out at, out since) && !chest && at == new Vector3(1, 1.5f, 0) && Near(since, .1, 1e-5), "at the place that the game has for it");
            Check(other.At(8_500, hole, out _, out at, out since) && at.y <= 100 && Near(since, .5, 1e-5), "no file puts it out of the world, and a new place isn't a new target");
            Check(one.At(19_000, hole, out _, out _, out since) && Near(since, 1.4, 1e-5), "however long it was locked on by then");
            Check(!other.At(9_500, hole, out _, out _, out _), "who has left isn't locked on");
        }

        private static void BarPlaces()
        {
            Vector3 cup = new Vector3(0, 0, 100);
            Check(HoleProgress.Place(Vector3.zero, cup, 100) == 0 && HoleProgress.Place(new Vector3(0, 0, 50), cup, 100) == .5f && HoleProgress.Place(cup, cup, 100) == 1, "from the tee to the hole");
            Check(HoleProgress.Place(new Vector3(0, 0, -500), cup, 100) == 0 && HoleProgress.Place(Vector3.zero, cup, 0) == 1 && HoleProgress.Place(new Vector3(float.NaN, 0, 0), cup, 100) == 1, "never off the bar");
            var hole = ScreenHole("", (1, true, false), (2, false, false), (3, false, true));
            Check(HoleProgress.IsOn(hole.Entity(1), false, 0) && !HoleProgress.IsOn(hole.Entity(1), false, 9_500) && !HoleProgress.IsOn(hole.Entity(3), true, 0), "who has left or only watches isn't on it");
            float Way(params (float, int)[] tees) => HoleProgress.LongestWay(tees.ToList(), hole, cup);
            Check(Way((90, 0), (80, 2), (60, 3)) == 80 && Way((90, 0), (95, 2)) == 90, "from the nearest tee that is used for so many players, and who only watches isn't one");
            Check(Way((70, 20), (75, 30)) == 70, "or the nearest at all");
            Check(Near(Way(), Mathf.Sqrt(100 * 100 + 9), 1e-3) && HoleProgress.LongestWay(new List<(float, int)>(), HoleTimeline.Build(new HoleInfo(), new[] { new SegmentData() }), cup) == 0, "or from where the furthest player began");
            var ended = new SegmentData();
            ended.Entities.Add(new EntitySample { Id = 1, Kind = EntityKind.Player, Here = true });
            ended.Poses.Add(new PoseSample { Id = 1, R = Quaternion.identity });
            ended.Steps.Add(new StepSample { Id = 1, Kind = StepKind.Result, Value = -1 });
            var later = new SegmentData { End = 10 };
            later.Steps.Add(new StepSample { Id = 1, Time = 5, Kind = StepKind.Result, Value = 1 });
            hole = HoleTimeline.Build(new HoleInfo(), new[] { ended, later });
            Check(HoleProgress.IsOn(hole.Entity(1), false, 4) && !HoleProgress.IsOn(hole.Entity(1), false, 5), "nor who has finished");
            Color[] colours = Enumerable.Range(0, 24).Select(PlayerColours.Of).ToArray();
            Check(colours.Distinct().Count() == 24 && colours.All(c => c.a == 1 && c.r >= 0 && c.r <= 1 && c.g >= 0 && c.g <= 1 && c.b >= 0 && c.b <= 1 && c.r + c.g + c.b > .8f), "each player has a colour of their own, and none is dark");
            double Apart(Color a, Color b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);
            Check(Enumerable.Range(0, 7).All(i => Apart(colours[i], colours[i + 1]) > .5), "and neighbours aren't alike");
        }

        private static void Markers()
        {
            var style = new MarkerStyle
            {
                FadeStart = 5, FadeEnd = 15, MinSize = 40, MaxSize = 80, MinSizeDistance = 200, MaxSizeDistance = 20, MinIconY = 10, MaxIconY = 30, OffscreenSize = 50, EdgeDistance = 60,
            };
            MarkerState At(Vector3 screen, Vector3 seen, float distance) => MarkerState.At(style, screen, seen, distance, 1920, 1080, 1.5f);
            MarkerState now = At(new Vector3(500, 400, 100), new Vector3(1, 1, 100), 110);
            Check(!now.IsOffscreen && now.Place == new Vector2(500, 400) && now.Alpha == 1 && Near(now.Size, 60, 1e-3) && Near(now.IconY, 20, 1e-3), "on the screen it is where the thing is, smaller further away");
            Check(At(new Vector3(500, 400, 4), default, 4).Alpha == 0 && Near(At(new Vector3(500, 400, 10), default, 10).Alpha, .5, 1e-4), "near the camera it fades");
            now = At(new Vector3(5000, 540, 50), new Vector3(30, 0, 50), 3);
            Check(now.IsOffscreen && Near(now.Place.x, 1920 - 90, 1e-2) && Near(now.Place.y, 540 - 25 * 1.5, 1e-2) && now.Angle == 0 && now.Alpha == 1 && now.Size == 50, "beside the screen it is at the edge, with the arrow that way");
            now = At(new Vector3(960, 540, -50), new Vector3(0, -20, -50), 50);
            Check(now.IsOffscreen && Near(now.Place.x, 960, 1e-2) && Near(now.Place.y, 90 - 37.5, 1e-2) && Near(now.Angle, -90, 1e-3), "behind the camera too");
            Check(!At(new Vector3(-30, 540, 50), new Vector3(-30, 0, 50), 50).IsOffscreen, "half of it is enough to be on the screen");
            now = At(new Vector3(960, 540, -50), Vector3.zero, 50);
            Check(float.IsFinite(now.Place.x) && float.IsFinite(now.Place.y), "straight behind it is somewhere");
            style.IsHiddenOnscreen = true;
            Check(At(new Vector3(500, 400, 100), default, 100).Alpha == 0 && At(new Vector3(5000, 400, 100), new Vector3(9, 0, 9), 100).Alpha == 1, "one that only shows at the edge");
        }

        private static void ScreensFromBadFiles()
        {
            var values = new[] { -2_000_000f, 2_000_000f, -1, .5f, 300, 1e30f };
            foreach (float bad in values)
            {
                var screen = new ScreenTrack();
                for (int slot = 0; slot <= byte.MaxValue; slot++)
                    screen.Add(new ScreenSample { Slot = (byte)slot, Time = slot % 7, Value = bad }, new MemoryBudget());
                foreach (int time in new[] { -1, 0, 3, 100, 100_000 })
                {
                    MeterState meter = MeterState.At(screen, time, Style);
                    Check(In(meter.Alpha, 0, 1) && In(meter.LevelAlpha, 0, 1) && In(meter.Power, 0, 2) && In(meter.Percent, 0, 999) && In(meter.Scale, 1, 2) && In(meter.Tilt, -3, 3) && In(meter.FlagAlpha, 0, 1)
                          && In(meter.FlagX, -50, 50) && In(meter.FlagHeight, 0, 2), $"the meter stays whole with {bad}");
                    var marks = new List<GroundMark>();
                    GroundMark.At(screen, time, marks);
                    Check(marks.Count <= ScreenSlots.MostMarks && marks.All(m => In(m.Start, 0, 2) && In(m.End, 0, 2)), "so do the marks");
                    HotbarState bar = HotbarState.At(screen, time, .1f, .1f);
                    Check(bar.Mode >= 0 && bar.Mode <= 3 && bar.Selected >= -1 && bar.Selected < ScreenSlots.MostHotkeys && In(bar.SwingAlpha, 0, 1) && In(bar.AngleAlpha, 0, 1) && In(bar.AngleFill, 0, 1) && In(bar.Angle, 0, 90), "and the slots");
                    ScreenTints tints = ScreenTints.At(screen, time);
                    Check(In(tints.StealthBlend, 0, 10) && In(tints.FlashBright, 0, 10) && In(tints.FlashDuplicate, 0, 10) && In(tints.FlashOffset, -10, 10) && In(tints.ImpactAt.x, -10, 10) && In(tints.ImpactTeam, 0, 2), "and the tints");
                    CrosshairState cross = CrosshairState.At(screen, false, time);
                    Check(cross.Type >= 0 && cross.Type <= 12 && In(cross.Charge, 0, 1), "and the crosshair");
                    PreviewState preview = PreviewState.At(screen, time);
                    Check(In(preview.From.x, -SegmentCodec.MaxDistance, SegmentCodec.MaxDistance) && (!preview.IsShown || Near(preview.Direction.magnitude, 1, 1e-3)), "and the line");
                }
            }
            bool In(float value, float from, float to) => value >= from && value <= to;
        }

        private static void ScreensOfOldFiles()
        {
            var old = new ScreenTrack();
            Check(!MeterState.At(old, 100, Style).IsThere && !HotbarState.At(old, 100, .1f, .1f).IsThere && !PreviewState.At(old, 100).IsShown, "an old replay has no meter, slots or line");
            HoleTimeline hole = ScreenHole("", (1, true, false));
            Check(new LockOns(HoleTimeline.Build(new HoleInfo(), new[] { new SegmentData() })).All.Count == 0 && new Viewer(hole).PlayerAt(0).Id == 1, "and nothing locked on");
        }

        /// <summary>What shows at a moment is the same however it was reached.</summary>
        private static void SameHoweverReached()
        {
            string Shown(ScreenTrack screen, int time)
            {
                MeterState m = MeterState.At(screen, time, Style);
                return $"{m.Alpha} {m.LevelAlpha} {m.Power} {m.Percent} {m.Scale} {m.Tilt}";
            }
            ScreenTrack forward = Screen(Swing), back = Screen(Swing), jumps = Screen(Swing);
            var times = Enumerable.Range(0, 500).Select(i => i * 100).ToArray();
            string[] first = times.Select(t => Shown(forward, t)).ToArray(), second = times.Reverse().Select(t => Shown(back, t)).Reverse().ToArray();
            var random = new System.Random(5);
            Check(first.SequenceEqual(second), "forward and in reverse");
            Check(Enumerable.Range(0, 300).Select(_ => random.Next(times.Length)).All(i => Shown(jumps, times[i]) == first[i]), "and after any jump");
        }

        private static void ScreenInTheReport()
        {
            var stats = new HoleStats(1);
            var data = new SegmentData();
            foreach (int slot in new[] { 4, 4, 11, 64, 65, 100, 200 })
                data.Screen.Add(new ScreenSample { Slot = (byte)slot });
            stats.Count(data);
            Check(stats.Samples().EndsWith(", screen by slot: 4 x 2, 11 x 1, 64 x 4"), "the report counts them by slot, all marks together: " + stats.Samples());
        }

        /// <summary>
        /// Three minutes in which somebody aims for half the time and turns all the while, with eight grounds ahead, in the
        /// files' blocks of two seconds.
        /// </summary>
        private static void WhatItTakes()
        {
            long bytes = 0;
            int samples = 0;
            var last = new int[ScreenSlots.Count];
            var data = new SegmentData();
            var opening = new SegmentData();
            var state = new HoleState();
            state.Begin(new SegmentData());
            var random = new System.Random(3);
            for (int tick = 0; tick <= 180 * 60; tick++)
            {
                int time = tick * 10_000 / 60, cycle = tick % 1200;
                void Set(int slot, double value, int steps = 1)
                {
                    var now = (int)Math.Round(value * steps);
                    if (now == last[slot])
                        return;
                    last[slot] = now;
                    data.Screen.Add(new ScreenSample { Time = time, Slot = (byte)slot, Value = now / (float)steps });
                }
                bool aims = cycle < 600;
                Set(ScreenSlots.MeterOpen, aims ? 1 : 0);
                Set(ScreenSlots.PreviewShown, aims ? 1 : 0);
                if (aims)
                {
                    double yaw = 20 * Math.Sin(tick / 40.0) + random.NextDouble() / 4;
                    Set(ScreenSlots.FlagYaw, yaw, 4);
                    Set(ScreenSlots.FlagPower, .6 + .1 * Math.Sin(tick / 300.0), 512);
                    Set(ScreenSlots.PreviewYaw, yaw, 4);
                    if (tick % 2 == 0)
                    {
                        Set(ScreenSlots.MarkCount, 7 + (cycle / 100) % 2);
                        for (int i = 0; i < 8; i++)
                        {
                            Set(ScreenSlots.Marks + 3 * i, 1 + (i + cycle / 200) % 5);
                            Set(ScreenSlots.Marks + 3 * i + 1, i / 8.0 + .05 * Math.Sin(yaw / 5 + i), 512);
                            Set(ScreenSlots.Marks + 3 * i + 2, (i + 1) / 8.0 + .05 * Math.Sin(yaw / 5 + i + 1), 512);
                        }
                    }
                    if (cycle >= 480)
                    {
                        Set(ScreenSlots.MeterPower, (cycle - 480) / 110.0, 512);
                        Set(ScreenSlots.MeterPercent, (cycle - 480) / 1.1);
                    }
                }
                if (tick % 40 == 0)
                    Set(ScreenSlots.Selected, random.Next(4));
                if (tick % 120 != 0 || tick == 0)
                    continue;
                data.End = time;
                samples += data.Screen.Count;
                // Each block says how all of it stood before, as the writing thread does it.
                state.WriteOpening(opening);
                data.Opening = opening;
                state.Fold(data);
                var packed = new ByteWriter();
                SegmentCodec.Pack(data, packed);
                using var file = new System.IO.MemoryStream();
                using (var deflate = new System.IO.Compression.DeflateStream(file, System.IO.Compression.CompressionLevel.Optimal, true))
                    deflate.Write(packed.Buffer, 0, packed.Length);
                bytes += file.Length;
                data.Clear();
                data.Start = time;
            }
            Check(bytes < 70_000, $"a busy hole's screen takes {bytes / 1000} KB, for {samples} samples");
        }
    }
}
