using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ReplayViewer.Dev
{
    /// <summary>The Controls tab of the options window: its rows, what a click on a box does, and what the foot says and asks.</summary>
    internal static partial class Tests
    {
        private static void ControlsTests()
        {
            RowsOfTheKeys();
            NamesInTheBoxes();
            OtherKeyboards();
            PartsOfARow();
            WaitingAndPressing();
            RefusedAtTheFoot();
            AskedAtTheFoot();
            SeveralAskedAtOnce();
            AskedAgain();
            NoKeyLeft();
            ListsOpen();
            MorePlayersInTheFile();
            MoreThatCut();
            FootOfTheKeys();
            UsualKeysBack();
            KeysNotWritten();
        }

        /// <summary>The tab over new settings with some of the keys set, in a file of their own.</summary>
        private static KeyTab Controls(string keys = "")
        {
            _optionsFile = Sample.TempPath("cfg");
            File.WriteAllText(_optionsFile, "[Keys]\n" + keys);
            Settings.Bind(new ConfigFile(_optionsFile, true));
            return new OptionTabs().All.OfType<KeyTab>().Single();
        }

        private static void Click(KeyTab tab, string words, int part) => tab.Press(RowOf<OptionRow>(tab, words), part);

        private static void ClickAndPress(KeyTab tab, string words, int part, KeyOrButton key, Key modifier = Key.None)
        {
            Click(tab, words, part);
            tab.PressKey(key, modifier);
        }

        private static string Boxes(KeyTab tab, string words) => RowOf<KeyRow>(tab, words).KeyIn(false) + "|" + RowOf<KeyRow>(tab, words).KeyIn(true);

        private static void RowsOfTheKeys()
        {
            KeyTab tab = Controls();
            string all = string.Join(" / ", tab.Rows.Select(row => row is HeadingRow ? row.Words.ToUpperInvariant() : row.Words));
            Check(all == "VIEWS / Player's view or third person / First person / Player or ball / Watch players 1 to 12 / Previous player / Next player / Go to the hole / Camera spots 1 to 9 / Save a spot (hold) / Zoom (hold) / Cut to the next view (hold) / Hide or show the panels / Hide or show the event list / Clean recording view / Options / "
                + "FREE CAMERA / Face the selected player / Fly forward / Fly left / Fly back / Fly right / Fly down / Fly up / Fly faster (hold) / Fly slower (hold) / PLAYBACK / Play or pause / Forward or reverse / Faster / Slower / Mute or unmute / Skip back / Skip forward / Long skip (hold) / Previous event / Next event / Back", "the rows of the picture, in its order: " + all);
            KeySetting[] have = tab.Rows.OfType<RowOfKeys>().Select(row => row.Setting).ToArray();
            Check(have.Length == Settings.AllKeys.Count && have.Distinct().Count() == have.Length && !Settings.AllKeys.Except(have).Any(), "every key setting has exactly one row: " + string.Join(", ", Settings.AllKeys.Except(have).Select(one => one.Name)));
            Check(tab.Rows.OfType<RowOfKeys>().All(row => row is KeyListRow == row.Setting.IsList && row.Words.EndsWith("(hold)") == row.Setting.Held), "a list opens, and what is held says so");
            Check(tab.Rows.OfType<HeadingRow>().Count(row => row.HasColumns) == 1 && ((HeadingRow)tab.Rows[0]).HasColumns, "over the first rows it says what the boxes are for");
            Check(tab.Name == "Controls" && tab.ResetWords == "Reset all keys" && Near(tab.Height, 3 * 36 + 35 * 32 + 12, .01), "its header and its height: " + tab.Height);
        }

        private static void NamesInTheBoxes()
        {
            KeyTab tab = Controls("NextPlayer = X | Tab\nReverse = | LeftShift+PageUp\nFaster =\n");
            foreach ((string words, string boxes) in new[] { ("Next player", "X|Tab"), ("Forward or reverse", "|Shift+Page Up"), ("Faster", "|"), ("Go to the hole", "0|"), ("Previous event", "Comma|"), ("Next event", "Period|"), ("Back", "Esc|"), ("Cut to the next view (hold)", "Mouse 4|Mouse 5"), ("Play or pause", "Ctrl+P|") })
                Check(Boxes(tab, words) == boxes, $"the boxes of {words}: {Boxes(tab, words)}");
            var row = RowOf<KeyRow>(tab, "Next player");
            double before = row.State;
            Check(ReferenceEquals(row.KeyIn(false), row.KeyIn(false)) && row.State == before && row.FootAt(KeyRow.Key) == row.FootAt(KeyRow.Key), "nothing is made anew while nothing changes");
            Settings.NextPlayer.Entry.Value = "G";
            Check(row.State != before && Boxes(tab, "Next player") == "G|", "a change from elsewhere shows");
            Check(RowOf<KeyListRow>(tab, "Watch players 1 to 12").Keys == "F1 to F12" && RowOf<KeyListRow>(tab, "Camera spots 1 to 9").Keys == "1 to 9", "a list says from where to where its keys go");
            foreach ((string keys, string says) in new[] { ("F1 | Numpad1, F2 | Q, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12", "F1 to F12"), ("F2, F1, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12", "Several"), ("F1, F2", "Several"), ("", "None"), (", ,", "None") })
            {
                Settings.Players.Entry.Value = keys;
                Check(RowOf<KeyListRow>(tab, "Watch players 1 to 12").Keys == says, $"or in a word what they are: \"{keys}\" is {RowOf<KeyListRow>(tab, "Watch players 1 to 12").Keys}");
            }
        }

        private static float InBox(bool isSecond, float x) => OptionsLook.KeyBox(isSecond).X + x;

        /// <summary>Keys are called by what is on them, and mean the same as before.</summary>
        private static void OtherKeyboards()
        {
            KeyTab tab = Controls();
            KeyRow mute = RowOf<KeyRow>(tab, "Mute or unmute"), next = RowOf<KeyRow>(tab, "Next event");
            string before = Settings.Mute.Hint;
            double state = mute.State;
            Key[] marks = { Key.M, Key.Comma, Key.Semicolon, Key.Q, Key.Period, Key.LeftBracket, Key.Digit1, Key.Space, Key.OEM1 };
            string[] french = { ",", ";", "M", "a", ":", "ACCENT CIRCONFLEXE", "&", "ESPACE", "<" };
            try
            {
                KeyOrButton.Printed = key => Array.IndexOf(marks, key) is int at && at >= 0 ? french[at] : null;
                foreach (KeySetting setting in Settings.AllKeys)
                    setting.Rename();
                Check(before == "M" && Settings.Mute.Hint == "," && mute.KeyIn(false) == "Comma" && mute.State != state, "on a French keyboard the key for mute has a comma: " + mute.KeyIn(false));
                Check(next.KeyIn(false) == "Colon" && Settings.NextEvent.Hint == ":" && Settings.PreviousEvent.Hint == ";", "and the next event is at the colon");
                Check(((KeyOrButton)Key.Semicolon).Name == "M" && ((KeyOrButton)Key.Q).Hint == "A" && ((KeyOrButton)Key.OEM1).Name == "<", "letters are written large");
                Check(((KeyOrButton)Key.Digit1).Hint == "1" && ((KeyOrButton)Key.Space).Name == "Space" && ((KeyOrButton)Key.W).Name == "W", "digits, words, and what the keyboard doesn't know keep their names");
                Check(((KeyOrButton)Key.LeftBracket).Hint == "[", "so does one with a name that has no room");
                Check(Settings.Mute.Actions[0].First.ToString() == "M" && Settings.Mute.Text.Trim() == "M", "the settings go by the place");
            }
            finally
            {
                KeyOrButton.Printed = null;
                foreach (KeySetting setting in Settings.AllKeys)
                    setting.Rename();
            }
            Check(Settings.Mute.Hint == "M" && mute.KeyIn(false) == "M", "another keyboard names them anew");
        }

        private static void PartsOfARow()
        {
            KeyTab tab = Controls("NextPlayer = X | Tab\n");
            KeyRow both = RowOf<KeyRow>(tab, "Next player"), one = RowOf<KeyRow>(tab, "Previous player");
            Check(both.At(100) == OptionRow.Nothing && both.At(439) == OptionRow.Nothing && both.At(OptionsLook.DefaultWords.Right - 5) == RowOfKeys.Default, "between the boxes is nothing, and before them what puts the row back");
            Check(both.At(InBox(false, 1)) == KeyRow.Key && both.At(InBox(false, 80)) == KeyRow.ClearKey && both.At(InBox(true, 46)) == KeyRow.Alternative && both.At(InBox(true, 91)) == KeyRow.ClearAlternative, "in a box a click is for its key, or at the cross for taking it out");
            Check(one.At(InBox(true, 80)) == KeyRow.Alternative, "an empty one has nothing to take out");
            var list = RowOf<KeyListRow>(tab, "Watch players 1 to 12");
            Check(list.At(50) == KeyListRow.Itself && list.At(500) == KeyListRow.Itself && list.At(OptionsLook.DefaultWords.Right - 5) == RowOfKeys.Default, "a list opens anywhere else");
            Click(tab, "Next player", KeyRow.ClearKey);
            Check(Settings.NextPlayer.Entry.Value == "| Tab" && InFile(_optionsFile)["Keys.NextPlayer"] == "| Tab" && tab.Says == null, "the cross takes one out, at once and in the file");
            Click(tab, "Next player", KeyRow.ClearAlternative);
            Check(!Settings.NextPlayer.HasKey && Boxes(tab, "Next player") == "|", "and the other");
        }

        private static void WaitingAndPressing()
        {
            KeyTab tab = Controls();
            KeyRow row = RowOf<KeyRow>(tab, "Go to the hole"), other = RowOf<KeyRow>(tab, "Next player");
            Click(tab, "Go to the hole", KeyRow.Alternative);
            Check(tab.IsWaiting && !tab.IsAsking && tab.Says == "Press a key for Go to the hole. Esc cancels.", "a click on a box waits for a key: " + tab.Says);
            Check(row.StateOf(true) == KeyBoxState.Waits && row.StateOf(false) == KeyBoxState.Rests && row.Marked == KeyBoxState.Waits && other.Marked == KeyBoxState.Rests && other.StateOf(true) == KeyBoxState.Rests, "which that box and its row show, and no other");
            Check(row.StateOfPart(KeyRow.Alternative) == KeyBoxState.Waits && row.StateOfPart(KeyRow.Key) == KeyBoxState.Rests && row.StateOfPart(OptionRow.Nothing) == KeyBoxState.Rests && row.StateOfPart(RowOfKeys.Default) == KeyBoxState.Rests, "and only a click on that box is one on it");
            tab.PressKey(Key.J, Key.LeftCtrl);
            Check(!tab.IsWaiting && tab.Says == null && Boxes(tab, "Go to the hole") == "0|Ctrl+J" && InFile(_optionsFile)["Keys.GoToHole"] == "Digit0 | LeftCtrl+J" && row.Marked == KeyBoxState.Rests, "a key goes into it: " + Boxes(tab, "Go to the hole"));
            ClickAndPress(tab, "Go to the hole", KeyRow.Alternative, Key.Escape);
            Check(!tab.IsWaiting && tab.Says == null && Boxes(tab, "Go to the hole") == "0|Ctrl+J", "Esc leaves it as it is");
            Click(tab, "Go to the hole", KeyRow.Key);
            tab.Cancel();
            Check(!tab.IsWaiting && tab.Says == null, "so does whoever ends it");
            Click(tab, "Zoom (hold)", KeyRow.Alternative);
            Check(tab.Says == "Press a key for Zoom. Esc cancels.", "in a sentence it is only named: " + tab.Says);
            tab.PressKey(Key.RightAlt, Key.RightAlt);
            Check(tab.IsWaiting, "Alt alone counts when it goes up");
            tab.LetGoOfKey(Key.RightAlt);
            Check(!tab.IsWaiting && Boxes(tab, "Zoom (hold)") == "H|Alt", "for what is held");
            ClickAndPress(tab, "Forward or reverse", KeyRow.Alternative, MouseButton.Middle);
            Check(Boxes(tab, "Forward or reverse") == "R|Mouse 3", "a button of the mouse goes as well");
            ClickAndPress(tab, "Forward or reverse", KeyRow.Alternative, Key.R);
            Check(!tab.IsWaiting && !tab.IsAsking && tab.Says == null && Boxes(tab, "Forward or reverse") == "R|Mouse 3", "a key that the row has already is refused quietly");
        }

        /// <summary>Somebody whose key isn't taken could think that the box doesn't work.</summary>
        private static void RefusedAtTheFoot()
        {
            KeyTab tab = Controls();
            tab.Press(RowOf<KeyListRow>(tab, "Camera spots 1 to 9"), KeyListRow.Itself);
            var row = RowOf<KeyRow>(tab, "Spot 4");
            void Spot(Key key, Key modifier)
            {
                Click(tab, "Spot 4", KeyRow.Alternative);
                tab.PressKey(modifier, modifier);
                Check(tab.Says == "Press a key for Spot 4. Esc cancels.", $"{modifier} can still be with another key: {tab.Says}");
                tab.PressKey(key, modifier);
            }
            Spot(Key.G, Key.LeftCtrl);
            string why = tab.Says;
            Check(why == "Camera spots can't use Ctrl. Holding it saves a spot." && tab.IsWaiting && row.StateOf(true) == KeyBoxState.Waits && Boxes(tab, "Spot 4") == "4|", "a spot can't be on the key for saving, and the box goes on waiting: " + why);
            tab.LetGoOfKey(Key.G);
            tab.LetGoOfKey(Key.LeftCtrl);
            tab.Follow(1);
            tab.Follow(1000);
            Check(tab.Says == why && tab.IsWaiting, "that stays until something else is done: " + tab.Says);
            tab.PressKey(Key.G, Key.None);
            Check(tab.Says == null && Boxes(tab, "Spot 4") == "4|G", "such as pressing another");
            Settings.SaveSpot.Entry.Value = "RightAlt | J";
            Spot(Key.K, Key.RightAlt);
            Check(tab.Says == "Camera spots can't use Alt. Holding it saves a spot." && tab.IsWaiting, "it names the key that is set: " + tab.Says);
            tab.Cancel();
            Check(tab.Says == null && !tab.IsWaiting, "Esc ends that as well");
            Spot(Key.K, Key.LeftCtrl);
            Check(tab.Says == null && Boxes(tab, "Spot 4") == "4|Ctrl+K", "what isn't for saving can be with a spot's key");
            Click(tab, "Spot 4", KeyRow.Key);
            tab.PressKey(Key.K, Key.LeftCtrl);
            Check(!tab.IsWaiting && tab.Says == null, "one that the row has already is still refused quietly");

            foreach ((Key key, string says) in new[] { (Key.LeftCtrl, "Ctrl"), (Key.RightShift, "Shift"), (Key.LeftAlt, "Alt") })
            {
                Click(tab, "Next event", KeyRow.Alternative);
                tab.PressKey(key, key);
                Check(tab.Says == "Press a key for Next event. Esc cancels.", "it can still be with another");
                tab.LetGoOfKey(key);
                Check(tab.Says == says + " alone only works for actions that you hold." && tab.IsWaiting, "let go of, it is said why not: " + tab.Says);
            }
            tab.PressKey(Key.LeftShift, Key.LeftShift);
            Check(tab.Says == "Press a key for Next event. Esc cancels.", "the next press is a new try: " + tab.Says);
            tab.PressKey(Key.LeftAlt, Key.LeftShift);
            tab.LetGoOfKey(Key.LeftAlt);
            tab.LetGoOfKey(Key.LeftShift);
            Check(tab.Says == "Press a key for Next event. Esc cancels.", "two of them at once are nothing to speak of");
            tab.PressKey(Key.LeftShift, Key.LeftShift);
            tab.PressKey(Key.Y, Key.LeftShift);
            Check(tab.Says == null && Boxes(tab, "Next event") == "Period|Shift+Y", "with another key it is taken");
        }

        private static void AskedAtTheFoot()
        {
            KeyTab tab = Controls("NextPlayer = X | Tab\n");
            ClickAndPress(tab, "Zoom (hold)", KeyRow.Alternative, Key.X);
            var row = RowOf<KeyRow>(tab, "Zoom (hold)");
            Check(tab.IsAsking && !tab.IsWaiting && tab.Says == "X is already used by Next player.", "a key that something else has is asked about: " + tab.Says);
            Check(row.StateOf(true) == KeyBoxState.Asks && row.Wanted == "X" && row.Marked == KeyBoxState.Asks && Boxes(tab, "Next player") == "X|Tab" && Settings.Zoom.Entry.Value == "H", "its box has the key already, and the settings don't");
            tab.Cancel();
            Check(!tab.IsAsking && tab.Says == null && row.Marked == KeyBoxState.Rests && Settings.Zoom.Entry.Value == "H", "Cancel leaves all as it was");
            ClickAndPress(tab, "Zoom (hold)", KeyRow.Alternative, Key.X);
            tab.UseHere();
            Check(!tab.IsAsking && tab.Says == null && Boxes(tab, "Zoom (hold)") == "H|X" && Boxes(tab, "Next player") == "|Tab", "used here, the other has it no more");
            ClickAndPress(tab, "Zoom (hold)", KeyRow.Alternative, Key.V);
            Click(tab, "Options", KeyRow.Key);
            Check(tab.IsWaiting && !tab.IsAsking && Boxes(tab, "Zoom (hold)") == "H|X", "a click on another box is an answer, too");
            tab.PressKey(Key.P, Key.None);
            Check(!tab.IsAsking && Settings.Options.Hint == "P", "P beside Ctrl+P is no question");
            ClickAndPress(tab, "Options", KeyRow.Key, Key.Digit3, Key.LeftCtrl);
            Check(tab.Says == "Ctrl+3 is already used by Spot 3.", "nor is one that saves a spot free: " + tab.Says);
            tab.Cancel();
            tab.Press(RowOf<KeyListRow>(tab, "Camera spots 1 to 9"), KeyListRow.Itself);
            ClickAndPress(tab, "Spot 4", KeyRow.Alternative, Key.P);
            Check(tab.Says == "Ctrl+P is already used by Play or pause and 1 more.", "nor is P, which would be saved with Ctrl+P: " + tab.Says);
            tab.Cancel();
            Click(tab, "Options", RowOfKeys.Default);
            ClickAndPress(tab, "Spot 4", KeyRow.Alternative, Key.P);
            Check(tab.Says == "Ctrl+P is already used by Play or pause.", "where the key with Ctrl is in the way, that is named: " + tab.Says);
        }

        private static void SeveralAskedAtOnce()
        {
            KeyTab tab = Controls("NextPlayer = X\nPreviousPlayer = X | X\nReverse = R | X\nPlayers = F2 | G, F1 | X\n");
            ClickAndPress(tab, "Zoom (hold)", KeyRow.Key, Key.X);
            Check(tab.Says == "X is already used by Player 2 and 3 more.", "the first is named, and how many more there are: " + tab.Says);
            tab.UseHere();
            Check(Settings.Zoom.Entry.Value == "X" && !Settings.NextPlayer.HasKey && !Settings.PreviousPlayer.HasKey && Settings.Reverse.Entry.Value == "R" && Settings.Players.Entry.Value == "F2 | G, F1 | H", "all of them lose it, and the first gets what was there: " + Settings.Players.Entry.Value);
            Check(tab.Says == "Previous player and 1 more have no key now.", "and it says who has none: " + tab.Says);
            tab = Controls("Players = , , F3\nReverse = R | F1\nGoToHole = F2\n");
            tab.Press(RowOf<KeyListRow>(tab, "Watch players 1 to 12"), RowOfKeys.Default);
            KeyListRow list = RowOf<KeyListRow>(tab, "Watch players 1 to 12");
            Check(tab.Says == "F1 is already used by Forward or reverse and 1 more." && list.Marked == KeyBoxState.Asks, "putting a list back can ask, and while it is closed the list itself is marked: " + tab.Says);
            tab.Press(list, KeyListRow.Itself);
            Check(!tab.IsAsking && list.IsOpen && list.Marked == KeyBoxState.Rests, "opening it is an answer");
            tab.Press(list, RowOfKeys.Default);
            Check(tab.IsAsking && list.Marked == KeyBoxState.Rests && RowOf<KeyRow>(tab, "Player 1").StateOf(false) == KeyBoxState.Asks, "and open, the row that it is about is");
            tab.UseHere();
            Check(list.Keys == "F1 to F12" && !Settings.GoToHole.HasKey && tab.Says == "Go to the hole has no key now.", "then it is as at first: " + tab.Says);
        }

        /// <summary>Between the question and the answer something else can have changed the settings.</summary>
        private static void AskedAgain()
        {
            KeyTab tab = Controls();
            ClickAndPress(tab, "Zoom (hold)", KeyRow.Key, Key.X);
            Settings.NextPlayer.Entry.Value = "Y";
            Settings.Reverse.Entry.Value = "X | I";
            tab.UseHere();
            Check(tab.IsAsking && tab.Says == "X is already used by Forward or reverse." && Settings.Zoom.Entry.Value == "H", "whoever has the key by now is asked about: " + tab.Says);
            tab.UseHere();
            Check(!tab.IsAsking && Settings.Zoom.Entry.Value == "X" && Settings.Reverse.Entry.Value == "H | I", "before it loses it");
        }

        private static void NoKeyLeft()
        {
            KeyTab tab = Controls();
            void Take()
            {
                ClickAndPress(tab, "Zoom (hold)", KeyRow.Alternative, Key.Z);
                tab.UseHere();
            }
            Take();
            Check(tab.Says == "Previous player has no key now." && !tab.IsAsking, "who is left without a key is told: " + tab.Says);
            tab.Follow(100);
            tab.Follow(105.9);
            Check(tab.Says != null, "for a while");
            tab.Follow(106);
            Check(tab.Says == null, "and not for ever");
            tab.Follow(107);
            Click(tab, "Zoom (hold)", KeyRow.ClearAlternative);
            Click(tab, "Previous player", RowOfKeys.Default);
            Take();
            tab.Follow(200);
            Check(tab.Says == "Previous player has no key now.", "each time for as long");
            Click(tab, "Options", KeyRow.Alternative);
            Check(tab.Says == "Press a key for Options. Esc cancels.", "until something else is done");
            tab.Follow(300);
            tab.Follow(400);
            Check(tab.IsWaiting && tab.Says == "Press a key for Options. Esc cancels.", "and that stays for as long as it takes");
            tab.Cancel();
            Click(tab, "Options", KeyRow.ClearKey);
            Check(tab.Says == null, "a key that was cleared by hand is no news");
        }

        private static void ListsOpen()
        {
            KeyTab tab = Controls("Players = F1 | Numpad1, F2\n");
            OptionRow[] closed = tab.Rows;
            var list = RowOf<KeyListRow>(tab, "Watch players 1 to 12");
            tab.Press(list, KeyListRow.Itself);
            Check(list.IsOpen && tab.Rows.Length == closed.Length + 12 && Near(tab.Height, 3 * 36 + 47 * 32 + 12, .01) && !ReferenceEquals(tab.Rows, closed), "a click opens a list, with a row for each");
            int at = Array.IndexOf(tab.Rows, list);
            Check(tab.Rows[at + 1].Words == "Player 1" && tab.Rows[at + 12].Words == "Player 12" && tab.Rows[at + 13].Words == "Previous player" && tab.Rows.Zip(tab.Rows.Skip(1), (a, b) => Near(b.Y - a.Y, a.Step, .001)).All(same => same), "right under it, and the others go on below");
            Check(Boxes(tab, "Player 1") == "F1|Num 1" && Boxes(tab, "Player 2") == "F2|" && Boxes(tab, "Player 3") == "|" && RowOf<KeyRow>(tab, "Player 1").IsOneOfMany && !RowOf<KeyRow>(tab, "Next player").IsOneOfMany, "with their keys");
            ClickAndPress(tab, "Player 3", KeyRow.Key, Key.G);
            Check(Settings.Players.Entry.Value == "F1 | Numpad1, F2, G" && tab.Says == null, "one of them gets a key: " + Settings.Players.Entry.Value);
            Click(tab, "Player 1", RowOfKeys.Default);
            Check(Settings.Players.Entry.Value == "F1, F2, G", "or its usual one, and the others keep theirs: " + Settings.Players.Entry.Value);
            ClickAndPress(tab, "Options", KeyRow.Key, Key.G);
            Check(tab.Says == "G is already used by Player 3.", "and is named in a question: " + tab.Says);
            OptionRow third = RowOf<OptionRow>(tab, "Player 3");
            tab.Press(list, KeyListRow.Itself);
            Check(!list.IsOpen && tab.Rows.SequenceEqual(closed) && !tab.IsAsking, "another click closes it");
            tab.Press(RowOf<KeyListRow>(tab, "Camera spots 1 to 9"), KeyListRow.Itself);
            tab.Press(list, KeyListRow.Itself);
            Check(tab.Rows.Length == closed.Length + 21 && RowOf<OptionRow>(tab, "Spot 9") != null && ReferenceEquals(third, RowOf<OptionRow>(tab, "Player 3")), "both can be open, and their rows are the same as before");
            OptionRow[] open = tab.Rows;
            tab.Follow(1);
            Check(ReferenceEquals(open, tab.Rows), "they aren't made anew for nothing");
        }

        /// <summary>The keys that a file has for more players than the usual ones have a row, so that nothing is in the way unseen.</summary>
        private static void MorePlayersInTheFile()
        {
            KeyTab tab = Controls("Players = F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, Numpad4, Numpad5 | G\nSpots = Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9, K\n");
            var list = RowOf<KeyListRow>(tab, "Watch players 1 to 14");
            Check(list.Keys == "Several" && RowOf<KeyListRow>(tab, "Camera spots 1 to 9") != null, "it says for how many there are keys");
            tab.Press(list, KeyListRow.Itself);
            Check(Boxes(tab, "Player 14") == "Num 5|G", "and each has its row");
            Settings.Players.Entry.Value += ", J";
            tab.Follow(1);
            Check(Boxes(tab, "Player 15") == "J|" && list.Words == "Watch players 1 to 15", "also one that comes from elsewhere meanwhile");
            for (int i = 15; i > 12; i--)
                foreach (int part in new[] { KeyRow.ClearKey, KeyRow.ClearAlternative })
                    Click(tab, "Player " + i, part);
            tab.Follow(1);
            Check(list.Words == "Watch players 1 to 12" && list.Keys == "F1 to F12" && !tab.Rows.Any(row => row.Words == "Player 13"), "when their keys are cleared all is as ever: " + list.Words + " " + list.Keys);
            Settings.Players.Entry.Value += ", J";
            tab.Follow(1);
            tab.Press(list, RowOfKeys.Default);
            tab.Follow(2);
            Check(list.Words == "Watch players 1 to 12" && !tab.Rows.Any(row => row.Words == "Player 13"), "until the usual ones are back");
            Settings.Players.Entry.Value = string.Join(",", Enumerable.Repeat(" ", 5000));
            tab.Follow(3);
            Check(list.Words == "Watch players 1 to 64" && tab.Rows.Length == 38 + 64, "a file can't make more rows than a match has players: " + tab.Rows.Length);
        }

        private static void MoreThatCut()
        {
            KeyTab tab = Controls("CutButtons = LeftButton, BackButton, K, J, ForwardButton\n");
            var row = RowOf<KeyRow>(tab, "Cut to the next view (hold)");
            Check(Boxes(tab, row.Words) == "Mouse 1|Mouse 4" && row.FootAt(OptionRow.Nothing) == "The settings file has 3 more for this, and they work as well.", "keys beyond the two boxes are told of: " + row.FootAt(OptionRow.Nothing));
            ClickAndPress(tab, "Options", KeyRow.Key, Key.K);
            Check(tab.Says == "K is already used by Cut to the next view.", "and by name when they are in the way: " + tab.Says);
            tab.Cancel();
            double before = row.State;
            Click(tab, row.Words, KeyRow.ClearAlternative);
            Click(tab, row.Words, KeyRow.ClearAlternative);
            Check(row.State != before && Boxes(tab, row.Words) == "Mouse 1|J" && row.FootAt(OptionRow.Nothing) == "The settings file has 1 more for this, and it works as well.", "they come up when one goes: " + Boxes(tab, row.Words));
            Click(tab, row.Words, RowOfKeys.Default);
            Check(Boxes(tab, row.Words) == "Mouse 4|Mouse 5" && row.FootAt(OptionRow.Nothing).StartsWith("While you hold it"), "with only two there is something else to say");
        }

        private static void FootOfTheKeys()
        {
            KeyTab tab = Controls("PlayPause = LeftCtrl+P | K\nReverse = LeftShift+NumpadMultiply\n");
            tab.IsTooLong = name => name.Length > 12;
            Check(tab.General == "Click a box, then press a key. Changes are saved right away." && RowOf<KeyRow>(tab, "Next player").FootAt(OptionRow.Nothing) == null, "most rows need no words of their own");
            var play = RowOf<KeyRow>(tab, "Play or pause");
            Check(play.FootAt(KeyRow.Alternative) == "The x clears this key. Default puts the whole row back." && play.FootAt(KeyRow.ClearKey) == play.FootAt(KeyRow.Alternative), "a box says what can be done with it");
            var reverse = RowOf<KeyRow>(tab, "Forward or reverse");
            Check(reverse.FootAt(KeyRow.Key) == "Shift+Num Multiply. The x clears this key. Default puts the whole row back." && reverse.FootAt(KeyRow.Alternative) == null, "and the whole name of a key that is too long for it: " + reverse.FootAt(KeyRow.Key));
            Check(play.FootAt(RowOfKeys.Default) == "Puts the usual keys of this row back.", "so does what puts it back");
            foreach (RowOfKeys row in tab.Rows.OfType<RowOfKeys>())
                Check(row.Foot == null || row.Foot.EndsWith(".") && row.Foot.Length < 125, $"what there is to say of {row.Words} is short: {row.Foot}");
        }

        private static void UsualKeysBack()
        {
            KeyTab tab = Controls("Zoom = X | Y\nNextPlayer = F3\nPlayers = Z\nCutButtons = K\nFirstPerson = G\n[Viewer]\nLookSensitivity = 2\n");
            Click(tab, "Next player", RowOfKeys.Default);
            Check(tab.Says == "X is already used by Zoom.", "a usual key can be somebody else's by now: " + tab.Says);
            tab.PutBack();
            Check(!tab.IsAsking && tab.Says == null && Settings.AllKeys.All(key => key.Entry.Value == (string)key.Entry.DefaultValue) && Settings.LookSensitivity.Value == 2 && InFile(_optionsFile)["Keys.Zoom"] == "H", "all of them at once need no question, and nothing but keys is put back");
            Click(tab, "Options", KeyRow.Alternative);
            tab.PutBack();
            Check(!tab.IsWaiting, "nor does a box wait after that");
        }

        /// <summary>That the file can't be written is told once for all tabs, when it was tried, and not again before it has worked.</summary>
        private static void KeysNotWritten()
        {
            Controls();
            var tabs = new OptionTabs();
            OptionTab viewer = tabs.All[0];
            var keys = (KeyTab)tabs.All[2];
            string kept = File.ReadAllText(_optionsFile);
            bool Told() => Settings.NewProblem() != null;
            void Break()
            {
                File.Delete(_optionsFile);
                Directory.CreateDirectory(_optionsFile);
            }
            void Mend()
            {
                Directory.Delete(_optionsFile);
                File.WriteAllText(_optionsFile, kept);
            }
            void Switch() => viewer.Press(RowOf<SwitchRow>(viewer, "Wind"), 1);

            Break();
            Click(keys, "Options", KeyRow.Key);
            Check(!Told(), "a click on a box tries nothing");
            keys.PressKey(Key.J, Key.None);
            Check(Told() && Settings.Options.Hint == "J", "a file that can't be written is told of, and the key counts");
            Check(!Told(), "once");
            Switch();
            Check(!Told() && Settings.ShowWind.Value, "the other tab doesn't tell it again");
            Click(keys, "Options", KeyRow.Key);
            keys.Cancel();
            Switch();
            Check(!Told(), "nor after a mere click");
            keys.PutBack();
            Check(!Told(), "nor when all are put back");

            Mend();
            Switch();
            Check(!Told() && InFile(_optionsFile)["Viewer.ShowWind"] == "true", "then it can be written");
            Click(keys, "Options", KeyRow.Key);
            Check(!Told(), "after which a click doesn't bring up what is over");
            Break();
            Click(keys, "Options", KeyRow.Key);
            Check(!Told(), "nor does it know of the next failure");
            Switch();
            Check(Told(), "which is told when something is changed, in either tab");
            keys.PutBack();
            Check(!Told(), "once again");
        }
    }
}
