using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ReplayViewer.Dev
{
    /// <summary>What is counted while a replay is watched, and what the check report says about it.</summary>
    internal static partial class Tests
    {
        private static void WatchingTests()
        {
            TimesInWords();
            LoadingParts();
            ShownAnimations();
            Reported();
            ReportedViews();
        }

        private static void TimesInWords()
        {
            string At(double seconds) => Ticks.Clock(Ticks.From(seconds));
            Check(At(0) == "0:00.0" && At(9.96) == "0:09.9" && At(59.9999) == "0:59.9" && At(60) == "1:00.0" && At(754.25) == "12:34.2", "minutes, seconds and the tenth that has begun");
            Check(Ticks.Clock(-5) == "0:00.0" && Ticks.Clock(int.MaxValue) == "3579:08.3", "any time a file may claim");
        }

        private static void LoadingParts()
        {
            var parts = new PartLoads();
            Check(parts.Done && parts.Line == null, "with nothing to load it is done");
            for (int i = 0; i < 5; i++)
                parts.Begin();
            Check(!parts.Done && parts.Asked == 5, "five to wait for");
            parts.End(false);
            Check(!parts.Done && parts.Failed == 0 && parts.Line == null, "one arrived");
            for (int i = 0; i < 3; i++)
                parts.End(true);
            Check(!parts.Done && parts.Failed == 3 && parts.Line == "3 outfit parts couldn't be loaded.", "what the player is told: " + parts.Line);
            parts.StopWaiting();
            Check(parts.Late == 1, "what isn't there when the wait ends is late");
            parts.End(true);
            Check(parts.Done && parts.Late == 1 && parts.Failed == 4, "and can still fail");
            var one = new PartLoads();
            one.Begin();
            one.End(true);
            one.StopWaiting();
            Check(one.Line == "1 outfit part couldn't be loaded." && one.Late == 0, "one part: " + one.Line);
        }

        private static void ShownAnimations()
        {
            var checks = new AnimatorChecks();
            string Text() => string.Join("\n", checks.Lines());
            Check(Text() == "Nothing was compared.", "nothing yet: " + Text());
            checks.State(5, 1.25f, 5, 1.259f, "Default");
            Check(Text().StartsWith("1 compared: 0 wrong states, 0 wrong phases") && !Text().Contains('\n'), "all as it was told: " + Text());

            checks.State(5, 1.25f, 5, 1.5f, "Default");
            checks.State(5, 2.25f, 5, .25f, "Default");
            checks.State(5, 1, 5, float.NaN, "Default");
            Check(Text().Contains("3 wrong phases (worst 2.000, 1 of them only by whole rounds)"), "phases that are off, and by how much: " + Text());

            for (int i = 0; i < 12; i++)
                for (int times = 0; times <= i; times++)
                    checks.State(0x1a2b, .5f, i + 100, .9f, i == 11 ? "Gun" : "Default");
            string[] lines = checks.Lines().ToArray();
            Check(lines[0].Contains("78 wrong states") && lines[0].Contains("3 wrong phases"), "a wrong state's phase says nothing: " + lines[0]);
            Check(lines.Length == 11 && lines[1] == "asked 00001a2b, shown 0000006f, Gun: 12" && lines[10] == "asked 00001a2b, shown 00000066, Default: 3", "the ten most frequent, the most frequent first: " + lines[1] + " to " + lines[lines.Length - 1]);

            checks = new AnimatorChecks();
            checks.State(1, 0, 1, 0, "");
            checks.Change(2, 1.25f, .5f, 2, 1.259f, .505f, "");
            checks.Change(2, 1.25f, .5f, 2, 1.25f, .75f, "");
            checks.Change(2, 1.25f, .5f, 0, 0, 0, "");
            Check(Text().Contains("3 changes: 1 wrong next state, 1 wrong blend (worst 0.250), 0 wrong next phases") && Text().Contains("asked next 00000002, shown 00000000, no name: 1"), "what it is changing to, and how far that is: " + Text());

            checks.Change(2, 1.25f, .5f, 2, 1.5f, .5f, "");
            checks.Change(2, 0, .5f, 2, float.NaN, .5f, "");
            Check(Text().Contains("2 wrong next phases (worst 0.250)") && Text().Contains("asked phase of next 00000002, shown another, no name: 2"), "how far through what it is changing to is: " + Text());

            checks.Unasked(3, 4, .2f, "Gun");
            checks.Unasked(3, 4, .7f, "Gun");
            checks.Unasked(3, 4, .1f, "Gun");
            Check(Text().Contains("3 changes nobody asked for (furthest 0.700)") && Text().Contains("asked no change from 00000003, going to 00000004, Gun: 3"), "a change of the animator's own: " + Text());

            checks.Weight(7, 7, .75f, .755f, "");
            checks.Weight(7, 8, .75f, 1, "");
            Check(Text().Contains("1 wrong weight of an upper layer (worst 0.250)") && Text().Contains("asked weight at 00000007, shown 00000008, no name: 1"), "how much of the upper body shows: " + Text());
        }

        private static void ReportedViews()
        {
            var report = new WatchReport("a", "0.1.0", "1.5.1-868");
            Check(report.Text().Contains("\nViews: none.\n"), "no view was watched");
            report.Views.Pass(ViewKind.Player, true, 12);
            report.Views.Pass(ViewKind.Player, false, 3.4);
            report.Views.Pass(ViewKind.Ball, false, 60);
            report.Camera(0);
            report.Views.Pass(ViewKind.FirstPerson, false, 5);
            Check(report.Views.Line() == "another player's view 3 s, first person 5 s, the ball 60 s, your own view 12 s", "each by its own name: " + report.Views.Line());
            report = new WatchReport("a", "0.1.0", "1.5.1-868");
            report.Views.Pass(ViewKind.Player, true, 12);
            report.Views.Pass(ViewKind.Player, false, 3.4);
            report.Views.Pass(ViewKind.Ball, false, 60);
            report.Camera(0);
            Check(report.Text().Contains("\nViews: another player's view 3 s, the ball 60 s, your own view 12 s. The camera took 0.000 ms a frame on average, 0.00 ms at worst.\n"), "which views, for how long, and what they cost: " + report.Text());
            report.Aims(7, 91.4);
            report.Aims(8, 100);
            Check(report.Text().Contains("0.00 ms at worst. Rebuilding 15 cameras took 191 ms beside the game.\n"), "and what working out the others' took");
            WatchedHole hole = report.Begin(new HoleInfo { Number = 3, Name = "Seaside Cliff" });
            Check(hole.RebuiltLine() == null && !report.Text().Contains("rebuilt"), "without your real camera nothing is compared");
            hole.Rebuilt = new[] { new Accuracy { Seconds = 12, Yaw = .26f, YawWorstTenth = 5.2f, Pitch = 8, PitchWorstTenth = 17.7f }, null, null, new Accuracy { Seconds = 3 } };
            Check(report.Text().Contains("  Your camera, rebuilt, is off by (median and worst tenth, in degrees): aiming a swing 0.3 and 5 around, 8.0 and 18 down (12 s); all else 0.0 and 0 around, 0.0 and 0 down (3 s).\n"), "how close it would be, for what there was: " + hole.RebuiltLine());
        }

        private static void Reported()
        {
            var report = new WatchReport("2026-12-22 18.31 Coast.sbgreplay", "0.1.0", "1.5.1-868");
            string empty = report.Text();
            Check(empty.StartsWith("Replay Viewer 0.1.0, game 1.5.1-868\n2026-12-22 18.31 Coast.sbgreplay\n") && empty.Contains("No hole was shown.") && empty.Contains("Turned off: none") && empty.Contains("Unity errors: none") && empty.Contains("Still open."), "before anything was shown: " + empty);

            WatchedHole hole = report.Begin(new HoleInfo { Number = 3, Name = "Twin Beach" });
            hole.Players = 16;
            hole.Balls = 1;
            hole.Unpacking = 120.4;
            hole.Scene = 480;
            hole.Bodies = 300;
            hole.Outfits = 900;
            hole.Parts.Begin();
            hole.Parts.Begin();
            hole.Parts.StopWaiting();
            hole.Parts.End(true);
            hole.Things.Count(EntityKind.Ice);
            report.Place(.001f, EntityKind.Player);
            report.Place(.5f, EntityKind.Player);
            report.Place(.25f, EntityKind.Ball);
            report.Place(.125f, EntityKind.Ice);
            report.NotDrawn();
            long ms = System.Diagnostics.Stopwatch.Frequency / 1000;
            report.Frame(1 * ms, 2 * ms, 0, .010);
            report.Frame(3 * ms, 2 * ms, 1 * ms, .020);
            report.Off("showing player 3 (Exception: 76561198012345678)");
            report.Off("showing player 3 (Exception: 76561198012345678)");
            report.Errors.Add("NullReferenceException", "at X");
            report.End = "Back in the menu: clean.";
            string text = report.Text();
            AssemblyMetadataAttribute other = new AssemblyMetadataAttribute("Other", "x"), label = new AssemblyMetadataAttribute(TestBuild.Key, "trial-7");
            Check(TestBuild.Name("0.1.0", TestBuild.Label(new[] { other })) == "0.1.0", "a release has no label");
            Check(TestBuild.Name("0.1.0", TestBuild.Label(new[] { other, label })) == "0.1.0, test build trial-7", "a test build says which one it is");
            foreach (string part in new[]
                     {
                         "Hole 3, Twin Beach: 16 players, 1 ball. Unpacking 120 ms, scene 480 ms, bodies 300 ms, outfits 900 ms. Outfit parts and ball skins: 2, 1 failed, 2 late.\n  Things: Ice 1. 0 models, 0 ms.\n  0 unknown.",
                         "Animations: Nothing was compared.",
                         "Places: players at most 0.5000 m from where they were recorded, balls 0.2500 m, objects 0.1250 m; 1 times a ball wasn't drawn.",
                         "2 frames while it played, 15.0 ms each on average (67 a second).",
                         "before the animations 2.00 ms on average, 3.00 ms at worst; after them 2.00 ms, 2.00 ms; the rest 0.50 ms, 1.00 ms.",
                         "Turned off:\n  showing player 3 (Exception: #)\n",
                         "Unity errors:\n  1x NullReferenceException | at X\n",
                         "\nBack in the menu: clean.\n",
                     })
                Check(text.Contains(part), "the report says \"" + part.Trim() + "\" in\n" + text);
            Check(!text.Contains("7656") && text.Split(new[] { "player 3 (" }, StringSplitOptions.None).Length == 2, "each once, and no ids");
        }
    }
}
