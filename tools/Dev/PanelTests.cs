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
            MarkColours();
            MarksOfEvents();
            ManyMarks();
            PanelPlaces();
            PartsOfACard();
            LineOfTheHole();
            CountdownUnderThePlayers();
            PlacesInTheList();
            NamesInALine();
            BelowAnEvent();
            BarRow();
            RightOfTheBar();
            LongTextsInTheBar();
            Tips();
            DisplayMovesAway();
            NamesBehindPanels();
            CardsInARow();
            ManyCards();
            WhatPlayersAreDoing();
            LinesOfHoles();
            LinesFiltered();
            LinesChosen();
            LinesScroll();
            AllLinesOpen();
            AllLinesClose();
            WhatIsInViewStays();
            TheChosenOneStays();
            AllOfALongMatch();
            EventsOfOtherHoles();
            ReadingMakesRoom();
            ReadingFails();
            PartsOfEvents();
            LongMenus();
            ShortenedTexts();
            HeldLines();
            CleanRecording();
            OnePressInTheCleanView();
            NoKeyForThePanels();
            ListPutAway();
            OptionsOpenAndClose();
            NamesOverHeads();
            NamesFarAway();
            KeyHints();
            WordsOnButtons();
            Symbols();
            RoundBoxes();
            TouchedColours();
            ViewerColours();
            ViewerContrast();
            ColoursSeenThrough();
        }

        // ---- the time line ----

        private const float RailWidth = 1872;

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

        private static void MarkColours()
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

        // ---- the players ----

        private static void CardsInARow()
        {
            var row = new CardRow();
            row.Lay(5, 1920);
            Check(row.First == 0 && row.End == 5 && !row.HasArrows && CardRow.EndOf(5, 1920) == 24 + 5 * 106 - 6, "five fit");
            Check(row.PlaceOf(0).X == 24 && row.PlaceOf(1).X == 130 && row.PlaceOf(4).Right == CardRow.EndOf(5, 1920) && row.PlaceOf(0).Y == 16 && row.PlaceOf(0).Height == 66 && row.PlaceOf(3).Width == 100, "one next to the other");
            Check(row.At(new Vector2(30, 30)) == 0 && row.At(new Vector2(135, 80)) == 1 && row.At(new Vector2(126, 50)) == CardRow.Between && row.At(new Vector2(30, 83)) == CardRow.Nothing && row.At(new Vector2(1000, 50)) == CardRow.Nothing, "what a click hits");
            Check(Same(row.All, new Place(24, 16, 524, 66)), "all of it: " + Say(row.All));
            row.Page(true);
            row.Scroll(3);
            Check(row.First == 0, "nothing to scroll");
            row.Lay(17, 1920);
            Check(!row.HasArrows && row.PlaceOf(16).Right == 1820, "seventeen fit on a screen of 16:9");
            row.Lay(18, 1920);
            Check(row.HasArrows && row.End == 17 && row.PlaceOf(0).X == 50 && row.ArrowBefore.X == 24 && row.ArrowAfter.X == 1852 && CardRow.EndOf(18, 1920) == 1872, "with more there are arrows, where the picture has them: " + Say(row.ArrowAfter));
            row.Lay(0, 1920);
            Check(row.End == 0 && row.At(new Vector2(30, 30)) == CardRow.Nothing && row.All.Width == 0 && CardRow.EndOf(0, 1920) == 24, "nobody");
        }

        private static void ManyCards()
        {
            foreach (int count in new[] { 18, 19, 40, 64, 1000 })
                foreach (float width in new[] { 1920f, 2520 })
                {
                    var row = new CardRow();
                    row.Lay(count, width);
                    if (!row.HasArrows)
                        continue;
                    string of = $" of {count} in {width}";
                    int fit = row.End;
                    Check(row.ArrowAfter.Right <= width - 24 && row.ArrowAfter.Right + 106 > width - 24, "as many as there is room for" + of);
                    var seen = new HashSet<int>();
                    bool isRight = true;
                    int pages = 0;
                    void Look()
                    {
                        for (int i = row.First; i < row.End; i++)
                            seen.Add(i);
                        isRight &= row.End - row.First == fit && row.PlaceOf(row.First).X == 50 && Near(row.PlaceOf(row.End - 1).Right + 6, row.ArrowAfter.X, .01);
                    }
                    Look();
                    for (; row.End < count && pages < 2000; pages++)
                    {
                        int end = row.End;
                        Check(row.At(new Vector2(row.ArrowAfter.X + 5, 20)) == CardRow.After && row.At(new Vector2(30, 20)) == CardRow.Before, "the arrows are hit" + of);
                        row.Page(true);
                        isRight &= row.First == end || row.End == count;
                        Look();
                    }
                    Check(isRight && seen.Count == count && pages == (count - 1) / fit, "pages of whole players, and everyone is on one" + of);
                    row.Page(true);
                    Check(row.End == count, "no further than the last" + of);
                    seen.Clear();
                    for (Look(); row.First > 0 && pages < 4000; pages++)
                    {
                        row.Page(false);
                        Look();
                    }
                    Check(isRight && seen.Count == count, "and back" + of);
                    foreach (int i in new[] { count - 1, 0, count / 2, count / 2 + 1 })
                    {
                        row.Reveal(i);
                        Check(row.First <= i && i < row.End, $"player {i} comes into view" + of);
                    }
                    row.Reveal(-1);
                    row.Reveal(count);
                    int before = row.First;
                    row.Reveal(row.First);
                    row.Reveal(row.End - 1);
                    Check(row.First == before, "who is in view already moves nothing" + of);
                    row.Scroll(-5000);
                    row.Scroll(1);
                    Check(row.First == 1, "the wheel goes one on" + of);
                    row.Scroll(5000);
                    Check(row.End == count, "and stops at the last" + of);
                    row.Lay(count, width * 2);
                    Check(row.End == count, "with more room none is left free" + of);
                    row.Lay(3, width);
                    Check(row.First == 0 && row.End == 3, "and with fewer players it begins with the first" + of);
                }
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
                return now.Words + (now.IsNumber ? "" : " (word)") + (now.IsDim ? ", dim" : "");
            }
            void Is(string name, double at, string words) => Check(Of(name, at) == words, $"{name} at {at} s: {Of(name, at)}, not {words}");
            Is("Henlo", 0, "0");
            Is("Henlo", 3, "1");
            Is("Henlo", 9, "3");
            Is("Mossy", 11, "0");
            Is("Pip", 19.9, "0");
            Is("Pip", 21, "In the hole (word)");
            Is("Waffle", 30.5, "Out (word)");
            Is("Waffle", 35, "Out (word), dim");
            Is("Biscuit", 45, "Time up (word), dim");
            Is("Zoe", 2, "Joining (word), dim");
            Is("Zoe", 16, "0");
            Is("Mossy", 51, "Left (word), dim");
            Is("Mossy", 49, "0");
            Is("Henlo", 4, "1");
            Check(standings.At(all.FindIndex(one => one.Name == "Pip"), Ticks.From(21)).IsHoled && !standings.At(0, Ticks.From(9)).IsHoled && !standings.At(all.FindIndex(one => one.Name == "Waffle"), Ticks.From(35)).IsHoled, "only who has holed out gets the flag");
            Check(ReferenceEquals(standings.At(0, Ticks.From(9)).Words, standings.At(0, Ticks.From(10)).Words), "the same words are the same text");

            // One who recorded it without playing.
            var watched = HoleTimeline.Build(new HoleInfo { Players = { new PlayerRecord { Id = 1, Name = "Henlo", Me = true, Spectator = true } } }, new[] { Part(0, 0), Part(0, 5) });
            Standing me = new Standings(watched, new Watchables(watched).All).At(0, 5);
            Check(me.Words == "Watching" && me.IsDim, "one who only watched: " + me.Words);
            HoleTimeline odd = HoleTimeline.Build(new HoleInfo { Players = { new PlayerRecord { Id = 1, Name = "Henlo", Me = true } } }, Recorded(Part(0, 0, d => Starts(d, 1, 0)), Part(0, 9, d => { d.Steps(1, 1, StepKind.Strokes, int.MinValue); d.Steps(1, 2, StepKind.Strokes, int.MaxValue); d.Steps(1, 3, StepKind.Result, 77); d.Steps(1, 4, StepKind.Result, 4); })));
            var one = new Standings(odd, new Watchables(odd).All);
            Check(one.At(0, 15000).Words == "0" && one.At(0, 25000).Words == "999" && one.At(0, 35000).Words == "999" && one.At(0, 45000).Words == "Watching", "numbers that only a made-up file has");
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
            LineKind.Heading => "H" + (line.Hole + 1), LineKind.Start => "start", LineKind.Event => line.Event.ToString(), LineKind.Below => "below", _ => "\"" + line.Words + "\"",
        }));

        private static void LinesOfHoles()
        {
            EventLines list = TheHoles(out HoleEvents[] known);
            Check(Lines(list) == "H1 H2 H3 H4 H5" && list.Height == 5 * 36, "all closed: " + Lines(list));
            Check(list.Toggle(0) && Lines(list) == "H1 start 0 2 3 4 H2 H3 H4 H5", "open: " + Lines(list));
            Check(list.All[1].Y == 36 && list.All[2].Y == 64 && list.All[6].Y == 36 + 5 * 28 + 4 && list.Height == 5 * 36 + 5 * 28 + 4, "each below the other, and a little free after a hole that is open");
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
            int filtered = list.Filtered;
            list.Refresh();
            list.ScrollBy(5);
            Check(list.Filtered == filtered, "only another filter is one");
            list.Show("Two", EventGroup.Scores);
            Check(list.Filtered != filtered && list.Has(same.List.All[0], same) && !list.Has(same.List.All[2], same) && !list.Has(new MatchEvent { Kind = EventKind.Popup, Actor = 1 }, same), "and the time line can ask what it leaves");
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
            list.Below = 58;
            Check(Lines(list) == "H1 start 0 2 below 3 4 H2 H3 H4 H5" && list.All[5].Y - list.All[4].Y == 58, "with more of it below: " + Lines(list));
            list.Show("Pip", EventGroup.All);
            Check(Lines(list) == "H1 start 0 H2 H3 H4 H5", "a filter that leaves it out hides that too: " + Lines(list));
            list.Show(null, EventGroup.All);
            Check(Lines(list).Contains("below"), "and they come back with it");
            list.Comes(0);
            Check(list.Chosen == (0, 2), "it stays chosen when its hole shows");
            list.Comes(1);
            Check(list.Chosen == null && list.IsOpen(1) && list.IsOpen(0) && !Lines(list).Contains("below"), "another hole forgets it, and opens: " + Lines(list));
        }

        private static void LinesScroll()
        {
            var many = new HoleEvents(new EventList(Enumerable.Range(0, 5000).Select(i => new MatchEvent { Time = i * 100, Kind = EventKind.QuickChat, Actor = 1, Text = "" }).ToArray(), At("5:00")), People(), false);
            var list = new EventLines(3, _ => true, hole => many);
            list.Room = 600;
            list.Open(1);
            Check(list.Scroll == 0 && list.All.Count == 3 + 1 + 5000, "thousands of events");
            (int from, int to) = list.Seen();
            Check(from == 0 && to - from < 25, "only those that are seen take a line: " + (to - from));
            list.ScrollBy(3000);
            (from, to) = list.Seen();
            Check(from > 0 && list.All[from].Y <= 3000 && list.All[from + 1].Y > 2900 && list.All[to - 1].Y < 3600 && to - from < 25, $"further down: {from} to {to}");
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

        private static void AllLinesOpen()
        {
            EventLines list = TheHoles(out HoleEvents[] known);
            Check(list.CanOpenAll && !list.CanCloseAll, "all closed there is nothing to close");
            list.OpenAll(true);
            Check(Lines(list) == "H1 start 0 2 3 4 H2 start \"Reading...\" H3 H4 \"This hole is damaged.\" H5 start \"No events\" \"Parts of this hole are damaged.\"", "every hole opens that can be: " + Lines(list));
            Check(!list.CanOpenAll && list.CanCloseAll && list.IsWanted(1) && !list.IsOpen(2) && !list.IsWanted(2), "the one that can't be played stays closed, and doesn't count as one that could be opened");
            int version = list.Version;
            list.OpenAll(true);
            Check(list.Version == version, "once more changes nothing");
            list.Toggle(0);
            Check(list.CanOpenAll && list.CanCloseAll, "with one closed there is something to do both ways");
            list.Show("Mossy", EventGroup.All);
            list.OpenAll(true);
            Check(Lines(list).StartsWith("H1 start 2 3 H2 start") && list.Player == "Mossy", "a filter stays as it is: " + Lines(list));
            var none = new EventLines(2, _ => false, _ => null);
            none.OpenAll(true);
            Check(!none.CanOpenAll && !none.CanCloseAll && Lines(none) == "H1 H2", "with no hole to play there is nothing to do");
            // A hole can turn out to be one that can't be shown.
            bool fine = true;
            var one = new EventLines(1, _ => fine, _ => known[0]);
            one.OpenAll(true);
            fine = false;
            one.Refresh();
            Check(!one.CanOpenAll && !one.CanCloseAll, "nor with one that was open until then");
        }

        private static void AllLinesClose()
        {
            EventLines list = TheHoles(out _);
            list.Room = 100;
            list.OpenAll(true);
            list.Choose(0, 2);
            list.Below = 58;
            list.ScrollBy(150);
            list.OpenAll(false);
            Check(Lines(list) == "H1 H2 H3 H4 H5" && list.Scroll == 0 && !list.IsWanted(1), "every hole closes, and the list is at its top: " + Lines(list));
            Check(list.CanOpenAll && !list.CanCloseAll && list.Chosen == (0, 2), "the event that is chosen stays that");
            int version = list.Version;
            list.OpenAll(false);
            Check(list.Version == version, "once more changes nothing");
            list.Comes(1);
            Check(list.IsOpen(1) && !list.IsOpen(0), "the next hole that begins opens by itself");
        }

        private static void WhatIsInViewStays()
        {
            HoleEvents Many(int count) => new HoleEvents(new EventList(Enumerable.Range(0, count).Select(i => new MatchEvent { Time = i * 100, Kind = EventKind.Finished, Actor = 1, Text = "" }).ToArray(), At("5:00")), People(), false);
            var known = new HoleEvents[9];
            known[4] = Many(30);
            var list = new EventLines(9, _ => true, hole => known[hole]) { Room = 600 };
            float TopOf(LineKind kind, int hole, int number = -1) => list.All.First(line => line.Kind == kind && line.Hole == hole && line.Event == number).Y - list.Scroll;
            list.Comes(4);
            list.Choose(4, 3);
            float was = TopOf(LineKind.Event, 4, 3);
            Check(list.Scroll == 0 && was > 0 && was < 600, "an event that is chosen, in view");
            list.OpenAll(true);
            Check(TopOf(LineKind.Event, 4, 3) == was && list.Scroll > 0, $"it is where it was when all open: {TopOf(LineKind.Event, 4, 3)}, {was} before");
            foreach (int hole in new[] { 0, 1, 2, 3, 5 })
            {
                known[hole] = Many(20 + hole);
                list.Refresh();
                Check(TopOf(LineKind.Event, 4, 3) == was, $"and stays there while hole {hole + 1} is read: {TopOf(LineKind.Event, 4, 3)}");
            }
            list.ScrollBy(-900);
            float top = TopOf(LineKind.Event, 2, 5);
            known[6] = Many(5);
            list.Refresh();
            Check(TopOf(LineKind.Event, 2, 5) == top, "once it is scrolled, what is in view then stays");

            // Opening one by hand keeps the heading under the mouse.
            known = new HoleEvents[9];
            known[1] = Many(3);
            known[4] = Many(30);
            list = new EventLines(9, _ => true, hole => known[hole]) { Room = 600 };
            list.Comes(4);
            list.Choose(4, 0);
            list.Toggle(1);
            Check(list.Scroll == 0, "a hole that is opened by hand stays where it was clicked");
            list.OpenAll(false);
            list.OpenAll(true);
            Check(list.Scroll == 0 && TopOf(LineKind.Heading, 0) == 0, "with the event not in view, the top line stays");

            // The one that is chosen is further down than what is seen.
            list = new EventLines(9, _ => true, _ => Many(30)) { Room = 600 };
            list.Comes(4);
            list.Choose(4, 29);
            list.ScrollBy(-9999);
            list.OpenAll(true);
            Check(list.Scroll == 0, "nor does the list go to one that wasn't in view");

            // Scrolled, with the chosen one out of view.
            list.OpenAll(false);
            list.Choose(4, 0);
            list.Comes(4);
            list.Choose(4, 29);
            list.ScrollBy(160 - list.Scroll);
            top = TopOf(LineKind.Event, 4, 0);
            Check(list.Scroll == 160 && top > 0 && TopOf(LineKind.Event, 4, 29) > 600, "further down than what is seen");
            list.OpenAll(true);
            Check(TopOf(LineKind.Event, 4, 0) == top, $"then the top line stays: {TopOf(LineKind.Event, 4, 0)}, {top} before");
        }

        /// <summary>An event of another hole was clicked, and that hole begins.</summary>
        private static void TheChosenOneStays()
        {
            var many = new HoleEvents(new EventList(Enumerable.Range(0, 30).Select(i => new MatchEvent { Time = i * 100, Kind = i % 2 == 0 ? EventKind.Finished : EventKind.ItemHit, Actor = 1, Target = 2, Text = "" }).ToArray(), At("5:00")), People(), false);
            var list = new EventLines(12, _ => true, _ => many) { Room = 780 };
            float TopOf(LineKind kind, int hole, int number = -1) => list.All.First(line => line.Kind == kind && line.Hole == hole && line.Event == number).Y - list.Scroll;
            list.OpenAll(true);
            list.ScrollBy(TopOf(LineKind.Event, 6, 28) - 400);
            list.Choose(6, 28);
            Check(TopOf(LineKind.Heading, 6) < 0, "its heading is above what is seen");
            list.Comes(6);
            Check(TopOf(LineKind.Event, 6, 28) == 400 && list.Chosen == (6, 28), $"it stays where it was clicked: {TopOf(LineKind.Event, 6, 28)}");
            list.ScrollBy(-9999);
            list.Comes(6);
            float at = TopOf(LineKind.Event, 6, 28);
            Check(at >= 0 && at + ViewerLook.EventStep <= 780, "when it was scrolled away meanwhile, it comes back into view: " + at);
            list.Comes(2);
            Check(list.Chosen == null && TopOf(LineKind.Heading, 2) == 0, "a hole with none chosen shows from its heading");
            list.Choose(6, 28);
            list.Show(null, EventGroup.Hits);
            list.ScrollBy(-9999);
            list.Comes(6);
            Check(TopOf(LineKind.Heading, 6) == 0, "and so does one whose chosen event a filter hides");

            // A filter takes the chosen event away: the top line stays, as ever.
            list = new EventLines(12, _ => true, _ => many) { Room = 780 };
            list.Comes(4);
            list.ScrollBy(TopOf(LineKind.Heading, 4));
            list.Choose(4, 3);
            list.OpenAll(true);
            Check(TopOf(LineKind.Heading, 4) == 0, "the heading is the top line");
            list.Show(null, EventGroup.Scores);
            Check(TopOf(LineKind.Heading, 4) == 0, $"and still is with a filter: {TopOf(LineKind.Heading, 4)}");
        }

        private static void AllOfALongMatch()
        {
            HoleEvents[] holes = Enumerable.Range(0, 99).Select(_ => new HoleEvents(new EventList(Enumerable.Range(0, 2000).Select(i => new MatchEvent { Time = i * 100, Kind = EventKind.ItemHit, Actor = Mossy, Target = Henlo, Text = "" }).ToArray(), At("5:00")), People(), false)).ToArray();
            var list = new EventLines(99, _ => true, hole => holes[hole]) { Room = 600 };
            list.Show("Henlo", EventGroup.Hits);
            list.OpenAll(true);
            list.OpenAll(false);
            double best = double.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                list.OpenAll(true);
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
                Check(list.All.Count == 99 * 2002, "99 holes of 2000 events");
                list.OpenAll(false);
            }
            Check(best < 50, $"they open within a frame that nobody notices: {best:F1} ms");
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
            var menu = new MenuRows(5, 0, 32, 140, 180, 976);
            Check(Same(menu.Box, new Place(32, 140, 180, 5 * 28 + 8)) && Same(menu.PlaceOf(0), new Place(36, 144, 172, 28)) && menu.First == 0 && menu.End == 5, "a short one is as high as its rows: " + Say(menu.Box));
            Check(menu.At(new Vector2(40, 150)) == 0 && menu.At(new Vector2(40, 144 + 28 * 4 + 5)) == 4 && menu.At(new Vector2(34, 142)) == MenuRows.Edge && menu.At(new Vector2(300, 150)) == MenuRows.Outside, "what a click hits");
            menu.Scroll(4);
            Check(menu.First == 0, "it doesn't scroll");
            menu = new MenuRows(65, 40, 32, 140, 180, 976);
            Check(menu.Box.Bottom <= 976 && menu.Box.Bottom > 940 && menu.Box.Height % 28 == 22 && menu.First <= 40 && menu.End > 40, $"a long one ends above the bar, and begins with the one that is chosen in view: {menu.First} to {menu.End}, {Say(menu.Box)}");
            float Inside(int row) => Math.Min(menu.PlaceOf(row).Bottom, menu.Box.Bottom - 4) - Math.Max(menu.PlaceOf(row).Y, menu.Box.Y + 4);
            Check(Inside(menu.First) == 28 && Inside(menu.End - 1) == 14, "with half a row at its end, as there is more");
            int first = menu.First;
            menu.Scroll(1);
            Check(menu.First == first + 1, "it goes on by whole rows");
            menu.Scroll(500);
            Check(menu.End == 65 && Inside(64) == 28 && Inside(menu.First) == 14, "to its end, which is a whole one, and then half a row is at the top");
            Check(menu.At(new Vector2(40, 146)) == menu.First && menu.At(new Vector2(40, menu.Box.Bottom - 5)) == 64, "a click hits what is there now");
            menu.Scroll(-1);
            Check(menu.End == 65 && Inside(64) == 14, "one back, and there is more again");
            menu.Scroll(-500);
            Check(menu.First == 0 && Inside(0) == 28, "and back");
            menu = new MenuRows(65, -1, 0, 0, 10, 60);
            Check(menu.End - menu.First == 2 && menu.Box.Height == 1.5f * 28 + 8, "however little room there is, a row and a half");
            menu = new MenuRows(15, 0, 32, 140, 180, 140 + 15 * 28 + 8);
            Check(menu.End == 15 && Inside(14) == 28, "one that just fits has no half rows");
            MenuRows speeds = ViewerLook.Speeds(7, 0, 1080);
            Check(Same(speeds.Box, new Place(292, 782, 76, 204)), "the one of the speeds goes up from the bar: " + Say(speeds.Box));
            Check(Screens.All(screen => ViewerLook.Speeds(7, 6, ViewerLook.Size(screen.Width, screen.Height).y) is MenuRows all && all.First == 0 && all.End == 7 && ViewerLook.Speeds(9, 6, ViewerLook.Size(screen.Width, screen.Height).y) is MenuRows finer && finer.First == 0 && finer.End == 9 && finer.Box.Y > 0), "with all of its rows on every screen, also with the finer speeds");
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

        private static void CountdownUnderThePlayers()
        {
            Place usual = ViewerLook.Countdown(50, 0, 1920), overtime = ViewerLook.Countdown(50, 65, 1920), long_ = ViewerLook.Countdown(120, 0, 2560);
            Check(usual.X == 912 && usual.Width == 96 && usual.Y == 98 && usual.Height == 54, "the countdown is in the middle, right under the players: " + usual.X + ", " + usual.Y);
            Check(overtime.X + overtime.Width / 2 == 960 && overtime.Y == usual.Y && overtime.Height == 72 && overtime.Width >= 65 + 32, "the word for the overtime makes it higher");
            Check(long_.X + long_.Width / 2 == 1280 && long_.Width == 152, "a longer number makes it wider");
            foreach (Place box in new[] { usual, overtime, long_ })
                Check(ViewerLook.CountdownNumber(box).Bottom == box.Height && ViewerLook.CountdownNumber(box).Width == box.Width, "the number has all of its width, at the bottom");
            Check(ViewerLook.CountdownWord(overtime).Bottom <= ViewerLook.CountdownNumber(overtime).Y + 8, "and the word is above it");
            // The widest line of a hole, under a full row.
            Place hole = ViewerLook.Hole(new[] { 80f, ViewerLook.MostHoleName, 60 }, 1890, 1920, new Place[3], new Place[3]);
            Check(hole.X > ViewerLook.Countdown(160, 70, 1920).Right && ViewerLook.Events(2000, 1080).Right < usual.X, "neither the hole nor the list of events is in its way, not even on the narrowest screen");
        }

        // ---- the clean recording view ----

        /// <summary>All that is on the display whether or not the panels are there, by the features' names.</summary>
        private static readonly string[] OnDisplay =
        {
            GameAccess.ShowFade, GameAccess.ShowMeter, GameAccess.ShowLockOns, GameAccess.ShowCrosshairs, GameAccess.ShowOverhead,
            GameAccess.ShowMarkers, GameAccess.ShowPreview, GameAccess.ShowNames,
        };
        /// <summary>What the panels are in the place of.</summary>
        private static readonly string[] BehindPanels = { GameAccess.ShowSlots, GameAccess.ShowProgress, GameAccess.ShowWindSign, GameAccess.ShowCountdown };
        private static readonly string[] InThePicture = { GameAccess.ShowScreenEffects, GameAccess.ShowSparkles };

        private static void CleanRecording()
        {
            foreach (bool hidden in new[] { false, true })
            {
                string from = hidden ? ", from panels that are hidden" : ", from panels that show";
                var shows = new WhatShows();
                if (hidden)
                    shows.TogglePanels();
                void IsAsBefore(string when) => Check(!shows.IsClean && shows.HasPanels == !hidden && shows.IsHidden == hidden && shows.HasTimeAlone == hidden && OnDisplay.All(Has) && InThePicture.All(Has) && BehindPanels.All(part => Has(part) == hidden), when + from);
                bool Has(string part) => shows.Has(part, shows.HasPanels);
                IsAsBefore("the slots, the bar toward the hole and the wind show without the panels, and all else always, names too");
                Check(shows.ToggleClean(10) && shows.IsClean, "it begins" + from);
                foreach (string part in OnDisplay.Concat(BehindPanels))
                    Check(!Has(part), part + " goes" + from);
                Check(!shows.HasPanels && !shows.HasTimeAlone && InThePicture.All(Has), "so do the panels, and what is a part of the picture stays" + from);
                shows.TogglePanels();
                Check(shows.IsHidden == hidden && !shows.HasPanels, "the key for the panels does nothing there" + from);
                Check(shows.ToggleClean(20), "its key ends it" + from);
                IsAsBefore("and all is as it was");

                shows.ToggleClean(30);
                Check(shows.Back(false, true, 40, isSeen: true) == BackStep.CleanView, "the key that leads back ends it" + from);
                IsAsBefore("with all as it was");
                Check(shows.Back(false, true, 50, isSeen: true) == BackStep.Replay, "and only the next press leaves the replay" + from);

                shows.ToggleClean(60);
                shows.End();
                IsAsBefore("it ends with the replay");
            }
        }

        private static void ListPutAway()
        {
            var shows = new WhatShows();
            Check(!shows.IsListHidden, "the list is there at first");
            shows.ToggleList();
            Check(shows.IsListHidden && shows.HasPanels && !shows.Has(GameAccess.ShowSlots, true), "its key puts it away, and nothing else changes");
            shows.TogglePanels();
            shows.ToggleList();
            Check(shows.IsListHidden, "without the panels the key does nothing");
            shows.TogglePanels();
            Check(shows.IsListHidden, "and it stays away when they come back");
            shows.ToggleClean(10);
            shows.ToggleList();
            shows.ToggleClean(20);
            Check(shows.IsListHidden, "so it does after the clean view");
            shows.ToggleList();
            Check(!shows.IsListHidden, "until the key brings it back");
            Check(shows.Has(GameAccess.ShowSlots, false) && shows.Has(GameAccess.ShowProgress, false), "with panels that have failed the display is all there");
            shows.Begin(false);
            Check(shows.IsListHidden && shows.HasPanels, "a replay can open without the list");
            shows.ToggleList();
            Check(!shows.IsListHidden, "and its key brings it then");
            shows.Begin(true);
            Check(!shows.IsListHidden, "or with it");
        }

        private static void OptionsOpenAndClose()
        {
            var shows = new WhatShows();
            Check(!shows.HasOptions && shows.HasPointer, "at first the options are closed, and the mouse is a pointer for the panels");
            shows.ToggleOptions();
            Check(shows.HasOptions && shows.HasPanels && shows.HasPointer, "they open beside the panels");
            Check(shows.Back(true, true, 5, isSeen: true) == BackStep.Menu && shows.HasOptions, "the key that leads back closes an open menu first");
            Check(shows.Back(false, true, 10, isSeen: true) == BackStep.Options && !shows.HasOptions, "then the options");
            Check(shows.Back(false, true, 11, isSeen: true) == BackStep.None && shows.Back(false, true, 20, isSeen: true) == BackStep.Replay, "and only the next press leaves the replay");

            shows.TogglePanels();
            Check(!shows.HasPointer, "without the panels the mouse turns the camera");
            shows.ToggleOptions();
            Check(shows.HasOptions && !shows.HasPanels && shows.HasPointer && shows.HasTimeAlone && shows.Has(GameAccess.ShowSlots, false) && shows.Has(GameAccess.ShowProgress, false), "the options open without them, too, with a pointer, and what shows without the panels does");
            shows.ToggleClean(30);
            Check(!shows.HasOptions && !shows.HasPointer, "the clean view has neither");
            shows.ToggleOptions();
            Check(shows.Back(false, true, 40, isSeen: true) == BackStep.CleanView && shows.HasOptions, "there the key does nothing, and after it they are as they were");
            Check(shows.Back(false, false, 50, isSeen: true) == BackStep.Options && shows.Back(false, false, 60, isSeen: true) == BackStep.Panels, "without a key for the panels those come back after the options have closed");
            shows.ToggleClean(70);
            shows.ToggleOptions();
            shows.ToggleClean(80);
            Check(!shows.HasOptions, "nor does it open them there for later");

            shows.ToggleOptions();
            Check(shows.Back(false, true, 90, isSeen: false) == BackStep.Replay && shows.HasOptions, "behind the loading screen they aren't seen, so a press leaves the replay");
            shows.CloseOptions();
            Check(!shows.HasOptions && shows.Back(false, true, 100, isSeen: true) == BackStep.Replay, "a window that has failed is no step");
        }

        private static void OnePressInTheCleanView()
        {
            var shows = new WhatShows();
            Check(shows.Back(true, true, 5, isSeen: true) == BackStep.Menu && shows.Back(false, true, 9, isSeen: true) == BackStep.Replay, "an open menu goes first");
            shows.ToggleClean(20);
            Check(shows.Back(true, true, 30, isSeen: true) == BackStep.CleanView, "in the clean view there is none, whatever was open before");
            // Both can be on the same key.
            Check(!shows.ToggleClean(30) && !shows.IsClean, "a press that ended it doesn't begin it again");
            Check(shows.ToggleClean(40) && shows.Back(false, true, 40, isSeen: true) == BackStep.None && shows.IsClean, "nor the other way round");
            Check(shows.Back(false, true, 41, isSeen: true) == BackStep.None && shows.Back(false, true, 50, isSeen: true) == BackStep.CleanView, "nor a frame later");

            // A message of the game's closes with the same press, before we look or after.
            foreach (bool clean in new[] { true, false })
            {
                string where = clean ? " in the clean view" : " with the panels";
                shows = new WhatShows();
                if (clean)
                    shows.ToggleClean(1);
                for (int frame = 10; frame <= 20; frame++)
                    shows.Block(frame);
                Check(shows.Back(false, true, 20, isSeen: true) == BackStep.None && shows.IsClean == clean, "a press for a window of the game's does nothing here" + where);
                Check(shows.Back(false, true, 21, isSeen: true) == BackStep.None && shows.IsClean == clean, "nor when that has gone just before" + where);
                Check(shows.Back(false, true, 23, isSeen: true) == (clean ? BackStep.CleanView : BackStep.Replay), "but the first one after that does" + where);
            }
        }

        /// <summary>Hide can be clicked, and then nothing but the key that leads back brings the panels of somebody without a key for them back.</summary>
        private static void NoKeyForThePanels()
        {
            var shows = new WhatShows();
            shows.TogglePanels();
            Check(shows.Back(false, false, 10, isSeen: true) == BackStep.Panels && shows.HasPanels, "without a key for hidden panels the key that leads back shows them");
            Check(shows.Back(false, false, 11, isSeen: true) == BackStep.None && shows.Back(false, false, 20, isSeen: true) == BackStep.Replay, "once for each press, and only the next one leaves the replay");
            shows.TogglePanels();
            shows.ToggleClean(30);
            Check(shows.Back(false, false, 40, isSeen: true) == BackStep.CleanView && shows.IsHidden && shows.Back(false, false, 50, isSeen: true) == BackStep.Panels, "the clean view goes first");
            Check(shows.Back(true, false, 60, isSeen: true) == BackStep.Menu && shows.Back(false, false, 70, isSeen: true) == BackStep.Replay, "with panels that show all is as ever");
            shows.TogglePanels();
            Check(shows.Back(false, true, 80, isSeen: true) == BackStep.Replay && shows.IsHidden, "and so it is with a key for them");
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
            Check(views.At(ViewKind.FirstPerson, 1).Own == views.Hole.Entity(1) && views.At(ViewKind.FirstPerson, 2).Own == views.Hole.Entity(2), "nor anybody's through their own eyes");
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
            Check(PanelWords.WatchFrom("Mossy", false) == "Watch from Mossy" && PanelWords.WatchFrom("Henlo", true) == "Watch from you", "an event is watched from somebody, or from you");
            Check(PanelWords.ViewOf("Mossy", false) == "Mossy's view" && PanelWords.ViewOf("Henlo", true) == "Your view" && PanelWords.ViewOf(null, false) == "Player's view" && PanelWords.ViewOf(null, true) == "Player's view", "the first view is named after who is followed");
            Check(PanelWords.WatchFrom(" ", false) == "Watch from them" && PanelWords.ViewOf("", false) == "Player's view" && PanelWords.Named(null) == "Someone", "somebody without a name has one all the same");
        }

        private static void KeyHints()
        {
            foreach ((string key, string hint) in new[]
                     {
                         ("N", "N"), ("Escape", "Esc"), ("Digit1", "1"), ("Numpad1", "Num 1"), ("LeftCtrl+P", "Ctrl+P"), ("RightShift+Comma", "Shift+,"), ("Period", "."), ("LeftArrow", "Left"), ("PageUp", "Page Up"), ("F12", "F12"),
                         ("Space", "Space"), ("Backspace", "Backspace"), ("NumpadEnter", "Num Enter"), ("LeftBracket", "["),
                         ("MiddleButton", "Mouse 3"), ("BackButton", "Mouse 4"), ("ForwardButton", "Mouse 5"), ("RightCtrl+BackButton", "Ctrl+Mouse 4"), ("LeftButton", "Mouse 1"), ("RightButton", "Mouse 2"),
                     })
                Check(KeyChord.TryParse(key, out KeyChord chord) && chord.Hint == hint, $"{key} is {hint}: {chord.Hint}");
            Check(default(KeyChord).Hint == "" && default(KeyChord).Name == "", "no key has no hint");
            foreach ((string key, string name) in new[] { ("Comma", "Comma"), ("LeftShift+Period", "Shift+Period"), ("LeftBracket", "Left Bracket"), ("Minus", "Minus"), ("Digit7", "7"), ("RightCtrl+BackButton", "Ctrl+Mouse 4"), ("Numpad3", "Num 3") })
                Check(KeyChord.TryParse(key, out KeyChord chord) && chord.Name == name, $"by itself {key} is {name}: {chord.Name}");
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
            byte[] cross = Alpha(Symbol.Cross);
            Check(At(cross, 32, 32) == 255 && At(cross, 10, 10) == 255 && At(cross, 54, 10) == 255 && At(cross, 10, 54) == 255 && At(cross, 54, 54) == 255 && At(cross, 32, 10) == 0 && At(cross, 10, 32) == 0 && At(cross, 3, 3) < 100, "a cross");
            byte[] ahead = Alpha(Symbol.ChevronRight), back = Alpha(Symbol.ChevronLeft), hollow = Alpha(Symbol.HollowLeft), flag = Alpha(Symbol.Flag);
            Check(At(ahead, 56, 32) > 200 && At(ahead, 10, 32) == 0 && At(ahead, 13, 8) > 200 && At(ahead, 13, 55) > 200, "an arrow of two lines");
            Check(Enumerable.Range(0, 64 * 64).All(i => Math.Abs(back[i] - ahead[i / 64 * 64 + 63 - i % 64]) <= 16), "and the same in a mirror");
            Check(At(hollow, 35, 32) == 0 && At(hollow, 8, 32) > 100 && At(hollow, 56, 32) == 255 && At(hollow, 30, 43) > 100, "one of which only the edge is there");
            byte[] speaker = Alpha(Symbol.Speaker), waves = Alpha(Symbol.SpeakerWaves);
            int Column(byte[] of, int x) => Enumerable.Range(0, 64).Count(y => of[y * 64 + x] > 127);
            Check(Column(speaker, 30) > 2 * Column(speaker, 8) && Column(speaker, 8) > 10 && Column(speaker, 40) == 0 && Enumerable.Range(0, 64).All(x => Enumerable.Range(0, 64).All(y => System.Math.Abs(speaker[y * 64 + x] - speaker[(63 - y) * 64 + x]) < 20)), "a speaker opens to the right, and its halves are alike");
            int thick = Enumerable.Range(0, 64).Count(x => waves[32 * 64 + x] > 127);
            Check(Column(waves, 20) == 0 && thick > 6 && thick < 16 && Enumerable.Range(0, 64 * 64).All(i => speaker[i] < 128 || waves[i] < 128), "its waves are beside it: " + thick);
            byte[] plus = Alpha(Symbol.Plus);
            Check(At(plus, 32, 6) == 255 && At(plus, 6, 32) == 255 && At(plus, 57, 31) == 255 && At(plus, 20, 20) == 0 && At(plus, 32, 1) == 0, "a plus");
            Check(At(flag, 7, 6) > 100 && At(flag, 7, 30) > 200 && At(flag, 52, 41) > 50 && At(flag, 40, 10) == 0 && At(flag, 20, 45) == 255, "and a flag");
        }

        private static void RoundBoxes()
        {
            const int side = SymbolPixels.BoxSide;
            foreach ((Corners corners, bool topLeft, bool topRight, bool bottomLeft, bool bottomRight) in new[]
                     {
                         (Corners.All, true, true, true, true), (Corners.Top, true, true, false, false), (Corners.TopRight, false, true, false, false), (Corners.Right, false, true, false, true), (Corners.Bottom, false, false, true, true),
                     })
            {
                byte[] box = SymbolPixels.Box(corners);
                bool IsRound(int x, int y) => box[y * side + x] < 30;
                Check(box.Length == side * side && IsRound(0, side - 1) == topLeft && IsRound(side - 1, side - 1) == topRight && IsRound(0, 0) == bottomLeft && IsRound(side - 1, 0) == bottomRight, corners + " are round, and the others aren't");
                Check(Enumerable.Range(0, side).All(i => box[(side / 2) * side + i] == 255 && box[i * side + side / 2] == 255), corners + ": what is stretched is full");
            }
            byte[] all = SymbolPixels.Box(Corners.All), frame = SymbolPixels.Frame();
            // At a radius of 2 three of its pixels are one unit.
            Check(Enumerable.Range(0, side).All(i => frame[(side / 2) * side + i] == (i < 3 || i >= side - 3 ? 255 : 0) && frame[i * side + side / 2] == (i < 3 || i >= side - 3 ? 255 : 0)), "a frame is the line around that, and nothing is in it");
            Check(Enumerable.Range(0, side * side).All(i => frame[i] <= all[i]) && frame[0] == all[0] && frame[2 * side + 2] > 200, "with the same corners");
        }

        private static void TouchedColours()
        {
            foreach (ListPreset preset in Enum.GetValues(typeof(ListPreset)))
                foreach (bool light in new[] { false, true })
                {
                    var palette = new ViewerPalette(ListPalette.Of(preset), light);
                    foreach (Color plain in new[] { Color.clear, palette.Cell, palette.Ground, palette.Hot })
                    {
                        Color over = palette.Touched(plain, Touch.Over), pressed = palette.Touched(plain, Touch.Pressed);
                        Check(palette.Touched(plain, Touch.None) == plain && over != plain && pressed != plain && pressed != over && over.a >= plain.a && pressed.a <= 1, preset + ": a button shows that the mouse is on it, also one that is clear");
                    }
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
                Check(new[] { palette.Hit, palette.Finish, palette.Other }.Distinct().Count() == 3 && palette.Record.r > .8f, preset + " has all the colours of the viewer");
            }
        }

        /// <summary>
        /// The viewer's texts and marks on its panels, whatever the match behind them is like and however the screen mixes. The
        /// looks of the betas were picked by eye, and some of their texts have less.
        /// </summary>
        private static void ViewerContrast()
        {
            foreach (ListPreset preset in Enum.GetValues(typeof(ListPreset)))
                foreach (bool light in new[] { false, true })
                {
                    var p = new ViewerPalette(ListPalette.Of(preset), light);
                    Color On(Color top, Color below)
                    {
                        float One(float a, float b) => light ? Mathf.Pow(Mathf.Pow(a, 2.2f) * top.a + Mathf.Pow(b, 2.2f) * (1 - top.a), 1 / 2.2f) : a * top.a + b * (1 - top.a);
                        return new Color(One(top.r, below.r), One(top.g, below.g), One(top.b, below.b), 1);
                    }
                    double texts = 21, marks = 21;
                    foreach (Color match in new[] { Color.black, Color.white, Color.gray, Color.blue, new Color(1, .5f, 0) })
                    {
                        Color[] grounds = { On(p.Ground, match), On(p.GroundOfMore, match), On(p.GroundOfOptions, match), p.GroundOnTop };
                        foreach (Color ground in grounds.Concat(grounds.Skip(1).Select(one => On(p.Cell, one))))
                        {
                            texts = Math.Min(texts, new[] { p.Text, p.Dim, p.Hot }.Min(text => Contrast(text, ground)));
                            marks = Math.Min(marks, new[] { p.Hit, p.Finish, p.Other }.Min(mark => Contrast(mark, ground)));
                        }
                        // The last seconds of the countdown are in large letters.
                        marks = Math.Min(marks, Contrast(p.Hit, grounds[0]));
                        // The question about a key that something else has is written in it.
                        texts = Math.Min(texts, Contrast(p.Hit, grounds[2]));
                    }
                    bool isNew = preset > ListPreset.LightGray;
                    Check(texts >= (isNew ? 4.5 : 3) && marks >= (isNew ? 3 : 2.8), $"{preset}{(light ? ", mixed as light" : "")}: the viewer's texts can be read on its panels, and the marks are seen: {texts:0.00} and {marks:0.00} to 1");
                }
        }

        /// <summary>Most games mix colours as light, but the looks were picked with their numbers mixed. Both have to look the same.</summary>
        private static void ColoursSeenThrough()
        {
            float Lit(float number) => Mathf.Pow(number, 2.2f);
            // What the screen shows of a colour over another: as a number again.
            float On(float colour, float alpha, float behind, bool light) => light ? Mathf.Pow(alpha * Lit(colour) + (1 - alpha) * Lit(behind), 1 / 2.2f) : alpha * colour + (1 - alpha) * behind;
            foreach (ListPreset preset in Enum.GetValues(typeof(ListPreset)))
            {
                ListPalette from = ListPalette.Of(preset);
                ViewerPalette numbers = new ViewerPalette(from, false), light = new ViewerPalette(from, true);
                bool isDark = from.Lift > 1;
                Check(Near(numbers.Ground.a, isDark ? .84 : .93, .001) && Near(numbers.GroundOfMore.a, isDark ? .9 : .99, .001) && numbers.Hot == (isDark ? from.Selected : from.WatchText), preset + ": as much is seen through as in the picture");
                Check(numbers.PictureOfGone == new Color(1, 1, 1, .55f), preset + ": the picture of somebody who has left is faint, in its own colors");
                Color ground = numbers.OnHot;
                foreach ((string what, Color a, Color b, float behind, double off) in new[]
                         {
                             ("a panel over the match", numbers.Ground, light.Ground, .5f, .02), ("over something dark", numbers.Ground, light.Ground, .2f, .06), ("over something bright", numbers.Ground, light.Ground, .85f, .1), ("a part of it", numbers.Cell, light.Cell, ground.g, .02), ("a line", numbers.Edge, light.Edge, ground.g, .02), ("a mark", numbers.RestMark, light.RestMark, ground.g, .02),
                             ("a letter or something bright in the picture of somebody who has left", numbers.PictureOfGone, light.PictureOfGone, numbers.PictureOfGone.a * from.Tile.g + (1 - numbers.PictureOfGone.a) * ground.g, .02),
                         })
                    Check(Near(On(a.g, a.a, behind, false), On(b.g, b.a, behind, true), off), FormattableString.Invariant($"{preset}: {what} looks the same however the screen mixes: {On(a.g, a.a, behind, false):F3} and {On(b.g, b.a, behind, true):F3}"));
            }
        }
    }
}
