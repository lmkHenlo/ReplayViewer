using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ReplayViewer
{
    /// <summary>What a row of the replay list says. Always in English, whatever the computer's language.</summary>
    internal static class RowText
    {
        /// <summary>What nearly every match is, so it isn't worth a word.</summary>
        internal const string UsualMode = "Free for all";
        private const string Older = "Older game version: holes may look different", Newer = "Newer game version: holes may look different";
        /// <summary>"SBG 1.5.1-868-steam": what comes after the build's number doesn't matter.</summary>
        private static readonly Regex _version = new Regex(@"(?<![0-9])([0-9]{1,9})\.([0-9]{1,9})\.([0-9]{1,9})(?:-([0-9]{1,9}))?", RegexOptions.CultureInvariant);

        /// <summary>"5 of 9 holes, 16 players" or "9 holes, teams, 8 players".</summary>
        internal static string Holes(ReplayInfo i)
        {
            string holes = i.Holes.Count < i.CourseHoles
                ? i.Holes.Count.ToString(CultureInfo.InvariantCulture) + " of " + HoleStats.Many(i.CourseHoles, "hole")
                : HoleStats.Many(i.Holes.Count, "hole");
            string mode = string.IsNullOrWhiteSpace(i.Mode) || i.Mode == UsualMode ? "" : ", " + i.Mode.ToLowerInvariant();
            return holes + mode + ", " + HoleStats.Many(i.PlayerCount, "player");
        }

        /// <summary>When it began, in this computer's time: "Today, 6:31 PM", "Dec 17" or "Dec 17, 2025".</summary>
        internal static string Date(DateTime utc, DateTime now)
        {
            DateTime then = utc.ToLocalTime();
            now = now.ToLocalTime();
            int days = (now.Date - then.Date).Days;
            if (days == 0 || days == 1)
                return (days == 0 ? "Today, " : "Yesterday, ") + then.ToString("h:mm tt", CultureInfo.InvariantCulture);
            return then.ToString(then.Year == now.Year ? "MMM d" : "MMM d, yyyy", CultureInfo.InvariantCulture);
        }

        /// <summary>How long it is: "31:20", or "1:02:03" from an hour on.</summary>
        internal static string Length(int seconds)
        {
            seconds = Math.Max(seconds, 0);
            string rest = (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
            int minutes = seconds / 60;
            return minutes < 60
                ? minutes.ToString(CultureInfo.InvariantCulture) + ":" + rest
                : (minutes / 60).ToString(CultureInfo.InvariantCulture) + ":" + (minutes % 60).ToString("00", CultureInfo.InvariantCulture) + ":" + rest;
        }

        /// <summary>
        /// What is special about it: that it isn't whole, or else that it is from another version of the game. Empty when nothing
        /// is.
        /// </summary>
        internal static string Tag(ReplayInfo i, string gameVersion)
        {
            if (i.Partial)
                return string.IsNullOrEmpty(i.PartialReason) ? "Partial" : "Partial: " + i.PartialReason;
            int order = Compare(i.GameVersion, gameVersion);
            return order < 0 ? Older : order > 0 ? Newer : "";
        }

        /// <summary>0 as well when one of them can't be made out.</summary>
        private static int Compare(string a, string b)
        {
            Match first = _version.Match(a ?? ""), second = _version.Match(b ?? "");
            for (int part = 1; part <= 4 && first.Groups[part].Success && second.Groups[part].Success; part++)
            {
                int order = Number(first.Groups[part]).CompareTo(Number(second.Groups[part]));
                if (order != 0)
                    return order;
            }
            return 0;
        }

        private static int Number(Group digits) => int.Parse(digits.Value, NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
