using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ReplayViewer.Dev
{
    /// <summary>Key names, and every setting with its default.</summary>
    internal static partial class Tests
    {
        private static void SettingsTests()
        {
            Check(KeyChord.TryParse("LeftCtrl+P", out var c) && c.Modifier == Key.LeftCtrl && c.Main == Key.P, "a key with a modifier");
            Check(KeyChord.TryParse(" leftctrl + p ", out c) && c.Modifier == Key.LeftCtrl && c.Main == Key.P, "any case, spaces around +");
            Check(KeyChord.TryParse("Space", out c) && c.Modifier == Key.None && c.Main == Key.Space, "a key alone");
            NamesAsShown();
            UnwritableAtTheStart();
            string[] bad = { "17", "-1", "+1", "", " ", null, "None", "Bee", "A,B", "LeftCtrl+", "+P", "LeftCtrl+17", "Mouse", "Mouse 0", "Mouse 6", "Num", "Mouse 4+A", "A+B+C", "IMESelected", "imeselected", "LeftCtrl+IMESelected", "IMESelected+A" };
            foreach (string text in bad)
                Check(!KeyChord.TryParse(text, out _), $"'{text}' is refused");

            Settings.Bind(new ConfigFile(Sample.TempPath("cfg"), false));
            Check(Settings.RecordMatches.Value, "matches are recorded by default");
            Check(Settings.ReplaysToKeep.Value == 50, "50 replays are kept by default");
            Check(Settings.FreeCameraSpeed.Value == 12f && Settings.FreeCameraSoftness.Value == 0.8f && Settings.LookSensitivity.Value == 1f, "free camera speed and look sensitivity");
            Check(Settings.GlideSeconds.Value == 0.35f && Settings.ShowNames.Value, "glide and names");
            Check(Settings.EffectBudgetMs.Value == 4f && !Settings.Reports.Value, "advanced defaults");
            SoundLevels levels = Settings.SoundLevels, usual = SoundLevels.Usual;
            Check(levels.Equals(usual), "a replay is as loud as the game at first, without music");
            Settings.PlayMusic.Value = true;
            Settings.MusicVolume.Value = 40;
            Settings.SoundVolume.Value = 250;
            Check(Settings.SoundLevels.Of(SoundGroup.Music) == .4f && Settings.SoundLevels.Overall == 1, "music has its own volume, and none is over 100%");
            Settings.PlayMusic.Value = false;
            Check(Settings.SoundLevels.Of(SoundGroup.Music) == 0 && Settings.MusicVolume.Value == 40, "turned off it keeps it");
            Settings.ReplaysToKeep.Value = 20000;
            Check(Settings.ReplaysToKeep.Value == 10000, "replays kept is clamped to 10000");

            Check(Settings.AllKeys.Count == 35, "every key setting is listed");
            Check(Settings.AllKeys.All(k => k.Parses), "every default key exists");
            Check(Settings.AllKeys.Where(k => k.Held).Select(k => k.Name).SequenceEqual(new[] { "FlyFaster", "FlySlower", "SaveSpot", "Zoom", "SkipFurther", "CutButtons" }), "the held keys, which Ctrl, Shift or Alt can be by themselves");
            Check(Settings.Players.Actions.Select(k => k.First.Main.Key).SequenceEqual(Enumerable.Range(0, 12).Select(i => Key.F1 + i)), "F1 to F12 watch players, in order");
            Check(Settings.Spots.Actions.Select(k => k.First.Main.Key).SequenceEqual(Enumerable.Range(0, 9).Select(i => Key.Digit1 + i)), "1 to 9 are the camera spots, in order");
            Check(Only(Settings.FlyForward) == Key.W && Only(Settings.FlyLeft) == Key.A && Only(Settings.FlyBack) == Key.S && Only(Settings.FlyRight) == Key.D, "flying is on WASD");
            Check(Settings.PlayPause.Actions.Length == 1 && Settings.PlayPause.Actions[0].First.Modifier == Key.LeftCtrl && Settings.PlayPause.Actions[0].First.Main == Key.P, "play or pause is Ctrl+P");
            Check(Only(Settings.CleanView) == Key.C && Only(Settings.Panels) == Key.N && Only(Settings.Back) == Key.Escape, "the clean view is C, beside N and Esc");
            Check(Only(Settings.EventList) == Key.L && Settings.AllKeys.Where(k => k != Settings.EventList).All(k => !Uses(k, Key.L)), "the list of events is on L, and nothing else is, with a modifier or without");
            Check(Settings.Panels.Hint == "N" && Settings.Back.Hint == "Esc" && Settings.PlayPause.Hint == "Ctrl+P" && ReferenceEquals(Settings.Players.Hint, Settings.Players.Hint), "each says what its key is called on a keyboard");
            Check(!Settings.ShowNames.Description.Description.Contains("panels") && !Settings.Panels.Entry.Description.Description.Contains("names"), "names above players stay when the panels are hidden, and nothing says otherwise");
            Check(Says(Settings.CutButtons) == "BackButton | ForwardButton" && Settings.CutButtons.Entry.Value == "BackButton, ForwardButton" && Settings.CutButtons.Hint == "Mouse 4", "the side buttons cut by default: " + Says(Settings.CutButtons));

            Check(!Settings.ShowDistanceMarkers.Value && !Settings.ShowShotPreview.Value, "the distance markers and the shot preview are off by default");
            Check(new[] { Settings.ShowItemSlots, Settings.ShowProgressBar, Settings.ShowWind, Settings.ShowTime }.All(shows => !shows.Value && shows.Definition.Section == "Viewer"), "nothing takes the place of the panels when they are hidden, unless that is set");
            Check(!Settings.Panels.Entry.Description.Description.Contains("slots"), "and their key doesn't promise it");

            Check(Settings.ShowPlayerRow.Value && Settings.ShowHoleSign.Value && Settings.StartWithEventList.Value && Settings.ShowCountdown.Value, "all panels are there by default");
            Check(Settings.LongSkipSeconds.Value == 20 && !Settings.FinerSpeeds.Value, "the long skip is 20 seconds, and there are the usual speeds");
            Check(InRange(Settings.LongSkipSeconds, 10, 60), "it can be from 10 to 60");
            Check(Settings.ZoomStep.Value == 1 && Settings.ZoomSmoothness.Value == 0 && Settings.WidestFreeCamera.Value == Zoom.Widest, "the zoom is as it was before it had settings");
            Check(InRange(Settings.ZoomStep, .25f, 3) && InRange(Settings.ZoomSmoothness, 0, 2) && InRange(Settings.WidestFreeCamera, 60, 170) && Settings.WidestFreeCamera.Value < Zoom.Most, "and has its limits, within what a camera can see");
            Check(new[] { Settings.ShowNames, Settings.ShowTexts, Settings.ShowCrosshairs, Settings.ShowSwingMeter, Settings.ShowScreenEffects }.All(shows => shows.Value && shows.Definition.Section == "Viewer"), "all else that was on the display is there by default");
            Check(Settings.FirstPersonBody.Value && Settings.FirstPersonHeadMovement.Value == 0 && InRange(Settings.FirstPersonHeadMovement, 0, 100), "in first person the body shows and the head moves nothing, unless that is set");

            Colours();
            BadNames();
            SecondKeys();
            MouseButtons();
            KeysThatCut();
            EmptyMeansNone();
            KeyOfTheBall();
            FileOfBeta2();
            FileWithTheOldDefaults();
            UnreadableNumberToKeep();
            ChangedOnes();
            OneWrongColour();
        }

        /// <summary>The replay list's colours. What stands for none of them is Graphite.</summary>
        private static void Colours()
        {
            Check(Settings.ReplayListColors.Value == ListPreset.Graphite && System.Enum.GetNames(typeof(ListPreset)).SequenceEqual(new[] { "Graphite", "Cream", "Charcoal", "LightGray", "Peach", "Mint", "Sky", "Lava" }), "the list is Graphite by default, and the four looks of the betas have kept their places");
            string path = Sample.TempPath("cfg");
            foreach ((string text, ListPreset preset) in new[] { ("LightGray", ListPreset.LightGray), ("cream", ListPreset.Cream), ("Charcoal", ListPreset.Charcoal), ("Graphite", ListPreset.Graphite), ("Peach", ListPreset.Peach), ("Mint", ListPreset.Mint), ("Sky", ListPreset.Sky), ("Lava", ListPreset.Lava), ("Pink", ListPreset.Graphite), ("17", ListPreset.Graphite), ("-1", ListPreset.Graphite), ("", ListPreset.Graphite) })
            {
                File.WriteAllText(path, "[General]\nReplayListColors = " + text + "\n");
                Settings.Bind(new ConfigFile(path, false));
                Check(ReferenceEquals(ListPalette.Of(Settings.ReplayListColors.Value), ListPalette.Of(preset)), $"\"{text}\" in the file is {preset}");
            }
            var saved = new ConfigFile(path, true);
            Settings.Bind(saved);
            Settings.ReplayListColors.Value = ListPreset.Charcoal;
            Check(File.ReadAllText(path).Contains("ReplayListColors = Charcoal"), "a change is saved");
        }

        /// <summary>B is for the options, also for somebody whose file is from when it was the ball's key.</summary>
        private static void KeyOfTheBall()
        {
            string path = Sample.TempPath("cfg");
            File.WriteAllText(path, "[Keys]\nBall = B\n");
            Settings.Bind(new ConfigFile(path, false));
            Check(Only(Settings.Ball) == Key.V && Settings.AllKeys.Where(k => Uses(k, Key.B)).SequenceEqual(new[] { Settings.Options }) && Only(Settings.Options) == Key.B, "V is for the ball, and only the options are on B");
        }

        /// <summary>What the second beta wrote with some settings changed, but for its comments, which nobody reads back.</summary>
        private const string Beta2 = @"
[Advanced]
EffectBudgetMs = 4
Reports = false
[General]
RecordMatches = false
ReplaysToKeep = 25
ReplayListColors = Cream
[Keys]
ThirdPerson = Space
BallView = G
Players = F1, F2,, F4
PreviousPlayer = Z
NextPlayer = X
FlyForward = W
FlyLeft = A
FlyBack = S
FlyRight = D
FlyDown = Q
FlyUp = E
FlyFaster = LeftShift
FlySlower = LeftCtrl
GoToHole = Digit0
Spots = Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9
SaveSpot = LeftCtrl
Zoom = 
PlayPause = LeftCtrl+P
Reverse = R
Faster = UpArrow
Slower = DownArrow
SkipBack = LeftArrow
SkipForward = RightArrow
SkipFurther = LeftShift
PreviousEvent = Comma
NextEvent = Period
Panels = LeftCtrl+N
Back = Backspace
CutButtons = BackButton, ForwardButton
[Viewer]
FreeCameraSpeed = 12
FreeCameraSoftness = 0.8
LookSensitivity = 1.75
GlideSeconds = 0.35
ShowNames = false
ShowWind = true
ShowProgressBar = false
ShowDistanceMarkers = false
ShowShotPreview = false
";

        /// <summary>An update keeps everything that somebody has set. The settings that are new since then are named here.</summary>
        private static void FileOfBeta2()
        {
            string path = Sample.TempPath("cfg");
            File.WriteAllText(path, Beta2);
            Dictionary<string, string> before = InFile(path);
            Settings.Bind(new ConfigFile(path, true));
            Check(!Settings.RecordMatches.Value && Settings.ReplaysToKeep.Value == 25 && Settings.ReplayListColors.Value == ListPreset.Cream, "what was set in beta 2 still counts");
            Check(Settings.LookSensitivity.Value == 1.75f && !Settings.ShowNames.Value && Settings.ShowWind.Value, "in the viewer too");
            Check(Only(Settings.Ball) == Key.G && Settings.Players.Actions.Length == 4 && !Settings.Zoom.HasKey && Only(Settings.Back) == Key.Backspace, "and so do the keys");
            Check(Settings.Panels.Actions[0].First.Modifier == Key.LeftCtrl && Settings.Panels.Actions[0].First.Main == Key.N, "with their modifiers");
            Dictionary<string, string> after = InFile(path);
            string lost = string.Join(", ", before.Where(old => !after.TryGetValue(old.Key, out string value) || value != old.Value).Select(old => old.Key));
            Check(before.Count == 43 && lost == "", "the file keeps every value: " + lost);
            string gained = string.Join(", ", after.Where(entry => !before.ContainsKey(entry.Key)).Select(entry => entry.Key + " = " + entry.Value).OrderBy(line => line, System.StringComparer.Ordinal));
            Check(gained == "Keys.CleanView = C, Keys.EventList = L, Keys.FacePlayer = T, Keys.FirstPerson = F, Keys.Mute = M, Keys.Options = B, Sound.AmbienceVolume = 100, Sound.AnnouncerVolume = 100, Sound.EffectsVolume = 100, Sound.MusicVolume = 100, Sound.PlayMusic = false, Sound.SoundVolume = 50, Viewer.FinerSpeeds = false, Viewer.FirstPersonBody = true, Viewer.FirstPersonHeadMovement = 0, Viewer.LongSkipSeconds = 20, Viewer.ShowCountdown = true, Viewer.ShowCrosshairs = true, Viewer.ShowHoleSign = true, Viewer.ShowItemSlots = false, Viewer.ShowPlayerRow = true, Viewer.ShowScreenEffects = true, Viewer.ShowSwingMeter = true, Viewer.ShowTexts = true, Viewer.ShowTime = false, Viewer.StartWithEventList = true, Viewer.ViewerColors = Graphite, Viewer.WidestFreeCamera = 100, Viewer.ZoomSmoothness = 0, Viewer.ZoomStep = 1", "and gains only the new ones: " + gained);
        }

        /// <summary>A file that a build from before January 2, 2027 wrote has the defaults of then, and they stay.</summary>
        private static void FileWithTheOldDefaults()
        {
            string path = Sample.TempPath("cfg");
            File.WriteAllText(path, "[General]\nReplaysToKeep = 99\n[Viewer]\nShowItemSlots = true\n");
            Settings.Bind(new ConfigFile(path, true));
            Check(Settings.ReplaysToKeep.Value == 99 && Settings.ShowItemSlots.Value, "a settings file keeps the number of replays and the item slots it has");
            Dictionary<string, string> after = InFile(path);
            Check(after["General.ReplaysToKeep"] == "99" && after["Viewer.ShowItemSlots"] == "true", "also once it is written again");
        }

        /// <summary>Nobody knows how many somebody wanted to keep when the file doesn't say it, and what is deleted is gone.</summary>
        private static void UnreadableNumberToKeep()
        {
            (int Number, bool Told) Of(string text)
            {
                string path = Sample.TempPath("cfg");
                if (text != null)
                    File.WriteAllText(path, text);
                Settings.Bind(new ConfigFile(path, false));
                Check(InFile(path)["General.ReplaysToKeep"] == Settings.ReplaysToKeep.Value.ToString(), "the file says the same");
                (int, bool) now = (Settings.ReplaysToKeep.Value, Settings.LostNumberToKeep);
                Settings.Bind(new ConfigFile(path, true));
                Check(Settings.ReplaysToKeep.Value == now.Item1 && !Settings.LostNumberToKeep, "the next time it is as good as set, and nobody is told again");
                return now;
            }
            foreach (string text in new[] { "", "[General]\nReplaysTo", "[General]\nReplaysToKeep = ", "[General]\nReplaysToKeep = all\n", "[General]\nReplaysToKeep = 99999999999\n", "[General]\nReplaysToKeep: 0\n", "\0\0\0\0", "ReplaysToKeep = 500\n", "[General]\nRecordMatches = true\n" })
                Check(Of(text) == (0, true), $"all are kept when the file is there but doesn't say how many: {text.Replace("\n", "|")}");
            foreach ((string text, int number) in new[] { ("0", 0), ("99", 99), (" 500 ", 500), ("-1", 0), ("20000", 10000), ("50", 50) })
                Check(Of($"[General]\nReplaysToKeep = {text}\n") == (number, false), $"a number counts, within its limits: {text}");
            Check(Of(null) == (50, false) && (int)Settings.ReplaysToKeep.DefaultValue == 50, "without a file it is the usual number");
        }

        /// <summary>The reports name every setting that somebody has changed, with what it is now.</summary>
        private static void ChangedOnes()
        {
            var file = new ConfigFile(Sample.TempPath("cfg"), false);
            Settings.Bind(file);
            Check(!Settings.Changed().Any(), "at first nothing is changed");
            Settings.ShowTime.Value = true;
            Settings.LookSensitivity.Value = 1.5f;
            Settings.ViewerColors.Value = ListPreset.Cream;
            Settings.Reverse.Entry.Value = "R | G";
            Settings.Panels.Entry.Value = "";
            Settings.CutButtons.Entry.Value = "MiddleButton";
            string[] wanted = { "Viewer.ViewerColors = Cream", "Viewer.ShowTime = true", "Viewer.LookSensitivity = 1.5", "Keys.Reverse = R | G", "Keys.Panels = ", "Keys.CutButtons = MiddleButton" };
            Check(Settings.Changed().OrderBy(line => line).SequenceEqual(wanted.OrderBy(line => line)), "then those that are, of every kind: " + string.Join(", ", Settings.Changed()));
            var watched = new WatchReport("a", "b", "c") { ChangedSettings = Settings.Changed };
            var recorded = new MatchReport { ChangedSettings = Settings.Changed };
            Check(watched.Text().Contains("\nSettings that were changed:\n  Viewer.") && recorded.Text(Coast()).Contains("\n  Keys.CutButtons = MiddleButton\n"), "in both reports");
            Settings.ShowTime.Value = false;
            Check(!watched.Text().Contains("ShowTime"), "as they are when the report is written");
            foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> one in file)
                one.Value.BoxedValue = one.Value.DefaultValue;
            Check(watched.Text().Contains("\nSettings that were changed: none\n"), "and none when all are put back");
        }

        /// <summary>The list's colours and the viewer's are read apart, also when one of them is wrong.</summary>
        private static void OneWrongColour()
        {
            foreach (bool viewer in new[] { true, false })
            {
                string path = Sample.TempPath("cfg");
                File.WriteAllText(path, $"[General]\nReplayListColors = {(viewer ? "Cream" : "Pink")}\n[Viewer]\nViewerColors = {(viewer ? "Pink" : "Cream")}\n");
                Settings.Bind(new ConfigFile(path, true));
                ConfigEntry<ListPreset> wrong = viewer ? Settings.ViewerColors : Settings.ReplayListColors, right = viewer ? Settings.ReplayListColors : Settings.ViewerColors;
                Check(wrong.Value == ListPreset.Graphite && right.Value == ListPreset.Cream, $"a wrong {wrong.Definition.Key} is the default, and {right.Definition.Key} stays");
                Dictionary<string, string> saved = InFile(path);
                Check(saved["General.ReplayListColors"] == Settings.ReplayListColors.Value.ToString() && saved["Viewer.ViewerColors"] == Settings.ViewerColors.Value.ToString(), "in the file as well");
            }
        }

        /// <summary>Every value in a settings file, by section and name.</summary>
        private static Dictionary<string, string> InFile(string path)
        {
            var found = new Dictionary<string, string>();
            string section = null;
            foreach (string line in File.ReadAllLines(path).Select(line => line.Trim()).Where(line => line != "" && line[0] != '#'))
            {
                if (line[0] == '[')
                    section = line.Trim('[', ']');
                else
                    found.Add(section + "." + line.Substring(0, line.IndexOf('=')).Trim(), line.Substring(line.IndexOf('=') + 1).Trim());
            }
            return found;
        }

        /// <summary>A setting left empty turns its key off; an empty list entry keeps its place.</summary>
        private static void EmptyMeansNone()
        {
            string path = Sample.TempPath("cfg");
            File.WriteAllText(path, "[Keys]\nBallView =\nReverse =    \nPlayers = F1,,F3\nSpots =\nCutButtons =\n");

            var lines = new List<string>();
            Plugin.Log = new ManualLogSource("test");
            Plugin.Log.LogEvent += (_, e) => lines.Add(e.Data.ToString());
            try
            {
                Settings.Bind(new ConfigFile(path, false));
                Check(Settings.Ball.Parses && !Settings.Ball.HasKey && Settings.Ball.Hint == "", "an empty key setting means no key");
                Check(Settings.Reverse.Parses && !Settings.Reverse.HasKey, "so does one of only spaces");
                Check(Settings.Spots.Parses && Settings.Spots.Actions.Length == 0 && !Settings.Spots.HasKey && Settings.Spots.Hint == "", "and an empty list");
                Check(Settings.Players.Parses && Settings.Players.Actions.Select(k => k.First.Main.Key).SequenceEqual(new[] { Key.F1, Key.None, Key.F3 }), "an empty entry keeps its place");
                Check(Settings.CutButtons.Parses && !Settings.CutButtons.HasKey && Settings.CutButtons.Actions.Length == 1, "nothing cuts when that is empty");
                Check(lines.Count == 0, "nothing is logged for empty settings");
                NullIsEmpty();
                Check(lines.Count == 0, "nor for what is null");

                Settings.Players.Entry.Value = "F1,,Bee";
                Check(!Settings.Players.Parses && Settings.Players.Actions.Length == 12 && lines.Count == 1, "a bad name beside an empty entry still falls back");
                Check(Settings.ThirdPerson.Entry.Description.Description.Contains("Clear a key setting to turn that key off"), "players are told that clearing a key turns it off");
                Check(new[] { "MiddleButton", "BackButton", "ForwardButton" }.All(Settings.ThirdPerson.Entry.Description.Description.Contains), "and which buttons of the mouse there are");
            }
            finally
            {
                Plugin.Log = null;
            }
        }

        /// <summary>A file that can't be written mustn't keep the mod from starting.</summary>
        private static void UnwritableAtTheStart()
        {
            string inTheWay = Sample.TempPath("txt");
            File.WriteAllText(inTheWay, "");
            Settings.Bind(new ConfigFile(Path.Combine(inTheWay, "settings.cfg"), false));
            Check(Settings.AllKeys.Count > 30 && Settings.RecordMatches.Value && Settings.Reports != null && Settings.NewProblem() != null, "without a place for the file every setting has its default, and somebody is told");

            string path = Sample.TempPath("cfg");
            Settings.Bind(new ConfigFile(path, false));
            Check(Settings.NewProblem() == null && InFile(path)["Keys.Reverse"] == "R" && InFile(path)["Advanced.Reports"] == "false", "it is written once all of them are there");
            Settings.Reverse.Entry.Value = "T";
            Check(InFile(path)["Keys.Reverse"] == "T", "and at each change from then on");
        }

        /// <summary>What the viewer calls a key can be written into the file.</summary>
        private static void NamesAsShown()
        {
            string Read(string text) => KeyPair.TryParse(text, out KeyPair pair, out string problem) ? pair.ToString() : "not: " + problem;
            foreach ((string shown, string wanted) in new[]
                     {
                         ("1", "Digit1"), ("Ctrl+P", "LeftCtrl+P"), ("ctrl + r", "LeftCtrl+R"), ("Shift", "LeftShift"), ("Alt+1", "LeftAlt+Digit1"), ("Esc", "Escape"), ("Up", "UpArrow"), ("Left", "LeftArrow"),
                         (".", "Period"), (",", "Comma"), ("-", "Minus"), ("Shift+,", "LeftShift+Comma"), ("Mouse 4", "BackButton"), ("mouse5", "ForwardButton"), ("Ctrl+Mouse 3", "LeftCtrl+MiddleButton"),
                         ("Num 1", "Numpad1"), ("Page Up", "PageUp"), ("Left Bracket", "LeftBracket"), ("Return", "Enter"), ("Control+P", "LeftCtrl+P"), ("Right Ctrl", "RightCtrl"), ("1 | Num 1", "Digit1 | Numpad1"),
                     })
                Check(Read(shown) == wanted, $"\"{shown}\" is {wanted}: {Read(shown)}");
            Check(Read("Mouse 1").StartsWith("not: ") && Read("Mouse 1").Contains("clicking"), "clicks stay clicks: " + Read("Mouse 1"));
            string wrong = "";
            foreach (Key key in Enum.GetValues(typeof(Key)))
                if (((KeyOrButton)key).IsUsable)
                {
                    var chord = new KeyChord { Main = key };
                    bool isRead = KeyChord.TryParse(chord.Name, out KeyChord named) & KeyChord.TryParse(chord.Hint, out KeyChord hinted);
                    if (!isRead || named.Name != chord.Name || hinted.Hint != chord.Hint)
                        wrong += " " + chord.Name;
                }
            Check(wrong == "", "every key can be written the way it is shown:" + wrong);
        }

        /// <summary>A file can't have a null in it, but another mod can set one.</summary>
        private static void NullIsEmpty()
        {
            foreach (KeySetting setting in new[] { Settings.ThirdPerson, Settings.Players, Settings.CutButtons })
            {
                string was = setting.Entry.Value;
                setting.Entry.Value = null;
                Check(setting.Parses && !setting.HasKey && setting.Hint == "", $"no text at all for {setting.Name} is no key");
                Check(Settings.Changed().Contains($"Keys.{setting.Name} = "), "the reports have it as that");
                Check(With(setting, 0, "Q") == "Q", "and one can be put there: " + With(setting, 0, "Q"));
                setting.Entry.Value = was;
            }
        }

        /// <summary>What a key setting says of each of its actions: "Space | Tab, , LeftCtrl+P".</summary>
        private static string Says(KeySetting setting) => string.Join(", ", setting.Actions.Select(keys => keys.ToString()));

        /// <summary>A bar between two keys for the same thing, in a setting of its own and for each entry of a list.</summary>
        private static void SecondKeys()
        {
            string path = Sample.TempPath("cfg");
            File.WriteAllText(path, "[Keys]\nThirdPerson = space|  tab\nBallView = LeftCtrl+V | RightAlt+B\nReverse = | Backspace\nFaster = PageUp |\nSlower = |\nPlayers = F1 | Numpad1, F2,, | Numpad4 ,F5\n"
                + "Zoom = H | J | K\nSpots = Digit1, Digit2 | Digit3 | Digit4\nPanels = N | Bee\nBack = Escape | Backspace\n");
            Dictionary<string, string> before = InFile(path);
            List<string> lines = Logged(() => Settings.Bind(new ConfigFile(path, true)));
            Check(Says(Settings.ThirdPerson) == "Space | Tab" && Settings.ThirdPerson.Actions.Length == 1 && Settings.ThirdPerson.Hint == "Space", "two keys for one thing, and the hint is the first: " + Says(Settings.ThirdPerson));
            Check(Says(Settings.Ball) == "LeftCtrl+V | RightAlt+B" && Settings.Ball.Hint == "Ctrl+V", "each with a modifier of its own");
            Check(Says(Settings.Reverse) == "| Backspace" && Settings.Reverse.HasKey && Settings.Reverse.Hint == "Backspace" && Settings.Reverse.Actions[0].First.IsNone, "without a first key the second works, and is the hint: " + Says(Settings.Reverse));
            Check(Says(Settings.Faster) == "PageUp" && Settings.Slower.Parses && !Settings.Slower.HasKey && Settings.Slower.Hint == "", "nothing after the bar is no second key, and a bar alone is no key at all");
            Check(Says(Settings.Players) == "F1 | Numpad1, F2, , | Numpad4, F5", "in a list each entry can have two, and all keep their places: " + Says(Settings.Players));
            Check(!Settings.Zoom.Parses && Says(Settings.Zoom) == "H" && !Settings.Spots.Parses && Settings.Spots.Actions.Length == 9 && !Settings.Panels.Parses && Says(Settings.Panels) == "N", "three keys, or a second one that doesn't exist, are the default");
            Check(lines.Count == 3 && lines.Any(l => l.Contains("Zoom") && l.Contains("\"H | J | K\"") && l.Contains("more than two")) && lines.Any(l => l.Contains("Spots") && l.Contains("\"Digit2 | Digit3 | Digit4\"")) && lines.Any(l => l.Contains("Panels") && l.Contains("\"Bee\" is not the name of a key or a mouse button")),
                "with one line each: " + string.Join(" / ", lines));
            Dictionary<string, string> after = InFile(path);
            Check(before.All(old => after[old.Key] == old.Value), "and the file keeps every one as it was written");
            Settings.ThirdPerson.Entry.Value = "G | Numpad0";
            Check(Says(Settings.ThirdPerson) == "G | Numpad0" && Settings.ThirdPerson.Hint == "G", "an edit takes effect at once");

            string edited = Sample.TempPath("cfg");
            File.WriteAllText(edited, "[Keys]\nReverse = R\n");
            var file = new ConfigFile(edited, true);
            Settings.Bind(file);
            File.WriteAllText(edited, File.ReadAllText(edited).Replace("Reverse = R", "Reverse = Y | T").Replace("LongSkipSeconds = 20", "LongSkipSeconds = 35"));
            file.Reload();
            Check(Says(Settings.Reverse) == "Y | T" && Settings.LongSkipSeconds.Value == 35, "so does one in the file, once that is read again: " + Says(Settings.Reverse));
            Settings.Bind(new ConfigFile(path, true));

            Check(With(Settings.Players, 2, "Q") == "F1 | Numpad1, F2, Q, | Numpad4 ,F5", "a change of one entry leaves the text of the others: " + With(Settings.Players, 2, "Q"));
            Check(With(Settings.Players, 3, "") == "F1 | Numpad1, F2,, ,F5" && With(Settings.Players, 6, "| Q") == "F1 | Numpad1, F2,, | Numpad4 ,F5, , | Q", "also when it is cleared, or further on than the list goes: " + With(Settings.Players, 3, "") + " and " + With(Settings.Players, 6, "| Q"));
            Check(With(Settings.Reverse, 0, "LeftShift+R | T") == "LeftShift+R | T" && With(Settings.Reverse, 0, "") == "", "a setting for one thing is written anew");
            Check(With(Settings.Spots, 0, "Q") == "Q, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9", "what couldn't be read gives way to the default: " + With(Settings.Spots, 0, "Q"));
            foreach (Key key in System.Enum.GetValues(typeof(Key)))
            {
                var both = new KeyPair(new KeyChord { Main = key }, new KeyChord { Modifier = Key.LeftAlt, Main = key });
                if (key != Key.None && key != ImeSelected && !(KeyPair.TryParse(both.ToString(), out KeyPair again, out _) && again.First == both.First && again.Second == both.Second))
                    Check(false, key + " can't be written and read again");
            }
        }

        /// <summary>The text of a setting with other keys for one of its actions.</summary>
        private static string With(KeySetting setting, int number, string keys)
        {
            Check(KeyPair.TryParse(keys, out KeyPair pair, out _), $"\"{keys}\" is a pair");
            KeyPair[] all = setting.Actions.ToArray();
            System.Array.Resize(ref all, System.Math.Max(all.Length, number + 1));
            all[number] = pair;
            return setting.With(all);
        }

        /// <summary>
        /// What makes the camera cut was a list of mouse buttons before it was like the other keys, and is still read and written
        /// as that: the first two are its two keys, and more of them work, too.
        /// </summary>
        private static void KeysThatCut()
        {
            string path = Sample.TempPath("cfg");
            foreach ((string text, string keys) in new[]
                     {
                         ("BackButton, ForwardButton", "BackButton | ForwardButton"), ("MiddleButton", "MiddleButton"), (" leftbutton, RIGHTBUTTON ,MiddleButton", "LeftButton | RightButton, MiddleButton"),
                         ("ForwardButton,BackButton,LeftButton,RightButton,MiddleButton", "ForwardButton | BackButton, LeftButton | RightButton, MiddleButton"), ("BackButton, ,", "BackButton"), ("BackButton, , ForwardButton", "BackButton | ForwardButton"),
                         (", BackButton", "| BackButton"), (",, BackButton", "| BackButton"), ("", ""), (" , ", ""),
                         // Written as the other settings are, which nobody could before.
                         ("K | BackButton", "K | BackButton"), ("| LeftCtrl+K", "| LeftCtrl+K"), ("LeftAlt", "LeftAlt"), ("K | BackButton, LeftShift+LeftButton", "K | BackButton, LeftShift+LeftButton"), ("|", ""),
                     })
            {
                File.WriteAllText(path, "[Keys]\nCutButtons = " + text + "\n");
                List<string> lines = Logged(() => Settings.Bind(new ConfigFile(path, true)));
                Check(Settings.CutButtons.Parses && lines.Count == 0 && Says(Settings.CutButtons) == keys && InFile(path)["Keys.CutButtons"] == text.Trim(), $"\"{text}\" is {keys}, and stays as it is: {Says(Settings.CutButtons)}");
            }
            File.WriteAllText(path, "[Keys]\nCutButtons = BackButton, 33\n");
            Settings.Bind(new ConfigFile(path, false));
            Check(!Settings.CutButtons.Parses && Says(Settings.CutButtons) == "BackButton | ForwardButton", "a number is no name");

            Settings.CutButtons.Entry.Value = "backbutton,  RightButton, MiddleButton, LeftButton";
            Check(With(Settings.CutButtons, 0, "K | BackButton") == "K, BackButton, MiddleButton, LeftButton", "a change is written as a list, with all that come after: " + With(Settings.CutButtons, 0, "K | BackButton"));
            Check(With(Settings.CutButtons, 0, "BackButton | MiddleButton") == "BackButton, MiddleButton, LeftButton", "and nothing is in it twice: " + With(Settings.CutButtons, 0, "BackButton | MiddleButton"));
            Check(With(Settings.CutButtons, 0, "| BackButton") == ", BackButton, MiddleButton, LeftButton", "an empty first place stays: " + With(Settings.CutButtons, 0, "| BackButton"));
            Check(With(Settings.CutButtons, 0, "BackButton") == "BackButton, MiddleButton, LeftButton", "into an empty second one the next moves up: " + With(Settings.CutButtons, 0, "BackButton"));
            Settings.CutButtons.Entry.Value = "BackButton";
            Check(With(Settings.CutButtons, 0, "") == "", "and it can have none");
        }

        /// <summary>The middle and the two side buttons of the mouse stand wherever a key can. The other two are for clicking.</summary>
        private static void MouseButtons()
        {
            string path = Sample.TempPath("cfg");
            File.WriteAllText(path, "[Keys]\nPlayPause = LeftCtrl+P | BackButton\nZoom = middlebutton\nReverse = LeftShift + ForwardButton\nPlayers = F1 | MiddleButton, BackButton\n"
                + "Panels = LeftButton\nBallView = V | LeftCtrl+RightButton\nEventList = BackButton+L\nCleanView = Mouse 9\n");
            Dictionary<string, string> before = InFile(path);
            List<string> lines = Logged(() => Settings.Bind(new ConfigFile(path, true)));
            Check(Says(Settings.PlayPause) == "LeftCtrl+P | BackButton" && Settings.PlayPause.Actions[0].Second.Main == MouseButton.Back && Settings.PlayPause.Actions[0].Second.Main.Key == Key.None, "a mouse button beside a key: " + Says(Settings.PlayPause));
            Check(Only(Settings.Zoom) == MouseButton.Middle && Settings.Zoom.HasKey && Settings.Zoom.Hint == "Mouse 3", "one alone, any case: " + Settings.Zoom.Hint);
            Check(Says(Settings.Reverse) == "LeftShift+ForwardButton" && Settings.Reverse.Hint == "Shift+Mouse 5", "one with Shift: " + Settings.Reverse.Hint);
            Check(Says(Settings.Players) == "F1 | MiddleButton, BackButton", "and in a list: " + Says(Settings.Players));
            Check(new[] { Settings.Panels, Settings.Ball }.All(k => !k.Parses) && Only(Settings.Panels) == Key.N && Only(Settings.Ball) == Key.V && lines.Any(l => l.Contains("Panels") && l.Contains("\"LeftButton\" is for clicking")) && lines.Any(l => l.Contains("BallView") && l.Contains("\"LeftCtrl+RightButton\" is for clicking")), "the left and the right one are the default, and it is said why: " + string.Join(" / ", lines));
            Check(!Settings.EventList.Parses && !Settings.CleanView.Parses && lines.Count == 4, "a button isn't held with a key, and there is no ninth");
            Dictionary<string, string> after = InFile(path);
            Check(before.All(old => after[old.Key] == old.Value), "the file keeps every one as it was written");
            foreach (MouseButton button in System.Enum.GetValues(typeof(MouseButton)))
            {
                var key = new KeyChord { Modifier = Key.LeftAlt, Main = button };
                Check(KeyChord.TryParse(key.ToString(), out KeyChord again) && again == key && again != new KeyChord { Modifier = Key.LeftAlt } && again != new KeyChord { Main = button } && again.GetHashCode() == key.GetHashCode(), $"{key} can be written and read again");
            }
            Check(System.Enum.GetValues(typeof(MouseButton)).Length == 5 && default(KeyOrButton).IsNone && (KeyOrButton)Key.None == default && (KeyOrButton)MouseButton.Left != default, "the first button isn't no button");
        }

        /// <summary>A name that doesn't exist falls back to the default and is logged once.</summary>
        private static void BadNames()
        {
            string path = Sample.TempPath("cfg");
            File.WriteAllText(path, "[Keys]\nBallView = Bee\nSpots = Digit1, Nine\nCutButtons = Thumb\n");

            Settings.Bind(new ConfigFile(path, false));
            Check(!Settings.Ball.Parses && Only(Settings.Ball) == Key.V, "a bad key falls back to the default, also with no log");

            var lines = new List<string>();
            Plugin.Log = new ManualLogSource("test");
            Plugin.Log.LogEvent += (_, e) => lines.Add(e.Data.ToString());
            try
            {
                Settings.Bind(new ConfigFile(path, false));
                Check(lines.Count == 3, "one line for each bad setting");
                Check(lines.Any(l => l.Contains("BallView") && l.Contains("\"Bee\"") && l.EndsWith("default: V.")), "it names the setting, the text and the default");
                Check(lines.Any(l => l.Contains("Spots") && l.Contains("\"Nine\"")) && !Settings.Spots.Parses && Settings.Spots.Actions.Length == 9, "one bad entry drops a list to its default");
                Check(lines.Any(l => l.Contains("CutButtons") && l.Contains("\"Thumb\"")) && !Settings.CutButtons.Parses && Says(Settings.CutButtons) == "BackButton | ForwardButton", "mouse buttons fall back too");

                lines.Clear();
                Settings.Ball.Entry.Value = "G";
                Check(Settings.Ball.Parses && Only(Settings.Ball) == Key.G && lines.Count == 0, "an edited key takes effect at once");
                Settings.Ball.Entry.Value = "77";
                Check(!Settings.Ball.Parses && Only(Settings.Ball) == Key.V && lines.Count == 1, "an edit to a bad name falls back and is logged");
            }
            finally
            {
                Plugin.Log = null;
            }
        }

        /// <summary>Whether a setting takes both, and nothing beyond. It is what it was afterwards.</summary>
        private static bool InRange<T>(ConfigEntry<T> setting, T least, T most) where T : System.IComparable
        {
            T was = setting.Value;
            var got = new List<T>();
            foreach (double beyond in new[] { -1e6, 1e6 })
            {
                setting.Value = (T)System.Convert.ChangeType(beyond, typeof(T));
                got.Add(setting.Value);
            }
            setting.Value = was;
            return got.SequenceEqual(new[] { least, most });
        }

        /// <summary>The key of a setting that has only one, and that without a modifier.</summary>
        private static KeyOrButton Only(KeySetting setting) => setting.Actions.Length == 1 && setting.Actions[0].Second.IsNone && setting.Actions[0].First.Modifier == Key.None ? setting.Actions[0].First.Main : Key.None;

        private static bool Uses(KeySetting setting, Key key) => setting.Actions.Any(one => one.First.Main == key || one.Second.Main == key);
    }
}
