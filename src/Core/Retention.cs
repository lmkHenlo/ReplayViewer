using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>Which replays are over the number that is kept.</summary>
    internal static class Retention
    {
        /// <summary>
        /// Those that go, the oldest first. Only readable ones that were recorded here and aren't pinned are counted, and only
        /// those can go. One that may have been pinned is treated like one that is.
        /// </summary>
        /// <param name="keep">How many stay; 0 keeps all.</param>
        internal static List<ReplayEntry> Extra(IReadOnlyList<ReplayEntry> all, int keep)
        {
            var extra = new List<ReplayEntry>();
            if (keep <= 0)
                return extra;
            foreach (ReplayEntry one in all)
                if (one.RecordedHere && one.Problem == null && one.Info != null && !one.Info.Pinned && !one.IsDoubtful)
                    extra.Add(one);
            extra.Sort(NewestFirst);
            extra.RemoveRange(0, Math.Min(keep, extra.Count));
            extra.Reverse();
            return extra;
        }

        /// <summary>For readable ones. Those with the same start go by name, so that the order is always the same.</summary>
        internal static int NewestFirst(ReplayEntry a, ReplayEntry b)
        {
            int order = b.Info.StartedUtc.CompareTo(a.Info.StartedUtc);
            return order != 0 ? order : ByName(a, b);
        }

        internal static int ByName(ReplayEntry a, ReplayEntry b)
        {
            int order = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            return order != 0 ? order : string.CompareOrdinal(a.Name, b.Name);
        }
    }
}
