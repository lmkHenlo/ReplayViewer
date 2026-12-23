using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>What a particle system is like, as far as it matters for when it shows something. In seconds.</summary>
    internal struct ParticleFacts
    {
        internal bool Loops;
        /// <summary>What it emits can be seen. Many only hold others together.</summary>
        internal bool Draws;
        /// <summary>Its particles don't go along with what it is on, or it emits by how far that goes.</summary>
        internal bool StaysBehind;
        /// <summary>How long it waits, how long it then emits or how long a round is, and how long a particle lives at most.</summary>
        internal float Delay, Duration, Life;
        /// <summary>Which system of the same thing it gets its particles from, or -1: then it starts nothing by itself.</summary>
        internal int FedBy;

        /// <summary>When it is over after a start that nothing stops, unless it loops.</summary>
        internal readonly float Length => Delay + Duration + Life;
    }

    /// <summary>
    /// One time that a particle system played: from when, until when it emitted, and until when anything of it can be seen.
    /// In ticks. It is worked out from what was recorded of the system (<see cref="ParticleState"/>).
    /// </summary>
    internal readonly struct ParticleRun
    {
        internal const int Never = int.MaxValue;
        /// <summary>
        /// A start or stop is seen when its thing has its next turn, 30 times a second, so two things that happened together
        /// can be this far apart.
        /// </summary>
        private const int Late = 2 * Stretch.Interval;

        internal readonly int Start;
        /// <summary>When it was made to stop. That it comes to its end by itself is no stop.</summary>
        internal readonly int Stop;
        /// <summary>From then on nothing of it shows: it is over, or was cleared or switched off.</summary>
        internal readonly int End;

        internal ParticleRun(int start, int stop, int end)
        {
            Start = start;
            Stop = stop;
            End = end;
        }

        /// <summary>All the times that a system played, in order. None overlap.</summary>
        /// <param name="steps">Null when it never did.</param>
        /// <param name="shown">Whether it and each of what it is in was on. Null for one that always was.</param>
        /// <param name="above">
        /// When the system above it played, or null. One is nearly always started with all that are below it. How the recording
        /// looks then depends on whether a system that is still waiting counts as emitting, so what comes soon enough after the
        /// one above has started with it.
        /// </param>
        internal static ParticleRun[] Of(StepTrack steps, in ParticleFacts facts, IReadOnlyList<StepTrack> shown, ParticleRun[] above)
        {
            if (steps == null)
                return Array.Empty<ParticleRun>();
            var runs = new List<ParticleRun>();
            for (int i = 0, next; i < steps.Count; i = next)
            {
                ParticleState first = ParticleState.Of(steps.Values[i].Value);
                next = i + 1;
                while (next < steps.Count && ParticleState.Of(steps.Values[next].Value).Starts == first.Starts)
                    next++;
                if (!first.Emitting)
                    continue;
                int start = steps.Times[i], end, stop = Never;
                bool cleared = false;
                for (int step = i + 1; step < next && stop == Never; step++)
                {
                    ParticleState state = ParticleState.Of(steps.Values[step].Value);
                    if (state.Emitting)
                        continue;
                    stop = steps.Times[step];
                    cleared = state.Cleared;
                }
                end = OffAfter(shown, start);
                if (end <= start)
                    continue;
                start = StartOf(start, facts.Delay, above);
                // It stops emitting by itself then, and nothing may be left of it by that time.
                if (!facts.Loops && stop >= After(start, facts.Delay + facts.Duration) - Late)
                    stop = Never;
                else if (cleared)
                    end = Math.Min(end, stop);
                // Starting again ends what was before.
                if (runs.Count > 0 && runs[runs.Count - 1].End > start)
                    runs[runs.Count - 1] = new ParticleRun(runs[runs.Count - 1].Start, runs[runs.Count - 1].Stop, start);
                runs.Add(new ParticleRun(start, stop, Math.Min(end, OverAt(start, stop, facts))));
            }
            return runs.ToArray();
        }

        /// <summary>Which of them is on at a time, or -1.</summary>
        internal static int At(ParticleRun[] runs, int time)
        {
            int last = LastBy(runs, time);
            return last >= 0 && time < runs[last].End ? last : -1;
        }

        /// <summary>
        /// When something is different for the first time after a time: another run begins, or the one that is on stops or
        /// ends. <see cref="Never"/> when nothing is.
        /// </summary>
        internal static int NextChange(ParticleRun[] runs, int time)
        {
            int last = LastBy(runs, time), next = last + 1 < runs.Length ? runs[last + 1].Start : Never;
            if (last < 0)
                return next;
            if (runs[last].Stop > time)
                next = Math.Min(next, runs[last].Stop);
            return runs[last].End > time ? Math.Min(next, runs[last].End) : next;
        }

        /// <summary>Which of them started last by a time, or -1.</summary>
        private static int LastBy(ParticleRun[] runs, int time)
        {
            int low = 0, high = runs.Length - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (runs[middle].Start <= time)
                    low = middle + 1;
                else
                    high = middle - 1;
            }
            return high;
        }

        /// <summary>When its last particle is gone by itself.</summary>
        internal static int OverAt(int start, int stop, in ParticleFacts facts)
        {
            int emits = facts.Loops ? stop : Math.Min(stop, After(start, facts.Delay + facts.Duration));
            return emits == Never ? Never : After(emits, facts.Life);
        }

        /// <summary>So many seconds after a time. What isn't a number is no time at all.</summary>
        internal static int After(int time, float seconds) =>
            seconds > 0 ? (int)Math.Min(time + (double)seconds * Ticks.PerSecond, Never) : time;

        private static int StartOf(int start, float delay, ParticleRun[] above)
        {
            int last = above == null ? -1 : LastBy(above, start);
            return last >= 0 && start <= After(above[last].Start, delay) + (long)Late ? above[last].Start : start;
        }

        /// <summary>When any of several things is first off from a time on, or <see cref="Never"/>.</summary>
        /// <param name="shown">Null for ones that always are on.</param>
        internal static int OffAfter(IReadOnlyList<StepTrack> shown, int time)
        {
            int first = Never;
            for (int i = 0; i < shown?.Count; i++)
                first = Math.Min(first, OffAfter(shown[i], time));
            return first;
        }

        /// <summary>The same for one.</summary>
        private static int OffAfter(StepTrack shown, int time)
        {
            if (shown == null)
                return Never;
            int i = shown.Find(time);
            if (i >= 0 && shown.Values[i].Value == 0)
                return time;
            for (i++; i < shown.Count; i++)
                if (shown.Values[i].Value == 0)
                    return shown.Times[i];
            return Never;
        }
    }
}
