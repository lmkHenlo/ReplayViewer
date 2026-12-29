using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine.InputSystem.LowLevel;

namespace ReplayViewer
{
    /// <summary>One key setting, read into keys. It is read again whenever the setting is edited.</summary>
    internal sealed class KeySetting
    {
        internal readonly ConfigEntry<string> Entry;
        /// <summary>Whether the key changes what something else does for as long as it is down.</summary>
        internal readonly bool Held;
        private readonly bool _list;

        internal string Name => Entry.Definition.Key;
        /// <summary>
        /// One key, or one per entry of a list setting, in order. Empty when the setting is empty; an empty entry of
        /// a list keeps its place with <see cref="KeyChord.Main"/> none.
        /// </summary>
        internal KeyChord[] Keys { get; private set; }
        /// <summary>The first of them as it is printed on a keyboard. Empty without one.</summary>
        internal string Hint { get; private set; }
        /// <summary>False when the text names a key that doesn't exist, so <see cref="Keys"/> are the default ones.</summary>
        internal bool Parses { get; private set; }

        internal KeySetting(ConfigEntry<string> entry, bool list, bool held)
        {
            Entry = entry;
            _list = list;
            Held = held;
            Read();
            entry.SettingChanged += (_, __) => Read();
        }

        private void Read()
        {
            Parses = TryRead(Entry.Value, out KeyChord[] keys, out string bad);
            if (!Parses)
            {
                string fallback = (string)Entry.DefaultValue;
                Plugin.Log?.LogWarning($"Setting {Name}: \"{bad}\" is not a key name. Using the default: {fallback}.");
                TryRead(fallback, out keys, out _);
            }
            Keys = keys;
            Hint = keys.Length == 0 ? "" : keys[0].Hint;
        }

