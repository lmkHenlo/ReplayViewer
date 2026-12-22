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
            Check(!KeyChord.TryParse("1", out _) && KeyChord.TryParse("digit1", out _), "Digit1 is a key name, 1 is not");
            string[] bad = { "17", "-1", "+1", "", null, "None", "Bee", "A,B", "LeftCtrl+", "+P", "LeftCtrl+1", "A+B+C" };
            foreach (string text in bad)
                Check(!KeyChord.TryParse(text, out _), $"'{text}' is refused");

            Settings.Bind(new ConfigFile(Sample.TempPath("cfg"), false));
            Check(Settings.RecordMatches.Value, "matches are recorded by default");
            Check(Settings.ReplaysToKeep.Value == 99, "99 replays are kept by default");
            Check(Settings.FreeCameraSpeed.Value == 12f && Settings.LookSensitivity.Value == 1f, "free camera speed and look sensitivity");
            Check(Settings.GlideSeconds.Value == 0.35f && Settings.ShowNames.Value, "glide and names");
            Check(Settings.EffectBudgetMs.Value == 4f && !Settings.Reports.Value, "advanced defaults");
            Settings.ReplaysToKeep.Value = 20000;
            Check(Settings.ReplaysToKeep.Value == 10000, "replays kept is clamped to 10000");

            Check(Settings.AllKeys.Count == 28, "every key setting is listed");
            Check(Settings.AllKeys.All(k => k.Parses), "every default key exists");
            Check(!Settings.AllKeys.Where(k => !k.Held).HasDuplicates(), "no two actions share a default key");
            Check(Settings.AllKeys.Where(k => k.Held).Select(k => k.Name).SequenceEqual(new[] { "SaveSpot", "Zoom", "SkipFurther" }), "the held keys");
            Check(Settings.Players.Keys.Select(k => k.Main).SequenceEqual(Enumerable.Range(0, 12).Select(i => Key.F1 + i)), "F1 to F12 watch players, in order");
            Check(Settings.Spots.Keys.Select(k => k.Main).SequenceEqual(Enumerable.Range(0, 9).Select(i => Key.Digit1 + i)), "1 to 9 are the camera spots, in order");
            Check(Only(Settings.FlyForward) == Key.W && Only(Settings.FlyLeft) == Key.A && Only(Settings.FlyBack) == Key.S && Only(Settings.FlyRight) == Key.D, "flying is on WASD");
            Check(Settings.PlayPause.Keys.Length == 1 && Settings.PlayPause.Keys[0].Modifier == Key.LeftCtrl && Settings.PlayPause.Keys[0].Main == Key.P, "play or pause is Ctrl+P");
            Check(Settings.CutButtons.SequenceEqual(new[] { MouseButton.Back, MouseButton.Forward }), "the side buttons cut by default");

            Check(Settings.TryParseButtons(" leftbutton, RIGHTBUTTON ,MiddleButton", out MouseButton[] buttons)
                  && buttons.SequenceEqual(new[] { MouseButton.Left, MouseButton.Right, MouseButton.Middle }), "mouse button names, any case");
            Check(!Settings.TryParseButtons("BackButton, SideButton", out _) && !Settings.TryParseButtons("3", out _), "unknown mouse button names are refused");

            BadNames();
        }

        /// <summary>A name that doesn't exist falls back to the default and is logged once.</summary>
        private static void BadNames()
        {
            string path = Sample.TempPath("cfg");
            File.WriteAllText(path, "[Keys]\nBall = Bee\nSpots = Digit1, Nine\nCutButtons = Thumb\n");

            Settings.Bind(new ConfigFile(path, false));
            Check(!Settings.Ball.Parses && Only(Settings.Ball) == Key.B, "a bad key falls back to the default, also with no log");

            var lines = new List<string>();
            Plugin.Log = new ManualLogSource("test");
            Plugin.Log.LogEvent += (_, e) => lines.Add(e.Data.ToString());
            try
            {
                Settings.Bind(new ConfigFile(path, false));
                Check(lines.Count == 3, "one line for each bad setting");
                Check(lines.Any(l => l.Contains("Ball") && l.Contains("\"Bee\"") && l.EndsWith("default: B.")), "it names the setting, the text and the default");
                Check(lines.Any(l => l.Contains("Spots") && l.Contains("\"Nine\"")) && !Settings.Spots.Parses && Settings.Spots.Keys.Length == 9, "one bad entry drops a list to its default");
                Check(lines.Any(l => l.Contains("CutButtons") && l.Contains("\"Thumb\"")) && Settings.CutButtons.Length == 2, "mouse buttons fall back too");

                lines.Clear();
                Settings.Ball.Entry.Value = "G";
                Check(Settings.Ball.Parses && Only(Settings.Ball) == Key.G && lines.Count == 0, "an edited key takes effect at once");
                Settings.Ball.Entry.Value = "7";
                Check(!Settings.Ball.Parses && Only(Settings.Ball) == Key.B && lines.Count == 1, "an edit to a bad name falls back and is logged");
            }
            finally
            {
                Plugin.Log = null;
            }
        }

        private static Key Only(KeySetting setting) => setting.Keys.Length == 1 ? setting.Keys[0].Main : Key.None;

        private static bool HasDuplicates(this IEnumerable<KeySetting> settings)
        {
            var seen = new HashSet<(Key, Key)>();
            return settings.SelectMany(s => s.Keys).Any(k => !seen.Add((k.Modifier, k.Main)));
        }
    }
}
