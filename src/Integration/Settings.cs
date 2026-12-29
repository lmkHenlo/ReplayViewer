using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine.InputSystem.LowLevel;

namespace ReplayViewer
{
    /// <summary>Every setting of the mod, bound in one place. Saved in BepInEx/config/com.lmkhenlo.replayviewer.cfg.</summary>
    internal static class Settings
    {
        internal static ConfigEntry<bool> RecordMatches;
        internal static ConfigEntry<int> ReplaysToKeep;
        internal static ConfigEntry<ListPreset> ReplayListColors, ViewerColors;

        internal static ConfigEntry<int> LongSkipSeconds;
        internal static ConfigEntry<bool> FinerSpeeds;
        internal static ConfigEntry<float> ZoomStep, ZoomSmoothness, WidestFreeCamera;
        internal static ConfigEntry<float> FreeCameraSpeed;
        internal static ConfigEntry<float> FreeCameraSoftness;
        internal static ConfigEntry<float> LookSensitivity;
        internal static ConfigEntry<float> GlideSeconds;
        internal static ConfigEntry<bool> ShowPlayerRow, ShowHoleSign, StartWithEventList, ShowTime;
        internal static ConfigEntry<bool> ShowNames, ShowTexts, ShowCrosshairs, ShowSwingMeter, ShowItemSlots, ShowScreenEffects;
        internal static ConfigEntry<bool> ShowWind, ShowProgressBar, ShowDistanceMarkers, ShowShotPreview;

        internal static KeySetting ThirdPerson, Ball, Players, PreviousPlayer, NextPlayer;
        internal static KeySetting FlyForward, FlyLeft, FlyBack, FlyRight, FlyDown, FlyUp, FlyFaster, FlySlower;
        internal static KeySetting GoToHole, Spots, SaveSpot, Zoom;
        internal static KeySetting PlayPause, Reverse, Faster, Slower, SkipBack, SkipForward, SkipFurther;
        internal static KeySetting PreviousEvent, NextEvent, Panels, Options, EventList, CleanView, Back;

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

        /// <summary>The setting that <see cref="CutButtons"/> are read from.</summary>
        internal static ConfigEntry<string> CutButtonNames { get; private set; }

        /// <summary>The mouse buttons that, held, make the camera cut to the next view.</summary>
        internal static MouseButton[] CutButtons { get; private set; }

        private static ConfigFile _file;