        private bool TryRead(string text, out KeyChord[] keys, out string bad)
        {
            bad = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                keys = Array.Empty<KeyChord>();
                return true;
            }
            string[] parts = _list ? text.Split(',') : new[] { text };
            keys = new KeyChord[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(parts[i]) || KeyChord.TryParse(parts[i], out keys[i]))
                    continue;
                bad = parts[i].Trim();
                return false;
            }
            return true;
        }
    }

    /// <summary>Every setting of the mod, bound in one place. Saved in BepInEx/config/com.lmkhenlo.replayviewer.cfg.</summary>
    internal static class Settings
    {
        internal static ConfigEntry<bool> RecordMatches;
        internal static ConfigEntry<int> ReplaysToKeep;
        internal static ConfigEntry<ListPreset> ReplayListColors, ViewerColors;

        internal static ConfigEntry<float> FreeCameraSpeed;
        internal static ConfigEntry<float> FreeCameraSoftness;
        internal static ConfigEntry<float> LookSensitivity;
        internal static ConfigEntry<float> GlideSeconds;
        internal static ConfigEntry<bool> ShowNames;
        internal static ConfigEntry<bool> ShowWind, ShowProgressBar, ShowDistanceMarkers, ShowShotPreview;

        internal static KeySetting ThirdPerson, Ball, Players, PreviousPlayer, NextPlayer;
        internal static KeySetting FlyForward, FlyLeft, FlyBack, FlyRight, FlyDown, FlyUp, FlyFaster, FlySlower;
        internal static KeySetting GoToHole, Spots, SaveSpot, Zoom;
        internal static KeySetting PlayPause, Reverse, Faster, Slower, SkipBack, SkipForward, SkipFurther;
        internal static KeySetting PreviousEvent, NextEvent, Panels, EventList, CleanView, Back;

        internal static ConfigEntry<float> EffectBudgetMs;
        internal static ConfigEntry<bool> Reports;

        /// <summary>Whether check reports are written: when the setting says so, and always in a build made for checking.</summary>
        internal static bool ReportsOn =>
#if DEV_BUILD
            true;
#else
            Reports.Value;
#endif

        private static readonly List<KeySetting> _allKeys = new List<KeySetting>();

        /// <summary>Every keyboard setting. The mouse buttons are in <see cref="CutButtons"/>.</summary>
        internal static IReadOnlyList<KeySetting> AllKeys => _allKeys;

        /// <summary>The mouse buttons that, held, make the camera cut to the next view.</summary>
        internal static MouseButton[] CutButtons { get; private set; }

        internal static void Bind(ConfigFile cfg)
        {
            RecordMatches = cfg.Bind("General", "RecordMatches", true, "Save a replay of every match you play.");
            ReplaysToKeep = cfg.Bind("General", "ReplaysToKeep", 99, new ConfigDescription("How many replays to keep; older ones are deleted. 0 keeps all. Pinned replays and replays recorded by someone else are never deleted.", new AcceptableValueRange<int>(0, 10000)));
            ReplayListColors = cfg.Bind("General", "ReplayListColors", ListPreset.Graphite, "The colors of the replay list. The upper squares at its bottom left change them, too.");

            ViewerColors = cfg.Bind("Viewer", "ViewerColors", ListPreset.Graphite, "The colors of the viewer. The lower squares at the bottom left of the replay list change them, too.");
            FreeCameraSpeed = cfg.Bind("Viewer", "FreeCameraSpeed", 12f, new ConfigDescription("How fast the free camera flies, in meters per second.", new AcceptableValueRange<float>(1f, 100f)));
            FreeCameraSoftness = cfg.Bind("Viewer", "FreeCameraSoftness", 0.8f, new ConfigDescription("How softly the free camera starts, stops and turns: about how many seconds it takes to reach its speed. Higher floats more. 0 follows the keys and the mouse exactly.", new AcceptableValueRange<float>(0f, 3f)));
            LookSensitivity = cfg.Bind("Viewer", "LookSensitivity", 1f, new ConfigDescription("How far the mouse turns the camera in a replay. 1 is as far as in a match, with the game's own mouse setting. Higher turns further.", new AcceptableValueRange<float>(0.1f, 5f)));
            GlideSeconds = cfg.Bind("Viewer", "GlideSeconds", 0.35f, new ConfigDescription("How many seconds the camera takes to glide from one view to the next. 0 cuts straight there.", new AcceptableValueRange<float>(0f, 2f)));
            ShowNames = cfg.Bind("Viewer", "ShowNames", true, "Show names above players in a replay, in their team's color in a team match. They go with the panels when you hide those.");
            ShowWind = cfg.Bind("Viewer", "ShowWind", false, "Show the wind: at the top right while the panels show, else at the top left. The swing meter keeps its own.");
            ShowProgressBar = cfg.Bind("Viewer", "ShowProgressBar", false, "Show the bar toward the hole at the top left, with everyone's picture, and the strokes of the player you follow. It only shows while the panels are hidden.");
            ShowDistanceMarkers = cfg.Bind("Viewer", "ShowDistanceMarkers", false, "Show the markers over the flag and over the ball of the player you follow, with how far away they are. From the ball and the free camera only the flag has one.");
            ShowShotPreview = cfg.Bind("Viewer", "ShowShotPreview", false, "Show the line of a shot while the player who recorded the replay aims it. The game doesn't send where others aim.");

            _allKeys.Clear();
            ThirdPerson = Key(cfg, "ThirdPerson", "Space", "Switches between the player's view and third person. Clear a key setting to turn that key off.");
            // Not "Ball" in the file: early builds saved B as that, which is for something else.
            Ball = Key(cfg, "BallView", "V", "Switches between the player and their ball.");
            Players = Keys(cfg, "Players", "F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12", "Watch a player, one key each in the order along the top, separated by commas.");
            PreviousPlayer = Key(cfg, "PreviousPlayer", "Z", "Watch the previous player.");
            NextPlayer = Key(cfg, "NextPlayer", "X", "Watch the next player.");
            FlyForward = Key(cfg, "FlyForward", "W", "Fly the free camera forward.");
            FlyLeft = Key(cfg, "FlyLeft", "A", "Fly the free camera left.");
            FlyBack = Key(cfg, "FlyBack", "S", "Fly the free camera backward.");
            FlyRight = Key(cfg, "FlyRight", "D", "Fly the free camera right.");
            FlyDown = Key(cfg, "FlyDown", "Q", "Fly the free camera down.");
            FlyUp = Key(cfg, "FlyUp", "E", "Fly the free camera up.");
            FlyFaster = Key(cfg, "FlyFaster", "LeftShift", "Hold to fly faster.");
            FlySlower = Key(cfg, "FlySlower", "LeftCtrl", "Hold to fly slower.");
            GoToHole = Key(cfg, "GoToHole", "Digit0", "Move the camera to the hole.");
            Spots = Keys(cfg, "Spots", "Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9", "Go back to a saved camera spot, one key per spot, separated by commas.");
            SaveSpot = Key(cfg, "SaveSpot", "LeftCtrl", "Hold and press a spot key to save the camera there.", held: true);
            Zoom = Key(cfg, "Zoom", "H", "Hold and scroll to zoom, in all views but your own; tap twice to reset the zoom.", held: true);
            PlayPause = Key(cfg, "PlayPause", "LeftCtrl+P", "Play or pause.");
            Reverse = Key(cfg, "Reverse", "R", "Switch between forward and reverse.");
            Faster = Key(cfg, "Faster", "UpArrow", "Play faster.");
            Slower = Key(cfg, "Slower", "DownArrow", "Play slower.");
            SkipBack = Key(cfg, "SkipBack", "LeftArrow", "Skip back 5 seconds.");
            SkipForward = Key(cfg, "SkipForward", "RightArrow", "Skip forward 5 seconds.");
            SkipFurther = Key(cfg, "SkipFurther", "LeftShift", "Hold to skip 20 seconds instead of 5.", held: true);
            PreviousEvent = Key(cfg, "PreviousEvent", "Comma", "Go to the previous event.");
            NextEvent = Key(cfg, "NextEvent", "Period", "Go to the next event.");
            Panels = Key(cfg, "Panels", "N", "Hide or show the panels and the names above players. While they are hidden, the mouse turns the camera, and the item slots show.");
            EventList = Key(cfg, "EventList", "L", "Hide or show the list of events.");
            CleanView = Key(cfg, "CleanView", "C", "Take everything off the picture so you can record it: panels, names, the display, messages and the mouse pointer. Press it again, or the Back key, to bring everything back.");
            Back = Key(cfg, "Back", "Escape", "Go back to the replay list. An open menu closes first, and the clean recording view ends first. Panels that you have hidden come back first if they have no key of their own.");

            ConfigEntry<string> cut = cfg.Bind("Keys", "CutButtons", "BackButton, ForwardButton", "Mouse buttons to hold so the camera cuts straight to the next view: BackButton, ForwardButton, LeftButton, RightButton or MiddleButton, separated by commas. Empty means none.");
            ReadCutButtons(cut);
            cut.SettingChanged += (_, __) => ReadCutButtons(cut);

            EffectBudgetMs = cfg.Bind("Advanced", "EffectBudgetMs", 4f, new ConfigDescription("The most milliseconds a frame spends on playing effects backwards. When it doesn't fit, the oldest effects are hidden.", new AcceptableValueRange<float>(1f, 16f)));
            Reports = cfg.Bind("Advanced", "Reports", false, "Write check reports to BepInEx/Replays/reports, for troubleshooting.");
        }

        /// <summary>Reads a comma list of mouse button names, any case. Empty text or entries name no button.</summary>
        internal static bool TryParseButtons(string text, out MouseButton[] buttons) => TryParseButtons(text, out buttons, out _);

        private static bool TryParseButtons(string text, out MouseButton[] buttons, out string bad)
        {
            var found = new List<MouseButton>();
            buttons = Array.Empty<MouseButton>();
            bad = null;
            foreach (string part in text.Split(','))
            {
                string name = part.Trim();
                switch (name.ToLowerInvariant())
                {
                    case "": break;
                    case "backbutton": found.Add(MouseButton.Back); break;
                    case "forwardbutton": found.Add(MouseButton.Forward); break;
                    case "leftbutton": found.Add(MouseButton.Left); break;
                    case "rightbutton": found.Add(MouseButton.Right); break;
                    case "middlebutton": found.Add(MouseButton.Middle); break;
                    default:
                        bad = name;
                        return false;
                }
            }
            buttons = found.ToArray();
            return true;
        }

        private static void ReadCutButtons(ConfigEntry<string> entry)
        {
            if (!TryParseButtons(entry.Value, out MouseButton[] buttons, out string bad))
            {
                string fallback = (string)entry.DefaultValue;
                Plugin.Log?.LogWarning($"Setting {entry.Definition.Key}: \"{bad}\" is not a mouse button name. Using the default: {fallback}.");
                TryParseButtons(fallback, out buttons);
            }
            CutButtons = buttons;
        }

        private static KeySetting Key(ConfigFile cfg, string name, string value, string description, bool held = false) =>
            Add(cfg, name, value, description, false, held);

        private static KeySetting Keys(ConfigFile cfg, string name, string value, string description) =>
            Add(cfg, name, value, description, true, false);

        private static KeySetting Add(ConfigFile cfg, string name, string value, string description, bool list, bool held)
        {
            var setting = new KeySetting(cfg.Bind("Keys", name, value, description), list, held);
            _allKeys.Add(setting);
            return setting;
        }
    }
}
