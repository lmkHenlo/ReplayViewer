using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer.Dev
{
    /// <summary>The lines on screen: how long each stays, how many there are, and that they work with no screen.</summary>
    internal static partial class Tests
    {
        private static void NoticesTests()
        {
            Lists();
            MissingThingsAreSaidOnce();
        }

        private static void MissingThingsAreSaidOnce()
        {
            var log = new NoticeLog();
            Check(Enumerable.Range(0, 50).Count(_ => log.First("model:Hover board")) == 1 && log.First("effect:Confetti"), "fifty missing hover boards make one line");
            log = new NoticeLog();
            Check(Enumerable.Range(0, 5000).Count(i => log.First("model:" + i)) == NoticeLog.Most && !log.First("model:0"), "a file full of things nobody has ever seen doesn't fill the screen");

            List<string> lines = Logged(() =>
            {
                Notices.NewReplay();
                Notices.SayOnce("model:Hover board", "No Hover board.");
                Notices.SayOnce("model:Hover board", "No Hover board.");
                Notices.NewReplay();
                Notices.SayOnce("model:Hover board", "No Hover board.");
            });
            Check(lines.SequenceEqual(new[] { "Info: No Hover board.", "Info: No Hover board." }), "once for each replay: " + string.Join(" | ", lines));
        }

        private static void Lists()
        {
            var list = new NoticeList();
            string Lines(double now) => string.Join("|", list.At(now));
            Check(Lines(0) == "", "nothing to show at first");
            list.Add("one", 10);
            list.Add("two", 12);
            Check(Lines(12) == "one|two", "the newest is at the bottom: " + Lines(12));
            Check(Lines(15.9) == "one|two" && Lines(16.1) == "two" && Lines(18.1) == "", "each stays for 6 seconds");

            list.Add("one", 20);
            list.Add("two", 21);
            list.Add("one", 24);
            Check(Lines(24) == "one|two", "the same line again isn't added: " + Lines(24));
            Check(Lines(28) == "one" && Lines(30.1) == "", "it only gets its time anew: " + Lines(28));

            foreach (string line in new[] { "a", "b", "c", "d", "e" })
                list.Add(line, 40);
            Check(Lines(40) == "b|c|d|e", "at most four at once, the newest: " + Lines(40));
            list.Add("", 41);
            list.Add(null, 41);
            Check(Lines(41) == "b|c|d|e", "nothing isn't a line");

            list.Add("first event", 60);
            list.Add("other", 60);
            list.Add("second event", 61, "first event");
            Check(Lines(61) == "other|second event", "a line can take the place of one that it makes useless: " + Lines(61));
            list.Add("second event", 63, "second event");
            list.Add("third event", 64, "long gone");
            Check(Lines(66.5) == "second event|third event", "the same again stays, and one that has gone already isn't missed: " + Lines(66.5));
            list.Remove("second event");
            list.Remove("second event");
            list.Remove(null);
            Check(Lines(67) == "third event", "one that isn't so any more can be taken away: " + Lines(67));

            List<string> lines = Logged(() =>
            {
                Notices.Say("This replay ends early.");
                Notices.Show("Already logged.");
            });
            Check(lines.SequenceEqual(new[] { "Info: This replay ends early." }), "with no screen a line is still logged, and one that was logged already isn't again: " + string.Join(" | ", lines));
        }
    }
}
