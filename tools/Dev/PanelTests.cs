using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ReplayViewer.Dev
{
    /// <summary>The viewer's panels: where everything is, what a click hits, and what is in them at a moment.</summary>
    internal static partial class Tests
    {
        private static void PanelTests()
        {
            TextsHaveRoom();
            TimeLine();
            ManyMarkers();
            MarkerColours();
            PanelPlaces();
            BarRow();
            DisplayMovesAway();
            CardsInARow();
            ManyCards();
            WhatPlayersAreDoing();
            LinesOfHoles();
            LinesFiltered();
            LinesChosen();
            LinesScroll();
            EventsOfOtherHoles();
            ReadingMakesRoom();
            ReadingFails();
            LongMenus();
            HeldLines();
            CleanRecording();
            OnePressInTheCleanView();
            RecordButton();
            NamesOverHeads();
            NamesFarAway();
            KeyHints();
            WordsOnButtons();
            Symbols();
            TouchedColours();
            ViewerColours();
        }

        // ---- the time line ----

        private const float RailWidth = 1824, MarkerGap = 10;

        private static void TimeLine()
        {
            int length = At("4:09.0");
            foreach (string time in new[] { "0:00.0", "1:42.0", "2:31.5", "4:09.0" })
                Check(Near(TimelineLayout.TimeAt(TimelineLayout.XOf(At(time), RailWidth, length), RailWidth, length), At(time), Ticks.From(.2)), "a click lands where the knob was: " + time);
            Check(TimelineLayout.TimeAt(-50, RailWidth, length) == 0 && TimelineLayout.TimeAt(9999, RailWidth, length) == length, "dragging past the ends stops at them");
            Check(TimelineLayout.TimeAt(float.NaN, RailWidth, length) == 0 && TimelineLayout.TimeAt(5, 0, length) == 0 && TimelineLayout.XOf(5, RailWidth, 0) == 0, "a bar or a hole without any length has only a start");
            Check(TimelineLayout.XOf(length * 2, RailWidth, length) == RailWidth && TimelineLayout.XOf(-5, RailWidth, length) == 0, "no time is outside of the bar");
            Check(Near(TimelineLayout.TimeAt(RailWidth, RailWidth, int.MaxValue), int.MaxValue, 1) && Near(TimelineLayout.XOf(int.MaxValue / 2, RailWidth, int.MaxValue), RailWidth / 2, .01), "nor does a length that only a made-up file has go wrong");
            foreach ((string clock, double seconds) in new[] { ("0:00", 0.0), ("0:00", .99), ("0:58", 58.4), ("1:42", 102.0), ("59:59", 3599.9), ("1:01:05", 3665.0), ("0:00", -4) })
                Check(TimelineLayout.Clock(Ticks.From(seconds)) == clock, $"{seconds} seconds are {clock}: {TimelineLayout.Clock(Ticks.From(seconds))}");
        }

        private static MatchEvent[] Happen(params string[] times) => times.Select(time => Event(time, EventKind.Knockout, Mossy, Henlo)).ToArray();

        private static void ManyMarkers()
        {
            int length = At("4:09.0");
            float[] Places(IReadOnlyList<MatchEvent> events) => TimelineLayout.Markers(events, RailWidth, length, MarkerGap);
            Check(Places(new MatchEvent[0]).Length == 0, "nothing happened");
            Check(Places(Happen("1:44.0", "1:44.0")).Distinct().Count() == 2, "markers don't cover each other");
            Check(Places(Happen("0:58.0", "2:05.0")).Zip(Happen("0:58.0", "2:05.0"), (x, e) => Near(x, TimelineLayout.XOf(e.Time, RailWidth, length), .01)).All(x => x), "one with room around it is at its time");
            float[] three = Places(Happen("2:00.0", "2:00.0", "2:00.0"));
            Check(Near(three[1], TimelineLayout.XOf(At("2:00.0"), RailWidth, length), .01) && Near(three[1] - three[0], MarkerGap, .01) && Near(three[2] - three[1], MarkerGap, .01), "several at one time are around it: " + string.Join(" ", three));

            foreach ((int count, string where) in new[] { (30, "0:00.0"), (30, "4:09.0"), (183, "1:00.0"), (184, "1:00.0"), (5000, "1:00.0") })
            {
                float[] all = Places(Enumerable.Repeat(where, count).SelectMany(time => Happen(time)).ToArray());
                Check(all.Length == count && all.All(x => x >= 0 && x <= RailWidth), $"{count} at {where} stay on the bar");
                double least = all.Zip(all.Skip(1), (a, b) => (double)b - a).Min();
                Check(count > RailWidth / MarkerGap + 1 ? least >= 0 : least >= MarkerGap - .01, $"{count} at {where} are apart as long as they fit: {least}");
                Check(all.Distinct().Count() <= RailWidth / MarkerGap + 1.01, $"{count} at {where} take no more markers than there is room for: {all.Distinct().Count()}");
            }

            // More than fit: each stays close to its time, on a marker that it shares.
            MatchEvent[] many = Enumerable.Range(0, 3000).Select(i => new MatchEvent { Time = (int)(length * (long)i / 3000), Kind = EventKind.QuickChat }).ToArray();
            float[] shared = Places(many);
            Check(shared.Zip(many, (x, e) => Math.Abs(x - TimelineLayout.XOf(e.Time, RailWidth, length))).Max() <= MarkerGap, "of thousands each is still near its time");
            Check(shared.Distinct().OrderBy(x => x).ToArray() is float[] places && places.Zip(places.Skip(1), (a, b) => b - a).Min() >= MarkerGap - .01, "and the markers don't cover each other");
        }

        private static void MarkerColours()
        {
            (MatchEvent What, EventColour Colour)[] all =
            {
                (Event("1:00", EventKind.ItemHit, Mossy, Henlo, InfoFeedIconType.Rocket), EventColour.Hit), (Event("1:00", EventKind.Knockout, Mossy, Henlo), EventColour.Hit),
                (Event("1:00", EventKind.SelfKnockout, Mossy, 0, InfoFeedIconType.Landmine), EventColour.Hit), (Event("1:00", EventKind.Elimination, Mossy, Henlo, InfoFeedIconType.FellIntoWater), EventColour.Hit),
                (Event("1:00", EventKind.SelfElimination, Pip, 0, InfoFeedIconType.FellIntoWater), EventColour.Other), (Event("1:00", EventKind.SelfElimination, Pip, 0, InfoFeedIconType.TimedOut), EventColour.Other),
                (Event("1:00", EventKind.Finished), EventColour.Finish), (Event("1:00", EventKind.QuickChat), EventColour.Other), (Event("1:00", EventKind.Joined), EventColour.Other), (Event("1:00", EventKind.Left), EventColour.Other),
            };
            foreach ((MatchEvent what, EventColour colour) in all)
                Check(EventColours.Of(what) == colour, $"{EventWords.For(what, Name)} is {colour}: {EventColours.Of(what)}");
        }

        // ---- places ----

        private static readonly (float Width, float Height)[] Screens = { (1920, 1080), (2560, 1440), (2520, 1080), (3440, 1440), (1920, 1200), (1280, 1024), (3840, 1080) };

        private static bool IsIn(Place inner, Place outer) => inner.X >= outer.X - .01 && inner.Y >= outer.Y - .01 && inner.Right <= outer.Right + .01 && inner.Bottom <= outer.Bottom + .01;

        private static bool Overlap(Place a, Place b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

        private static void PanelPlaces()
        {
            Check(new Place(10, 20, 30, 40) is Place p && p.Contains(new Vector2(10, 20)) && p.Contains(new Vector2(39, 59)) && !p.Contains(new Vector2(40, 30)) && !p.Contains(new Vector2(20, 19)), "what is in a place");
            foreach ((float width, float height) in Screens)
            {
                string on = $" on {width} x {height}";
                Vector2 size = ViewerLook.Size(width, height);
                Check(size.x >= 1919.9 && size.y >= 1079.9 && (Near(size.x, 1920, .1) || Near(size.y, 1080, .1)) && Near(size.x / size.y, width / height, .001), "more room and never less" + on + $": {size}");
                float w = size.x, h = size.y;
                var screen = new Place(0, 0, w, h);
                Place bar = ViewerLook.Bar(w, h), line = ViewerLook.BarLine(w, h), rail = ViewerLook.Rail(w, h);
                Check(Near(bar.Bottom, h, .01) && bar.Width == w && Near(line.Bottom, bar.Y, .01) && Near(rail.X, 48, .01) && Near(rail.Right, w - 48, .01) && IsIn(rail, bar), "the bar is at the bottom, as wide as the screen" + on);
                ViewerLook.HoleBoxes(80, 74, w, out Place hole, out Place par);
                Check(Near(par.Right, w - 24, .01) && Near(par.X - hole.Right, 12, .01) && par.Y == 21, "hole and par are at the right" + on);
                Place list = ViewerLook.Events(5000, h);
                Check(Near(list.Right, 477, .01) && list.Y == 144 && Near(list.Bottom, line.Y - 16, .01), "a long list ends 16 above the bar" + on);
                Check(ViewerLook.Events(100, h).Bottom < list.Bottom, "a short one before that");
                Place[] views = ViewerLook.Views(new[] { 134f, 130, 40, 124 }, w, h, out Place around);
                Check(Near((around.X + around.Right) / 2, w / 2, .6) && Near(around.Bottom, line.Y - 21, .01) && views.All(v => IsIn(v, around)) && !views.Where((v, i) => views.Skip(i + 1).Any(o => Overlap(v, o))).Any(), "the view buttons are in the middle, one next to the other" + on);
                Place said = ViewerLook.Said(300, 46, 0, w, h);
                Check(Near((said.X + said.Right) / 2, w / 2, .6) && Near(around.Y - said.Bottom, 16, .01), "the mod's lines are above them" + on);
                Check(ViewerLook.MostSaid(w) + 2 * 477 <= w, "however long, beside the list" + on);
                Check(IsIn(ViewerLook.Filter(0), screen) && !Overlap(ViewerLook.Filter(0), ViewerLook.Filter(1)) && ViewerLook.Filter(1).Right <= list.Right, "both filters are in the list" + on);
            }
            // The numbers of the approved picture.
            Check(Same(ViewerLook.Events(6 * 40 + 50 + 4 * 57, 1080), new Place(-30, 144, 507, 610)), "the list of the picture: " + Say(ViewerLook.Events(6 * 40 + 50 + 4 * 57, 1080)));
            Check(Same(ViewerLook.Bar(1920, 1080), new Place(0, 889, 1920, 191)) && Same(ViewerLook.Rail(1920, 1080), new Place(48, 934, 1824, 15)), "the bar of the picture");
            Check(Same(ViewerLook.Said(300, 46, 0, 1920, 1080), new Place(810, 733, 300, 46)), "the line of the picture: " + Say(ViewerLook.Said(300, 46, 0, 1920, 1080)));
            Check(ViewerLook.Views(new[] { 134f, 130, 40, 124 }, 1920, 1080, out Place box)[0].Y == 801 && box.Y == 795 && box.Height == 63, "the view buttons of the picture");
            // The widths of "Third person", "Ball" and "Free camera". With the picture's numbers the wind under the meter ends at 622.
            foreach (float name in new[] { 60f, 136, 178, 220, ViewerLook.MostView })
            {
                ViewerLook.Views(new[] { name, 129, 39, 125 }, 1920, 1080, out box);
                Check(box.X >= 622 + 6 && box.Right <= 1420 && (name > 150 || Near((box.X + box.Right) / 2, 960, .01)), $"however long a name is, they are beside the meter and the slots, and in the middle while they fit there: {name} {Say(box)}");
            }
            Check(ViewerLook.MostView >= 220, "a name of twenty letters is there as a whole");

            Place[] two = ViewerLook.EventButtons(168, 102, 500);
            Check(Same(two[0], new Place(36, 501, 202, 42)) && Same(two[1], new Place(248, 501, 136, 42)), "the buttons of an event: " + Say(two[0]) + Say(two[1]));
            two = ViewerLook.EventButtons(900, 700, 0);
            Check(two[1].Right <= 456.1 && two[0].Width > 150 && two[1].Width > 150 && !Overlap(two[0], two[1]), "with long names both still fit: " + Say(two[0]) + Say(two[1]));
            two = ViewerLook.EventButtons(900, 60, 0);
            Check(two[1].Right <= 456.1 && Near(two[1].Width, 94, .01) && two[0].Width > 300, "and a short one leaves its room to the other: " + Say(two[0]));

            foreach ((int display, int? loading, int ours) in new (int, int?, int)[] { (0, 100, 1), (5, 6, 5), (0, null, 1), (10, 5, 4), (0, 32767, 1), (32767, null, 32767) })
                Check(ViewerLook.Order(display, loading) == ours, $"over a display at {display} and under a loading screen at {loading}: {ViewerLook.Order(display, loading)}");
        }

        private static bool Same(Place a, Place b) => Near(a.X, b.X, .01) && Near(a.Y, b.Y, .01) && Near(a.Width, b.Width, .01) && Near(a.Height, b.Height, .01);

        private static string Say(Place p) => FormattableString.Invariant($"({p.X} {p.Y} {p.Width} {p.Height})");

        private static void BarRow()
        {
            var row = new List<BarButton> { BarButton.Back20, BarButton.Back5, BarButton.Reverse, BarButton.Play, BarButton.On5, BarButton.On20, BarButton.Speed, BarButton.PreviousEvent, BarButton.NextEvent };
            float[] x = { 46, 155, 250, 427, 530, 625, 734, 869, 1082 };
            Check(row.Select((one, i) => Near(ViewerLook.BarButtonAt(row, i, 1080).X, x[i], .01) && ViewerLook.BarButtonAt(row, i, 1080).Y == 973).All(at => at), "the buttons are where the picture has them");
            float end = ViewerLook.BarButtonAt(row, row.Count - 1, 1080).Right;
            row.Add(BarButton.Record);
            Check(Near(ViewerLook.BarButtonAt(row, row.Count - 1, 1080).X, end + 13, .01), "one more goes after the last");
        }

        private static void DisplayMovesAway()
        {
            foreach ((float width, float height) in Screens)
            {
                Vector2 panels = ViewerLook.Size(width, height);
                float middle = panels.y - 495;
                foreach (float units in new[] { 1080f, 1440 })
                {
                    // The display's own units: so many to its height.
                    var display = new Vector2(units * width / height, units);
                    Vector2 own = new Vector2(520, 720) * units / 1080, by = ViewerLook.Shift(own, ViewerLook.MeterMiddle(panels.y), display);
                    Vector2 there = (own + by) * (panels.y / units);
                    Check(Near(there.x, 585, .1) && Near(there.y, middle, .1), $"the meter goes to its place on {width} x {height}, {units}: {there}");
                }
            }
            Check(ViewerLook.MeterMiddle(1080) == new Vector2(585, 585) && ViewerLook.SlotsBottom(1080).y == 846 && ViewerLook.ProgressBar(1080) == new Vector2(500, 124) && ViewerLook.WindRow(1080) == new Vector2(500, 172), "the places of the picture");
            Vector2 slots = ViewerLook.Shift(new Vector2(1700, 1020), ViewerLook.SlotsBottom(1080), new Vector2(1920, 1080));
            Check(slots.x == 0 && Near(slots.y, -174, .01), "the slots only go up: " + slots);
            Check(ViewerLook.Shift(new Vector2(float.NaN, 585), ViewerLook.MeterMiddle(1080), new Vector2(1920, 1080)) == Vector2.zero && ViewerLook.Shift(new Vector2(5, 5), ViewerLook.MeterMiddle(1080), Vector2.zero) == Vector2.zero, "with nothing to go by they stay");
        }

        // ---- the players ----

        private static void CardsInARow()
        {
            var row = new CardRow();
            row.Lay(new float[] { 172, 127, 124, 140, 135 }, 1596);
            Check(row.First == 0 && row.End == 5 && row.ArrowBefore == null && row.ArrowAfter == null, "five fit");
            Check(row.PlaceOf(0).X == 24 && row.PlaceOf(1).X == 24 + 172 + 12 && row.PlaceOf(4).Right <= 1596 && row.PlaceOf(0).Y == 21 && row.PlaceOf(0).Height == 82, "one next to the other");
            Check(row.At(new Vector2(30, 30)) == 0 && row.At(new Vector2(210, 100)) == 1 && row.At(new Vector2(200, 50)) == CardRow.Between && row.At(new Vector2(30, 110)) == CardRow.Nothing && row.At(new Vector2(1000, 50)) == CardRow.Nothing, "what a click hits");
            row.Page(true);
            row.Scroll(3);
            Check(row.First == 0, "nothing to scroll");
            row.Lay(new float[0], 1596);
            Check(row.End == 0 && row.At(new Vector2(30, 30)) == CardRow.Nothing, "nobody");
        }

        private static void ManyCards()
        {
            foreach (int count in new[] { 13, 16, 64, 1000 })
                foreach (float room in new[] { 1596f, 2196 })
                {
                    float[] widths = Enumerable.Range(0, count).Select(i => 110f + i * 37 % 230).ToArray();
                    var row = new CardRow();
                    row.Lay(widths, room);
                    if (row.End == count)
                        continue;
                    string of = $" of {count} in {room}";
                    var seen = new HashSet<int>();
                    bool isRight = true;
                    int pages = 0;
                    void Look()
                    {
                        for (int i = row.First; i < row.End; i++)
                            seen.Add(i);
                        float right = (row.ArrowAfter ?? row.PlaceOf(row.End - 1)).Right, left = (row.ArrowBefore ?? row.PlaceOf(row.First)).X;
                        isRight &= right <= room && left == 24 && row.End > row.First && (row.ArrowBefore == null) == (row.First == 0) && (row.ArrowAfter == null) == (row.End == count);
                        // No more would fit.
                        isRight &= row.End == count || row.PlaceOf(row.End - 1).Right + 12 + widths[row.End] + (row.End + 1 < count ? 50 : 0) > room;
                    }
                    Look();
                    while (row.ArrowAfter is Place after && pages++ < 2000)
                    {
                        int end = row.End;
                        Check(row.At(new Vector2(after.X + 5, after.Y + 5)) == CardRow.After, "the arrow is hit" + of);
                        row.Page(true);
                        isRight &= row.First == end || row.End == count;
                        Look();
                    }
                    Check(isRight && seen.Count == count, "pages of whole players, and everyone is on one" + of);
                    seen.Clear();
                    while (row.ArrowBefore is Place && pages++ < 4000)
                    {
                        int first = row.First;
                        row.Page(false);
                        isRight &= row.First < first && row.End >= first;
                        Look();
                    }
                    Check(isRight && seen.Count >= count - 30 && row.First == 0, "and back" + of);
                    foreach (int i in new[] { count - 1, 0, count / 2, count / 2 + 1 })
                    {
                        row.Reveal(i);
                        Check(row.First <= i && i < row.End, $"player {i} comes into view" + of);
                    }
                    int before = row.First;
                    row.Reveal(row.First);
                    row.Reveal(row.End - 1);
                    Check(row.First == before, "who is in view already moves nothing" + of);
                    row.Scroll(1);
                    Check(row.First == before + 1, "the wheel goes one on" + of);
                    row.Scroll(-5000);
                    Check(row.First == 0, "and stops at the first" + of);
                    row.Scroll(5000);
                    Look();
                    Check(row.End == count && isRight, "and at the last" + of);
                    row.Lay(widths.Select(x => x + 20).ToArray(), room);
                    Check(row.First > 0 && row.End > row.First, "with other widths it stays about where it was" + of);
                    row.Lay(widths.Take(3).ToArray(), room);
                    Check(row.First == 0 && row.End == 3, "until there are fewer" + of);
                }
            var wide = new CardRow();
            wide.Lay(new float[] { 5000, 5000, 5000 }, 1596);
            Check(wide.End == 1 && wide.ArrowAfter is Place, "one that is wider than all the room is still shown");
        }

        private static void WhatPlayersAreDoing()
        {
            var info = new HoleInfo
            {
                Players =
                {
                    new PlayerRecord { Id = 1, Name = "Henlo", Me = true }, new PlayerRecord { Id = 2, Name = "Mossy" }, new PlayerRecord { Id = 3, Name = "Pip" },
                    new PlayerRecord { Id = 4, Name = "Waffle" }, new PlayerRecord { Id = 5, Name = "Biscuit" }, new PlayerRecord { Id = 6, Name = "Zoe" },
                },
            };
            void Starts(SegmentData d, int id, double at)
            {
                d.Comes(id, at, EntityKind.Player);
                d.Is(id, at, id);
                d.Looks(id, at, Look.Visible);
                d.Steps(id, at, StepKind.Strokes, 0);
                d.Steps(id, at, StepKind.Result, 0);
            }
            HoleTimeline hole = HoleTimeline.Build(info, Recorded(
                Part(0, 0, d =>
                {
                    for (int id = 1; id <= 5; id++)
                        Starts(d, id, 0);
                }),
                Part(0, 60, d =>
                {
                    d.Steps(1, 3, StepKind.Strokes, 1);
                    d.Steps(1, 8, StepKind.Strokes, 3);
                    d.Looks(2, 10, 0);
                    d.Looks(2, 12, Look.Visible);
                    d.Steps(3, 20, StepKind.Result, 1);
                    d.Steps(4, 30, StepKind.Result, 2);
                    d.Looks(4, 31, 0);
                    d.Steps(5, 40, StepKind.Result, 2);
                    d.Looks(5, 41, 0);
                    Starts(d, 6, 15);
                    d.Goes(2, 50, EntityKind.Player);
                    d.Events.AddRange(new[]
                    {
                        new MatchEvent { Time = Ticks.From(5), Kind = EventKind.SelfElimination, Actor = 4, Icon = (int)InfoFeedIconType.TimedOut, Text = "" },
                        new MatchEvent { Time = Ticks.From(30.1), Kind = EventKind.SelfElimination, Actor = 4, Icon = (int)InfoFeedIconType.FellIntoLava, Text = "" },
                        new MatchEvent { Time = Ticks.From(40.4), Kind = EventKind.SelfElimination, Actor = 5, Icon = (int)InfoFeedIconType.TimedOut, Text = "" },
                    });
                })));
            var all = new Watchables(hole).All;
            var standings = new Standings(hole, all);
            string Of(string name, double at)
            {
                Standing now = standings.At(all.FindIndex(one => one.Name == name), Ticks.From(at));
                return now.Words + (now.IsDim ? ", dim" : "");
            }
            void Is(string name, double at, string words) => Check(Of(name, at) == words, $"{name} at {at} s: {Of(name, at)}, not {words}");
            Is("Henlo", 0, "0 strokes");
            Is("Henlo", 3, "1 stroke");
            Is("Henlo", 9, "3 strokes");
            Is("Mossy", 11, "0 strokes");
            Is("Pip", 19.9, "0 strokes");
            Is("Pip", 21, "In the hole");
            Is("Waffle", 30.5, "Eliminated");
            Is("Waffle", 35, "Eliminated, dim");
            Is("Biscuit", 45, "Out of time, dim");
            Is("Zoe", 2, "Not here yet, dim");
            Is("Zoe", 16, "0 strokes");
            Is("Mossy", 51, "Left, dim");
            Is("Mossy", 49, "0 strokes");
            Is("Henlo", 4, "1 stroke");
            Check(ReferenceEquals(standings.At(0, Ticks.From(9)).Words, standings.At(0, Ticks.From(10)).Words), "the same words are the same text");

            // One who recorded it without playing.
            var watched = HoleTimeline.Build(new HoleInfo { Players = { new PlayerRecord { Id = 1, Name = "Henlo", Me = true, Spectator = true } } }, new[] { Part(0, 0), Part(0, 5) });
            Standing me = new Standings(watched, new Watchables(watched).All).At(0, 5);
            Check(me.Words == "Watching" && me.IsDim, "one who only watched: " + me.Words);
            HoleTimeline odd = HoleTimeline.Build(new HoleInfo { Players = { new PlayerRecord { Id = 1, Name = "Henlo", Me = true } } }, Recorded(Part(0, 0, d => Starts(d, 1, 0)), Part(0, 9, d => { d.Steps(1, 1, StepKind.Strokes, int.MinValue); d.Steps(1, 2, StepKind.Strokes, int.MaxValue); d.Steps(1, 3, StepKind.Result, 77); d.Steps(1, 4, StepKind.Result, 4); })));
            var one = new Standings(odd, new Watchables(odd).All);
            Check(one.At(0, 15000).Words == "0 strokes" && one.At(0, 25000).Words == "999 strokes" && one.At(0, 35000).Words == "999 strokes" && one.At(0, 45000).Words == "Watching", "numbers that only a made-up file has");
        }

        // ---- the list of events ----

        /// <summary>Three holes: the first with two events, the second still being read, the third not in this version.</summary>
        private static EventLines TheHoles(out HoleEvents[] known)
        {
            HoleEvents[] all =
            {
                new HoleEvents(Events(Event("0:58", EventKind.SelfElimination, Pip, 0, InfoFeedIconType.FellIntoWater), Event("1:00", EventKind.Popup, Pip), Event("1:44", EventKind.ItemHit, Mossy, Henlo), Event("2:31", EventKind.Finished, Mossy), Event("2:40", EventKind.QuickChat, Henlo)), People(), false),
                null, null, new HoleEvents("This hole is damaged."), new HoleEvents(Events(), People(), true),
            };
            known = all;
            return new EventLines(5, hole => hole != 2, hole => all[hole]);
        }

        private static List<PlayerRecord> People() => new List<PlayerRecord> { new PlayerRecord { Id = Mossy, Name = "Mossy" }, new PlayerRecord { Id = Henlo, Name = "Henlo", Me = true }, new PlayerRecord { Id = Pip, Name = "Pip" } };

        private static string Lines(EventLines list) => string.Join(" ", list.All.Select(line => line.Kind switch
        {
            LineKind.Heading => "H" + (line.Hole + 1), LineKind.Start => "start", LineKind.Event => line.Event.ToString(), LineKind.Buttons => "buttons", _ => "\"" + line.Words + "\"",
        }));

        private static void LinesOfHoles()
        {
            EventLines list = TheHoles(out HoleEvents[] known);
            Check(Lines(list) == "H1 H2 H3 H4 H5" && list.Height == 5 * 57, "all closed: " + Lines(list));
            Check(list.Toggle(0) && Lines(list) == "H1 start 0 2 3 4 H2 H3 H4 H5", "open: " + Lines(list));
            Check(list.All[1].Y == 57 && list.All[2].Y == 97 && list.All[6].Y == 57 + 5 * 40 && list.Height == 5 * 57 + 5 * 40, "each below the other");
            Check(list.Toggle(1) && Lines(list) == "H1 start 0 2 3 4 H2 start \"Reading...\" H3 H4 H5" && list.IsWanted(1) && !list.IsWanted(0) && !list.IsWanted(3), "two at once, and one that is still being read: " + Lines(list));
            known[1] = new HoleEvents(Events(), People(), false);
            list.Refresh();
            Check(Lines(list) == "H1 start 0 2 3 4 H2 start \"No events\" H3 H4 H5" && !list.IsWanted(1), "with nothing in it: " + Lines(list));
            Check(!list.Toggle(2) && !list.IsOpen(2) && !list.Toggle(7) && !list.Toggle(-1), "one that can't be played doesn't open");
            list.Toggle(0);
            list.Toggle(1);
            list.Toggle(3);
            list.Toggle(4);
            Check(Lines(list) == "H1 H2 H3 H4 \"This hole is damaged.\" H5 start \"No events\" \"Parts of this hole are damaged.\"", "damage is said in the list: " + Lines(list));
            list.Open(0);
            list.Open(0);
            Check(list.IsOpen(0) && Lines(list).StartsWith("H1 start"), "opening one that is open keeps it open");
        }

        private static void LinesFiltered()
        {
            EventLines list = TheHoles(out _);
            list.Open(0);
            foreach ((string name, EventGroup group, string lines) in new[]
                     {
                         (null, EventGroup.Hits, "2"), (null, EventGroup.Knockouts, "0"), (null, EventGroup.Scores, "3"), (null, EventGroup.Chat, "4"), ("Mossy", EventGroup.All, "2 3"), ("Henlo", EventGroup.All, "2 4"),
                         ("Henlo", EventGroup.Scores, "\"No events\""), ("Nobody here", EventGroup.All, "\"No events\""), (null, EventGroup.All, "0 2 3 4"),
                     })
            {
                list.Show(name, group);
                Check(Lines(list) == "H1 start " + lines + " H2 H3 H4 H5", $"{name ?? "everyone"}, {group}: {Lines(list)}");
            }
            // Two with one name, and one without any.
            var people = new List<PlayerRecord> { new PlayerRecord { Id = 1, Name = "Two" }, new PlayerRecord { Id = 2, Name = "Two" }, new PlayerRecord { Id = 3, Name = "" } };
            var same = new HoleEvents(Events(Event("0:10", EventKind.Finished, 1), Event("0:20", EventKind.Finished, 2), Event("0:30", EventKind.Finished, 3)), people, false);
            list = new EventLines(1, _ => true, _ => same);
            list.Open(0);
            list.Show("Two", EventGroup.All);
            Check(Lines(list) == "H1 start 0 1", "a name that two have is both: " + Lines(list));
            Check(same.NameOf(3) == "" && same.NameOf(9) == null && EventWords.For(same.List.All[2], same.NameOf) == "Someone finished", "nobody knows some names");
            Check(string.Join(",", EventLines.Names(new[] { known("Pip", "Mossy"), null, known("Mossy", "Zoe", " ") }, "Gone")) == "Pip,Mossy,Zoe,Gone", "the names to choose from, each once, with the one that is chosen");

            HoleEvents known(params string[] names) => new HoleEvents(Events(), names.Select((name, i) => new PlayerRecord { Id = i + 1, Name = name }).ToList(), false);
        }

        private static void LinesChosen()
        {
            EventLines list = TheHoles(out _);
            list.Open(0);
            list.Choose(0, 2);
            Check(Lines(list) == "H1 start 0 2 3 4 H2 H3 H4 H5" && list.IsChosen(list.All[3]) && !list.IsChosen(list.All[2]), "one that is chosen");
            list.HasButtons = true;
            Check(Lines(list) == "H1 start 0 2 buttons 3 4 H2 H3 H4 H5" && list.All[5].Y - list.All[4].Y == 50, "with buttons for its players: " + Lines(list));
            list.Show("Pip", EventGroup.All);
            Check(Lines(list) == "H1 start 0 H2 H3 H4 H5", "a filter that leaves it out hides the buttons too: " + Lines(list));
            list.Show(null, EventGroup.All);
            Check(Lines(list).Contains("buttons"), "and they come back with it");
            list.Comes(0);
            Check(list.Chosen == (0, 2), "it stays chosen when its hole shows");
            list.Comes(1);
            Check(list.Chosen == null && list.IsOpen(1) && list.IsOpen(0) && !Lines(list).Contains("buttons"), "another hole forgets it, and opens: " + Lines(list));
        }

        private static void LinesScroll()
        {
            var many = new HoleEvents(new EventList(Enumerable.Range(0, 5000).Select(i => new MatchEvent { Time = i * 100, Kind = EventKind.QuickChat, Actor = 1, Text = "" }).ToArray(), At("5:00")), People(), false);
            var list = new EventLines(3, _ => true, hole => many);
            list.Room = 600;
            list.Open(1);
            Check(list.Scroll == 0 && list.All.Count == 3 + 1 + 5000, "thousands of events");
            (int from, int to) = list.Seen();
            Check(from == 0 && to - from < 20, "only those that are seen take a line: " + (to - from));
            list.ScrollBy(3000);
            (from, to) = list.Seen();
            Check(from > 0 && list.All[from].Y <= 3000 && list.All[from + 1].Y > 2900 && list.All[to - 1].Y < 3600 && to - from < 20, $"further down: {from} to {to}");
            Check(list.At(0) >= from - 1 && list.At(599) <= to && list.At(700) == -1 && list.At(-3) == -1, "what is at a height");
            int at = list.At(100);
            Check(list.All[at].Y <= 3100 && list.All[at + 1].Y > 3100, "a click hits the line that is there");
            list.ScrollBy(1e9f);
            Check(list.Scroll == list.Height - 600, "it stops at the end");
            list.Toggle(1);
            Check(list.Scroll == 0, "closed there is nothing to scroll");
            list.Open(0);
            list.ScrollBy(5000);
            list.Comes(2);
            int heading = list.All.ToList().FindIndex(line => line.Kind == LineKind.Heading && line.Hole == 2);
            Check(list.All[heading].Y >= list.Scroll && list.All[heading].Y < list.Scroll + 600, "the hole that comes is in view");
            float was = list.Scroll;
            list.Refresh();
            Check(list.Scroll == was, "and nothing else moves it");
        }

        // ---- reading the events of holes that aren't shown ----

        /// <summary>A replay with two whole holes in it, and what each has when it is unpacked for playing.</summary>
        private static string TwoHoles(out HoleTimeline[] holes, Action<List<byte[]>, int> spoil = null)
        {
            string path = Sample.TempPath("sbgreplay");
            using (var file = new ReplayWriter(new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read), Sample.Info("", 2, 4)))
            {
                for (int hole = 0; hole < 2; hole++)
                {
                    var match = new SampleMatch(hole + 1, 4, 30);
                    var blocks = new List<byte[]>();
                    foreach (SegmentData part in match.Parts())
                    {
                        var to = new ByteWriter();
                        if (blocks.Count == 0)
                            match.Hole.Write(to);
                        SegmentCodec.Pack(part, to);
                        blocks.Add(to.Buffer.Take(to.Length).ToArray());
                    }
                    spoil?.Invoke(blocks, hole);
                    for (int i = 0; i < blocks.Count; i++)
                        file.Append(i == 0 ? ChunkType.HoleStart : ChunkType.Segment, hole, blocks[i], blocks[i].Length);
                    var end = new ByteWriter();
                    end.I32(Ticks.From(30));
                    file.Append(ChunkType.HoleEnd, hole, end.Buffer, end.Length);
                }
            }
            holes = new HoleTimeline[2];
            using ReplayReader reader = ReplayReader.Open(path);
            List<HoleIndex> index = reader.ReadIndex(out _);
            for (int i = 0; i < 2; i++)
                try
                {
                    holes[i] = HoleTimeline.Load(reader, index[i]);
                }
                catch (ReplayFormatException)
                {
                    // That is what it is for.
                }
            return path;
        }

        private static HoleEvents ReadAll(string path, int hole, MemoryBudget kept = null)
        {
            using ReplayReader reader = ReplayReader.Open(path);
            var reading = new EventReading(reader, reader.ReadIndex(out _)[hole], kept ?? new MemoryBudget());
            for (int steps = 0; steps < 10000; steps++)
                if (reading.Step() is HoleEvents read)
                    return read;
            return null;
        }

        private static bool SameEvents(HoleEvents read, HoleTimeline hole)
        {
            var whole = new EventList(hole.Events, hole.Length);
            return read.Problem == null && whole.All.Count > 0 && read.List.All.Select(e => (e.Time, e.Kind, e.Actor, e.Target, e.Icon, e.Number, e.Text)).SequenceEqual(whole.All.Select(e => (e.Time, e.Kind, e.Actor, e.Target, e.Icon, e.Number, e.Text)))
                   && hole.Info.Players.All(player => read.NameOf(player.Id) == player.Name) && read.IsPartial == hole.LostBlocks > 0
                   && whole.All.All(e => new[] { false, true }.All(reverse => read.List.Landing(e, new Transport { Reverse = reverse }) == whole.Landing(e, new Transport { Reverse = reverse })));
        }

        private static void EventsOfOtherHoles()
        {
            string path = TwoHoles(out HoleTimeline[] holes);
            for (int i = 0; i < 2; i++)
                Check(SameEvents(ReadAll(path, i), holes[i]), $"hole {i + 1}: the same events, names and length as when it is unpacked for playing");

            path = TwoHoles(out holes, (blocks, hole) =>
            {
                if (hole == 0)
                    blocks[4][10] ^= 0xff;
                else
                    blocks[0] = new byte[] { 1, 2, 3 };
            });
            HoleEvents read = ReadAll(path, 0);
            Check(holes[0].LostBlocks > 0 && read.IsPartial && SameEvents(read, holes[0]), "a damaged segment is left out of both, and said");
            Check(holes[1] == null && ReadAll(path, 1).Problem == ReplayFormatException.HoleDamaged, "a hole that can't be read says so: " + ReadAll(path, 1).Problem);
            var little = new MemoryBudget();
            little.Take(MemoryBudget.Bytes - 1000);
            Check(ReadAll(path, 0, little).Problem == ReplayFormatException.HoleTooBig, "what is kept of all holes together has a limit");
            path = TwoHoles(out holes);
            var kept = new MemoryBudget();
            read = ReadAll(path, 0, kept);
            int texts = read.List.All.Sum(e => 2 * e.Text.Length);
            Check(texts > 0 && kept.Used >= 200 * read.List.All.Count + 400 * holes[0].Info.Players.Count + texts, $"so do their texts: {kept.Used} for {read.List.All.Count} events with {texts}");
            var random = new System.Random(5);
            byte[] whole = File.ReadAllBytes(TwoHoles(out _));
            for (int i = 0; i < 40; i++)
            {
                byte[] bad = (byte[])whole.Clone();
                bad[random.Next(ReplayLimits.FrontSize, bad.Length)] ^= (byte)(1 << random.Next(8));
                File.WriteAllBytes(path, bad);
                using ReplayReader reader = ReplayReader.Open(path);
                List<HoleIndex> index = reader.ReadIndex(out _);
                foreach (HoleIndex one in index)
                {
                    HoleTimeline hole = null;
                    try
                    {
                        hole = HoleTimeline.Load(reader, one);
                    }
                    catch (ReplayFormatException)
                    {
                    }
                    var reading = new EventReading(reader, one, new MemoryBudget());
                    do
                        read = reading.Step();
                    while (read == null);
                    Check(hole == null ? read.Problem != null : SameEvents(read, hole), "however a file is damaged, both ways of reading it agree");
                }
            }
        }

        /// <summary>What is wanted for playing doesn't wait for a hole whose events are being read.</summary>
        private static void ReadingMakesRoom()
        {
            string path = TwoHoles(out HoleTimeline[] holes);
            using var replay = new OpenReplay(path);
            replay.Open().Wait();
            var book = new EventBook(2, replay);
            bool Wanted(int hole) => hole == 1;
            int turns = 0;
            while (book[1] == null && turns++ < 100000)
                if (!book.Step(Wanted))
                    System.Threading.Thread.Sleep(1);
            Check(book[1] != null && SameEvents(book[1], holes[1]) && book[0] == null && !replay.Busy, "only the hole that is wanted is read, and what isn't urgent doesn't make the replay busy");
            HoleEvents first = book[1];
            for (int i = 0; i < 20; i++)
                book.Step(_ => true);
            Check(ReferenceEquals(book[1], first), "and once");

            // One that never ends by itself: a step that waits stands for a long block.
            EventReading reading = replay.EventsOf(0, new MemoryBudget());
            System.Threading.Tasks.Task<HoleEvents> turn = replay.ReadOn(reading);
            System.Threading.Tasks.Task<HoleTimeline> urgent = replay.Unpack(0);
            Check(replay.Busy, "a hole to play is urgent");
            urgent.Wait();
            Check(turn.IsCompleted && urgent.Result.Events.Count == holes[0].Events.Count, "it comes after at most a turn");
            HoleEvents read = turn.Result;
            for (int i = 0; read == null && i < 1000; i++)
                read = replay.ReadOn(reading).Result;
            Check(read != null && SameEvents(read, holes[0]), "and the reading goes on where it stopped");
            var kept = new HoleEvents("kept");
            book = new EventBook(2, replay);
            book.Step(_ => true);
            book.Keep(0, kept);
            for (int i = 0; i < 2000 && book[1] == null; i++)
                if (!book.Step(_ => true))
                    System.Threading.Thread.Sleep(1);
            Check(ReferenceEquals(book[0], kept) && book[1] != null, "a hole that is shown meanwhile keeps what it brought");
            replay.Dispose();
            book = new EventBook(2, replay);
            for (int i = 0; i < 50; i++)
            {
                book.Step(_ => true);
                System.Threading.Thread.Sleep(1);
            }
            Check(book[0] == null && book[1] == null, "after the replay is closed nothing is read, and nothing goes wrong");
        }

        /// <summary>What went wrong without the file being at fault is in the log, and isn't called damage.</summary>
        private static void ReadingFails()
        {
            string path = TwoHoles(out HoleTimeline[] holes);
            using var replay = new OpenReplay(path);
            replay.Open().Wait();
            replay.Holes[0].Chunks = null;
            var book = new EventBook(2, replay);
            List<string> log = Logged(() =>
            {
                for (int i = 0; i < 2000 && (book[0] == null || book[1] == null); i++)
                    if (!book.Step(_ => true))
                        System.Threading.Thread.Sleep(1);
            });
            Check(book[0]?.Problem != null && book[0].Problem != ReplayFormatException.HoleDamaged && book[0].Problem.Contains("log"), "it says where to look: " + book[0]?.Problem);
            Check(log.Count == 1 && log[0].StartsWith("Error: ") && log[0].Contains(nameof(NullReferenceException)) && log[0].Contains(nameof(EventReading)), "and there is the cause, and where it was: " + string.Join(" / ", log));
            Check(book[1] != null && SameEvents(book[1], holes[1]), "the other hole is read all the same");
            var list = new EventLines(2, _ => true, hole => book[hole]);
            list.Toggle(0);
            Check(Lines(list) == "H1 \"The events of this hole can't be read.\" \"Details are in the log.\" H2", "two lines, as one doesn't have room for it: " + Lines(list));
        }

        // ---- menus, lines and small things ----

        private static void LongMenus()
        {
            var menu = new MenuRows(5, 0, 24, 211, 210, 847);
            Check(Same(menu.Box, new Place(24, 211, 210, 5 * 42 + 14)) && Same(menu.PlaceOf(0), new Place(31, 218, 196, 42)) && menu.First == 0 && menu.End == 5, "a short one is as high as its rows: " + Say(menu.Box));
            Check(menu.At(new Vector2(40, 220)) == 0 && menu.At(new Vector2(40, 218 + 42 * 4 + 5)) == 4 && menu.At(new Vector2(27, 213)) == MenuRows.Edge && menu.At(new Vector2(300, 220)) == MenuRows.Outside, "what a click hits");
            menu.Scroll(4);
            Check(menu.First == 0, "it doesn't scroll");
            menu = new MenuRows(65, 40, 24, 211, 210, 847);
            Check(menu.Box.Bottom <= 847 && menu.Box.Height == 14.5f * 42 + 14 && menu.First <= 40 && menu.End > 40, $"a long one ends above the bar, and begins with the one that is chosen in view: {menu.First} to {menu.End}, {Say(menu.Box)}");
            float Inside(int row) => Math.Min(menu.PlaceOf(row).Bottom, menu.Box.Bottom - 7) - Math.Max(menu.PlaceOf(row).Y, menu.Box.Y + 7);
            Check(Inside(menu.First) == 42 && Inside(menu.End - 1) == 21, "with half a row at its end, as there is more");
            int first = menu.First;
            menu.Scroll(1);
            Check(menu.First == first + 1, "it goes on by whole rows");
            menu.Scroll(500);
            Check(menu.End == 65 && Inside(64) == 42 && Inside(menu.First) == 21, "to its end, which is a whole one, and then half a row is at the top");
            Check(menu.At(new Vector2(40, 220)) == menu.First && menu.At(new Vector2(40, menu.Box.Bottom - 8)) == 64, "a click hits what is there now");
            menu.Scroll(-1);
            Check(menu.End == 65 && Inside(64) == 21, "one back, and there is more again");
            menu.Scroll(-500);
            Check(menu.First == 0 && Inside(0) == 42, "and back");
            menu = new MenuRows(65, -1, 0, 0, 10, 100);
            Check(menu.End - menu.First == 2 && menu.Box.Height == 1.5f * 42 + 14, "however little room there is, a row and a half");
            menu = new MenuRows(15, 0, 24, 211, 210, 211 + 15 * 42 + 14);
            Check(menu.End == 15 && Inside(14) == 42, "one that just fits has no half rows");
            var speeds = MenuRows.Above(7, 0, 724, 965, 142);
            Check(Same(speeds.Box, new Place(724, 657, 142, 308)), "the one of the speeds goes up: " + Say(speeds.Box));
            Check(Screens.All(screen => ViewerLook.BarButtonAt(new[] { BarButton.Speed }, 0, ViewerLook.Size(screen.Item1, screen.Item2).y) is Place button && MenuRows.Above(7, 6, 5, button.Y - 8, 142).End == 7), "with all of its rows on every screen");
            Check(new MenuRows(0, -1, 0, 0, 10, 100).At(new Vector2(5, 5)) == MenuRows.Edge, "one with nothing in it");
        }

        private static void HeldLines()
        {
            var list = new NoticeList();
            string Now(double now) => string.Join("|", list.At(now));
            list.Add("one", 0);
            int version = list.Version;
            Check(Now(1) == "one" && list.Version == version, "looking changes nothing");
            Check(Now(7) == "" && list.Version != version, "a line that goes is a change");
            list.Add("two", 10);
            list.Hold(12);
            Check(Now(12) == "" && Now(100) == "", "held back, nothing shows");
            foreach (string line in new[] { "a", "b", "a", "c", "d" })
                list.Add(line, 50);
            list.Add("e", 60, "b");
            list.Release(200);
            Check(Now(200) == "a|c|d|e" && Now(205.9) == "a|c|d|e" && Now(206.1) == "", "let go, the newest have their full time, in order and each once: " + Now(200));
            list.Add("x", 300);
            list.Hold(303);
            list.Hold(304);
            list.Release(400);
            Check(Now(405) == "x", "so has one that was showing when it began");
            list.Release(500);
            list.Add("y", 500);
            Check(Now(505) == "y" && Now(506.1) == "", "letting go of nothing changes nothing");
        }

        // ---- the clean recording view ----

        /// <summary>All that is on the display, but for the names, by the features' names.</summary>
        private static readonly string[] OnDisplay =
        {
            GameAccess.ShowFade, GameAccess.ShowWindSign, GameAccess.ShowMeter, GameAccess.ShowSlots, GameAccess.ShowLockOns, GameAccess.ShowCrosshairs, GameAccess.ShowOverhead,
            GameAccess.ShowProgress, GameAccess.ShowMarkers, GameAccess.ShowPreview,
        };
        private static readonly string[] InThePicture = { GameAccess.ShowScreenEffects, GameAccess.ShowSparkles };

        private static void CleanRecording()
        {
            foreach (bool hidden in new[] { false, true })
            {
                string from = hidden ? ", from panels that are hidden" : ", from panels that show";
                var shows = new WhatShows();
                if (hidden)
                    shows.TogglePanels();
                void IsAsBefore(string when) => Check(!shows.IsClean && shows.HasPanels == !hidden && shows.IsHidden == hidden && shows.Has(GameAccess.ShowNames) == !hidden && OnDisplay.All(shows.Has) && InThePicture.All(shows.Has), when + from);
                IsAsBefore("the display always shows, and the names go with the panels");
                Check(shows.ToggleClean(10) && shows.IsClean, "it begins" + from);
                foreach (string part in OnDisplay.Append(GameAccess.ShowNames))
                    Check(!shows.Has(part), part + " goes" + from);
                Check(!shows.HasPanels && InThePicture.All(shows.Has), "so do the panels, and what is a part of the picture stays" + from);
                shows.TogglePanels();
                Check(shows.IsHidden == hidden && !shows.HasPanels, "the key for the panels does nothing there" + from);
                Check(shows.ToggleClean(20), "its key ends it" + from);
                IsAsBefore("and all is as it was");

                shows.ToggleClean(30);
                Check(shows.Back(false, 40) == BackStep.CleanView, "the key that leads back ends it" + from);
                IsAsBefore("with all as it was");
                Check(shows.Back(false, 50) == BackStep.Replay, "and only the next press leaves the replay" + from);

                shows.ToggleClean(60);
                shows.End();
                IsAsBefore("it ends with the replay");
            }
        }

        private static void OnePressInTheCleanView()
        {
            var shows = new WhatShows();
            Check(shows.Back(true, 5) == BackStep.Menu && shows.Back(false, 9) == BackStep.Replay, "an open menu goes first");
            shows.ToggleClean(20);
            Check(shows.Back(true, 30) == BackStep.CleanView, "in the clean view there is none, whatever was open before");
            // Both can be on the same key.
            Check(!shows.ToggleClean(30) && !shows.IsClean, "a press that ended it doesn't begin it again");
            Check(shows.ToggleClean(40) && shows.Back(false, 40) == BackStep.None && shows.IsClean, "nor the other way round");
            Check(shows.Back(false, 41) == BackStep.None && shows.Back(false, 50) == BackStep.CleanView, "nor a frame later");

            // A message of the game's closes with the same press, before we look or after.
            foreach (bool clean in new[] { true, false })
            {
                string where = clean ? " in the clean view" : " with the panels";
                shows = new WhatShows();
                if (clean)
                    shows.ToggleClean(1);
                for (int frame = 10; frame <= 20; frame++)
                    shows.Block(frame);
                Check(shows.Back(false, 20) == BackStep.None && shows.IsClean == clean, "a press for a window of the game's does nothing here" + where);
                Check(shows.Back(false, 21) == BackStep.None && shows.IsClean == clean, "nor when that has gone just before" + where);
                Check(shows.Back(false, 23) == (clean ? BackStep.CleanView : BackStep.Replay), "but the first one after that does" + where);
            }
        }

        private static void RecordButton()
        {
            Place at = ViewerLook.BarButtonAt(new[] { BarButton.Record }, 0, 1080);
            // A C is 17 wide there, and the key has a least width.
            Check(Near(ViewerLook.RecordWidth(17), 118, .01) && Near(ViewerLook.RecordKey(17).X, 66, .01) && Near(ViewerLook.RecordKey(17).Width, 37, .01) && Near(at.Width, 118, .01), "the recording button of the picture");
            Place ring = ViewerLook.RecordRing;
            Check(Near(ring.X, ViewerLook.RecordWidth(0) - ring.Right, .01), "without a key the symbol is in its middle: " + Say(ring) + " " + ViewerLook.RecordWidth(0));
            foreach (float key in new[] { 5f, 17, 60, 140 })
                Check(Near(ViewerLook.RecordWidth(key) - ViewerLook.RecordKey(key).Right, 15, .01) && ViewerLook.RecordKey(key).Width >= key + 18, "a longer name of a key fits: " + key);
        }

        // ---- names above players ----

        private static readonly NameStyle OverHead = new NameStyle { FadeStart = 40, FadeEnd = 60, MinScale = .5f, MaxSizeDistance = 10, MinSizeDistance = 30, Local = new Vector3(0, 0, 1), World = new Vector3(0, 2, 0) };

        private static void NamesOverHeads()
        {
            const int You = 1, Other = 2, Third = 3, Cart = 9, Smoked = (int)Look.SmokeHidden, Shown = (int)Look.Visible;
            HoleTimeline hole = new HoleOf().InTeams().Player(You, "Henlo", true).Player(Other, "Mossy").Player(Third, "Pip").Player(4, "Watcher", spectator: true)
                .Here(You, EntityKind.Player).Here(Other, EntityKind.Player).Here(Third, EntityKind.Player, 0, 8).Here(4, EntityKind.Player).Here(Cart, EntityKind.Spawned)
                .Pose(You, 0, Vector3.zero).Pose(Other, 0, new Vector3(5, 1, 0), 90).Pose(Third, 0, new Vector3(0, 0, 7)).Pose(4, 0, Vector3.zero).Pose(Cart, 0, new Vector3(20, 0, 0)).Pose(Third, 5, new Vector3(1, 1, 0), 0, Mark.Jump, Cart)
                .Size(Other, 0, 1).Size(Other, 5, 3)
                .Step(You, StepKind.Look, 0, Shown).Step(Other, StepKind.Look, 0, Shown).Step(Other, StepKind.Look, 2, 0).Step(Other, StepKind.Look, 3, Smoked).Step(Other, StepKind.Look, 4, Shown).Step(Third, StepKind.Look, 0, Shown).Step(4, StepKind.Look, 0, Shown)
                .Step(You, StepKind.Team, 0, 1).Step(Other, StepKind.Team, 0, 2).Step(Other, StepKind.Team, 6, 1).Step(Third, StepKind.Team, 0, 77).Step(4, StepKind.Team, 0, 1).Make(10);
            EntityTrack you = hole.Entity(You), other = hole.Entity(Other), third = hole.Entity(Third);
            string Names(EntityTrack own, double at) => string.Join(" ", hole.Info.Players.Where(one => HeadNames.Shows(hole.Entity(one.Id), own, Ticks.From(at))).Select(one => one.Name));
            Check(Names(null, 1) == "Henlo Mossy Pip Watcher" && Names(you, 1) == "Mossy Pip Watcher", "everyone on the hole, but for the one whose own view it is: " + Names(you, 1));
            var views = new ScreensOf(Pair().Make(10));
            Check(views.At(ViewKind.Player, 1).Own == views.Hole.Entity(1) && views.At(ViewKind.Player, 2).Own == views.Hole.Entity(2) && new[] { ViewKind.ThirdPerson, ViewKind.Ball, ViewKind.Free }.All(kind => views.At(kind, 2).Own == null) && default(WhoseScreen).Own == null, "whose own view it is");
            Check(views.At(ViewKind.Player, 1, 6).Own == views.Hole.Entity(1), "your view is yours also while you watched somebody, whose name you saw then");
            Check(!HeadNames.Rides(third, Ticks.From(1)) && HeadNames.Rides(third, Ticks.From(6)) && !HeadNames.Rides(you, 5), "who sits in a cart");
            Check(Names(null, 2.5) == "Henlo Pip Watcher" && Names(null, 3.5) == "Henlo Mossy Pip Watcher" && Names(null, 9) == "Henlo Mossy Watcher", "not who is hidden or has left, but one whom smoke hides, as they show, too");

            bool At(EntityTrack who, double time, Vector3? head, out Vector3 place) => HeadNames.StandsAt(hole, who, Ticks.From(time), head, OverHead, out place);
            bool Close(Vector3 a, Vector3 b) => (a - b).magnitude < .01f;
            Check(At(you, 1, null, out Vector3 at) && Close(at, new Vector3(0, 2, 1)), "over the feet, and a little to the front: " + at);
            Check(At(other, 1, new Vector3(9, 9, 9), out at) && Close(at, new Vector3(6, 3, 0)), "to where the player faces, wherever the head is: " + at);
            Check(At(other, 5, null, out at) && Close(at, new Vector3(8, 7, 0)), "a giant's is as much higher: " + at);
            Check(At(third, 6, new Vector3(21, 2, 0), out at) && Close(at, new Vector3(21, 4, 0)), "in a cart it goes by the head: " + at);
            Check(At(third, 6, null, out at) && at.x > 20.5f && at.y > 3.5f, "or by about where that is, without a body: " + at);

            string Teams(double time) => string.Join(" ", hole.Info.Players.Select(one => HeadNames.TeamOf(hole, one, hole.Entity(one.Id), Ticks.From(time))));
            Check(Teams(1) == "1 2 0 0" && Teams(7) == "1 1 0 0", "in the team that they are in then, and one who watches in none: " + Teams(1) + ", " + Teams(7));
            HoleTimeline alone = new HoleOf().Player(You, "Henlo", true).Here(You, EntityKind.Player).Pose(You, 0, Vector3.zero).Step(You, StepKind.Team, 0, 1).Make(2);
            Check(HeadNames.TeamOf(alone, alone.Info.Players[0], alone.Entity(You), 5) == 0, "without teams there are none");
        }

        private static void NamesFarAway()
        {
            NameState At(float distance) => NameState.At(OverHead, distance);
            Check(At(5).Scale == 1 && Near(At(20).Scale, .75, 1e-4) && Near(At(30).Scale, .5, 1e-4) && Near(At(500).Scale, .5, 1e-4), "a name is smaller further away");
            Check(At(5).Alpha == 1 && At(40).Alpha == 1 && Near(At(50).Alpha, .5, 1e-4) && At(60).Alpha == 0 && At(500).Alpha == 0, "and fades");
            Check(NameState.At(default, 5) is NameState odd && odd.Alpha == 0 && !float.IsNaN(odd.Scale), "a style with nothing in it shows nothing");
        }

        private static void WordsOnButtons()
        {
            Check(PanelWords.WatchFrom("Mossy", false, true) == "Watch from Mossy" && PanelWords.WatchFrom("Juno", false, false) == "From Juno", "an event is watched from who did it, or from the other");
            Check(PanelWords.WatchFrom("Henlo", true, true) == "Watch from you" && PanelWords.WatchFrom("Henlo", true, false) == "From you", "or from you");
            Check(PanelWords.ViewOf("Mossy", false) == "Mossy's view" && PanelWords.ViewOf("Henlo", true) == "Your view" && PanelWords.ViewOf(null, false) == "Player's view" && PanelWords.ViewOf(null, true) == "Player's view", "the first view is named after who is followed");
            Check(PanelWords.WatchFrom(" ", false, true) == "Watch from them" && PanelWords.ViewOf("", false) == "Player's view" && PanelWords.Named(null) == "Someone", "somebody without a name has one all the same");
        }

        private static void KeyHints()
        {
            foreach ((string key, string hint) in new[]
                     {
                         ("N", "N"), ("Escape", "Esc"), ("Digit1", "1"), ("Numpad1", "Num 1"), ("LeftCtrl+P", "Ctrl+P"), ("RightShift+Comma", "Shift+,"), ("Period", "."), ("LeftArrow", "Left"), ("PageUp", "Page Up"), ("F12", "F12"),
                         ("Space", "Space"), ("Backspace", "Backspace"), ("NumpadEnter", "Num Enter"), ("LeftBracket", "["),
                     })
                Check(KeyChord.TryParse(key, out KeyChord chord) && chord.Hint == hint, $"{key} is {hint}: {chord.Hint}");
            Check(default(KeyChord).Hint == "", "no key has no hint");
            foreach (Key key in Enum.GetValues(typeof(Key)))
                if (key != Key.None && new KeyChord { Main = key }.Hint.Length == 0)
                    Check(false, key + " has no name");
        }

        private static void Symbols()
        {
            byte[] Alpha(Symbol symbol) => SymbolPixels.Of(symbol, 64);
            byte At(byte[] all, int x, int y) => all[y * 64 + x];
            byte[] dot = Alpha(Symbol.Dot), right = Alpha(Symbol.Right), left = Alpha(Symbol.Left), up = Alpha(Symbol.Up), down = Alpha(Symbol.Down);
            Check(dot.Length == 64 * 64 && At(dot, 32, 32) == 255 && At(dot, 1, 1) == 0 && At(dot, 32, 6) == 255 && At(dot, 11, 11) == 0, "a round one");
            Check(new[] { dot, right, left, up, down }.All(all => all.Any(a => a > 20 && a < 235)), "with soft edges");
            Check(new[] { dot, right, left, up, down }.All(all => Enumerable.Range(0, 64).All(i => At(all, i, 0) == 0 && At(all, i, 63) == 0 && At(all, 0, i) == 0 && At(all, 63, i) == 0)), "and nothing at the very edge of the picture");
            // The rows go up, as the engine has them.
            Check(At(right, 6, 40) == 255 && At(right, 58, 55) == 0 && At(right, 56, 32) > 100 && At(left, 57, 40) == 255 && At(left, 5, 55) == 0, "to the right and the left");
            Check(At(up, 40, 6) == 255 && At(up, 55, 58) == 0 && At(down, 40, 57) == 255 && At(down, 55, 5) == 0, "up and down");
            Place around = SymbolPixels.Around(new Place(10, 20, 56, 28));
            Check(Near(around.X, 6, .01) && Near(around.Width, 64, .01) && Near(around.Y, 18, .01) && Near(around.Height, 32, .01), "it is drawn so much bigger that it is as big as it should be: " + Say(around));
            byte[] shadow = SymbolPixels.Shadow(out int side, out int border);
            Check(shadow.Length == side * side && shadow[side / 2 * side + side / 2] > 240 && shadow[0] == 0 && shadow[side / 2] <= 8 && border * 2 < side, "a shadow, dark in the middle and gone at its edge");
            // The engine squeezes edges that don't fit, and the shadow would end too suddenly.
            Check(2 * border <= ViewerLook.SaidHeightOf(100, 1920) + 2 * ViewerLook.ShadowBeyond, "its edges fit around the lowest box, a line of the mod's: " + border);
            Check(Enumerable.Range(0, side / 2 - 1).All(x => shadow[side / 2 * side + x] <= shadow[side / 2 * side + x + 1]), "getting darker all the way in");
        }

        private static void TouchedColours()
        {
            foreach (ListPreset preset in Enum.GetValues(typeof(ListPreset)))
            {
                ListPalette palette = ListPalette.Of(preset);
                Color plain = palette.Button, over = palette.Touched(plain, Touch.Over), pressed = palette.Touched(plain, Touch.Pressed);
                Check(palette.Touched(plain, Touch.None) == plain && over != plain && pressed != plain && pressed != over && over.a == plain.a, preset + ": a button shows that the mouse is on it");
                Check(palette.Lift > 1 == over.r > plain.r && pressed.r < over.r, preset + ": dark ones get lighter, as in the list");
            }
        }

        private static void ViewerColours()
        {
            Settings.Bind(new BepInEx.Configuration.ConfigFile(Sample.TempPath("cfg"), false));
            Check(Settings.ViewerColors.Value == ListPreset.Graphite && Settings.ViewerColors.Definition.Section == "Viewer", "the viewer has colours of its own, Graphite at first");
            Settings.ViewerColors.Value = ListPreset.Cream;
            Check(Settings.ReplayListColors.Value == ListPreset.Graphite, "they are apart from the list's");
            Settings.ReplayListColors.Value = ListPreset.Charcoal;
            Check(Settings.ViewerColors.Value == ListPreset.Cream, "both ways");
            foreach (ListPreset preset in Enum.GetValues(typeof(ListPreset)))
            {
                ListPalette palette = ListPalette.Of(preset);
                Check(new[] { palette.Hit, palette.Finish, palette.Other }.Distinct().Count() == 3 && palette.Record.r > .8f && palette.Shadow.a > 0, preset + " has all the colours of the viewer");
            }
        }
    }
}
