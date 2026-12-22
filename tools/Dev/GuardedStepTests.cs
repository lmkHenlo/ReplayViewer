using System;
using System.Collections.Generic;
using BepInEx.Logging;

namespace ReplayViewer.Dev
{
    /// <summary>A step that throws is turned off, reported once, and the rest still run.</summary>
    internal static partial class Tests
    {
        private static void GuardedStepTests()
        {
            int resets = 0, runs = 0;
            bool fail = true;
            var bad = new GuardedStep("recording players", () => { runs++; if (fail) throw new InvalidOperationException("boom"); }, () => resets++);
            var good = new GuardedStep("recording balls", () => runs++);
            var quiet = new GuardedStep("quiet", () => throw new Exception("a"));
            Check(!quiet.Run() && quiet.Off, "with no log yet, a failing step is still turned off");

            var lines = new List<string>();
            Plugin.Log = new ManualLogSource("test");
            Plugin.Log.LogEvent += (_, e) => lines.Add(e.Data.ToString());
            try
            {
                bad.Try();
                Check(!bad.Off && runs == 1 && lines.Count == 0 && resets == 0, "a step that is only tried may throw");
                Check(!bad.Run() && bad.Off, "a step that throws is turned off");
                Check(lines.Count == 1 && lines[0].Contains("recording players") && lines[0].Contains("boom"), "and reported once with its name and the error");
                Check(bad.Name == "recording players" && bad.Problem == "InvalidOperationException: boom" && good.Problem == null, "the step can say so later too");
                Check(resets == 1, "and its clean-up runs");
                fail = false;
                int before = runs;
                bad.Try();
                Check(!bad.Run() && runs == before && lines.Count == 1 && resets == 1, "an off step never runs or reports again");
                Check(good.Run() && good.Run() && !good.Off, "a step that works keeps running");

                var badCleanUp = new GuardedStep("the viewer", () => throw new Exception("a"), () => throw new Exception("b"));
                Check(!badCleanUp.Run() && badCleanUp.Off && lines.Count == 3, "a clean-up that also throws is reported, not thrown");
            }
            finally
            {
                Plugin.Log = null;
            }
        }
    }
}
