using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// How to bring a particle system to an age: start over if asked, let it emit for so many seconds, stop it, and let what
    /// it has emitted go on for so many more.
    /// </summary>
    internal struct AgeStep
    {
        internal bool Restart;
        internal float Emit, Fade;
    }

    /// <summary>
    /// Works out how particles get to where they were at a moment. They can't go back, so that means starting over, and for a
    /// loop that has been running for minutes, starting over close enough to that moment. All times are in seconds since the
    /// system started.
    /// </summary>
    internal static class AgePlan
    {
        /// <summary>Further ahead than this is a jump. What took so long isn't worth going through.</summary>
        internal const float MostAhead = 1;
        private const float LongestWindow = 10, ShortestWindow = .1f;
        /// <summary>How far, as a part of a round, a window may be from a whole number of them.</summary>
        private const float Even = .01f;

        /// <param name="from">The age it is at. Below 0 when it shows nothing of this start.</param>
        /// <param name="stoppedAt">When it stopped emitting, or a time that is never reached.</param>
        /// <param name="window">For one that loops, see <see cref="Window"/>.</param>
        /// <param name="delay">How long one that loops waits before it emits. It does that again when it starts over.</param>
        internal static AgeStep For(float from, float to, float stoppedAt, bool loops, float window, float delay = 0)
        {
            bool restart = !(from >= 0 && from <= to && to - from <= MostAhead);
            if (restart)
                // Counted back from when it stopped: from then on nothing changes any more in what there was.
                from = loops ? Math.Max((float)Math.Floor((Math.Min(to, stoppedAt) - delay) / window) - 1, 0) * window : 0;
            return new AgeStep { Restart = restart, Emit = Math.Max(Math.Min(to, stoppedAt) - from, 0), Fade = Math.Max(to - Math.Max(from, stoppedAt), 0) };
        }

        /// <summary>
        /// How far back a loop has to start for everything that shows to be there: as many of its rounds as its longest
        /// particle lives, so that what comes in bursts comes when it did. 10 seconds at most: what lives longer is one
        /// particle that is there all the time.
        /// </summary>
        internal static float Window(float duration, float life)
        {
            // Not a number is no length either.
            duration = duration > 0 ? duration : ShortestWindow;
            life = life > ShortestWindow ? life : ShortestWindow;
            double window = Math.Max(Math.Ceiling(life / (double)duration - Even), 1) * duration;
            if (window <= LongestWindow)
                return (float)window;
            return duration < LongestWindow ? (float)Math.Floor(LongestWindow / (double)duration) * duration : LongestWindow;
        }

        /// <summary>The window of several loops that start over together: whole rounds of each. 0 when there is none.</summary>
        internal static float SharedWindow(IReadOnlyList<float> durations, float life)
        {
            float longest = 0;
            bool same = true;
            foreach (float duration in durations)
            {
                same &= duration == durations[0];
                longest = Math.Max(longest, duration);
            }
            if (same)
                return Window(longest, life);
            if (!(longest > ShortestWindow))
                return 0;
            for (int rounds = 1; rounds * longest <= LongestWindow; rounds++)
                if (rounds * longest >= life && AreWhole(rounds * longest, durations))
                    return rounds * longest;
            return 0;
        }

        private static bool AreWhole(float window, IReadOnlyList<float> durations)
        {
            foreach (float duration in durations)
            {
                double rounds = window / (double)duration;
                if (!(Math.Abs(rounds - Math.Round(rounds)) < Even))
                    return false;
            }
            return true;
        }

        /// <summary>How many of them there is time for. The first always plays, whatever it costs.</summary>
        internal static int Affordable(IReadOnlyList<float> costsNewestFirst, float limitMs)
        {
            float total = 0;
            for (int i = 0; i < costsNewestFirst.Count; i++)
                if ((total += costsNewestFirst[i]) > limitMs && i > 0)
                    return i;
            return costsNewestFirst.Count;
        }
    }
}
