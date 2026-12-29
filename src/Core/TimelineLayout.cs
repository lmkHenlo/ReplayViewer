using System;

namespace ReplayViewer
{
    /// <summary>What an event's marks look like, in the list and on the time line: hits and knockouts, finishes, and the rest.</summary>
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

    /// <summary>The time line at the bottom: which place on it is which time.</summary>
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
    }
}
