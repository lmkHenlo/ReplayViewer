using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>How one kind of effect is saved. That depends on what is on it alone, so it is worked out once for each kind.</summary>
    internal sealed class EffectTraits
    {
        /// <summary>In seconds.</summary>
        internal const float Longest = 30;

        /// <summary>
        /// It plays once and is over. Some have a root that nobody sees and that loops, so the game never takes them back:
        /// what can't be seen doesn't count.
        /// </summary>
        internal readonly bool IsOnce;
        /// <summary>
        /// Nothing on it does anything but play particles once, so it is enough to know when and where. Every step of every
        /// player makes one.
        /// </summary>
        internal readonly bool IsBurst;
        /// <summary>How many seconds after its start nothing of it shows any more, if it plays once.</summary>
        internal readonly float Length;

        /// <param name="hasMore">There is something on it besides particles that matters.</param>
        /// <param name="hasTrail">It draws a trail for as long as it is told to.</param>
        /// <param name="showsMore">
        /// Something else can be seen, such as a scorch mark. The game goes by all of the particles then, those that nobody
        /// sees too.
        /// </param>
        internal EffectTraits(IReadOnlyList<ParticleFacts> systems, bool hasMore, bool hasTrail, bool showsMore)
        {
            IsOnce = !hasTrail;
            foreach (ParticleFacts system in systems)
            {
                if (!system.Draws && !showsMore)
                    continue;
                // What comes from another's particles starts when those end, at the latest, and again and again if they do.
                float length = system.Length;
                bool loops = system.Loops;
                int feeder = system.FedBy;
                for (int steps = 0; feeder >= 0 && feeder < systems.Count && steps < systems.Count; steps++)
                {
                    length += systems[feeder].Length;
                    loops = systems[feeder].Loops;
                    feeder = systems[feeder].FedBy;
                }
                IsOnce &= !loops;
                Length = Math.Max(Length, Math.Min(length, Longest));
            }
            IsBurst = IsOnce && !hasMore && !showsMore;
        }
    }
}
