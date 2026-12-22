using System;

namespace ReplayViewer
{
    /// <summary>A replay's unit of time: tenths of a millisecond since the hole started.</summary>
    internal static class Ticks
    {
        internal const int PerSecond = 10000;

        internal static int From(double seconds) => (int)Math.Round(seconds * PerSecond);

        internal static double ToSeconds(int ticks) => ticks / (double)PerSecond;

        /// <summary>Minutes, seconds and tenths, as a clock shows them: a tenth shows once it has begun.</summary>
        internal static string Clock(int ticks)
        {
            int tenths = Math.Max(ticks, 0) / (PerSecond / 10);
            return FormattableString.Invariant($"{tenths / 600}:{tenths / 10 % 60:00}.{tenths % 10}");
        }
    }
}
