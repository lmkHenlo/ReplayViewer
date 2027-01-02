using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx.Configuration;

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
        internal static ConfigEntry<bool> FirstPersonBody;
        internal static ConfigEntry<int> FirstPersonHeadMovement;
        internal static ConfigEntry<int> SoundVolume, EffectsVolume, AnnouncerVolume, AmbienceVolume, MusicVolume;
        internal static ConfigEntry<bool> PlayMusic;
        internal static ConfigEntry<bool> ShowPlayerRow, ShowHoleSign, StartWithEventList, ShowTime;
        internal static ConfigEntry<bool> ShowNames, ShowTexts, ShowCrosshairs, ShowSwingMeter, ShowItemSlots, ShowScreenEffects;
        internal static ConfigEntry<bool> ShowCountdown, ShowWind, ShowProgressBar, ShowDistanceMarkers, ShowShotPreview;

        internal static KeySetting ThirdPerson, FirstPerson, Ball, Players, PreviousPlayer, NextPlayer;
        internal static KeySetting FlyForward, FlyLeft, FlyBack, FlyRight, FlyDown, FlyUp, FlyFaster, FlySlower;
        internal static KeySetting FacePlayer, GoToHole, Spots, SaveSpot, Zoom;
        internal static KeySetting PlayPause, Reverse, Faster, Slower, SkipBack, SkipForward, SkipFurther;
        internal static KeySetting PreviousEvent, NextEvent, Panels, Options, EventList, CleanView, Mute, Back, CutButtons;

        internal static ConfigEntry<float> EffectBudgetMs;
        internal static ConfigEntry<bool> Reports;

        /// <summary>How loud a replay and its groups are.</summary>
        internal static SoundLevels SoundLevels => new SoundLevels
        {
            Overall = SoundVolume.Value / 100f,
            Effects = EffectsVolume.Value / 100f,
            Announcer = AnnouncerVolume.Value / 100f,
            Ambience = AmbienceVolume.Value / 100f,
            Music = PlayMusic.Value ? MusicVolume.Value / 100f : 0,
        };

        /// <summary>Whether check reports are written: when the setting says so, and always in a build made for checking.</summary>
        internal static bool ReportsOn =>
#if DEV_BUILD
            true;
#else
            Reports.Value;
