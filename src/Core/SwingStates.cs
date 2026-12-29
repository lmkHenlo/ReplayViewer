using System;
using System.Linq;
using System.Text;

namespace ReplayViewer
{
    /// <summary>What the player's animator says about a swing. It is saved of everyone.</summary>
    internal static class SwingStates
    {
        /// <summary>The slot of the animator's numbers that says how far a swing is drawn back.</summary>
        internal const int Charge = 16;
        /// <summary>The layer that draws back, and the one that swings.</summary>
        internal const int Arms = 1, Body = 0;

        /// <summary>The states of the arms while they draw back or hold it.</summary>
        internal static readonly int[] Charging =
            Of("Upper body.Swing.", "Charge swing.Charge regular swing", "Fully charged swing cycle.Fully charged regular swing", "Charge swing.Charge putt", "Fully charged swing cycle.Fully charged putt");
        /// <summary>The states of the body from when a swing is let go.</summary>
        internal static readonly int[] Swinging = Of("Base Layer.Grounded.Swing.", "Rocket driver swing",
            "Regular swing.25% swing", "Regular swing.50% swing", "Regular swing.75% swing", "Regular swing.100% swing", "Putt.25% swing", "Putt.50% swing", "Putt.75% swing", "Putt.100% swing");

        /// <summary>What the engine knows states by.</summary>
        internal static int[] Of(string group, params string[] names) => names.Select(name =>
        {
            byte[] text = Encoding.ASCII.GetBytes(group + name);
            return unchecked((int)Crc32.Of(text, 0, text.Length));
        }).ToArray();

        /// <summary>The number stays as it was after a swing, so only the animation tells whether the next one is drawn back.</summary>
        internal static bool IsCharging(EntityTrack player, int time)
        {
            if (!(player.Anim(0, Arms) is AnimTrack arms))
                return false;
            arms.At(time, out AnimPose pose);
            return Is(Charging, pose.State, pose.Next);
        }

        internal static bool IsCharging(in AnimSample arms) => Is(Charging, arms.State, arms.Next);

        /// <summary>Whether a swing was let go and the body still follows it.</summary>
        internal static bool IsSwinging(EntityTrack player, int time)
        {
            if (!(player.Anim(0, Body) is AnimTrack body))
                return false;
            body.At(time, out AnimPose pose);
            return Is(Swinging, pose.State, pose.Next);
        }

        internal static bool IsSwinging(in AnimSample body) => Is(Swinging, body.State, body.Next);

        /// <param name="next">What it is changing to, or 0. That counts then.</param>
        internal static bool Is(int[] states, int state, int next) => Array.IndexOf(states, next != 0 ? next : state) >= 0;
    }
}