        internal static void Bind(ConfigFile cfg)
        {
            _file = cfg;
            RecordMatches = cfg.Bind("General", "RecordMatches", true, "Save a replay of every match you play.");
            ReplaysToKeep = cfg.Bind("General", "ReplaysToKeep", 99, new ConfigDescription("How many replays to keep; older ones are deleted. 0 keeps all. Pinned replays and replays recorded by someone else are never deleted.", new AcceptableValueRange<int>(0, 10000)));
            ReplayListColors = cfg.Bind("General", "ReplayListColors", ListPreset.Graphite, "The colors of the replay list. The upper squares at its bottom left change them, too.");

            ViewerColors = cfg.Bind("Viewer", "ViewerColors", ListPreset.Graphite, "The colors of the viewer. The lower squares at the bottom left of the replay list change them, too.");
            ShowPlayerRow = cfg.Bind("Viewer", "ShowPlayerRow", true, "Show the players along the top while the panels show.");
            ShowHoleSign = cfg.Bind("Viewer", "ShowHoleSign", true, "Show the number, name and par of the hole at the top right while the panels show.");
            StartWithEventList = cfg.Bind("Viewer", "StartWithEventList", true, "Whether the list of events is there when you open a replay. Its key and the arrow at its edge hide or show it at any time.");
            ShowTime = cfg.Bind("Viewer", "ShowTime", false, "Show the time of the replay at the top right while the panels are hidden. It isn't in the clean recording view.");
            LongSkipSeconds = cfg.Bind("Viewer", "LongSkipSeconds", 20, new ConfigDescription("How many seconds the long skip goes: the two outer skip buttons, and the skip keys while the one for skipping further is held.", new AcceptableValueRange<int>(10, 60)));
            FinerSpeeds = cfg.Bind("Viewer", "FinerSpeeds", false, "Add 1.25x and 1.75x to the speeds.");
            ZoomStep = cfg.Bind("Viewer", "ZoomStep", 1f, new ConfigDescription("How far each notch of the wheel zooms. 2 is twice as far as 1.", new AcceptableValueRange<float>(0.25f, 3f)));
            ZoomSmoothness = cfg.Bind("Viewer", "ZoomSmoothness", 0f, new ConfigDescription("How softly the camera zooms: about how many seconds it takes to get where the wheel sends it. 0 is at once.", new AcceptableValueRange<float>(0f, 2f)));
            WidestFreeCamera = cfg.Bind("Viewer", "WidestFreeCamera", 100f, new ConfigDescription("How far the free camera zooms out at most, in degrees from the top of the picture to the bottom.", new AcceptableValueRange<float>(60f, 170f)));
            FreeCameraSpeed = cfg.Bind("Viewer", "FreeCameraSpeed", 12f, new ConfigDescription("How fast the free camera flies, in meters per second.", new AcceptableValueRange<float>(1f, 100f)));
            FreeCameraSoftness = cfg.Bind("Viewer", "FreeCameraSoftness", 0.8f, new ConfigDescription("How softly the free camera starts, stops and turns: about how many seconds it takes to reach its speed. Higher floats more. 0 follows the keys and the mouse exactly.", new AcceptableValueRange<float>(0f, 3f)));
            LookSensitivity = cfg.Bind("Viewer", "LookSensitivity", 1f, new ConfigDescription("How far the mouse turns the camera in a replay. 1 is as far as in a match, with the game's own mouse setting. Higher turns further.", new AcceptableValueRange<float>(0.1f, 5f)));
            GlideSeconds = cfg.Bind("Viewer", "GlideSeconds", 0.35f, new ConfigDescription("How many seconds the camera takes to glide from one view to the next. 0 cuts straight there.", new AcceptableValueRange<float>(0f, 2f)));
            ShowNames = cfg.Bind("Viewer", "ShowNames", true, "Show names above players in a replay, in their team's color in a team match.");
            ShowTexts = cfg.Bind("Viewer", "ShowTexts", true, "Show the texts above heads in a replay, such as points and penalties.");
            ShowCrosshairs = cfg.Bind("Viewer", "ShowCrosshairs", true, "Show crosshairs, and the marks on what you locked on to.");
            ShowSwingMeter = cfg.Bind("Viewer", "ShowSwingMeter", true, "Show the swing meter of the player you follow.");
            ShowItemSlots = cfg.Bind("Viewer", "ShowItemSlots", true, "Show the item slots of the player you follow. They only show while the panels are hidden.");
            ShowScreenEffects = cfg.Bind("Viewer", "ShowScreenEffects", true, "Show the effects over your own view: the smoke bomb's tint, camera flashes, explosion flashes and the old television. They are a part of the clean recording view, too.");
            ShowWind = cfg.Bind("Viewer", "ShowWind", false, "Show the wind: at the top right while the panels show, else at the top left. The swing meter keeps its own.");
            ShowProgressBar = cfg.Bind("Viewer", "ShowProgressBar", false, "Show the bar toward the hole at the top left, with everyone's picture, and the strokes of the player you follow. It only shows while the panels are hidden.");
            ShowDistanceMarkers = cfg.Bind("Viewer", "ShowDistanceMarkers", false, "Show the markers over the flag and over the ball of the player you follow, with how far away they are. From the ball and the free camera only the flag has one.");
            ShowShotPreview = cfg.Bind("Viewer", "ShowShotPreview", false, "Show the line of a shot while the player who recorded the replay aims it. The game doesn't send where others aim.");

            _allKeys.Clear();
            ThirdPerson = Key(cfg, "ThirdPerson", "Space", "Switches between the player's view and third person. Clear a key setting to turn that key off. Any of them can have a second key that does the same, after a bar: Space | Tab.");
            // Not "Ball" in the file: early builds saved B as that, which is for something else.
            Ball = Key(cfg, "BallView", "V", "Switches between the player and their ball.");
            Players = Keys(cfg, "Players", "F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12", "Watch a player, one key each in the order along the top, separated by commas. Each can have a second key: F1 | Numpad1, F2 | Numpad2.");
            PreviousPlayer = Key(cfg, "PreviousPlayer", "Z", "Watch the previous player.");
            NextPlayer = Key(cfg, "NextPlayer", "X", "Watch the next player.");
            FlyForward = Key(cfg, "FlyForward", "W", "Fly the free camera forward.");
            FlyLeft = Key(cfg, "FlyLeft", "A", "Fly the free camera left.");
            FlyBack = Key(cfg, "FlyBack", "S", "Fly the free camera backward.");
            FlyRight = Key(cfg, "FlyRight", "D", "Fly the free camera right.");
            FlyDown = Key(cfg, "FlyDown", "Q", "Fly the free camera down.");
            FlyUp = Key(cfg, "FlyUp", "E", "Fly the free camera up.");
            FlyFaster = Key(cfg, "FlyFaster", "LeftShift", "Hold to fly faster.", held: true);
            FlySlower = Key(cfg, "FlySlower", "LeftCtrl", "Hold to fly slower.", held: true);
            GoToHole = Key(cfg, "GoToHole", "Digit0", "Move the camera to the hole.");
            Spots = Keys(cfg, "Spots", "Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9", "Go back to a saved camera spot, one key per spot, separated by commas. Each can have a second key: Digit1 | Numpad1, Digit2 | Numpad2.");
            SaveSpot = Key(cfg, "SaveSpot", "LeftCtrl", "Hold and press a spot key to save the camera there.", held: true);
            Zoom = Key(cfg, "Zoom", "H", "Hold and scroll to zoom, in all views but your own; tap twice to reset the zoom.", held: true);
            PlayPause = Key(cfg, "PlayPause", "LeftCtrl+P", "Play or pause.");
            Reverse = Key(cfg, "Reverse", "R", "Switch between forward and reverse.");
            Faster = Key(cfg, "Faster", "UpArrow", "Play faster.");
            Slower = Key(cfg, "Slower", "DownArrow", "Play slower.");
            SkipBack = Key(cfg, "SkipBack", "LeftArrow", "Skip back 5 seconds.");
            SkipForward = Key(cfg, "SkipForward", "RightArrow", "Skip forward 5 seconds.");
            SkipFurther = Key(cfg, "SkipFurther", "LeftShift", "Hold to skip further: by LongSkipSeconds instead of 5 seconds.", held: true);
            PreviousEvent = Key(cfg, "PreviousEvent", "Comma", "Go to the previous event.");
            NextEvent = Key(cfg, "NextEvent", "Period", "Go to the next event.");
            Panels = Key(cfg, "Panels", "N", "Hide or show the panels. While they are hidden, the mouse turns the camera, and the item slots show.");
            Options = Key(cfg, "Options", "B", "Open or close the options.");
            EventList = Key(cfg, "EventList", "L", "Hide or show the list of events.");
            CleanView = Key(cfg, "CleanView", "C", "Take everything off the picture so you can record it: panels, names, the display, messages and the mouse pointer. Press it again, or the Back key, to bring everything back.");
            Back = Key(cfg, "Back", "Escape", "Go back to the replay list. An open menu closes first, and the clean recording view ends first. Panels that you have hidden come back first if they have no key of their own.");

            CutButtonNames = cfg.Bind("Keys", "CutButtons", "BackButton, ForwardButton", "Mouse buttons to hold so the camera cuts straight to the next view: BackButton, ForwardButton, LeftButton, RightButton or MiddleButton, separated by commas. Empty means none.");
            ConfigEntry<string> cut = CutButtonNames;
            ReadCutButtons(cut);
            cut.SettingChanged += (_, __) => ReadCutButtons(cut);

            EffectBudgetMs = cfg.Bind("Advanced", "EffectBudgetMs", 4f, new ConfigDescription("The most milliseconds a frame spends on playing effects backwards. When it doesn't fit, the oldest effects are hidden.", new AcceptableValueRange<float>(1f, 16f)));
            Reports = cfg.Bind("Advanced", "Reports", false, "Write check reports to BepInEx/Replays/reports, for troubleshooting.");
        }

        /// <summary>Every setting that isn't what it is by default, for the reports: "Viewer.ShowWind = true".</summary>
        internal static IEnumerable<string> Changed()
        {
            foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> one in _file)
                if (!Equals(one.Value.BoxedValue, one.Value.DefaultValue))
                    yield return $"{one.Key.Section}.{one.Key.Key} = {one.Value.GetSerializedValue()}";
        }

        /// <summary>
        /// Changes some settings and writes the file once, after all of it. When that fails they count all the same, until the
        /// game closes; BepInEx by itself would tell nobody of the change then.
        /// </summary>
        /// <returns>Why the file couldn't be written, or null.</returns>
        internal static Exception Change(Action changes)
        {
            bool saves = _file.SaveOnConfigSet;
            _file.SaveOnConfigSet = false;
            try
            {
                changes();
            }
            finally
            {
                _file.SaveOnConfigSet = saves;
            }
            if (!saves)
                return null;
            try
            {
                _file.Save();
                return null;
            }
            catch (Exception e)
            {
                return e;
            }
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
