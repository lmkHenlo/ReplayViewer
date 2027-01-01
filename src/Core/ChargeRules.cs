using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What a swing is made with, as far as that changes what it is worth.</summary>
    internal enum SwingKind { Regular, RocketDriver, Giant }

    /// <summary>What the game's own settings say about how long things take to charge, and what a swing is worth.</summary>
    internal struct ChargeRules
    {
        /// <summary>
        /// How many seconds a swing is drawn back until it is as strong as it gets, how long it stays at just full on the way, and
        /// how far over full it goes.
        /// </summary>
        internal float SwingSeconds, SwingRest, SwingOver;
        /// <summary>The power of a swing that is hardly drawn back and of a full one, where that isn't 0 and 1.</summary>
        internal float RocketLeast, RocketFull, GiantLeast, GiantFull;
        internal float RailgunSeconds, FireballSeconds;

        /// <summary>When a swing is full, and stays so for a moment.</summary>
        private readonly float FullAfter => SwingSeconds * Mathf.Sqrt(1 / (1 + SwingOver));

        /// <summary>How far a swing is drawn back after so many seconds: 1 is full, and more is too strong. As PlayerGolfer has it.</summary>
        internal readonly float ChargeAfter(float seconds)
        {
            float full = FullAfter;
            if (seconds >= full && seconds <= full + SwingRest)
                return 1;
            float way = Mathf.Clamp01((seconds < full ? seconds : seconds - SwingRest) / SwingSeconds);
            return way * way * (1 + SwingOver);
        }

        /// <summary>After how many seconds a swing is drawn back so far, for the first time.</summary>
        internal readonly float SecondsFor(float charge) => SwingSeconds * Mathf.Sqrt(Mathf.Clamp(charge, 0, 1 + SwingOver) / (1 + SwingOver)) + (charge > 1 ? SwingRest : 0);

        /// <summary>What a charge is worth in percent, as the meter says it.</summary>
        internal readonly float Percent(SwingKind kind, float charge)
        {
            float power = kind == SwingKind.RocketDriver ? Between(RocketLeast, RocketFull, charge) : kind == SwingKind.Giant ? Between(GiantLeast, GiantFull, charge) : charge;
            return Mathf.Round(power * 100);
        }

        private static float Between(float least, float full, float charge) => charge > 1 ? full + (charge - 1) : Mathf.Lerp(least, full, charge);
    }
}
