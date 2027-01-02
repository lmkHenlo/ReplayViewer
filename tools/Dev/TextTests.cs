using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// Every text of the mod has a place that is high enough for its letters. A lower one isn't cut off, it is gone, and nobody
    /// sees that here.
    /// </summary>
    internal static partial class Tests
    {
        /// <summary>Where a text goes, and how high that is for each of its lines.</summary>
        private static (string Where, float Height)[] At(params (string, float)[] places) => places;

        /// <summary>
        /// For each look the parts of the code that make a text with it, and for each part all the places that it puts that text.
        /// </summary>
        private static Dictionary<string, (string, float)[][]> PlacesOfTexts() => new Dictionary<string, (string, float)[][]>
        {
            ["ViewerLook.StrokesText"] = new[] { At(("card", ViewerLook.Strokes(false).Height), ("your card", ViewerLook.Strokes(true).Height)) },
            ["ViewerLook.WordText"] = new[] { At(("card", ViewerLook.CardWord.Height)) },
            ["ViewerLook.NameText"] = new[] { At(("card", ViewerLook.CardName.Height)) },
            ["ViewerLook.LetterText"] = new[] { At(("card", ViewerLook.CardSquare.Height)) },
            ["ViewerLook.YouText"] = new[] { At(("card", ViewerLook.YouBox.Height)) },
            ["ViewerLook.HoleText"] = new[] { At(("number, name and par", HoleLine().Height)) },
            ["ViewerLook.CountdownText"] = new[] { At(("box", ViewerLook.CountdownNumber(ViewerLook.Countdown(50, 0, 1920)).Height)) },
            ["ViewerLook.OvertimeText"] = new[] { At(("box", ViewerLook.CountdownWord(ViewerLook.Countdown(50, 60, 1920)).Height)) },
            ["ViewerLook.FilterText"] = new[] { At(("filter", ViewerLook.FilterWords.Height)) },
            ["ViewerLook.AllText"] = new[] { At(("button", ViewerLook.AllButton(0).Height)) },
            ["ViewerLook.HeadingText"] = new[] { At(("heading", ViewerLook.HeadingWords.Height)) },
            ["ViewerLook.RefusalText"] = new[] { At(("heading", ViewerLook.Refusal.Height)) },
            ["ViewerLook.TimeText"] = new[] { At(("event", ViewerLook.EventTime.Height)) },
            ["ViewerLook.EventText"] = new[] { At(("event", ViewerLook.EventWordsAt.Height)), At(("who", InLine(0).Height)), At(("whom", InLine(1).Height)) },
            ["ViewerLook.ItemText"] = new[] { At(("event", InLine(2).Height)) },
            ["ViewerLook.NoteText"] = new[] { At(("note", ViewerLook.NoteWords.Height)) },
            ["ViewerLook.WayText"] = new[] { At(("one line below an event", ViewerLook.Way(1).Height), ("two", ViewerLook.Way(2).Height / 2)) },
            ["ViewerLook.ChoiceText"] = new[] { At(("event's button", ViewerLook.EventButtons(100, 100, 1)[1].Height - 2)) },
            ["ViewerLook.TabKeyText"] = new[] { At(("tab of the list", ViewerLook.ShowKey(10).Height)) },
            ["ViewerLook.SkipBackText"] = new[] { At(("20", ViewerLook.SkipWords(BarButton.BackFar).Height), ("5", ViewerLook.SkipWords(BarButton.Back5).Height)) },
            ["ViewerLook.SkipOnText"] = new[] { At(("20", ViewerLook.SkipWords(BarButton.OnFar).Height), ("5", ViewerLook.SkipWords(BarButton.On5).Height)) },
            ["ViewerLook.SpeedText"] = new[] { At(("speed", ViewerLook.SpeedWords.Height)) },
            ["ViewerLook.NowText"] = new[] { At(("bar", ViewerLook.Now(50, 1080).Height)) },
            ["ViewerLook.LengthText"] = new[] { At(("bar", ViewerLook.Length(50, 50, 1080).Height)) },
            ["ViewerLook.NowAloneText"] = new[] { At(("time by itself", ViewerLook.NowAlone(50).Height)) },
            ["ViewerLook.LengthAloneText"] = new[] { At(("time by itself", ViewerLook.LengthAlone(50, 50).Height)) },
            ["ViewerLook.ViewText"] = new[] { At(("view", ViewerLook.ViewWords(100).Height)) },
            ["ViewerLook.KeyText"] = new[] { At(("bar", AtRight().Key.Height)), At(("words for a button", ViewerLook.TipKey(10, new Place(0, 0, 100, ViewerLook.TipHeight)).Height)), At(("header of the options", OptionsLook.CloseKey(20).Height)) },
            ["ViewerLook.RightText"] = new[] { At(("bar", AtRight().Words.Height)) },
            ["ViewerLook.TipText"] = new[] { At(("words for a button", ViewerLook.TipWords(100).Height)) },
            ["ViewerLook.SaidText"] = new[] { At(("line of the mod's", ViewerLook.SaidHeightOf(100, 1920)), ("two of them", ViewerLook.SaidHeightOf(5000, 1920) / 2)) },
            ["ViewerLook.AloneText"] = new[] { At(("line of the mod's by itself", ViewerLook.Alone(100, 1, 0, 1080).Height), ("three of them", ViewerLook.Alone(100, 3, 0, 1080).Height / 3)) },
            ["ViewerLook.MenuText"] = new[] { At(("row", ViewerLook.MenuWords(100, false).Height), ("speed", ViewerLook.MenuWords(100, true).Height)) },

            ["OptionsLook.TabText"] = new[] { At(("tab", OptionsLook.Tabs(new float[] { 50 })[0].Height)) },
            ["OptionsLook.ResetText"] = new[] { At(("header", OptionsLook.Reset(100, 20).Height)) },
            ["OptionsLook.HeadingText"] = new[] { At(("row", OptionsLook.HeadingWords.Height)) },
            ["OptionsLook.RowText"] = new[] { At(("row", OptionsLook.RowWords.Height)) },
            ["OptionsLook.ValueText"] = new[] { At(("switch", OptionsLook.SwitchWords.Height), ("colors", OptionsLook.SquareWords.Height), ("slider", OptionsLook.SliderWords.Height)) },
            ["OptionsLook.ColumnText"] = new[] { At(("over the boxes", OptionsLook.Column(true).Height)) },
            ["OptionsLook.KeyText"] = new[] { At(("box", OptionsLook.KeyWords(false).Height), ("with the mouse on it", OptionsLook.KeyWords(true).Height)), At(("all keys of a list", OptionsLook.KeyBox(false).Height)) },
            ["OptionsLook.WaitText"] = new[] { At(("box", OptionsLook.KeyWords(false).Height)) },
            ["OptionsLook.BesideKeyText"] = new[] { At(("what puts a row back", OptionsLook.DefaultWords.Height)) },
            ["OptionsLook.QuestionText"] = new[] { At(("two lines at the foot", OptionsLook.Question(OptionsLook.Window(1920, 1080), new Place(300, 0, 0, 0)).Height / 2)) },
            ["OptionsLook.AnswerText"] = new[] { At(("answer", OptionsLook.Answers(OptionsLook.Window(1920, 1080), new float[] { 50 })[0].Height)), At(("the other", OptionsLook.Answers(OptionsLook.Window(1920, 1080), new float[] { 50 })[0].Height - 2)) },
            ["OptionsLook.FootText"] = new[] { At(("two lines at the foot", OptionsLook.FootWords(OptionsLook.Window(1920, 1080)).Height / 2)) },

            ["ListLook.TitleText"] = new[] { At(("title", ListLook.Title.Height)) },
            ["ListLook.FilterText"] = new[] { At(("filter", ListLook.Filter(0, true).Height)) },
            ["ListLook.SquareText"] = new[] { At(("over a row of squares", ListLook.SquareLabel(ColourChoice.List, 1080).Height)) },
            ["ListLook.EmptyText"] = new[] { At(("what is seen of the list", ListLook.View(ListLook.Panel(1920, 1080)).Height / 2)) },
            ["ListLook.HeadingText"] = new[] { At(("heading", ListLook.Heading(0, 1000).Height)) },
            ["ListLook.NameText"] = new[] { At(("row", ListLook.Name.Height)) },
            ["ListLook.UnderText"] = new[] { At(("row", ListLook.Under.Height)) },
            ["ListLook.FileNameText"] = new[] { At(("row", ListLook.FileName(1000).Height)) },
            ["ListLook.ProblemText"] = new[] { At(("row", ListLook.Problem(1000).Height)) },
            ["ListLook.NoteText"] = new[] { At(("row", ListLook.Note(1000, 0).Height / 3), ("over a tag", ListLook.Note(1000, 1).Height)), At(("field", ListLook.Field(1000).Height)) },
            ["ListLook.TagText"] = new[] { At(("tag", ListLook.Tag(1000, 50, true).Height)) },
            ["ListLook.DateText"] = new[] { At(("row", ListLook.Date(1000).Height)) },
            ["ListLook.LengthText"] = new[] { At(("row", ListLook.Length(1000).Height)) },
            ["ListLook.PillText"] = new[] { At(("result", ListLook.Pill(1000).Height - 12)) },
            ["ListLook.ButtonText"] = new[] { At(("button", ListLook.Button(ListButton.Watch, 1920, 1080).Height)) },
            ["ListLook.LineText"] = new[] { At(("under the buttons", ListLook.Line(100, 1920, 1080).Height)) },
        };

        private static Place HoleLine()
        {
            var at = new Place[3];
            ViewerLook.Hole(new float[] { 50, 100, 50 }, 500, 1920, at, new Place[3]);
            return at[1];
        }

        private static Place InLine(int part)
        {
            ViewerLook.EventNamesAt(50, 50, 50, out Place first, out _, out Place second, out Place what);
            return part == 0 ? first : part == 1 ? second : what;
        }

        private static ViewerLook.RightButton AtRight() => ViewerLook.RightButtons(new float[] { 30 }, new float[] { 10 }, 1920, 1080)[0];

        private static void TextsHaveRoom()
        {
            Dictionary<string, (string Where, float Height)[][]> known = PlacesOfTexts();
            Dictionary<string, int> used = TextsInTheCode();
            foreach (Type look in new[] { typeof(ViewerLook), typeof(OptionsLook), typeof(ListLook) })
                foreach (FieldInfo field in look.GetFields(BindingFlags.Static | BindingFlags.NonPublic).Where(field => field.FieldType == typeof(TextLook)))
                {
                    string name = look.Name + "." + field.Name;
                    var text = (TextLook)field.GetValue(null);
                    bool isKnown = known.TryGetValue(name, out (string Where, float Height)[][] uses);
                    used.TryGetValue(name, out int count);
                    Check(isKnown && uses.Length == count, $"this test knows where every text with {name} goes: {uses?.Length ?? 0} of {count}");
                    foreach ((string where, float height) in (uses ?? new (string, float)[0][]).SelectMany(use => use))
                        Check(text.LineHeight <= height, FormattableString.Invariant($"{name} fits in its place ({where}): {text.LineHeight} into {height}"));
                }
            // Letters of other scripts come from fonts whose lines are higher than the game's: 1.45 of the size for the highest that is known.
            foreach (int lines in new[] { 1, 2, 3 })
                Check(LineHeights.Room(lines) >= 1.45f * lines && LineHeights.Room(lines) < LineHeights.Of(Lettering.Medium) * (lines + 1) - .1f, $"what is the least for {lines} lines has room for any script, and for no line more: {LineHeights.Room(lines)}");
            Check(Sources().All(file => !Regex.IsMatch(File.ReadAllText(file), @"\.offsetM(in|ax)\b")), "nobody sets the edges of a text that has its height already");
            Check(Near(new TextLook(Lettering.Heading, 100).LineHeight, 126, .01) && Near(new TextLook(Lettering.Medium, 10, lines: 3).LineHeight, 12, .01) && Near(new TextLook(Lettering.Heavy, 10).LineHeight, 12, .01), "how high a line of each font is");
        }

        private static string[] Sources([CallerFilePath] string here = null)
        {
            string root = Path.GetDirectoryName(here);
            while (!Directory.Exists(Path.Combine(root, "src", "UI")))
                root = Path.GetDirectoryName(root);
            return Directory.GetFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories);
        }

        /// <summary>How many texts the code makes with each look. Only asking for its font, or how wide a text is, makes none.</summary>
        private static Dictionary<string, int> TextsInTheCode()
        {
            var found = new Dictionary<string, int>();
            foreach (string file in Sources())
                foreach (Match match in Regex.Matches(File.ReadAllText(file), @"(?<!(?:WidthOf|Shorten)\()\b(?:ViewerLook|OptionsLook|ListLook)\.\w+Text\b(?!\.)"))
                    found[match.Value] = found.TryGetValue(match.Value, out int count) ? count + 1 : 1;
            return found;
        }
    }
}
