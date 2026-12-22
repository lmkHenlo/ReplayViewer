using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The rules for the time between two samples. A value is saved when it changed, once in a sampling interval at most,
    /// so a long time without a sample means that it stood still.
    /// </summary>
    internal static class Stretch
    {
        /// <summary>With more ticks than this between two samples, nothing changed until just before the second.</summary>
        internal const int Quiet = Ticks.PerSecond / 12;
        /// <summary>The ticks from one sample to the next while a value changes. The camera and the screen are saved more often.</summary>
        internal const int Interval = 333, CameraInterval = 167;

        /// <summary>For how many ticks before the second sample the value was moving.</summary>
        internal static int Moving(int from, int to, int interval) => to - from > Quiet ? interval : to - from;

        /// <summary>How much of the way from one sample to the next is behind at a time between them: 0 while it is quiet.</summary>
        internal static float Fraction(int from, int to, int time, int interval)
        {
            int moving = Moving(from, to, interval), passed = time - (to - moving);
            return passed > 0 ? passed / (float)moving : 0;
        }

        /// <summary>
        /// The speed at a sample, from the ways to both sides of it and the ticks they took. The nearer side counts for
        /// more. At most three times the slower side's: more would swing out past the samples.
        /// </summary>
        internal static Vector3 Speed(Vector3 before, float ticksBefore, Vector3 after, float ticksAfter)
        {
            before /= ticksBefore;
            after /= ticksAfter;
            Vector3 speed = (before * ticksAfter + after * ticksBefore) / (ticksBefore + ticksAfter);
            float length = speed.magnitude, most = 3 * Mathf.Min(before.magnitude, after.magnitude);
            return length > most ? speed * (most / length) : speed;
        }
    }
}
