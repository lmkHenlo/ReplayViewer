using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>What an event's dot and its marker look like: hits and knockouts, finishes, and the rest.</summary>
    internal enum EventColour { Hit, Finish, Other }

    internal static class EventColours
    {
        internal static EventColour Of(in MatchEvent e)
        {
            switch (EventList.GroupOf(e.Kind))
            {
                case EventGroup.Hits:
                    return EventColour.Hit;
                case EventGroup.Knockouts:
                    // Falling into the water is nobody's hit.
                    return EventWords.IsNobodysDoing(e) ? EventColour.Other : EventColour.Hit;
                case EventGroup.Scores:
                    return EventColour.Finish;
                default:
                    return EventColour.Other;
            }
        }
    }

    /// <summary>The time line at the bottom: which place on it is which time, and where its markers go.</summary>
    internal static class TimelineLayout
    {
        /// <param name="x">From the left end of the line. Past an end it is that end.</param>
        /// <returns>In ticks.</returns>
        internal static int TimeAt(float x, float width, int length)
        {
            if (!(width > 0) || !(x > 0) || length <= 0)
                return 0;
            return (int)Math.Round(Math.Min(x / (double)width, 1) * length);
        }

        internal static float XOf(int time, float width, int length) =>
            length <= 0 || time <= 0 ? 0 : (float)(Math.Min(time / (double)length, 1) * width);

        /// <summary>Minutes and seconds, and hours when there are any.</summary>
        internal static string Clock(int time)
        {
            int seconds = Math.Max(time, 0) / Ticks.PerSecond;
            return seconds < 3600 ? FormattableString.Invariant($"{seconds / 60}:{seconds % 60:00}") : FormattableString.Invariant($"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}");
        }

        /// <summary>
        /// Where the marker of each event goes: at its time, moved aside as little as it takes to keep all of them apart. When
        /// there are more than fit, those next to each other share a marker.
        /// </summary>
        /// <param name="events">In order of time.</param>
        /// <param name="minGap">How far two markers are apart at least.</param>
        internal static float[] Markers(IReadOnlyList<MatchEvent> events, float width, int length, float minGap)
        {
            var places = new float[events.Count];
            int most = (int)(width / minGap) + 1;
            if (events.Count <= most)
                Spread(events, width, length, minGap, places);
            else
            {
                float step = most > 1 ? width / (most - 1) : 0;
                for (int i = 0; i < places.Length; i++)
                    places[i] = step == 0 ? 0 : (float)Math.Round(XOf(events[i].Time, width, length) / step) * step;
            }
            return places;
        }

        /// <summary>
        /// With the gaps taken out, places may be equal but not go back. Neighbours that would are put together where they are
        /// on average, which is the nearest that all of them can be to their own times.
        /// </summary>
        private static void Spread(IReadOnlyList<MatchEvent> events, float width, int length, float gap, float[] places)
        {
            int count = places.Length, groups = 0;
            var sums = new double[count];
            var sizes = new int[count];
            for (int i = 0; i < count; i++)
            {
                sums[groups] = XOf(events[i].Time, width, length) - (double)i * gap;
                sizes[groups++] = 1;
                for (; groups > 1 && sums[groups - 2] / sizes[groups - 2] > sums[groups - 1] / sizes[groups - 1]; groups--)
                {
                    sums[groups - 2] += sums[groups - 1];
                    sizes[groups - 2] += sizes[groups - 1];
                }
            }
            double last = width - (count - 1) * (double)gap;
            for (int group = 0, i = 0; group < groups; group++)
            {
                double at = Math.Min(Math.Max(sums[group] / sizes[group], 0), last);
                for (int end = i + sizes[group]; i < end; i++)
                    places[i] = (float)(at + (double)i * gap);
            }
        }
    }
}
