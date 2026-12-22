using System;

namespace ReplayViewer
{
    /// <summary>A replay's unit of time: tenths of a millisecond since the hole started.</summary>
    internal static class Ticks
    {
        internal const int PerSecond = 10000;

        internal static int From(double seconds) => (int)Math.Round(seconds * PerSecond);

        internal static double ToSeconds(int ticks) => ticks / (double)PerSecond;
    }
}