#endif

        private static readonly List<KeySetting> _allKeys = new List<KeySetting>();

        /// <summary>Every setting that is a key or a mouse button.</summary>
        internal static IReadOnlyList<KeySetting> AllKeys => _allKeys;

        /// <summary>
        /// The settings file didn't say how many replays to keep, or not in a way that can be read. So all are kept until somebody
        /// sets the number again: what a guess of ours deletes is gone.
        /// </summary>
        internal static bool LostNumberToKeep { get; private set; }

        private static ConfigFile _file;
        /// <summary>The last write didn't work.</summary>
        private static bool _isFailing;
        /// <summary>Why, until somebody has asked for it.</summary>
        private static Exception _newProblem;

        internal static void Bind(ConfigFile cfg)
        {
            _file = cfg;
            _isFailing = false;
            _newProblem = null;
            // BepInEx writes the file for each of them, and throws when it can't. They count all the same then.
            ChangeUnsaved(() => BindAll(cfg));
            Save();
        }

        private static void BindAll(ConfigFile cfg)
        {
            RecordMatches = cfg.Bind("General", "RecordMatches", true, "Save a replay of every match you play.");
            // BepInEx takes the usual number for one that it can't read, and says so only in its log. As a text it is what the file has.
            var toKeep = new ConfigDefinition("General", "ReplaysToKeep");
            string written = cfg.Bind(toKeep, "").Value;
            cfg.Remove(toKeep);
            ReplaysToKeep = cfg.Bind("General", "ReplaysToKeep", 50, new ConfigDescription("How many replays to keep; older ones are deleted. 0 keeps all. Pinned replays and replays recorded by someone else are never deleted.", new AcceptableValueRange<int>(0, 10000)));
            bool isRead = int.TryParse(written, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number);
            LostNumberToKeep = !isRead && File.Exists(cfg.ConfigFilePath);
            if (isRead || LostNumberToKeep)
                ReplaysToKeep.Value = number;
            ReplayListColors = cfg.Bind("General", "ReplayListColors", ListPreset.Graphite, "The colors of the replay list. The squares under Replay list at its bottom left change them, too.");

            ViewerColors = cfg.Bind("Viewer", "ViewerColors", ListPreset.Graphite, "The colors of the viewer. The squares under Viewer at the bottom left of the replay list and those in the options window change them, too.");
            ShowPlayerRow = cfg.Bind("Viewer", "ShowPlayerRow", true, "Show the players along the top while the panels show.");
            ShowHoleSign = cfg.Bind("Viewer", "ShowHoleSign", true, "Show the number, name and par of the hole at the top right while the panels show.");
            StartWithEventList = cfg.Bind("Viewer", "StartWithEventList", true, "Whether the list of events is there when you open a replay. Its key and the arrow at its edge hide or show it at any time.");
            ShowTime = cfg.Bind("Viewer", "ShowTime", false, "Show the time of the replay at the top right while the panels are hidden. It isn't in the clean recording view.");
            LongSkipSeconds = cfg.Bind("Viewer", "LongSkipSeconds", 20, new ConfigDescription("How many seconds the long skip goes: the two outer skip buttons, and the skip keys while the one for skipping further is held.", new AcceptableValueRange<int>(10, 60)));
            FinerSpeeds = cfg.Bind("Viewer", "FinerSpeeds", false, "Add 1.25x and 1.75x to the speeds.");
            FirstPersonBody = cfg.Bind("Viewer", "FirstPersonBody", true, "Show the arms, club and body of the golfer whose eyes you look through in first person. The head never shows.");
            FirstPersonHeadMovement = cfg.Bind("Viewer", "FirstPersonHeadMovement", 0, new ConfigDescription("How much of the small movements of the golfer's head the picture follows in first person, in percent. In a fall or a dive it always goes along.", new AcceptableValueRange<int>(0, 100)));
            ZoomStep = cfg.Bind("Viewer", "ZoomStep", 1f, new ConfigDescription("How far each notch of the wheel zooms. 2 is twice as far as 1.", new AcceptableValueRange<float>(0.25f, 3f)));
            ZoomSmoothness = cfg.Bind("Viewer", "ZoomSmoothness", 0f, new ConfigDescription("How softly the camera zooms: about how many seconds it takes to get where the wheel sends it. 0 is at once.", new AcceptableValueRange<float>(0f, 2f)));
            WidestFreeCamera = cfg.Bind("Viewer", "WidestFreeCamera", 100f, new ConfigDescription("How far the free camera zooms out at most, in degrees from the top of the picture to the bottom. The field of view that is set in the game is always allowed.", new AcceptableValueRange<float>(60f, 170f)));
            FreeCameraSpeed = cfg.Bind("Viewer", "FreeCameraSpeed", 12f, new ConfigDescription("How fast the free camera flies, in meters per second.", new AcceptableValueRange<float>(1f, 100f)));
            FreeCameraSoftness = cfg.Bind("Viewer", "FreeCameraSoftness", 0.8f, new ConfigDescription("How softly the free camera starts, stops and turns: about how many seconds it takes to reach its speed. Higher floats more. 0 follows the keys and the mouse exactly.", new AcceptableValueRange<float>(0f, 3f)));
            LookSensitivity = cfg.Bind("Viewer", "LookSensitivity", 1f, new ConfigDescription("How far the mouse turns the camera in a replay. 1 is as far as in a match, with the game's own mouse setting. Higher turns further.", new AcceptableValueRange<float>(0.1f, 5f)));
            GlideSeconds = cfg.Bind("Viewer", "GlideSeconds", 0.35f, new ConfigDescription("How many seconds the camera takes to glide from one view to the next. 0 cuts straight there.", new AcceptableValueRange<float>(0f, 2f)));
            ShowNames = cfg.Bind("Viewer", "ShowNames", true, "Show names above players in a replay, in their team's color in a team match.");
            ShowTexts = cfg.Bind("Viewer", "ShowTexts", true, "Show the texts above heads in a replay, such as points and penalties.");
            ShowCrosshairs = cfg.Bind("Viewer", "ShowCrosshairs", true, "Show crosshairs, and the marks on what you locked on to.");
            ShowSwingMeter = cfg.Bind("Viewer", "ShowSwingMeter", true, "Show the swing meter of the player you follow.");
            ShowItemSlots = cfg.Bind("Viewer", "ShowItemSlots", false, "Show the item slots of the player you follow. They only show while the panels are hidden.");
            ShowScreenEffects = cfg.Bind("Viewer", "ShowScreenEffects", true, "Show the effects over your own view, and over first person through your own eyes: the smoke bomb's tint, camera flashes, explosion flashes and the old television. They are a part of the clean recording view, too.");
            ShowCountdown = cfg.Bind("Viewer", "ShowCountdown", true, "Show the countdown to the end of the hole, which begins once somebody has finished it. Replays from before this setting don't have it.");
            ShowWind = cfg.Bind("Viewer", "ShowWind", false, "Show the wind at the top left while the panels are hidden. The swing meter keeps its own.");
            ShowProgressBar = cfg.Bind("Viewer", "ShowProgressBar", false, "Show the bar toward the hole at the top left, with everyone's picture, and the strokes of the player you follow. It only shows while the panels are hidden.");
            ShowDistanceMarkers = cfg.Bind("Viewer", "ShowDistanceMarkers", false, "Show the markers over the flag and over the ball of the player you follow, with how far away they are. From the ball and the free camera only the flag has one.");
            ShowShotPreview = cfg.Bind("Viewer", "ShowShotPreview", false, "Show the line of a shot while the player who recorded the replay aims it. The game doesn't send where others aim.");

            _allKeys.Clear();
            ThirdPerson = Key(cfg, "ThirdPerson", "Space", "Switches between the player's view and third person. Clear a key setting to turn that key off. Any of them can have a second key that does the same, after a bar: Space | Tab. MiddleButton, BackButton and ForwardButton are the middle and side buttons of the mouse, for any of them. Ctrl+R, 1, Esc or Mouse 4, as the viewer shows them, are understood, too.");
            FirstPerson = Key(cfg, "FirstPerson", "F", "Switches between first person, through the player's own eyes, and the view before.");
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
            FacePlayer = Key(cfg, "FacePlayer", "T", "Keep the free camera on the player you watched last, or let go of them.");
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
            Panels = Key(cfg, "Panels", "N", "Hide or show the panels. While they are hidden, the mouse turns the camera.");
            Options = Key(cfg, "Options", "B", "Open or close the options.");
            EventList = Key(cfg, "EventList", "L", "Hide or show the list of events.");
            Mute = Key(cfg, "Mute", "M", "Mute the sound of the replay, or bring it back.");
            CleanView = Key(cfg, "CleanView", "C", "Take everything off the picture so you can record it: panels, names, the display, messages and the mouse pointer. Press it again, or the Back key, to bring everything back.");
            Back = Key(cfg, "Back", "Escape", "Go back to the replay list. An open menu closes first, and the clean recording view ends first. Panels that you have hidden come back first if they have no key of their own.");

            CutButtons = Add(cfg, "CutButtons", "BackButton, ForwardButton", "Hold so the camera cuts straight to the next view: any number of mouse buttons (MiddleButton, BackButton, ForwardButton) and keys, separated by commas. LeftButton and RightButton work only here. Empty means none.", list: false, held: true, any: true);

            SoundVolume = cfg.Bind("Sound", "SoundVolume", 50, new ConfigDescription("How loud a replay is as a whole, in percent. The game's own volumes don't count in a replay.", new AcceptableValueRange<int>(0, 100)));
            EffectsVolume = cfg.Bind("Sound", "EffectsVolume", 100, new ConfigDescription("How loud swings, steps, items, carts and everything else of the match is in a replay, in percent.", new AcceptableValueRange<int>(0, 100)));
            AnnouncerVolume = cfg.Bind("Sound", "AnnouncerVolume", 100, new ConfigDescription("How loud the announcer is in a replay, in percent.", new AcceptableValueRange<int>(0, 100)));
            AmbienceVolume = cfg.Bind("Sound", "AmbienceVolume", 100, new ConfigDescription("How loud wind, city noise and the like are in a replay, in percent.", new AcceptableValueRange<int>(0, 100)));
            PlayMusic = cfg.Bind("Sound", "PlayMusic", false, "Play the music of the match in a replay. It always plays forward and at normal speed.");
            MusicVolume = cfg.Bind("Sound", "MusicVolume", 100, new ConfigDescription("How loud the music is in a replay, in percent.", new AcceptableValueRange<int>(0, 100)));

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
        internal static void Change(Action changes)
        {
            ChangeUnsaved(changes);
            Save();
        }

        /// <summary>The same, but the file stays as it is until <see cref="Save"/>: for what changes from frame to frame.</summary>
        internal static void ChangeUnsaved(Action changes)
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
        }

        /// <summary>Writes the file. When that fails, <see cref="NewProblem"/> says so.</summary>
        internal static void Save()
        {
            if (!_file.SaveOnConfigSet)
                return;
            try
            {
                _file.Save();
                _isFailing = false;
                _newProblem = null;
            }
            catch (Exception e)
            {
                if (!_isFailing)
                    _newProblem = e;
                _isFailing = true;
            }
        }

        /// <summary>
        /// Why the file couldn't be written, for whoever tells the player, or null. It is given only once, and then not again before
        /// a write has worked and another one hasn't, whatever tries it.
        /// </summary>
        internal static Exception NewProblem()
        {
            Exception problem = _newProblem;
            _newProblem = null;
            return problem;
        }

        private static KeySetting Key(ConfigFile cfg, string name, string value, string description, bool held = false) =>
            Add(cfg, name, value, description, list: false, held: held, any: false);

        private static KeySetting Keys(ConfigFile cfg, string name, string value, string description) =>
            Add(cfg, name, value, description, list: true, held: false, any: false);

        private static KeySetting Add(ConfigFile cfg, string name, string value, string description, bool list, bool held, bool any)
        {
            var setting = new KeySetting(cfg.Bind("Keys", name, value, description), list, held, any);
            _allKeys.Add(setting);
            return setting;
        }
    }
}
