using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>The options window: where things are in it, what is in its rows, and what the mouse does with them.</summary>
    internal static partial class Tests
    {
        private static void OptionsWindowTests()
        {
            WindowPlaces();
            RowPlaces();
            KeyPlaces();
            Answers();
            Handle();
            RowsOfTheViewer();
            FootOfTheRows();
            SwitchRows();
            ColourRow();
            PartsOfTheRows();
            SliderRows();
            SlidersInTheFile();
            RowsUnderTheMouse();
            PutBackTheTab();
            UnsavedChanges();
        }

        // ---- places ----

        private static void WindowPlaces()
        {
            Check(Same(OptionsLook.Window(1920, 1080), new Place(1336, 180, 560, 796)), "the window of the picture: " + Say(OptionsLook.Window(1920, 1080)));
            foreach ((float width, float height) in Screens)
            {
                string on = $" on {width} x {height}";
                Vector2 size = ViewerLook.Size(width, height);
                Place window = OptionsLook.Window(size.x, size.y), inside = new Place(0, 0, window.Width, window.Height);
                Check(Near(window.Right, size.x - 24, .01) && Near(window.Bottom, ViewerLook.Bar(size.x, size.y).Y - 16, .01) && window.Y == 180, "it is at the right, down to 16 above the bar" + on);
                Check(ViewerLook.HideTab(ViewerLook.Events(5000, size.y)).Right < window.X - 500, "far from the list of events" + on);
                Check(window.Y >= ViewerLook.Hole(new float[] { 70, 107, 48 }, size.x, size.x, new Place[3], new Place[3]).Bottom + 40, "and under the hole at its lowest" + on);
                Place said = ViewerLook.Said(5000, 32, 0, size.x, size.y);
                Check(said.Right - ViewerLook.SaidPadding / 2 <= window.X, "the words of the mod's longest line aren't behind it" + on);

                foreach (float text in new[] { 40f, 105, 160 })
                {
                    Place[] tabs = OptionsLook.Tabs(new float[] { 56, 70 });
                    const float key = 20;
                    Place reset = OptionsLook.Reset(text, key), close = OptionsLook.Close(key);
                    Check(AreApart(tabs.Append(reset).Append(OptionsLook.HeaderDivider(key)).Append(close)) && tabs.Append(reset).Append(close).All(one => IsIn(one, inside) && one.Bottom < OptionsLook.HeaderLine.Y), "in the header are both tabs, what puts back and what closes, beside each other" + on);
                    Check(IsIn(OptionsLook.CloseKey(key), close) && IsIn(OptionsLook.Cross, close) && !Overlap(OptionsLook.CloseKey(key), OptionsLook.Cross), "the key and the cross can both be clicked");
                }
                Place view = OptionsLook.View(window), rail = OptionsLook.Rail(window), foot = OptionsLook.FootWords(window);
                Check(view.Y > OptionsLook.HeaderLine.Y && Near(view.Bottom, OptionsLook.FootLine(window).Y, .01) && IsIn(foot, inside) && !Overlap(foot, view), "the rows are between the header and the foot" + on);
                Check(IsIn(rail, OptionsLook.RailArea(window)) && IsIn(OptionsLook.RailArea(window), view) && OptionsLook.RailArea(window).X >= OptionsLook.RowBox.Right, "with the bar that scrolls them at their right" + on);
            }
        }

        private static void RowPlaces()
        {
            var row = new Place(0, 0, OptionsLook.RowBox.Right, OptionsLook.RowStep);
            Check(IsIn(OptionsLook.RowBox, row) && OptionsLook.RowBox.Width == 534, "a row is lit in all of its width");
            foreach (bool isOn in new[] { false, true })
                Check(IsIn(OptionsLook.SwitchKnob(isOn), OptionsLook.SwitchBox), "the knob is in the switch");
            Check(OptionsLook.SwitchKnob(true).X - OptionsLook.SwitchBox.X == 20 && OptionsLook.SwitchKnob(false).X - OptionsLook.SwitchBox.X == 2, "at the right when it is on");
            Place[] squares = Enumerable.Range(0, ListPalette.Count).Select(OptionsLook.Square).ToArray();
            Check(AreApart(squares.Select(one => one.Inside(-OptionsLook.SquareRing))) && squares.Length == 8 && Same(squares[7], new Place(512, 5, 22, 22)) && Same(squares[0], new Place(302, 5, 22, 22)), "eight squares, with room for the line around each");
            Check(Same(OptionsLook.SliderRail, new Place(384, 14, 150, 4)) && Same(OptionsLook.SliderDone(.5f), new Place(384, 14, 75, 4)), "the slider");
            foreach (float part in new[] { 0, .3f, 1 })
            {
                Place knob = OptionsLook.SliderKnob(part);
                Check(IsIn(knob, OptionsLook.SliderArea) && Near(OptionsLook.SliderPart(knob.X + 3), part, .001), "its knob is where it is taken hold of, and is picked there: " + part);
            }
            Check(OptionsLook.SliderPart(-50) == 0 && OptionsLook.SliderPart(5000) == 1, "beyond the ends is the end");
            // "Colors" is 48 wide in the letters of the game, and the longest name of a look 69.
            Check(AreApart(new[] { new Place(OptionsLook.RowWords.X, 0, 80, OptionsLook.RowStep), OptionsLook.SquareWords, squares[0].Inside(-OptionsLook.SquareRing) }) && OptionsLook.SquareWords.Width == 90, "the name of the look has its place between the words and the squares");
            foreach ((string what, Place words, Place right) in new[] { ("switch", OptionsLook.SwitchWords, OptionsLook.SwitchBox), ("slider", OptionsLook.SliderWords, OptionsLook.SliderKnob(0)) })
                Check(AreApart(new[] { OptionsLook.RowWords, words, right }), "the words, the value and the " + what + " are beside each other");
        }

        private static void KeyPlaces()
        {
            Place first = OptionsLook.KeyBox(false), second = OptionsLook.KeyBox(true), lit = OptionsLook.RowBox;
            Check(Same(first, new Place(344, 3, 92, 26)) && Same(second, new Place(442, 3, 92, 26)) && IsIn(first, lit) && IsIn(second, lit), "the two boxes of the picture: " + Say(first) + Say(second));
            foreach (Place words in new[] { OptionsLook.RowWords, OptionsLook.InnerWords })
                Check(IsIn(words, lit) == false && AreApart(new[] { words, OptionsLook.DefaultWords, first, second }) && words.Right == OptionsLook.RowWords.Right, "beside the words and what puts the row back");
            Check(AreApart(new[] { OptionsLook.DefaultArea, first }) && OptionsLook.DefaultArea.X <= OptionsLook.DefaultWords.X && OptionsLook.DefaultArea.Right >= OptionsLook.DefaultWords.Right, "which is hit where it is seen");
            foreach (bool isSecond in new[] { false, true })
            {
                Place column = OptionsLook.Column(isSecond), box = OptionsLook.KeyBox(isSecond);
                Check(column.X == box.X && column.Width == box.Width && column.Y >= 0 && column.Bottom <= OptionsLook.HeadingStep, "each has a word over it");
            }
            var inside = new Place(0, 0, first.Width, first.Height);
            Place rests = OptionsLook.KeyWords(false), over = OptionsLook.KeyWords(true), cross = OptionsLook.KeyCross, plus = OptionsLook.KeyPlus;
            Check(new[] { rests, over, cross, plus }.All(one => IsIn(one, inside)) && Near(rests.X + rests.Width / 2, 46, .01) && Near(plus.X + plus.Width / 2, 46, .01), "in a box the key and the plus are in its middle");
            Check(Near(over.X + over.Width / 2, 39, .01) && AreApart(new[] { over, cross }) && OptionsLook.ClearFrom > over.X + over.Width / 2 && OptionsLook.ClearFrom < cross.X, "with the mouse on it the key moves over for the cross");
            Check(IsIn(OptionsLook.RowMark, lit) && OptionsLook.RowMark.Right < OptionsLook.RowWords.X, "the mark is at the row's left");
            foreach (bool isOpen in new[] { false, true })
            {
                Place arrow = OptionsLook.OpensArrow(isOpen);
                Check(AreApart(new[] { first, arrow }) && IsIn(arrow, lit) && Near(arrow.X + arrow.Width / 2, second.X + second.Width / 2, .01) && Near(arrow.Y + arrow.Height / 2, second.Y + second.Height / 2, .51), "a row that opens has an arrow in the middle of the second box's place: " + Say(arrow));
            }
            Check(PartsAreFew(), "the window has numbers for all parts of a row");
        }

        /// <summary>The window counts with 8 for each row, the row itself among them.</summary>
        private static bool PartsAreFew() => new[] { KeyRow.Key, KeyRow.Alternative, KeyRow.ClearKey, KeyRow.ClearAlternative, RowOfKeys.Default }.Distinct().Count(part => part > 0 && part < 8) == 5;

        private static void Answers()
        {
            foreach ((float width, float height) in Screens)
            {
                Vector2 size = ViewerLook.Size(width, height);
                Place window = OptionsLook.Window(size.x, size.y);
                Place[] answers = OptionsLook.Answers(window, new float[] { 76, 49 });
                Place question = OptionsLook.Question(window, answers[0]);
                Check(AreApart(answers.Append(question)) && answers.Append(question).All(one => IsIn(one, new Place(0, 0, window.Width, window.Height)) && one.Y >= OptionsLook.FootLine(window).Y), $"at the foot are the question and its answers, beside each other on {width} x {height}");
                Check(Near(answers[1].Right, 546, .01) && Near(answers[1].Width, 75, .01) && Near(answers[1].X - answers[0].Right, 8, .01) && Near(answers[0].Y, window.Height - 40, .01) && question.X == 20 && question.Width > 300, "as in the picture: " + Say(answers[0]) + Say(question));
            }
        }

        private static void Handle()
        {
            var rail = new Place(549, 54, 4, 700);
            var scroll = new Scrolling();
            scroll.Fit(500, 700);
            scroll.To(50);
            Check(!scroll.IsNeeded && scroll.By == 0 && Same(scroll.Handle(rail), rail), "what fits isn't scrolled");
            scroll.Grab(400, rail);
            Check(scroll.By == 0, "nor with the mouse");
            scroll.Fit(1400, 700);
            Check(scroll.IsNeeded && Same(scroll.Handle(rail), new Place(549, 54, 4, 350)), "with twice as much the handle is half as long, and at the top: " + Say(scroll.Handle(rail)));
            scroll.To(99999);
            Check(scroll.By == 700 && Near(scroll.Handle(rail).Bottom, rail.Bottom, .01), "at the end it is at the bottom");
            scroll.To(-5);
            Check(scroll.By == 0, "and never before the start");
            scroll.Grab(154, rail);
            Check(scroll.By == 0, "taken hold of it stays where it is");
            scroll.Drag(254, rail);
            Check(Near(scroll.By, 200, .01) && Near(scroll.Handle(rail).Y, 154, .01), "and goes along with the mouse: " + scroll.By);
            scroll.Drag(9999, rail);
            scroll.Drag(254, rail);
            Check(Near(scroll.By, 200, .01), "also back from beyond the end");
            scroll.Grab(650, rail);
            Check(Near(scroll.Handle(rail).Y + 175, 579, .01), "pressed beside it, its middle comes there as far as it can: " + Say(scroll.Handle(rail)));
            scroll.To(300);
            scroll.Fit(1400, 1200);
            Check(scroll.By == 200, "with more room it is scrolled less if it has to be");
            scroll.Fit(1_000_000, 700);
            scroll.To(float.MaxValue);
            Check(scroll.Handle(rail).Height == 24 && Near(scroll.Handle(rail).Bottom, rail.Bottom, .1), "and it never gets too small to grab");
        }

        // ---- rows ----

        /// <summary>The window's tab over new settings in a file of their own.</summary>
        private static OptionTab ViewerTab(string text = "")
        {
            _optionsFile = Sample.TempPath("cfg");
            if (text != "")
                File.WriteAllText(_optionsFile, text);
            Settings.Bind(new ConfigFile(_optionsFile, false));
            return new OptionTabs().All.Single(tab => tab.Name == "Viewer");
        }

        private static T RowOf<T>(OptionTab tab, string words) where T : OptionRow => (T)tab.Rows.Single(row => row.Words == words);

        private static void RowsOfTheViewer()
        {
            OptionTab tab = ViewerTab();
            string all = string.Join(" / ", tab.Rows.Select(row => row is HeadingRow ? row.Words.ToUpperInvariant() : row.Words));
            Check(all == "LOOK / Colors / PANELS / Player row / Event list at the start / Hole, name and par / WHILE THE PANELS ARE HIDDEN / Item slots / Progress bar / Wind / Time / IN THE MATCH / Names above players / Texts above heads / Crosshairs / Swing meter / "
                + "Screen effects / Countdown / Distance markers / Shot preview / PLAYBACK / Length of the long skip / Finer speeds / FIRST PERSON / Arms, club and body / Head movement / CAMERA / Zoom step / Zoom smoothness / Widest free camera view / Free camera speed / Free camera softness / Mouse sensitivity / Glide time", "the rows of the picture, in its order: " + all);
            Check(tab.Rows.Zip(tab.Rows.Skip(1), (a, b) => Near(b.Y - a.Y, a is HeadingRow ? 36 : 32, .001)).All(same => same) && tab.Rows[0].Y == 2 && Near(tab.Height, 7 * 36 + 27 * 32 + 12, .01), "one under the other: " + tab.Height);
            // Each row changes one setting, and none is forgotten.
            var changed = new List<string>();
            foreach (OptionRow row in tab.Rows)
            {
                string[] before = Settings.Changed().ToArray();
                row.Press(row is ColoursRow ? 2 : 1);
                if (row.IsDragged(1))
                    row.Drag(OptionsLook.SliderRail.Right);
                changed.AddRange(Settings.Changed().Except(before).Select(line => line.Split(' ')[0]));
            }
            string[] ofTheViewer = InFile(_optionsFile).Keys.Where(name => name.StartsWith("Viewer.")).OrderBy(name => name).ToArray();
            Check(changed.Count == 27 && changed.OrderBy(name => name).SequenceEqual(ofTheViewer), "every setting of the viewer has a row, and no other one has: " + string.Join(", ", ofTheViewer.Except(changed).Concat(changed.Except(ofTheViewer))));
        }

        private static void FootOfTheRows()
        {
            OptionTab tab = ViewerTab();
            foreach (OptionRow row in tab.Rows)
                Check(row is HeadingRow ? row.Foot == null : row.Foot.EndsWith(".") && row.Foot.Length < 135, $"there is something short to say of {row.Words}: {row.Foot}");
            OptionRow list = RowOf<OptionRow>(tab, "Event list at the start"), slots = RowOf<OptionRow>(tab, "Item slots"), skip = RowOf<OptionRow>(tab, "Length of the long skip");
            Check(list.Foot.Contains(" L hides or shows it") && slots.Foot.EndsWith("with N.") && skip.Foot.EndsWith("hold Shift."), "with the keys: " + list.Foot);
            Check(ReferenceEquals(list.Foot, list.Foot), "it is made once");
            Settings.EventList.Entry.Value = "F9 | L";
            Check(list.Foot.Contains(" F9 hides or shows it"), "and again when the key is another");
            Settings.EventList.Entry.Value = Settings.Panels.Entry.Value = Settings.SkipFurther.Entry.Value = "";
            Check(list.Foot.Contains("The arrow at its edge") && slots.Foot.EndsWith("hide the panels.") && skip.Foot.EndsWith("skip buttons.") && !list.Foot.Contains("{0}"), "without a key it names none");
        }

        private static void SwitchRows()
        {
            OptionTab tab = ViewerTab();
            var row = RowOf<SwitchRow>(tab, "Wind");
            Check(!row.IsOn && row.Value == "Off" && row.State == 0, "off, as the setting is");
            Check(Enumerable.Range(0, 540).All(x => row.At(x) == 1), "all of the row is the switch");
            row.Press(1);
            Check(Settings.ShowWind.Value && row.IsOn && row.Value == "On" && row.State == 1, "a click turns it on");
            Settings.ShowWind.Value = false;
            Check(!row.IsOn && row.State == 0, "and it goes along when something else changes the setting");
            var list = RowOf<SwitchRow>(tab, "Event list at the start");
            Check(list.Value == "Shown", "one says what it is about in other words");
            list.Press(1);
            Check(list.Value == "Hidden" && !Settings.StartWithEventList.Value, "both ways");
            var body = RowOf<SwitchRow>(tab, "Arms, club and body");
            Check(body.Value == "Shown" && Settings.FirstPersonBody.Value, "in first person the body is there at first");
            body.Press(1);
            Check(body.Value == "Hidden" && !Settings.FirstPersonBody.Value, "and can be hidden");
        }

        private static void ColourRow()
        {
            OptionTab tab = ViewerTab();
            var row = RowOf<ColoursRow>(tab, "Colors");
            Check(row.Chosen == 0 && row.Value == "Graphite", "Graphite at first");
            foreach ((int number, string name) in new[] { (1, "Cream"), (2, "Charcoal"), (3, "Light gray"), (4, "Peach"), (5, "Mint"), (6, "Sky"), (7, "Lava"), (0, "Graphite") })
            {
                Place square = OptionsLook.Square(number);
                int part = row.At(square.X + 1);
                Check(part == number + 1 && row.At(square.Right - 1) == part, "each square can be hit");
                row.Press(part);
                Check((int)Settings.ViewerColors.Value == number && row.Chosen == number && row.Value == name && row.State == number, "and picks its look: " + name);
            }
            Check(row.At(298) == OptionRow.Nothing && row.At(328) == OptionRow.Nothing && Settings.ReplayListColors.Value == ListPreset.Graphite, "beside them is nothing, and the list has colors of its own");
            Settings.ViewerColors.Value = (ListPreset)17;
            Check(row.Chosen == 0 && row.Value == "Graphite", "a number that stands for none is the first");
        }

        /// <summary>The window has one number for each part of all rows, so none may have more than there is room for.</summary>
        private static void PartsOfTheRows()
        {
            Settings.Bind(new ConfigFile(Sample.TempPath("cfg"), false));
            foreach (OptionTab tab in new OptionTabs().All)
            {
                int most = tab.Rows.Max(row => Enumerable.Range(0, (int)OptionsLook.RowBox.Right).Max(x => row.At(x)));
                Check(tab.Rows.Length > 0 && most > 0 && most < OptionsLook.PartsOfRow, tab.Name + ": the window has a number for each part of its rows, of which one has " + most);
            }
        }

        /// <summary>Where on a slider's row a part of its way is.</summary>
        private static float Along(double part) => OptionsLook.SliderRail.X + (float)part * OptionsLook.SliderRail.Width;

        private static void SliderRows()
        {
            OptionTab tab = ViewerTab();
            foreach ((string words, string usual, string least, string most, int steps) in new[]
                     {
                         ("Length of the long skip", "20 s", "10 s", "60 s", 10), ("Head movement", "0%", "0%", "100%", 20), ("Zoom step", "1", "0.25", "3", 11), ("Zoom smoothness", "0 s", "0 s", "2 s", 40), ("Widest free camera view", "100°", "60°", "170°", 22),
                         ("Free camera speed", "12 m/s", "1 m/s", "100 m/s", 99), ("Free camera softness", "0.8 s", "0 s", "3 s", 30), ("Mouse sensitivity", "1", "0.1", "5", 49), ("Glide time", "0.35 s", "0 s", "2 s", 40),
                     })
            {
                var row = RowOf<SliderRow>(tab, words);
                Check(row.Value == usual && row.At(Along(0)) == 1 && row.At(Along(1)) == 1 && row.At(100) == OptionRow.Nothing && row.IsDragged(1) && !row.IsDragged(OptionRow.Nothing), $"{words} is {row.Value} at first, and its slider can be taken hold of");
                float knob = row.Along;
                Check(!row.Drag(Along(knob)) && row.Value == usual, "what it is at first is one of its steps, so a press on the knob changes nothing");
                Check(row.Drag(-500) == (least != usual) && row.Value == least && row.Along == 0, $"pulled past its start it is {row.Value}");
                Check(!row.Drag(-600), "and there is nothing before that");
                var seen = new HashSet<string>();
                bool isUp = true;
                double last = row.State;
                for (int i = 0; i <= 1500; i++)
                {
                    row.Drag(Along(i / 1500.0));
                    seen.Add(row.Value);
                    isUp &= row.State >= last;
                    last = row.State;
                }
                Check(row.Value == most && row.Along == 1 && isUp && seen.Count == steps + 1, $"up to {row.Value} in {seen.Count - 1} steps");
                // One of them is at least as wide as a pixel of the smallest screens that are common.
                Check(OptionsLook.SliderRail.Width / steps >= 1.5f, "none of which is too small to hit");
                row.PutBack();
                Check(row.Value == usual, "and back");
            }
            Check(!Settings.Changed().Any(), "all are what they were: " + string.Join(", ", Settings.Changed()));
        }

        private static void SlidersInTheFile()
        {
            OptionTab tab = ViewerTab("[Viewer]\nGlideSeconds = 0.33\nLongSkipSeconds = 500\nZoomStep = many\nLookSensitivity = 0.123\n");
            var glide = RowOf<SliderRow>(tab, "Glide time");
            Check(glide.Value == "0.33 s" && Near(glide.Along, .165, 1e-4), "what the file says can be between two steps, and stays: " + glide.Value);
            Check(RowOf<SliderRow>(tab, "Length of the long skip").Value == "60 s" && RowOf<SliderRow>(tab, "Zoom step").Value == "1" && RowOf<SliderRow>(tab, "Mouse sensitivity").Value == "0.12", "or too much, or no number");
            glide.Drag(Along(.175));
            Check(InFile(_optionsFile)["Viewer.GlideSeconds"] == "0.35", "a step is written as it is read: " + InFile(_optionsFile)["Viewer.GlideSeconds"]);
        }

        private static void RowsUnderTheMouse()
        {
            OptionTab tab = ViewerTab();
            Place view = OptionsLook.View(OptionsLook.Window(1920, 1080));
            tab.Scroll.Fit(tab.Height, view.Height);
            string At(float x, float y)
            {
                int row = tab.At(new Vector2(x, y), out int part);
                return row < 0 ? "none" : tab.Rows[row].Words + " " + part;
            }
            Check(tab.Scroll.IsNeeded && At(100, 1) == "none" && At(100, 20) == "none", "nothing above the rows, and a heading is none");
            Check(At(100, 2 + 36 + 1) == "Colors 0" && At(OptionsLook.Square(1).X + 5, 2 + 36 + 16) == "Colors 2" && At(100, 2 + 36 + 31.9f) == "Colors 0", "a row, and what is in it");
            Check(At(3, 60) == "none" && At(545, 60) == "none", "not beside it");
            tab.Scroll.To(99999);
            Check(At(100, view.Height - 11) == "Glide time 0" && At(Along(.5), view.Height - 20) == "Glide time 1" && At(100, view.Height - 5) == "none", "scrolled to the end the last one is there: " + At(100, view.Height - 11));
        }

        private static void PutBackTheTab()
        {
            OptionTab tab = ViewerTab("[General]\nRecordMatches = false\nReplaysToKeep = 50\nReplayListColors = Cream\n[Viewer]\nViewerColors = Charcoal\nShowWind = true\nLongSkipSeconds = 35\nGlideSeconds = 0\nFirstPersonBody = false\nFirstPersonHeadMovement = 40\n[Keys]\nReverse = Y\n[Advanced]\nReports = true\n");
            tab.PutBack();
            string left = string.Join(", ", Settings.Changed().OrderBy(line => line, StringComparer.Ordinal));
            Check(left == "Advanced.Reports = true, General.RecordMatches = false, General.ReplayListColors = Cream, Keys.Reverse = Y", "only this tab's settings are put back: " + left);
            Dictionary<string, string> file = InFile(_optionsFile);
            Check(file["Viewer.ViewerColors"] == "Graphite" && file["Viewer.ShowWind"] == "false" && file["Viewer.LongSkipSeconds"] == "20" && file["Viewer.FirstPersonBody"] == "true" && file["Viewer.FirstPersonHeadMovement"] == "0" && file["Keys.Reverse"] == "Y", "in the file, too");
        }

        /// <summary>A slider that is pulled changes the setting in every frame, and the file only at the end.</summary>
        private static void UnsavedChanges()
        {
            OptionTab tab = ViewerTab();
            var row = RowOf<SliderRow>(tab, "Free camera speed");
            string before = File.ReadAllText(_optionsFile);
            for (int i = 1; i <= 10; i++)
                Settings.ChangeUnsaved(() => row.Drag(Along(i / 10.0)));
            Check(Settings.FreeCameraSpeed.Value == 100 && File.ReadAllText(_optionsFile) == before, "until then the file stays as it is");
            Settings.Save();
            Check(InFile(_optionsFile)["Viewer.FreeCameraSpeed"] == "100", "then it has it");
            row.PutBack();
            Check(InFile(_optionsFile)["Viewer.FreeCameraSpeed"] == "12", "and a change of anything else is written as ever");
            File.Delete(_optionsFile);
            Directory.CreateDirectory(_optionsFile);
            Settings.Change(() => row.Drag(Along(1)));
            Check(Settings.NewProblem() != null && Settings.FreeCameraSpeed.Value == 100, "one that can't be written counts, and is told");
        }
    }
}
