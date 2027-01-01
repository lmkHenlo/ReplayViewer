using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>Where the parts of the viewer's panels are, on screens of every shape and with the longest texts.</summary>
    internal static partial class Tests
    {
        // ---- the marks on the time line ----

        /// <summary>What was drawn, by columns and rows from the bottom left.</summary>
        private static Color32[] Drawn(float scale, out RectInt at, params EventMark[] marks)
        {
            Place rail = ViewerLook.Rail(1920, 1080);
            at = ViewerLook.Marks(rail, scale);
            return MarkPixels.Draw(marks, 100000, rail, scale, at, Numbers);
        }

        private static ViewerPalette Numbers => new ViewerPalette(ListPalette.Of(ListPreset.Graphite), false);

        private static void MarksOfEvents()
        {
            Color32 hit = Numbers.Hit, finish = Numbers.Finish, rest = Numbers.RestMark;
            foreach (float scale in new[] { 2 / 3f, 1, 4 / 3f, 2 })
            {
                string on = " at " + scale;
                Color32[] all = Drawn(scale, out RectInt at, new EventMark(50000, EventColour.Hit, true), new EventMark(50900, EventColour.Hit, true), new EventMark(20000, EventColour.Other, false), new EventMark(80000, EventColour.Finish, true));
                Check(Near(at.yMax, (1080 - 88 + 27 - 1) * scale, .51) && at.x >= 0 && at.xMax <= 1920 * scale + 1, "they stand on the rail" + on);
                int Column(int time) => Mathf.RoundToInt((24 + 1872f * time / 100000) * scale) - at.x;
                int High(int x, Color32 colour) => Enumerable.Range(x - 1, 3).Max(one => Enumerable.Range(0, at.height).Count(y => all[y * at.width + one].Equals(colour)));
                int Wide(int x, Color32 colour) => Enumerable.Range(Math.Max(x - 5, 0), 11).Count(i => all[at.width + i].Equals(colour));
                Check(High(Column(50000), hit) == Mathf.RoundToInt(15 * scale) && Wide(Column(50000), hit) == Math.Max(1, (int)(2.5f * scale + .5f)), "one that the list has is tall, and exactly at its time" + on);
                Check(High(Column(50900), hit) == Mathf.RoundToInt(15 * scale), "so is one right beside it, which moves nothing aside" + on);
                Check(High(Column(20000), rest) == Mathf.RoundToInt(7 * scale) && Wide(Column(20000), rest) == Math.Max(1, (int)(1.5f * scale + .5f)), "the rest are short and faint" + on);
                int Seen(int x) => Enumerable.Range(0, at.height).Count(y => all[y * at.width + x].a > 128);
                Check(Enumerable.Range(Column(80000) - 1, 3).Max(Seen) >= 16 * scale && Seen(Column(80000) + (int)(5 * scale)) is int cloth && cloth >= 3 * scale && cloth <= 10 * scale && Seen(Column(80000) + (int)(15 * scale)) == 0, "a finish is a flag" + on);
                Check(all.Count(pixel => pixel.a > 0) < 700 * scale * scale + 50, "and nothing else is there" + on);
            }
            Color32[] both = Drawn(1, out RectInt place, new EventMark(50000, EventColour.Hit, true), new EventMark(50000, EventColour.Hit, false));
            Check(both[place.width * 3 + 24 + 936 - place.x].Equals((Color32)Numbers.Hit), "one of the list's is over the others");
            Color32[] ends = Drawn(1, out place, new EventMark(0, EventColour.Finish, true), new EventMark(100000, EventColour.Finish, true));
            Check(ends.Where((pixel, i) => i % place.width < 20).Count(pixel => pixel.a == 255) == ends.Where((pixel, i) => i % place.width >= place.width - 22).Count(pixel => pixel.a == 255), "a flag at the very end is there as a whole, as at the start");
        }

        private static void ManyMarks()
        {
            EventMark[] many = Enumerable.Range(0, 3000).Select(i => new EventMark(i * 33, (EventColour)(i % 3), i % 2 == 0)).ToArray();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Color32[] all = Drawn(2, out RectInt at, many);
            Check(all.Length == at.width * at.height && at.width < 4000 && at.height < 50 && watch.Elapsed.TotalSeconds < 1, $"thousands are one picture of {at.width} x {at.height}, made in {watch.ElapsedMilliseconds} ms");
            Color32[] same = Drawn(1, out _, Enumerable.Repeat(new EventMark(500, EventColour.Finish, false), 3000).ToArray()), one = Drawn(1, out _, new EventMark(500, EventColour.Finish, false));
            Check(same.SequenceEqual(one), "many on one place are drawn once");
            Check(Drawn(1, out _).All(pixel => pixel.a == 0), "and with none there is nothing");
            Check(MarkPixels.Draw(new[] { new EventMark(5, EventColour.Hit, true) }, 0, ViewerLook.Rail(1920, 1080), 1, ViewerLook.Marks(ViewerLook.Rail(1920, 1080), 1), Numbers).Any(pixel => pixel.a > 0), "a hole without any length has them at its start");
        }

        // ---- places ----

        private static readonly (float Width, float Height)[] Screens = { (1920, 1080), (2560, 1440), (2520, 1080), (3440, 1440), (1920, 1200), (1280, 1024), (3840, 1080) };

        private static bool IsIn(Place inner, Place outer) => inner.X >= outer.X - .01 && inner.Y >= outer.Y - .01 && inner.Right <= outer.Right + .01 && inner.Bottom <= outer.Bottom + .01;

        private static bool Overlap(Place a, Place b) => a.X < b.Right - .01 && b.X < a.Right - .01 && a.Y < b.Bottom - .01 && b.Y < a.Bottom - .01;

        private static bool AreApart(IEnumerable<Place> places)
        {
            Place[] all = places.ToArray();
            return !all.Where((a, i) => all.Skip(i + 1).Any(b => Overlap(a, b))).Any();
        }

        private static bool Same(Place a, Place b) => Near(a.X, b.X, .01) && Near(a.Y, b.Y, .01) && Near(a.Width, b.Width, .01) && Near(a.Height, b.Height, .01);

        private static string Say(Place p) => FormattableString.Invariant($"({p.X} {p.Y} {p.Width} {p.Height})");

        private static void PanelPlaces()
        {
            Check(new Place(10, 20, 30, 40) is Place p && p.Contains(new Vector2(10, 20)) && p.Contains(new Vector2(39, 59)) && !p.Contains(new Vector2(40, 30)) && !p.Contains(new Vector2(20, 19)), "what is in a place");
            foreach ((float width, float height) in Screens)
            {
                string on = $" on {width} x {height}";
                Vector2 size = ViewerLook.Size(width, height);
                Check(size.x >= 1919.9 && size.y >= 1079.9 && (Near(size.x, 1920, .1) || Near(size.y, 1080, .1)) && Near(size.x / size.y, width / height, .001), "more room and never less" + on + $": {size}");
                float w = size.x, h = size.y;
                Place bar = ViewerLook.Bar(w, h), rail = ViewerLook.Rail(w, h), scrub = ViewerLook.Scrub(w, h);
                Check(Near(bar.Bottom, h, .01) && bar.Width == w && bar.Height == 88 && Near(rail.X, 24, .01) && Near(rail.Right, w - 24, .01) && IsIn(rail, scrub) && IsIn(scrub, bar), "the bar is at the bottom, as wide as the screen" + on);
                Check(ViewerLook.Knob.All(disc => IsIn(ViewerLook.KnobAt(500, disc, rail), scrub)) && rail.Y - ViewerLook.TallFlag - 2 >= scrub.Y, "the time line can be dragged on all of its knob and its marks" + on);
                Place list = ViewerLook.Events(5000, h);
                Check(Near(list.Bottom, bar.Y - 16, .01) && ViewerLook.Events(100, h).Bottom < list.Bottom && ViewerLook.HideTab(list).Bottom < bar.Y, "a long list ends 16 above the bar, and a short one before that" + on);
                Check(IsIn(ViewerLook.LinesView(list), list) && Near(ViewerLook.LinesView(list).Height, ViewerLook.LinesRoom(h), .01) && ViewerLook.LinesView(ViewerLook.Events(100, h)).Height >= 100, "its lines have as much room as it says" + on);
                foreach (float text in new[] { 300f, 5000 })
                {
                    float high = ViewerLook.SaidHeightOf(text, w);
                    Place said = ViewerLook.Said(text, high, 0, w, h), over = ViewerLook.Said(text, high, high + ViewerLook.SaidGap, w, h);
                    Check(Near((said.X + said.Right) / 2, w / 2, .6) && said.Bottom <= ViewerLook.TipOverBar(h) && Near(said.Y - over.Bottom, ViewerLook.SaidGap, .01), "the mod's lines are above the words for the bar, one over the other" + on);
                    Check(said.X >= 560 && said.Right <= w - 560, "however long, beside the list and the swing meter" + on + ": " + Say(said));
                }
            }
            // The numbers of the approved pictures.
            Check(Same(ViewerLook.Rail(1920, 1080), new Place(24, 1019, 1872, 4)) && Same(ViewerLook.Bar(1920, 1080), new Place(0, 992, 1920, 88)), "the bar of the picture");
            Place card = new Place(130, 16, 100, 66);
            Check(IsIn(ViewerLook.CardWord, ViewerLook.CardCell) && ViewerLook.CardWord.Right <= ViewerLook.CardSquare.X && Same(ViewerLook.CardTile, new Place(34, 0, 66, 46)) && Same(ViewerLook.CardSquare, new Place(54, 0, 46, 46)), "words on a card are beside a profile picture");
            Place[] frame = Enumerable.Range(0, 4).Select(side => ViewerLook.Frame(card, side)).ToArray();
            Check(AreApart(frame.Append(card)) && Same(frame[0], new Place(128, 14, 104, 2)) && Same(frame[1], new Place(128, 82, 104, 2)) && frame[2].X == 128 && frame[3].X == 230 && ViewerLook.CardGap > 4, "the line around the card that is watched");
            foreach ((int display, int? loading, int ours) in new (int, int?, int)[] { (0, 100, 1), (5, 6, 5), (0, null, 1), (10, 5, 4), (0, 32767, 1), (32767, null, 32767) })
                Check(ViewerLook.Order(display, loading) == ours, $"over a display at {display} and under a loading screen at {loading}: {ViewerLook.Order(display, loading)}");
        }

        private static void PartsOfACard()
        {
            foreach (bool isWide in new[] { false, true })
            {
                Place picture = isWide ? ViewerLook.CardTile : ViewerLook.CardSquare, you = ViewerLook.InCell(ViewerLook.YouBox, isWide);
                foreach (bool isMe in new[] { false, true })
                {
                    Place flag = ViewerLook.InCell(ViewerLook.CardFlag(isMe), isWide);
                    Check(flag.X >= 0 && flag.Y >= 0 && flag.Right < picture.X && flag.Bottom < (isMe ? you.Y : ViewerLook.CardStrip.Y), "the flag is beside the picture, and over the sign for you: " + Say(flag));
                }
                Check(you.Bottom < ViewerLook.CardStrip.Y && you.Right < picture.X, "that sign is over the name");
            }
            // Beside a square there is more room, and an empty strip where a golfer would begin looks like a mistake.
            foreach (Place at in new[] { ViewerLook.Strokes(false), ViewerLook.Strokes(true), ViewerLook.CardFlag(false), ViewerLook.CardFlag(true), ViewerLook.CardWord, ViewerLook.YouBox })
            {
                Place beside = ViewerLook.InCell(at, false);
                Check(Near(beside.X + beside.Width / 2, ViewerLook.CardSquare.X / 2, .01) && beside.X >= 0 && beside.Y == at.Y && beside.Width == at.Width && beside.Height == at.Height, "in the middle beside a profile picture: " + Say(beside));
                Check(Same(ViewerLook.InCell(at, true), at), "where the approved picture has it beside a golfer");
            }
        }

        private static void LineOfTheHole()
        {
            var at = new Place[3];
            var dividers = new Place[3];
            Place box = ViewerLook.Hole(new float[] { 70, 107, 48 }, CardRow.EndOf(16, 1920), 1920, at, dividers);
            Check(Near(box.Right, 1896, .01) && box.Y == 98 && box.Height == 34 && Near(box.Width, 70 + 107 + 48 + 6 * 12 + 2, .01), "with sixteen players it is under them, level with the list: " + Say(box));
            Check(Near(at[0].X, box.X + 12, .01) && Near(dividers[1].X, at[0].Right + 12, .01) && Near(at[1].X, dividers[1].Right + 12, .01) && Near(at[2].Right, box.Right - 12, .01) && dividers[0].Width == 0 && at.Concat(dividers.Skip(1)).All(one => IsIn(one, box)) && AreApart(at.Concat(dividers.Skip(1))), "number, name and par, with a line between");
            box = ViewerLook.Hole(new float[] { 70, 107, 48 }, CardRow.EndOf(4, 1920), 1920, at, dividers);
            Check(box.Y == 16 && ViewerLook.WindTop(box, CardRow.EndOf(4, 1920), 1920) == 56, "with four it is beside them, and the wind under it: " + Say(box));
            foreach ((float width, int players) in new[] { (1920f, 1), (1920, 10), (1920, 14), (1920, 17), (1920, 64), (2520, 17), (2520, 64) })
                foreach (float name in new[] { 0f, 107, ViewerLook.MostHoleName })
                {
                    float end = CardRow.EndOf(players, width);
                    box = ViewerLook.Hole(new[] { 70f, name, 48 }, end, width, at, dividers);
                    Check(box.Y == 16 ? box.X >= end + 16 : box.Y == 98 && box.X - end < 16, $"{players} players and a name {name} wide on {width}: beside the players when there is room, else under them");
                    Check(box.X > 420 + 540, "never at the list or the meter");
                    foreach (bool isThere in new[] { true, false })
                    {
                        float top = ViewerLook.WindTop(isThere ? box : default, end, width);
                        // As wide as it may get.
                        var wind = new Place(width - 24 - 260, top, 260, 40);
                        Check(!Overlap(wind, new Place(24, 16, end - 24, 66)) && (wind.X >= end + 16 || top >= 98) && (!isThere || top >= box.Bottom + 6), $"{players} players and a name {name} wide on {width}{(isThere ? "" : ", without the line of the hole")}: the wind touches neither: {top}");
                    }
                }
            box = ViewerLook.Hole(new float[] { 70, 0, 48 }, 24, 1920, at, dividers);
            Check(Near(box.Width, 70 + 48 + 4 * 12 + 1, .01) && at[1].Width == 0 && dividers[1].Width == 0 && dividers[2].Width == 1, "without a name that part and its line are left out");
            box = ViewerLook.Hole(new float[] { 70, 0, 0 }, 24, 1920, at, dividers);
            Check(Near(box.Width, 94, .01) && dividers.All(one => one.Width == 0), "and with the number alone there is no line");
            Check(ViewerLook.WindTop(default, 24, 1920) == 16 && ViewerLook.WindTop(default, CardRow.EndOf(64, 1920), 1920) == 98, "without it the wind is at the top, or under the players when they reach that far");
            Check(ViewerLook.WindTop(new Place(1756, 16, 140, 34), 1726, 1920) == 98, "so it is under a short line that is beside them: the wind is wider than that");
            foreach (float width in new[] { 1920f, 2580 })
            {
                Place time = ViewerLook.TimeAlone(50, 40, width), now = ViewerLook.NowAlone(50), length = ViewerLook.LengthAlone(50, 40);
                Check(time.Right == width - 24 && time.Y == 16 && now.X == time.Width - length.Right && length.X > now.Right && now.Width == 50 && length.Width == 40, "the time by itself is at the top right, as wide as its texts: " + Say(time));
            }
        }

        private static void PlacesInTheList()
        {
            Place list = ViewerLook.Events(3 * 36 + 10 * 28 + 58 + 4, 1080);
            Check(Same(list, new Place(24, 98, 380, 540)), "the list of the picture: " + Say(list));
            Check(IsIn(ViewerLook.Filter(0), list) && IsIn(ViewerLook.Filter(1), list) && AreApart(new[] { ViewerLook.Filter(0), ViewerLook.Filter(1) }) && Same(ViewerLook.Filter(1), new Place(216, 106, 180, 30)), "with both filters");
            Place close = ViewerLook.AllButton(0), open = ViewerLook.AllButton(1);
            Check(IsIn(close, list) && IsIn(open, list) && AreApart(new[] { ViewerLook.Filter(0), ViewerLook.Filter(1), close, open, ViewerLook.LinesView(list) }), "the buttons for all holes are between the filters and the lines");
            Check(Same(close, new Place(32, 142, 180, 26)) && Same(open, new Place(216, 142, 180, 26)) && ViewerLook.LinesTop == 178, "each as wide as the filter over it: " + Say(close) + " " + Say(open));
            Place heading = ViewerLook.Heading(200), line = ViewerLook.Event(200);
            Check(heading.X == 32 && heading.Right == 396 && line.X == 32 && line.Right == 396 && heading.Height < ViewerLook.HeadingStep && line.Height == ViewerLook.EventStep, "headings and events are inside");
            Place whole = new Place(0, 0, line.Width, line.Height);
            Check(new[] { ViewerLook.EventMark, ViewerLook.EventWordsAt, ViewerLook.NoteWords, ViewerLook.Stripe(28) }.All(one => IsIn(one, whole)) && AreApart(new[] { ViewerLook.EventTime, ViewerLook.EventMark, ViewerLook.EventWordsAt }), "the parts of a line are beside each other");
            Check(new[] { ViewerLook.HeadingWords, ViewerLook.Minus, ViewerLook.Plus, ViewerLook.Refusal }.All(one => IsIn(one, new Place(0, 0, 364, 32))) && Near(ViewerLook.Minus.X + ViewerLook.Minus.Width / 2, ViewerLook.Plus.X + 1, .01) && Near(ViewerLook.Minus.Y + 1, ViewerLook.Plus.Y + ViewerLook.Plus.Height / 2, .01), "and those of a heading");
            Place hide = ViewerLook.HideTab(list);
            Check(hide.X == list.Right && Near(hide.Y + 24, list.Y + list.Height / 2, .01), "what hides it is at the middle of its edge");
            Place show = ViewerLook.ShowTab(7, 1080), none = ViewerLook.ShowTab(0, 1080), longer = ViewerLook.ShowTab(50, 1080);
            Check(Same(show, new Place(0, 482, 24, 68)) && IsIn(ViewerLook.ShowKey(7), new Place(0, 0, show.Width, show.Height)), "what brings it back is at the edge of the screen: " + Say(show));
            Check(none.Height == 48 && Near(none.Y + 24, show.Y + 34, .01) && ViewerLook.ShowArrow(none, false).Y + 5.5f == 24, "lower without a key");
            Check(ViewerLook.ShowKey(50).Right + 4 <= longer.Width + .01, "and wider with a longer one");
        }

        private static void NamesInALine()
        {
            foreach ((float actor, float target, float item) in new[] { (60f, 50f, 50f), (150, 130, 50), (300, 40, 90), (40, 300, 90), (900, 900, 110), (0, 0, 0), (120, 120, 500) })
            {
                ViewerLook.EventNames(actor, target, item, out float a, out float b);
                ViewerLook.EventNamesAt(a, b, item, out Place first, out Place arrow, out Place second, out Place what);
                Check(a <= actor && b <= target && a >= 0 && b >= 0, "no name gets more than it needs");
                if (item > 200)
                    continue;
                Check(AreApart(new[] { first, arrow, second, what }) && IsIn(second, ViewerLook.EventWordsAt) && Near(what.Right, 354, .01) && what.Width == item, $"names of {actor} and {target} leave the item as it is: {Say(second)} {Say(what)}");
                float room = 286 - item - 33;
                Check(actor + target <= room ? a == actor && b == target : Near(a + b, room, .01) && (a == actor || a >= room / 2 - .01) && (b == target || b >= room / 2 - .01), $"and a short one keeps its room: {a} {b} of {room}");
            }
        }

        private static void BelowAnEvent()
        {
            Check(ViewerLook.BelowStep(1, true) == 58 && ViewerLook.BelowStep(0, false) == 0, "as high as in the picture");
            foreach (int lines in new[] { 0, 1, 2 })
            {
                Place[] two = ViewerLook.EventButtons(94, 86, lines);
                Check(two.Append(ViewerLook.Way(lines)).All(one => IsIn(one, new Place(0, 0, 364, ViewerLook.BelowStep(lines, true)))) && AreApart(two.Append(ViewerLook.Way(lines))), $"with {lines} lines of words the buttons are under them");
                Check(lines == 0 || ViewerLook.Way(lines).Height <= ViewerLook.BelowStep(lines, false), "or there are only words");
                Check(two[0].X == 68 && two[0].Width == 112 && two[1].X == 186 && two[1].Width == 104, "side by side: " + Say(two[0]) + Say(two[1]));
                two = ViewerLook.EventButtons(900, 700, lines);
                Check(two[1].Right <= 354.1 && two[0].Width == 140 && two[1].Width == 140 && !Overlap(two[0], two[1]), "with long names both still fit: " + Say(two[0]) + Say(two[1]));
                two = ViewerLook.EventButtons(900, 60, lines);
                Check(two[1].Right <= 354.1 && Near(two[1].Width, 78, .01) && two[0].Width == 202, "and a short one leaves its room to the other: " + Say(two[0]));
                Check(ViewerLook.EventButtons(900, 0, lines)[0].Width == 286, "one alone has all of it");
            }
        }

        private static readonly BarButton[] Left = { BarButton.BackFar, BarButton.Back5, BarButton.Reverse, BarButton.Play, BarButton.On5, BarButton.OnFar, BarButton.Speed, BarButton.PreviousEvent, BarButton.NextEvent };

        private static void BarRow()
        {
            float[] x = { 18, 68, 108, 148, 196, 236, 296, 374, 412 };
            Place[] at = Left.Select(one => ViewerLook.LeftButton(one, 1080)).ToArray();
            Check(at.Length == ViewerLook.LeftButtons && at.Select((one, i) => one.X == x[i] && one.Y == 1035 && one.Height == 36).All(same => same), "the buttons are where the picture has them: " + string.Join(" ", at.Select(Say)));
            Check(AreApart(at.Concat(ViewerLook.LeftDividers(1080)).Append(ViewerLook.Now(60, 1080)).Append(ViewerLook.Length(60, 50, 1080))) && ViewerLook.LeftDividers(1080).Select(one => one.X).SequenceEqual(new[] { 291f, 369, 455 }) && ViewerLook.Now(60, 1080).X == 472, "with lines between, and then the time");
            foreach (BarButton one in new[] { BarButton.BackFar, BarButton.Back5, BarButton.On5, BarButton.OnFar })
            {
                Place all = new Place(0, 0, ViewerLook.LeftButton(one, 1080).Width, 36);
                bool isFar = one == BarButton.BackFar || one == BarButton.OnFar;
                Place[] arrows = Enumerable.Range(0, isFar ? 2 : 1).Select(i => ViewerLook.SkipArrow(one, i)).ToArray();
                Check(arrows.Append(ViewerLook.SkipWords(one)).All(part => IsIn(part, all)) && arrows.All(arrow => one < BarButton.Play ? arrow.Right <= ViewerLook.SkipWords(one).Right - (isFar ? 18 : 9) : arrow.X >= ViewerLook.SkipWords(one).X + (isFar ? 18 : 9)), one + " has its arrows beside the number");
            }
            Place[] parts = { ViewerLook.ReverseBox, ViewerLook.ReverseOff, ViewerLook.ReverseOn };
            Check(parts.All(part => IsIn(part, new Place(0, 0, 40, 36))) && new[] { ViewerLook.PlayArrow, ViewerLook.PauseLeft, ViewerLook.PauseRight }.All(part => IsIn(part, ViewerLook.PlayBox)) && IsIn(ViewerLook.SpeedArrow, new Place(0, 0, 68, 36)) && new[] { ViewerLook.PreviousArrow, ViewerLook.PreviousLine, ViewerLook.NextArrow, ViewerLook.NextLine }.All(part => IsIn(part, new Place(0, 0, 38, 36))), "and all other signs are on their buttons");
        }

        private static void RightOfTheBar()
        {
            // The widths of nothing, "Hide", "Back", and of C, N, Esc. "Options" is before them, and is laid out like the others.
            ViewerLook.RightButton[] at = ViewerLook.RightButtons(new float[] { 0, 33, 34 }, new float[] { 9, 9, 19 }, 1920, 1080);
            Check(Near(at[2].All.X + at[2].Words.Right, 1896, .01) && at.All(one => IsIn(one.Key, new Place(0, 0, one.All.Width, 36)) && IsIn(one.Words, new Place(0, 0, one.All.Width, 36)) && !Overlap(one.Key, one.Words)), "the last word ends at the margin");
            Check(AreApart(at.Select(one => one.All)) && at[0].Divider.Width == 0 && at[1].Divider.X == at[1].All.X && at[2].Divider.X == at[2].All.X, "with lines between them");
            Check(Near(at[1].Key.X, 12, .01) && at[1].Key.Width == 18 && Near(at[1].Words.X, 37, .01) && Near(at[2].Key.Width, 27, .01) && at[0].Words.Width == 18, "each with its key at the left");
            Check(Enumerable.Range(0, 3).All(disc => IsIn(ViewerLook.RecordDisc(at[0].Words, disc), at[0].Words)), "the symbol for recording is in the place of a word");
            Place speaker = ViewerLook.Speaker(at[0].Words), cross = ViewerLook.SpeakerCross(at[0].Words);
            Check(IsIn(speaker, new Place(0, 0, at[0].All.Width, 36)) && speaker.X > at[0].Key.Right + 4 && cross.X > speaker.X + speaker.Width / 2 && cross.Right < at[0].All.Width - 8 && Near(cross.Y + cross.Height / 2, 18, .01), "so is the speaker, with the cross in place of its waves");
            at = ViewerLook.RightButtons(new float[] { 0, 33, 34 }, new float[] { 0, 0, 0 }, 1920, 1080);
            Check(at.All(one => one.Key.Width == 0 && one.Words.X == 12) && at[2].All.Width == 58, "without a key only the word is there, and it can be pressed all the same");
        }

        /// <summary>Everything in the row under the time line, with the longest texts that there can be.</summary>
        private static void LongTextsInTheBar()
        {
            // "Options", the two symbols, "Hide" and "Back".
            float[] words = { 56, 0, 0, 33, 34 };
            foreach ((float width, float height) in Screens)
            {
                Vector2 size = ViewerLook.Size(width, height);
                // "59:39:08", which is as long as a hole in a file can be.
                const float now = 116, length = 89;
                Place[] views = ViewerLook.Views(new[] { ViewerLook.MostView, 92, 95, 28, 93 }, size.x, size.y, ViewerLook.Length(now, length, size.y).Right);
                ViewerLook.RightButton[] right = ViewerLook.RightButtons(words, Enumerable.Repeat(200f, 5).ToArray(), size.x, size.y);
                IEnumerable<Place> all = Left.Select(one => ViewerLook.LeftButton(one, size.y)).Append(ViewerLook.Now(now, size.y)).Append(ViewerLook.Length(now, length, size.y)).Concat(views).Concat(right.Select(one => one.All));
                Check(AreApart(all) && all.All(one => IsIn(one, ViewerLook.Bar(size.x, size.y))), $"nothing in the bar overlaps on {width} x {height}: {string.Join(" ", all.Skip(9).Select(Say))}");
                Check(right[0].All.X - views[^1].Right >= 8 && right.All(one => one.Key.Width <= ViewerLook.MostKey + 8 && one.Key.Width >= 55 && one.Key.Right < one.Words.X), $"long keys get less until there is some room beside the views: {right[0].Key.Width} on {width} x {height}");
                ViewerLook.RightButton[] mixed = ViewerLook.RightButtons(words, new float[] { 8, 8, 8, 95, 19 }, size.x, size.y);
                Check(mixed[3].Key.Width == 103 && mixed[0].Key.Width == 18 && mixed[4].Key.Width == 27, "one long key beside short ones is all there");
                Check(IsIn(ViewerLook.OpenBox(right[0].All.Width), new Place(0, 0, right[0].All.Width, 36)) && IsIn(ViewerLook.OpenLine(right[0].All.Width), ViewerLook.OpenBox(right[0].All.Width)), "what marks an open window is on its button");
                Check(Near((views[0].X + views[^1].Right) / 2, size.x / 2, .01) && views.Zip(views.Skip(1), (a, b) => Near(a.Right, b.X, .01)).All(x => x) && views.All(view => ViewerLook.ViewWords(view.Width).Right <= view.Width), "the views are in the middle, one next to the other");
                // A hole of 9:59:59 and one of 59:59.
                Check(new[] { (100f, 75f), (76, 56) }.All(time => ViewerLook.Views(new[] { ViewerLook.MostView, 92, 95, 28, 93 }, size.x, size.y, ViewerLook.Length(time.Item1, time.Item2, size.y).Right)[0].Width >= (time.Item1 < 100 ? ViewerLook.MostView + 30 : 160)), "the longest name has all its room but in a hole of many hours");
            }
        }

        private static void Tips()
        {
            foreach (float middle in new[] { 5f, 88, 960, 1900 })
            {
                Place tip = ViewerLook.Tip(120, 30, middle, false, ViewerLook.TipOverBar(1080), 1920);
                Check(tip.X >= 24 && tip.Right <= 1896 && tip.Bottom == 984 && (middle < 150 || middle > 1800 || Near(tip.X + tip.Width / 2, middle, .01)), $"the words for {middle} are above it, and on the screen: {Say(tip)}");
                Check(!Overlap(ViewerLook.TipWords(120), ViewerLook.TipKey(30, tip)) && IsIn(ViewerLook.TipKey(30, tip), new Place(0, 0, tip.Width, tip.Height)), "with the key beside them");
            }
            Check(ViewerLook.Tip(120, 0, 960, false, 0, 1920).Width == 138, "or without one");
            Check(ViewerLook.Tip(120, 0, 420, true, 0, 1920).X == 420, "or beside what they are for");
            Check(ViewerLook.TipUnderCard == 88, "a whole name is under its card");
        }

        private static void DisplayMovesAway()
        {
            foreach ((float width, float height) in Screens)
            {
                Vector2 panels = ViewerLook.Size(width, height);
                foreach (float units in new[] { 1080f, 1440 })
                {
                    // The display's own units: so many to its height.
                    var display = new Vector2(units * width / height, units);
                    foreach ((string what, Vector2 wanted) in new[] { ("meter", new Vector2(478, panels.y - 388)), ("wind", new Vector2(panels.x - 24, 56)) })
                    {
                        Vector2 own = new Vector2(520, 720) * units / 1080, by = ViewerLook.Shift(own, what == "meter" ? ViewerLook.MeterMiddle(panels) : ViewerLook.Wind(panels, 56), display);
                        Vector2 there = (own + by) * (panels.y / units);
                        Check(Near(there.x, wanted.x, .1) && Near(there.y, wanted.y, .1), $"the {what} goes to its place on {width} x {height}, {units}: {there}");
                    }
                }
            }
            Vector2 meter = ViewerLook.MeterMiddle(new Vector2(1920, 1080));
            Check(meter == new Vector2(478, 692) && meter.x - 35 > ViewerLook.HideTab(ViewerLook.Events(0, 1080)).Right, "the place of the picture, clear of the list and its tab");
            Vector2 zero = ViewerLook.Shift(new Vector2(float.NaN, 585), meter, new Vector2(1920, 1080));
            Check(zero.x == 0 && Near(zero.y, 107, .01) && ViewerLook.Shift(new Vector2(5, 5), meter, Vector2.zero) == Vector2.zero, "with nothing to go by they stay");
        }

        /// <summary>A name that a panel would cover isn't drawn, as its letters would be seen among those on the panel.</summary>
        private static void NamesBehindPanels()
        {
            var room = new PanelRoom();
            Place name = new Place(500, 300, 80, 30);
            Check(!room.IsTaken && !room.Covers(name), "without panels all of them are drawn");
            room.Take(4 / 3f, true);
            room.Set(0, new Place(24, 98, 380, 500));
            room.Set(3, new Place(1600, 16, 296, 34));
            Check(room.IsTaken && room.Covers(name) && room.Covers(new Place(100, 200, 50, 20)) && room.Covers(new Place(2200, 40, 50, 20)), "one that is behind a panel, or half of it, isn't: the screen has more pixels than the panels have units");
            Check(!room.Covers(new Place(540, 300, 80, 30)) && !room.Covers(new Place(400, 100, 80, 29)) && !room.Covers(new Place(2300, 90, 50, 20)), "one beside them is");
            Check(room.Covers(new Place(538, 300, 80, 30)), "and one that touches one isn't");
            room.Set(0, default);
            Check(!room.Covers(name), "a panel that goes covers nothing");
            room.Set(5, new Place(0, 0, 1920, 1080));
            room.Leave();
            Check(!room.IsTaken && !room.Covers(name), "nor do all of them when they are put away");
            room.Take(1, true);
            Check(!room.Covers(name), "and they begin anew");
            room.Set(99, name);
            room.Take(4 / 3f, false);
            room.Set(6, new Place(1700, 16, 204, 34));
            Check(!room.IsTaken && room.CanCover && room.Covers(new Place(2300, 30, 80, 30)) && !room.Covers(name), "what stands without the panels covers a name as well, though nothing makes room for it");
            room.Leave();
            Check(!room.CanCover && !room.Covers(new Place(2300, 30, 80, 30)), "until it goes");
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                room.Covers(name);
            Check(GC.GetAllocatedBytesForCurrentThread() == before, "asking makes no garbage");

            // One that has no place would be ignored, and names drawn behind it.
            int panels = typeof(ViewerPanel).Assembly.GetTypes().Count(type => type.IsSubclassOf(typeof(ViewerPanel)) && !type.IsAbstract), kept = 0;
            for (int i = 0; i < panels; i++)
            {
                room.Take(1, true);
                room.Set(i, name);
                kept += room.Covers(name) ? 1 : 0;
                room.Leave();
            }
            Check(panels >= 10 && kept == panels, $"there is a place for each of the viewer's panels: {kept} of {panels}");
        }

        // ---- texts ----

        private static void ShortenedTexts()
        {
            // Every letter is 10 wide, and a dot 4.
            float Wide(string text) => text.Sum(letter => letter == '.' ? 4 : 10);
            string To(string text, float room) => Shortened.To(text, room, Wide);
            Check(To("Mossy", 50) == "Mossy" && To("", 0) == "" && To("Mossy", 49) == "Mos..." && To("Mossy", 42) == "Mos...", "a text that fits stays, and else as much of it as fits with the dots");
            Check(To("The Sand Wizard", 72) == "The Sa..." && To("The Sand Wizard", 53) == "The...", "with no space before them");
            Check(To("Mossy", 5) == "...", "however little room there is");
            Check(To("ab\ud83d\ude00cd", 45) == "ab..." && To("ab\ud83d\ude00cd", 52) == "ab\ud83d\ude00...", "a letter of two characters is there or not, but never half");
            int asked = 0;
            Shortened.To(new string('x', 64), 300, text => { asked++; return Wide(text); });
            Check(asked <= 8, "it doesn't measure much: " + asked);
        }

        private static void PartsOfEvents()
        {
            string Of(EventKind kind, InfoFeedIconType icon, int actor = Mossy, int target = Henlo) =>
                EventWords.Parts(new MatchEvent { Kind = kind, Actor = actor, Target = target, Icon = (int)icon }, Name, out string a, out string b, out string with, out string way) ? $"{a} > {b}, {with}: {way}" : null;
            Check(Of(EventKind.Knockout, InfoFeedIconType.Landmine) == "Mossy > Henlo, Landmine: Knocked out with a landmine", "a knockout: " + Of(EventKind.Knockout, InfoFeedIconType.Landmine));
            Check(Of(EventKind.ItemHit, InfoFeedIconType.OrbitalLaserPeriphery) == "Mossy > Henlo, Orbital laser: Hit with the edge of an orbital laser", "a hit: " + Of(EventKind.ItemHit, InfoFeedIconType.OrbitalLaserPeriphery));
            Check(Of(EventKind.Elimination, InfoFeedIconType.FellIntoWater) == "Mossy > Henlo, Water: Eliminated in the water", "an elimination: " + Of(EventKind.Elimination, InfoFeedIconType.FellIntoWater));
            Check(Of(EventKind.Knockout, InfoFeedIconType.SwingHit) == "Mossy > Henlo, Swing: Knocked out with a golf club", "a swing");
            Check(Of(EventKind.Knockout, InfoFeedIconType.Rocket, 99) == "Someone > Henlo, Rocket: Knocked out with a rocket", "by somebody whose name isn't known");
            Check(Of(EventKind.SelfKnockout, InfoFeedIconType.Landmine) == null && Of(EventKind.Domination, InfoFeedIconType.Rocket) == null && Of(EventKind.Finished, 0) == null && Of(EventKind.Deflection, InfoFeedIconType.RocketLauncherBallDeflection) == null, "all others keep their words");
            Check(Of(EventKind.Knockout, (InfoFeedIconType)9999) == null && Of(EventKind.Knockout, InfoFeedIconType.Rocket, 0) == null && Of(EventKind.Knockout, InfoFeedIconType.Rocket, Mossy, 0) == null, "and so does one that lacks a part");
            foreach (InfoFeedIconType icon in Enum.GetValues(typeof(InfoFeedIconType)))
                if (EventWords.Parts(new MatchEvent { Kind = EventKind.Knockout, Actor = Mossy, Target = Henlo, Icon = (int)icon }, Name, out _, out _, out string with, out string way))
                    Check(with.Length <= 14 && char.IsUpper(with[0]) && way.StartsWith("Knocked out ") && EventWords.For(new MatchEvent { Kind = EventKind.Knockout, Actor = Mossy, Target = Henlo, Icon = (int)icon }, Name) == "Mossy knocked out Henlo" + way.Substring(11), $"{icon} is short and says the same as its sentence: {with}, {way}");
        }
    }
}
