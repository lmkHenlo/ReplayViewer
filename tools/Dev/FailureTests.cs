using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ReplayViewer.Dev
{
    /// <summary>What the mod does, and says, when something of it or of the game doesn't work.</summary>
    internal static partial class Tests
    {
        private static void FailureTests()
        {
            AnotherChance();
            PartsMissing();
            WordsAtTheStart();
        }

        private static void AnotherChance()
        {
            int runs = 0, undone = 0, resumed = 0;
            bool fails = true;
            var step = new GuardedStep("recording balls", () =>
            {
                runs++;
                if (fails)
                    throw new InvalidOperationException("gone for a moment");
            }, () => undone++, 3, () => resumed++);
            step.Again();
            Check(resumed == 1 && !step.Off, "what hasn't failed stays on, and what it listens to begins anew");
            step.Run();
            Check(step.Off && !step.IsOver && !step.Run() && runs == 1, "a failure turns it off for now");
            fails = false;
            step.Again();
            Check(!step.Off && step.Problem == null && resumed == 2 && step.Run() && runs == 2, "in the next match it works again");
            fails = true;
            step.Run();
            step.Again();
            Check(!step.Run() && step.Off && step.IsOver && undone == 3, "three failures are enough");
            step.Again();
            Check(step.Off && resumed == 3 && step.Problem == "InvalidOperationException: gone for a moment", "then it stays off, and still says why");
            var once = new GuardedStep("the list", () => throw new Exception());
            once.Run();
            once.Again();
            Check(once.IsOver && once.Off, "everything else has one chance, as before");
        }

        private static void PartsMissing()
        {
            Check(InWords.Some(new[] { "a" }) == "a" && InWords.Some(new[] { "a", "b" }) == "a and b" && InWords.Some(new[] { "a", "b", "c", "d" }) == "a, b, c and d"
                  && InWords.Some(new[] { "a", "b", "c", "d", "e" }) == "a, b, c and 2 more", "lists are words");

            var match = new MatchDescription();
            Check(!match.Make().Partial && match.Make("left on hole 2").PartialReason == "left on hole 2" && match.WhyPartial(null) == null, "a whole match says nothing");
            match.Lacks(GameAccess.ExitCause);
            Check(!match.Make().Partial, "nor does one in which only the reason for leaving couldn't be told");
            match.Lacks("recording animations");
            match.Lacks("recording animations");
            ReplayInfo info = match.Make();
            Check(info.Partial && info.PartialReason == "without animations" && RowText.Tag(info, "") == "Partial: without animations", "one without its animations says so in the list: " + RowText.Tag(info, ""));
            match.Lacks("recording spring boots");
            Check(match.Make("left on hole 2").PartialReason == "left on hole 2, without animations and spring boots", "after what else is wrong with it");
            foreach (GameAccess.Need need in GameAccess.Needs)
                match.Lacks(need.Feature);
            string all = match.Make("joined on hole 4, left on hole 4").PartialReason;
            Check(all.Length < 120 && all.EndsWith(" more"), "a lot of it stays short: " + all);

            // What was written before the game closed keeps it, too.
            var file = new MemoryStream();
            var lacking = new MatchDescription();
            lacking.Lacks("recording balls");
            using (var pump = new SegmentPump(() => new KeptStream(file), lacking.Make()))
                pump.StartHole(0, new HoleInfo(), new SegmentData(), lacking.Make());
            string path = Sample.TempPath("sbgreplay");
            File.WriteAllBytes(path, file.ToArray());
            using ReplayReader reader = ReplayReader.Open(path);
            Check(reader.Info.PartialReason == "the game closed, without balls", "a match that was cut off says both: " + reader.Info.PartialReason);
        }

        /// <summary>What was written can be read when it is closed.</summary>
        private sealed class KeptStream : MemoryStream
        {
            private readonly MemoryStream _to;

            internal KeptStream(MemoryStream to) => _to = to;

            protected override void Dispose(bool disposing)
            {
                if (disposing && _to.Length == 0)
                    WriteTo(_to);
                base.Dispose(disposing);
            }
        }

        private static void WordsAtTheStart()
        {
            Check(StartWords.Of(new string[0]) == null && StartWords.Of(new[] { GameAccess.ShowWalls, GameAccess.ExitCause, GameAccess.ListSounds }) == null, "what is said elsewhere, or hardly matters, isn't said at the menu");
            string matches = StartWords.Of(new[] { GameAccess.Matches, GameAccess.Balls }), list = StartWords.Of(new[] { GameAccess.ReplaysButton });
            Check(matches.StartsWith("Your matches can't be recorded in this version of the game."), matches);
            Check(list == "Replays can't be opened in this version of the game. Matches are still recorded. Look for an update of Replay Viewer.", list);
            Check(!StartWords.Of(new[] { GameAccess.Playback, GameAccess.Balls }).Contains("still recorded"), "nothing is promised when some of it isn't recorded");
            Check(StartWords.Of(new[] { GameAccess.Playback, GameAccess.Matches }).Contains("nothing is recorded"), "nothing works at all");
            string some = StartWords.Of(new[] { GameAccess.Outfits, GameAccess.Balls, GameAccess.ShowWalls });
            Check(some == "Not recorded in this version of the game: balls and outfits. Look for an update of Replay Viewer.", some);
            string most = StartWords.Of(GameAccess.Needs.Select(need => need.Feature).Distinct().Where(one => one != GameAccess.Matches && one.StartsWith("recording ")));
            Check(most.Length < 200, "and a lot of it stays short: " + most);
        }
    }
}
