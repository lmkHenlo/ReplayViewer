using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>The main menu's column with more buttons, and the replay list: what it shows, where and what it says.</summary>
    internal static partial class Tests
    {
        /// <summary>The game's own column, build 1.5.1-868.</summary>
        internal static MenuColumn GameColumn() => new MenuColumn(new[] { 700f, 592, 508, 462, 508, 592 }.Select((w, i) => new Slot(461.08f + i * 98, w)).ToArray(), 92, 6);

        private static void MenuColumnTests()
        {
            MenuColumn game = GameColumn();
            foreach (int count in new[] { 7, 8, 9, 12 })
            {
                MenuColumn more = game.With(count);
                Slot first = more.Slots[0], last = more.Slots[count - 1];
                Check(more.Slots.Count == count && first.Equals(game.Slots[0]) && Close(last.Y, game.Slots[5].Y, .01) && Close(last.Width, 592, .01), $"{count} buttons: first and last stay where they were");
                float pitch = more.Height + more.Gap;
                Check(Enumerable.Range(1, count - 1).All(i => Close(more.Slots[i].Y - more.Slots[i - 1].Y, pitch, .01)), $"{count} buttons: evenly spaced, and none covers another");
                Check(more.Slots.All(s => OffTheCurve(s, game) < .01), $"{count} buttons: the curve is kept");
                Check(more.Gap > 0 && Close(more.Height / more.Gap, 92 / 6f, .01) && Close(more.SizeNextTo(game), more.Height / 92, 1e-5), $"{count} buttons: heights and gaps shrink alike");

                // What the game's layout makes of it: the logo, a spacer, and the buttons, in the middle of what the padding leaves.
                Slot[] laid = Laid(game, more, 1080), before = Laid(game, game, 1080);
                Check(Close(before[0].Y, 461.08, .01) && laid.Zip(more.Slots, (a, b) => Close(a.Y, b.Y, .3)).All(x => x), $"{count} buttons: the game's layout puts them there: {laid[0].Y} to {laid[count - 1].Y}");
                Check(Close(Laid(game, more, 1200)[0].Y, Laid(game, game, 1200)[0].Y, .3), $"{count} buttons: on a higher screen as well");
            }
            RoomAbove(game);
            Check(Close(game.With(7).Height + game.With(7).Gap, 490 / 6f, .01), "seven are 82 apart");
            Check(game.With(6).Slots.SequenceEqual(game.Slots) && game.With(6).Height == 92 && game.With(6).Gap == 6, "with its own number it is the game's");
            Check(game.With(5).Slots.SequenceEqual(game.Slots.Take(5)) && game.With(5).Height == 92, "fewer aren't blown up");
            MenuColumn two = new MenuColumn(new[] { new Slot(100, 300) }, 92, 6).With(2);
            Check(two.Slots.Count == 2 && two.Slots[1].Equals(new Slot(198, 300)) && two.Height == 92, "works with a single button: the next goes below it");
            Check(new MenuColumn(new Slot[0], 92, 6).With(1).Slots.Count == 1, "and with none");
        }

        /// <summary>Another mod has made the logo smaller, so there is more room above the first button.</summary>
        private static void RoomAbove(MenuColumn game)
        {
            const float room = 380.16f - 340;
            foreach ((int count, float pitch) in new[] { (7, (490 + room) / 6), (8, (490 + room) / 7) })
            {
                MenuColumn more = game.With(count, room);
                Slot first = more.Slots[0], last = more.Slots[count - 1];
                Check(Close(first.Y, 461.08 - room, .01) && Close(last.Y, 951.08, .01) && Close(last.Width, 592, .01), $"{count} buttons under a smaller logo: they begin higher up, and the last stays");
                Check(Close(more.Height + more.Gap, pitch, .01) && more.Height <= 92 && Enumerable.Range(1, count - 1).All(i => Close(more.Slots[i].Y - more.Slots[i - 1].Y, pitch, .01)), $"{count} buttons under a smaller logo: evenly spaced");
                Check(Close(first.Width, 700 + room * 108 / 98, .01) && more.Slots.All(s => s.Y < game.Slots[0].Y || OffTheCurve(s, game) < .01), $"{count} buttons under a smaller logo: the curve goes on");
                foreach (float screen in new[] { 1080f, 1200 })
                {
                    Slot[] laid = Laid(game, more, screen, room), before = Laid(game, game, screen);
                    float moved = before[0].Y - game.Slots[0].Y;
                    Check(laid.Zip(more.Slots, (a, b) => Close(a.Y, b.Y + moved, .3)).All(x => x), $"{count} buttons under a smaller logo: the game's layout puts them there on {screen}: {laid[0].Y} to {laid[count - 1].Y}");
                }
            }
            MenuColumn six = game.With(6, room);
            Check(six.Height == 92 && six.Slots.SequenceEqual(game.Slots) && Close(Laid(game, six, 1080, room)[0].Y, 461.08, .3), "the game's own number of buttons isn't blown up for it");
            MenuColumn seven = game.With(7, 150);
            Check(seven.Height == 92 && Close(seven.Slots[0].Y, 951.08 - 6 * 98, .01) && Close(Laid(game, seven, 1080, 150)[6].Y, 951.08, .3), "nor are more of them, when there is room for all");
            MenuColumn tight = game.With(7, -40);
            Check(Close(tight.Slots[0].Y, 501.08, .01) && Close(Laid(game, tight, 1080, -40)[0].Y, 501.08, .3), "a bigger logo pushes them down");
            Check(Close(Laid(game, game.With(5), 1080)[0].Y, 461.08, .3), "fewer stay at the top");
        }

        private static bool Close(double a, double b, double by) => Math.Abs(a - b) <= by;

        private static double OffTheCurve(Slot s, MenuColumn game)
        {
            float at = Math.Min(Math.Max((s.Y - game.Slots[0].Y) / 98, 0), 4.9999f);
            float a = game.Slots[(int)at].Width, b = game.Slots[(int)at + 1].Width;
            return Math.Abs(s.Width - (a + (b - a) * (at - (int)at)));
        }

        /// <summary>The menu's VerticalLayoutGroup: 75 free at the bottom, a logo of 380.16, a spacer of 15, all in the middle.</summary>
        private static Slot[] Laid(MenuColumn game, MenuColumn now, float screen, float room = 0)
        {
            float spacer = 15 + now.MoreAbove(game, 2, room), padding = 75 + (float)Math.Round(now.MoreBelow(game)), count = now.Slots.Count;
            float logo = 380.16f - room, all = logo + now.Gap + spacer + now.Gap + count * now.Height + (count - 1) * now.Gap;
            float top = (screen - padding - all) / 2 + logo + now.Gap + spacer + now.Gap;
            return now.Slots.Select((s, i) => new Slot(top + now.Height / 2 + i * (now.Height + now.Gap), s.Width)).ToArray();
        }

        private static void ReplayListTests()
        {
            Listing();
            Selecting();
            Scrolling();
            LongLists();
            Rows();
            ListPlaces();
            EveryReasonShowsWhole();
            Binder();
            Squares();
            Contrast();
            OnePressOneStep();
            WorkOffTheGamesThread();
        }

        private static ReplayEntry Listed(string name, int day, bool pinned = false, bool host = true) =>
            new ReplayEntry { Path = "/replays/" + name + ".sbgreplay", Info = new ReplayInfo { StartedUtc = Day(day), Pinned = pinned, WasHost = host, Course = name } };

        private static ReplayEntry Unreadable(string name) => new ReplayEntry { Path = "/replays/" + name + ".sbgreplay", Problem = ReplayFormatException.Damaged, WrittenUtc = Day(3) };

        private static ReplayList ListOf(params ReplayEntry[] all)
        {
            var list = new ReplayList { Room = 800 };
            list.Fill(all.ToList());
            return list;
        }

        private static string Shown(ReplayList list) => string.Join(", ", list.Lines.Select(l => l.Heading ?? l.Entry.Name.Replace(".sbgreplay", "")));

        private static string SelectedIn(ReplayList list) => list.Selected?.Name.Replace(".sbgreplay", "");

        private static void Listing()
        {
            ReplayList list = ListOf(Unreadable("x"), Listed("a", 1), Listed("b", 2, host: false), Listed("c", 3, pinned: true), Listed("d", 4));
            Check(Shown(list) == "Pinned (1), c, Recent (3), d, b, a, Can't be read (1), x", "pinned first, then the newest, then what can't be read: " + Shown(list));
            Check(Close(list.Lines[1].Y - list.Lines[0].Y, ListLook.HeadingHeight, .01) && Close(list.Lines[2].Y - list.Lines[1].Y, 124.5, .01) && Close(list.Lines[4].Y - list.Lines[3].Y, 124.5, .01), "each line has its place");
            Check(Close(list.Height, list.Lines[7].Y + ListLook.RowHeight + ListLook.Edge, .01), "and all together a height");
            list.Show(ListFilter.Hosted);
            Check(Shown(list) == "Pinned (1), c, Recent (2), d, a", "only what you hosted: " + Shown(list));
            list.Show(ListFilter.Joined);
            Check(Shown(list) == "Recent (1), b" && SelectedIn(list) == "b", "only what you joined");
            Check(ListOf().Empty == ReplayList.NoReplays && ListOf().Selected == null && ListOf().Height == 0 && list.Empty == null, "an empty list says so");
            ReplayList hosted = ListOf(Listed("a", 1), Unreadable("x"));
            hosted.Show(ListFilter.Joined);
            Check(hosted.Empty == ReplayList.NoneJoined && hosted.Selected == null, "so does an empty filter");
            hosted.Show(ListFilter.All);
            Check(hosted.Empty == null && SelectedIn(hosted) == "a", "and back");
            ReplayList joined = ListOf(Listed("a", 1, host: false));
            joined.Show(ListFilter.Hosted);
            Check(joined.Empty == ReplayList.NoneHosted, "for both of them");
            joined.Show(ListFilter.All);
            joined.CantBeRead();
            Check(Shown(joined) == "Recent (1), a" && SelectedIn(joined) == "a", "what is shown stays when the folder can't be read");
            var unread = new ReplayList { Room = 800 };
            unread.CantBeRead();
            Check(unread.Empty == null, "and nobody is told that there are no replays");
            unread.Fill(new List<ReplayEntry>());
            Check(unread.Empty == ReplayList.NoReplays, "until it is known");
        }

        private static void Selecting()
        {
            ReplayEntry a = Listed("a", 1), b = Listed("b", 2), c = Listed("c", 3), d = Listed("d", 4), p = Listed("p", 0, pinned: true);
            ReplayList list = ListOf(a, b, c, d, p, Unreadable("x"));
            Check(SelectedIn(list) == "d", "the newest is selected at first, not the first");
            Check(SelectedIn(ListOf(Unreadable("x"), Unreadable("y"))) == "x", "or one that can't be read when there is nothing else");
            list.Select(b);
            list.Fill(new List<ReplayEntry> { Listed("a", 1), Listed("b", 2), Listed("c", 3), Listed("e", 5) });
            Check(SelectedIn(list) == "b", "the same one stays selected when the folder was read again");
            Check(!list.Has(b) && list.Has(list.Selected), "though it is another entry");

            list = ListOf(a, b, c, d, p);
            list.Select(c);
            list.Remove(c);
            Check(SelectedIn(list) == "b", "after deleting one, the one after it is selected");
            list.Select(a);
            list.Remove(a);
            Check(SelectedIn(list) == "b", "after the last one, the one before it");
            list.Select(p);
            list.Remove(p);
            Check(SelectedIn(list) == "d", "after the only pinned one, the first below");
            list.Remove(d);
            list.Remove(b);
            Check(list.Selected == null && list.Empty == ReplayList.NoReplays, "until there are none");

            list = ListOf(a, b, c, d);
            list.SelectIfThere(c.Path);
            Check(SelectedIn(list) == "c", "one can be selected by its path");
            list.SelectIfThere(p.Path);
            Check(SelectedIn(list) == "c", "but not one that isn't shown");
            list.Select(b);
            b.Info.Pinned = true;
            list.Changed();
            Check(Shown(list) == "Pinned (1), b, Recent (3), d, c, a" && SelectedIn(list) == "b", "a pin moves the row up and keeps it selected");
            b.Info.Pinned = false;
            list.Changed();
            Check(Shown(list) == "Recent (4), d, c, b, a" && SelectedIn(list) == "b", "and down again");
            b.Info.WasHost = false;
            list.Show(ListFilter.Hosted);
            Check(SelectedIn(list) == "d", "what a filter hides isn't selected");
        }

        private static void Scrolling()
        {
            ReplayEntry[] many = Enumerable.Range(1, 30).Select(i => Listed("r" + i, i, pinned: i <= 3)).ToArray();
            ReplayList list = ListOf(many);
            Check(list.Scroll == 0 && Close(list.MostScroll, list.Height - 800, .01), "it begins at the top");
            list.ScrollTo(1e9f);
            Check(list.Scroll == list.MostScroll, "and ends at the end");
            list.ScrollTo(-5);
            list.ScrollTo(float.NaN);
            Check(list.Scroll == 0, "never beyond");
            Check(list.Seen().From == 0 && list.Lines[list.Seen().To - 2].Y < 800, "what is seen begins with the first line");

            list.Select(many[0]);
            list.Reveal();
            Check(list.Scroll == 0, "a row that is seen isn't scrolled to");
            list.Select(many[14]);
            list.Reveal();
            ListLine row = list.Lines[list.SelectedLine];
            Check(Close(list.Scroll + 800, row.Y + ListLook.RowHeight + ListLook.Edge, .01), "one further down comes in at the bottom");
            list.ScrollTo(list.MostScroll);
            list.Reveal();
            Check(Close(list.Scroll, row.Y - ListLook.Edge, .01), "one further up at the top");
            list.Select(many[29]);
            list.Reveal();
            Check(Close(list.Scroll, list.Lines[list.SelectedLine - 1].Y - ListLook.Edge, .01), "with the heading right above it");

            list.ScrollTo(0);
            Check(!list.Step(1), "it stands still by itself");
            list.Roll(300);
            bool forward = true;
            for (int i = 0; i < 5; i++)
            {
                float before = list.Scroll;
                forward &= list.Step(1 / 60f) && list.Scroll > before && list.Scroll < 300;
            }
            list.Roll(200);
            for (int i = 0; i < 200; i++)
                list.Step(1 / 60f);
            Check(forward && list.Scroll == 500 && !list.Step(1), "the wheel rolls it softly, and turns add up: " + list.Scroll);
            list.Roll(-1e9f);
            list.Step(100);
            Check(list.Scroll == 0, "never beyond");
            list.Roll(500);
            list.ScrollTo(20);
            Check(!list.Step(1) && list.Scroll == 20, "dragging the bar stops that");

            many[4].Info.Pinned = true;
            list.Select(many[4]);
            list.ScrollTo(list.MostScroll);
            list.Changed();
            list.Reveal();
            Check(list.Lines[list.SelectedLine].Y >= list.Scroll && SelectedIn(list) == "r5" && list.Scroll < 700, "a pinned row is followed to the top");
            list.ScrollTo(list.MostScroll);
            list.Fill(many.Take(4).ToList());
            Check(list.Scroll <= list.MostScroll, "a list that got shorter is never scrolled beyond its end");
            list.Room = 5000;
            Check(list.Scroll == 0 && list.MostScroll == 0, "nor one that is seen whole");
        }

        private static void LongLists()
        {
            ReplayList list = ListOf(Enumerable.Range(0, 2000).Select(i => Listed("r" + i, i % 300, pinned: i % 7 == 0)).ToArray());
            foreach (float room in new[] { 853f, 973, 1500 })
            {
                list.Room = room;
                int most = 0;
                bool all = true;
                for (float at = 0; at <= list.MostScroll; at += 37.3f)
                {
                    list.ScrollTo(at);
                    (int from, int to) = list.Seen();
                    most = Math.Max(most, to - from);
                    all &= (from == 0 || list.Lines[from].Y + list.Lines[from].Height <= at) && (to == list.Lines.Count || list.Lines[to - 1].Y >= at + room);
                }
                Check(all && most <= ReplayList.MostSeen(room), $"of 2,000 only what is seen is shown, and one more on each side: {most} of at most {ReplayList.MostSeen(room)}");
            }
        }

        private static void Rows()
        {
            DateTime now = Day(20);
            ReplayEntry e = Listed("Coast", 17);
            ReplayInfo i = e.Info;
            i.GameVersion = "SBG 1.5.1-868-steam";
            i.CourseHoles = 2;
            i.PlayerCount = 4;
            i.Seconds = 1684;
            i.Result = "2nd";
            i.Note = "Mossy got me";
            i.Holes = new List<HoleSummary> { new HoleSummary { Guid = "gone" }, new HoleSummary { Guid = "here" } };
            RowLook Look(string version = "SBG 1.5.1-868-steam") => RowLook.Of(e, now, version, id => id == "here");
            RowLook row = Look();
            Check(row.Name == "Coast" && row.Under == "2 holes, 4 players" && row.Note == "Mossy got me" && row.Tag == "" && row.Length == "28:04" && row.Result == "2nd" && row.Date == RowText.Date(i.StartedUtc, now), "a row says what the replay is");
            Check(row.CanWatch && row.Hole == "here" && row.IsWhole && row.Problem == null, "with the picture of the first hole that the game has");
            Check(Look("SBG 1.6.0-900").Tag.StartsWith("Older game version"), "the tag of an older one");
            i.Partial = true;
            Check(!Look().IsWhole && Look().Tag == "Partial" && Look().CanWatch, "a partial one has a result that stands back");
            row = RowLook.Of(e, now, "", _ => false);
            Check(!row.CanWatch && !row.IsWhole && row.Tag == RowLook.NotPlayable && row.Hole == null && row.Note == "Mossy got me", "without any of its holes it can't be watched, and says why");
            i.Holes.Clear();
            Check(!Look().CanWatch && Look().Tag == RowLook.NoHoles, "nor without holes");
            i.Course = " ";
            i.Result = i.Note = null;
            i.Holes.Add(new HoleSummary { Guid = null });
            Check(Look().Name == "Unknown course" && Look().Note == "" && Look().Result == "" && !Look().CanWatch, "what isn't there doesn't matter");
            row = RowLook.Of(Unreadable("odd"), now, "", _ => true);
            Check(row.Name == "odd.sbgreplay" && row.Problem == ReplayFormatException.Damaged && row.Date == RowText.Date(Day(3), now) && !row.CanWatch && row.Deleting == "odd.sbgreplay", "one that can't be read has the file's name and date, and the reason");
            Check(RowLook.Of(Listed("Forest", 19), now, "", _ => true).Deleting == "Forest, " + RowText.Date(Day(19), now), "what is asked before deleting");
            Check(RowText.Length(0) == "0:00" && RowText.Length(1880) == "31:20" && RowText.Length(3723) == "1:02:03" && RowText.Length(-5) == "0:00" && RowText.Length(int.MaxValue).StartsWith("596523:"), "lengths");
        }

        /// <summary>The places against the approved picture, and on screens of other shapes.</summary>
        private static void ListPlaces()
        {
            Place panel = ListLook.Panel(1920, 1080);
            Check(panel.X == 450 && panel.Y == 42 && panel.Width == 1428 && panel.Height == 873, "the panel is where the picture has it");
            ReplayList list = ListOf(Listed("f", 1, pinned: true), Listed("c", 5), Listed("d", 4));
            Place view = ListLook.View(panel);
            float left = panel.X + view.X;
            float[] rows = list.Lines.Where(l => l.Entry != null).Select(l => panel.Y + view.Y + l.Y).ToArray();
            Check(Close(rows[0], 124.5, 1) && Close(rows[1], 305, 1) && Close(rows[2], 429.5, 1), "and so are the rows: " + string.Join(", ", rows));
            Place row = ListLook.Row(0, view.Width), heading = ListLook.Heading(0, view.Width);
            Check(Close(left + row.X, 524, .1) && Close(left + row.Right, 1854, .1) && Close(left + heading.X, 530, .1) && Close(left + heading.Right, 1854, .1), "from edge to edge");
            Place pill = ListLook.Pill(row.Width), date = ListLook.Date(row.Width);
            Check(Close(524 + pill.X, 1675.5, .1) && Close(524 + date.Right, 1654.5, .1) && Close(524 + ListLook.Note(row.Width, 0).X, 1038.5, .1) && Close(ListLook.Note(row.Width, 0).Width, 395, .1) && Close(524 + ListLook.Name.X, 744.5, .1), "with what is in them");

            Check(new[] { 174, 268.5, 363 }.Select((y, i) => Close(ListLook.Filter((ListFilter)i, false).Y, y, .01)).All(x => x), "the filters are under the title");
            Check(ListLook.Tag(row.Width, 376, false).Width == 400 && ListLook.Tag(row.Width, 5000, false).Right < date.X, "the longest tag has room for its text and stays off the date");

            foreach ((float width, float height) in new[] { (1920f, 1080f), (1920f, 1200f), (2520f, 1080f), (3840f, 1080f), (1920f, 1440f) })
            {
                string on = $"{width} x {height}: ";
                panel = ListLook.Panel(width, height);
                Place[] buttons = Enum.GetValues(typeof(ListButton)).Cast<ListButton>().Select(b => ListLook.Button(b, width, height)).ToArray();
                Check(buttons.All(b => b.Y > panel.Bottom && b.Bottom < height && b.X >= panel.X && b.Right <= panel.Right + .1f) && Enumerable.Range(1, 5).All(b => buttons[b].X > buttons[b - 1].Right), on + "the buttons are under the panel, next to each other");
                Place line = ListLook.Line(9000, width, height);
                Check(line.Y >= buttons[0].Bottom && line.Bottom <= height && line.X == panel.X && Close(line.Right, panel.Right, .1) && ListLook.Line(100, width, height).Width == 124, on + "the line is below them");
                view = ListLook.View(panel);
                row = ListLook.Row(0, view.Width);
                Place note = ListLook.Note(row.Width, 1), tag = ListLook.Tag(row.Width, 5000, true), length = ListLook.Length(row.Width);
                Check(ListLook.Name.Right <= note.X && note.Right <= ListLook.Date(row.Width).X && tag.Right <= length.X && length.Right < ListLook.Pill(row.Width).X && ListLook.Pill(row.Width).Right < row.Width, on + "nothing in a row covers another");
                Check(note.Bottom <= tag.Y && tag.Bottom < ListLook.RowHeight, on + "a tag fits under a note");
                Check(ListLook.Track(view).X > view.X + row.Right - 1, on + "the bar is beside the rows");
                Check(ListLook.Filter(ListFilter.Joined, true).Right < panel.X + ListLook.Ring(0, panel).X && ListLook.Title.Bottom < ListLook.Filter(ListFilter.All, true).Y, on + "the left side stays clear of it");
            }
            // The game's text needs so much height for a line; with less it shows nothing at all.
            void Fits(TextLook look, Place place, string what) => Check(place.Height >= look.Size * (look.Font == Lettering.Heading ? 1.26f : 1.2f), "there is room for " + what);
            row = ListLook.Row(0, 1366);
            Fits(ListLook.TitleText, ListLook.Title, "the title");
            Fits(ListLook.FilterText, ListLook.Filter(ListFilter.All, true), "the filters");
            Fits(ListLook.HeadingText, ListLook.Heading(0, 1366), "headings");
            Fits(ListLook.NameText, ListLook.Name, "names");
            Fits(ListLook.UnderText, ListLook.Under, "what is under them");
            Fits(ListLook.FileNameText, ListLook.FileName(row.Width), "file names");
            Fits(ListLook.ProblemText, ListLook.Problem(row.Width), "problems");
            Fits(ListLook.NoteText, ListLook.Note(row.Width, 1), "notes");
            Fits(ListLook.NoteText, ListLook.Field(row.Width).Inside(ListLook.FieldBorder), "typing them");
            Fits(ListLook.TagText, ListLook.Tag(row.Width, 10, true), "tags");
            Fits(ListLook.DateText, ListLook.Date(row.Width), "dates");
            Fits(ListLook.LengthText, ListLook.Length(row.Width), "lengths");
            Fits(ListLook.PillText, ListLook.Pill(row.Width).Inside(6), "results");
            Fits(ListLook.ButtonText, ListLook.Button(ListButton.Pin, 1920, 1080), "the buttons");
            Fits(ListLook.LineText, ListLook.Line(100, 1920, 1080), "the line at the bottom");
            Check(ListLook.Tag(1330, 100, false).Width == 124 && Close(ListLook.Tag(1330, 100, false).Y, 41.5, .01), "a tag is as wide as its text");
            Check(Close(ListLook.Picture(16 / 9f).Width, 195, .01) && ListLook.Picture(16 / 9f).Height > 102 && ListLook.Picture(16 / 9f).Y < 0 && ListLook.Picture(4).Height == 102 && ListLook.Picture(0).Height == 102, "pictures fill their tile");
            Check(ListLook.Handle(800, 700) == 1 && ListLook.Handle(800, 1600) == .5f && ListLook.Handle(800, 250000) == .08f, "the bar's handle stays big enough to grab");
        }

        /// <summary>A replay that isn't whole says why, and all of it.</summary>
        private static void EveryReasonShowsWhole()
        {
            // The game's letters are 7.9 to 8.6 wide on average, in texts like these.
            const float letter = 8.7f;
            float Wide(string text) => text.Length * letter;
            string[] joined = { "", "joined on hole 18" }, stopped = { "", "left on hole 18", "connection lost after hole 18", "recording stopped on hole 18" }, never = { "the game closed", "the disk was too slow", "the file couldn't be written" };
            string[] features = typeof(GameAccess).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => MatchDescription.What((string)f.GetRawConstantValue())).Where(what => what != null).OrderByDescending(what => what.Length).ToArray();
            Check(features.Length > 30, "all that can be missing: " + features.Length);
            string Without(int count) => count == 0 ? "" : "without " + InWords.Some(features.Take(count).ToArray());
            string[] reasons = joined.SelectMany(a => stopped.Concat(never).SelectMany(b => new[] { 0, 1, 2, 4, features.Length }.Select(c => string.Join(", ", new[] { a, b, Without(c) }.Where(part => part != "")))))
                .Concat(features.Select(what => "without " + what)).Where(reason => reason != "").Select(reason => "Partial: " + reason).ToArray();
            Check(reasons.Max(Wide) > 1500, "a very long one is among them");
            foreach ((float width, float height) in new[] { (1920f, 1080f), (1920f, 1200f), (2520f, 1080f), (1920f, 1440f) })
            {
                float row = ListLook.Row(0, ListLook.View(ListLook.Panel(width, height)).Width).Width;
                foreach (bool underNote in new[] { false, true })
                    foreach (string reason in reasons)
                    {
                        TagShape tag = TagShape.Of(reason, row, underNote, Wide);
                        string what = $"{width} x {height}, {(underNote ? "under a note" : "alone")}: {tag.Text}";
                        string[] lines = tag.Text.Split('\n');
                        float room = tag.Box.Width - 2 * ListLook.TagPadding + .01f;
                        bool isWhole = string.Join(" ", lines) == reason && lines.Length == tag.Lines && lines.All(line => Wide(line) * tag.Size / ListLook.TagText.Size <= room);
                        bool hasPlace = tag.Box.Height >= tag.Lines * tag.Size * 1.2f && tag.Box.Right <= ListLook.Date(row).X - 7.9f && tag.Box.Y >= (underNote ? ListLook.Note(row, tag.Lines).Bottom : 7.9f) && tag.Box.Bottom <= ListLook.RowHeight - 5.4f;
                        if (!isWhole || !hasPlace)
                            Check(false, $"{what}, {tag.Size} in {Say(tag.Box)}");
                    }
                Check(true, "every reason is whole, and in its row");
            }
            const float usual = 1330;
            foreach (bool underNote in new[] { false, true })
            {
                TagShape brief = TagShape.Of("Partial: joined on hole 5", usual, underNote, Wide), two = TagShape.Of("Partial: joined on hole 1, connection lost after hole 9", usual, underNote, Wide);
                Check(brief.Lines == 1 && Same(brief.Box, ListLook.Tag(usual, Wide(brief.Text), underNote)) && brief.Size == ListLook.TagText.Size, "a short one is as it was");
                Check(two.Text == "Partial: joined on hole 1,\nconnection lost after hole 9" && two.Size == ListLook.TagText.Size && Close(two.Box.Width, 28 * letter + 24, .01), "a longer one has two lines of about the same length, in the same letters: " + two.Text);
            }
            string older = RowText.Tag(new ReplayInfo { GameVersion = "SBG 1.5.0-850-steam" }, "SBG 1.5.1-868-steam");
            Check(TagShape.Of(older, usual, false, text => text.Length * 8.61f).Lines == 1, "what is said of an older version has one line");
            foreach (string breaks in new[] { "Partial: a\nb\r\nc", "Partial:  a b c " })
                Check(TagShape.Of(breaks, usual, false, Wide) is TagShape plain && plain.Text == "Partial: a b c" && plain.Lines == 1, "line breaks of a file's own are spaces");
            int asked = 0;
            TagShape.Of("Partial: joined on hole 1, connection lost after hole 9", usual, false, text => { asked++; return Wide(text); });
            Check(asked <= 15, "few texts are measured for it: " + asked);
            // Only a file that was made up says more, or in words without end.
            foreach (string odd in new[] { "Partial: " + new string('W', 280), string.Concat(Enumerable.Repeat("so much to say ", 40)), new string(' ', 200), "a\nb\n\n\nc" + new string('d', 60), "Partial: " + string.Concat(Enumerable.Repeat("\ud83d\ude00", 100)) })
                foreach (bool underNote in new[] { false, true })
                {
                    TagShape tag = TagShape.Of(odd, usual, underNote, Wide);
                    Check(tag.Box.Right <= ListLook.Date(usual).X && tag.Box.Bottom <= ListLook.RowHeight && tag.Box.Y >= 0 && tag.Text.Split('\n').All(line => Wide(line) * tag.Size / ListLook.TagText.Size <= tag.Box.Width - 2 * ListLook.TagPadding + .01f), "whatever a file says stays in the row: " + Say(tag.Box));
                }
        }

        /// <summary>The strip, the page and the rings of the panel.</summary>
        private static void Binder()
        {
            Place panel = ListLook.Panel(1920, 1080);
            Place[] rings = Enumerable.Range(0, ListLook.Rings(panel)).Select(i => ListLook.Ring(i, panel)).ToArray();
            Check(rings.Length == 9 && rings.Select((r, i) => Close(panel.X + r.X, 427, .1) && Close(panel.Y + r.Y, 76 + i * 96.6, .3) && r.Width == 83 && r.Height == 32).All(x => x), "nine rings, where the picture has them");
            Check(ListLook.Page(panel).X == 62 && ListLook.Page(panel).Right == panel.Width, "the page is beside the strip");
            foreach ((float height, int count) in new[] { (1200f, 10), (1440f, 13), (1097.1f, 9), (300f, 1) })
            {
                panel = ListLook.Panel(1920, height);
                rings = Enumerable.Range(0, ListLook.Rings(panel)).Select(i => ListLook.Ring(i, panel)).ToArray();
                Check(rings.Length == count, $"{height} high: {rings.Length} rings");
                if (count > 1)
                    Check(Close(rings[0].Y, panel.Height - rings.Last().Bottom, .1) && Enumerable.Range(1, count - 1).All(i => Close(rings[i].Y - rings[i - 1].Y, rings[1].Y - rings[0].Y, .1)) && Close(rings[1].Y - rings[0].Y, 96.6, 6), $"{height} high: evenly spaced, with the same above and below");
                Check(rings[0].Right < ListLook.Page(panel).X, "and none of them on the page");
            }
        }

        private static void Squares()
        {
            foreach (float height in new[] { 1080f, 1200, 1440 })
            {
                Place[] Row(ColourChoice of) => Enumerable.Range(0, ListPalette.Count).Select(i => ListLook.Square(of, i, height)).ToArray();
                Place[] list = Row(ColourChoice.List), viewer = Row(ColourChoice.Viewer);
                Check(viewer.Length == 8 && viewer.Select((s, i) => s.X == 62 + 62 * (i % 4) && s.Y == height - (i < 4 ? 172 : 110) && s.Width == 48).All(x => x) && viewer[7].Bottom == height - 62, $"{height} high: the viewer's squares are at the bottom left, in two lines of four");
                Check(list.Select((s, i) => s.X == viewer[i].X && s.Y == viewer[i].Y - 170 && s.Width == 48 && s.Height == 48).All(x => x), "and the list's above them");
                Place overList = ListLook.SquareLabel(ColourChoice.List, height), overViewer = ListLook.SquareLabel(ColourChoice.Viewer, height);
                Check(overList.X == 61 && overViewer.X == 61 && overList.Y == height - 383 && overViewer.Y == height - 213 && overList.Height == 35, "each with its name above it");
                Check(overList.Bottom <= list[0].Y - ListLook.SquareRing && overViewer.Bottom <= viewer[0].Y - ListLook.SquareRing && list[7].Bottom + ListLook.SquareRing < overViewer.Y, "which no ring touches");
                Check(list.Concat(viewer).All(s => s.Right + ListLook.SquareRing < ListLook.Sidebar(height).Width) && overList.Right < ListLook.Sidebar(height).Width && overList.Y > ListLook.Filter(ListFilter.Joined, true).Bottom + 60, "beside and below everything else there");
                Check(list[1].X - ListLook.SquareRing > list[0].Right + ListLook.SquareFocus && list[4].Y - ListLook.SquareRing > list[0].Bottom + ListLook.SquareFocus, "a ring and a frame next to each other don't touch, nor one above the other");
            }
            Check(ListLook.Dot.X == 15 && ListLook.Dot.Y == 15 && ListLook.Dot.Width == 18, "with a dot in the middle");
            Check(ListLook.SquareRing - ListLook.SquareRingWidth > ListLook.SquareFocus, "on the one in use both the ring and the frame are seen");
        }

        /// <summary>How well one colour is told from another: 1 for the same, 21 for black on white.</summary>
        private static double Contrast(Color a, Color b)
        {
            double One(float c) => c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
            double Light(Color c) => .2126 * One(c.r) + .7152 * One(c.g) + .0722 * One(c.b);
            double x = Light(a), y = Light(b);
            return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
        }

        /// <summary>What is seen of a colour that lets some of another through.</summary>
        private static Color Over(Color top, Color below) =>
            new Color(top.r * top.a + below.r * (1 - top.a), top.g * top.a + below.g * (1 - top.a), top.b * top.a + below.b * (1 - top.a), 1);

        /// <summary>
        /// Every text of the list on what is behind it, in all its looks: at least 4.5 to 1, or 3 to 1 for big letters. What can't
        /// be pressed now may be less. The pairs in <c>approved</c> were picked by eye and are below that.
        /// </summary>
        private static void Contrast()
        {
            var approved = new Dictionary<string, double>
            {
                ["Graphite: the small text in the selected row"] = 4.05, ["Graphite: the length in the selected row"] = 4.05,
                ["Cream: the small text in a row"] = 4.3, ["Cream: the length in a row"] = 4.3,
                ["Cream: the small text in the selected row"] = 4.4, ["Cream: the length in the selected row"] = 4.4,
                ["LightGray: the small text in a row"] = 4.45, ["LightGray: the length in a row"] = 4.45,
            };
            foreach (ListPreset preset in Enum.GetValues(typeof(ListPreset)))
            {
                ListPalette p = ListPalette.Of(preset);
                var found = new List<string>();
                void Reads(string what, TextLook look, Color text, Color on)
                {
                    double has = Contrast(text, on), needs = look.Size > 24 ? 3 : 4.5;
                    string name = preset + ": " + what;
                    if (has < needs)
                        found.Add(name);
                    Check(has >= (approved.TryGetValue(name, out double least) ? least : needs) && text.a == 1 && on.a == 1, $"{name} can be read: {has:0.00} to 1");
                }
                void Seen(string what, Color one, Color on, double needs = 3) => Check(Contrast(one, on) >= needs, $"{preset}: {what} can be seen: {Contrast(one, on):0.00} to 1");

                Reads("the title", ListLook.TitleText, p.Title, p.Side);
                Reads("the filter in use", ListLook.FilterText, p.FilterOnText, p.FilterOn);
                Reads("the other filters", ListLook.FilterText, p.FilterText, p.Filter);
                Reads("headings", ListLook.HeadingText, p.Heading, p.Panel);
                Reads("the text of an empty list", ListLook.EmptyText, p.Dim, p.Panel);
                Reads("the line at the bottom", ListLook.LineText, p.Text, p.Panel);
                foreach ((string row, Color on) in new[] { ("a row", p.Row), ("the selected row", p.RowSelected) })
                {
                    Reads("the name in " + row, ListLook.NameText, p.Text, on);
                    Reads("the note in " + row, ListLook.NoteText, p.Text, on);
                    Reads("the date in " + row, ListLook.DateText, p.Text, on);
                    Reads("the small text in " + row, ListLook.UnderText, p.Dim, on);
                    Reads("the length in " + row, ListLook.LengthText, p.Dim, on);
                }
                Reads("the note in a row that can't be watched", ListLook.NoteText, p.OffText, p.RowOff);
                Reads("the small text in a row that can't be watched", ListLook.UnderText, p.OffText, p.RowOff);
                Reads("the length in a row that can't be watched", ListLook.LengthText, p.OffText, p.RowOff);
                Reads("the name of a file that can't be read", ListLook.FileNameText, p.OffText, p.RowOff);
                Reads("why a file can't be read", ListLook.ProblemText, p.Problem, p.RowOff);
                Reads("tags", ListLook.TagText, p.TagText, p.Tag);
                Reads("results", ListLook.PillText, p.ResultText, p.Result);
                Reads("results that stand back", ListLook.PillText, p.PartText, p.Result);
                Reads("a note that is typed", ListLook.NoteText, p.Text, p.Field);
                Reads("what is marked in it", ListLook.NoteText, p.Text, Over(p.Marked, p.Field));
                Reads("Watch", ListLook.ButtonText, p.WatchText, p.Watch);
                Reads("the other buttons", ListLook.ButtonText, p.ButtonText, p.Button);
                // Under the mouse. The selected row doesn't change there.
                Color Hovered(Color c) => p.Lift > 1 ? new Color(c.r * p.Lift, c.g * p.Lift, c.b * p.Lift) : new Color(c.r * .93f, c.g * .93f, c.b * .93f);
                Seen("the small text in a row under the mouse", p.Dim, Hovered(p.Row), 3.7);
                Seen("the text in a row under the mouse", p.Text, Hovered(p.Row), 4.5);
                Seen("the text in a row that can't be watched, under the mouse", p.OffText, Hovered(p.RowOff), 3.9);
                Seen("Watch under the mouse", p.WatchText, Hovered(p.Watch));
                Seen("a button under the mouse", p.ButtonText, Hovered(p.Button));
                Seen("a filter under the mouse", p.FilterText, Hovered(p.Filter));
                Check(new[] { p.Row, p.RowOff, p.Watch, p.Button, p.Filter, p.FilterOn, p.ButtonOff }.All(c => Mathf.Max(c.r, Mathf.Max(c.g, c.b)) * p.Lift <= 1), $"{preset}: no box is lifted beyond white");
                Check(Contrast(p.ButtonOffText, p.ButtonOff) >= 1.5, $"{preset}: a button that does nothing now can still be made out");
                Check(approved.Keys.Where(k => k.StartsWith(preset + ":")).All(found.Contains), $"{preset}: nothing is let off that needn't be");

                Seen("the frame of the selected row on the page", p.Selected, p.Panel, 2.2);
                Check(Contrast(p.RowSelected, p.Row) > 1.01 && !p.RowSelected.Equals(p.Row), $"{preset}: and the row itself changes, too");
                Seen("a controller's frame beside the line around Watch", p.FocusInside, p.WatchLine);
                // Whatever is behind it, one half is told from that at least by the root of this.
                Seen("one half of that frame on the other", p.Focus, p.FocusInside, 9);
                Seen("the frame on a square beside it", p.SquareFocus, p.Side);
                Seen("that frame beside the thin edge that it covers", p.SquareFocus, p.SquareLine, 1.4);
                Check(!p.SquareFocus.Equals(p.SquareRing), $"{preset}: and it isn't the ring around the square in use");
                Seen("the ring around the square in use", p.SquareRing, p.Side, 2.2);
                Reads("the names over the squares", ListLook.SquareText, p.SquareLabel, p.Side);
                if (p.HasScenery)
                    Reads("the names over the squares where they are on the next wave", ListLook.SquareText, p.SquareLabel, p.Waves[1]);
                Seen("the edge of the field for a note", p.FieldLine, p.RowSelected, 2.2);
                Seen("the bar's handle on its track", p.Grip, p.Rail, 2.2);
                // Only what lets the menu's scenery through, or marks a text, can be seen through.
                Check(new[] { p.Back, p.Side, p.Panel, p.Strip, p.Row, p.RowSelected, p.RowOff, p.Field, p.Button, p.Watch, p.ButtonOff, p.Result, p.Filter, p.FilterOn, p.Tag }.All(c => c.a == 1), $"{preset}: no box can be seen through");
            }
            ListPreset[] all = Enum.GetValues(typeof(ListPreset)).Cast<ListPreset>().ToArray();
            Check(ListPalette.Count == all.Length && all.Select(ListPalette.Of).Distinct().Count() == 8 && all.Where(one => ListPalette.Of(one).HasScenery).SequenceEqual(new[] { ListPreset.Cream }), "eight looks, and only Cream shows the menu's scenery");
            Check(all.Select(one => (ListPalette.Of(one).Square, ListPalette.Of(one).Dot)).Distinct().Count() == 8, "each with a square of its own");
        }

        private static void OnePressOneStep()
        {
            var steps = new BackSteps();
            Check(steps.Take(0), "the first press goes back");
            Check(!steps.Take(0) && !steps.Take(1), "whoever notices it too, then or a frame later, doesn't");
            Check(steps.Take(10), "the next one does");
            steps.Block(20);
            Check(!steps.Take(20) && steps.Take(40), "a press for a message that is on top doesn't");
            steps.Block(50);
            Check(!steps.Take(51) && steps.Take(53), "nor when that has gone by then");
        }

        private static void WorkOffTheGamesThread()
        {
            var work = new LibraryWork();
            int mine = Thread.CurrentThread.ManagedThreadId, there = 0, back = 0;
            string order = "";
            work.Do(() => { there = Thread.CurrentThread.ManagedThreadId; Thread.Sleep(30); order += "a"; return 5; }, (n, e) => { back = Thread.CurrentThread.ManagedThreadId; order += n; });
            work.Do<int>(() => { order += "b"; throw new InvalidOperationException("odd"); }, (n, e) => order += e.Message + n);
            work.Do(() => { order += "c"; return 1; }, (n, e) => order += e == null ? "fine" : "bad");
            Check(order == "", "nobody waits for it");
            Check(work.Flush(5000) && order == "abc", "one thing after the other, and a failure stops nothing");
            Check(there != 0 && there != mine, "on another thread");
            work.Look();
            Check(order == "abc5odd0fine" && back == mine, "what came of it is handed over on this one: " + order);
            work.Look();
            Check(order.Length == 12, "once");
        }
    }
}
