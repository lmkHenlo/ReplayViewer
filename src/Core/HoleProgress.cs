using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The bar that says how far each player is on the way to the hole.</summary>
    internal static class HoleProgress
    {
        /// <summary>0 at the tee and 1 at the hole, as the game has it (HoleProgressBarPlayerEntryUi).</summary>
        /// <param name="longest">How far the tee is from the hole. Without one everyone is at the end.</param>
        internal static float Place(Vector3 player, Vector3 cup, float longest)
        {
            float far = Vector3.Distance(player, cup) / longest;
            return longest > 0 && !float.IsNaN(far) ? 1 - Mathf.Clamp01(far) : 1;
        }

        /// <summary>
        /// How far the tee is from the hole: the nearest that is in use, as in the game. One is once there are enough players
        /// (GolfTeeManager.UpdateActivePlatforms), and stays so when some leave.
        /// </summary>
        /// <param name="tees">How far each is from the hole, and from how many players on it is used.</param>
        /// <returns>Without any tee, how far away the furthest player was at first. 0 without one either.</returns>
        internal static float LongestWay(List<(float Way, int Players)> tees, HoleTimeline hole, Vector3 cup)
        {
            int players = hole.Info.Players.FindAll(player => !player.Spectator).Count;
            float used = float.PositiveInfinity, any = float.PositiveInfinity, furthest = 0;
            foreach ((float way, int least) in tees)
            {
                any = Mathf.Min(any, way);
                if (least <= players)
                    used = Mathf.Min(used, way);
            }
            if (!float.IsInfinity(any))
                return float.IsInfinity(used) ? any : used;
            foreach (EntityTrack thing in hole.Entities)
                if (thing.Kind == EntityKind.Player && thing.HasPlace)
                    furthest = Mathf.Max(furthest, Vector3.Distance(thing.Pose.Values[0].P, cup));
            return furthest;
        }

        /// <summary>Whether a player is on the bar: here, playing, and not done with the hole.</summary>
        /// <param name="watches">They are in the match only to watch.</param>
        internal static bool IsOn(EntityTrack player, bool watches, int time) => !watches && player.Here(time) && player.HasPlace && !IsDone(player, time);

        /// <summary>Whether a player has holed out or is out.</summary>
        internal static bool IsDone(EntityTrack player, int time) => (player.Step(StepKind.Result, 0)?.At(time) ?? 0) > 0;
    }

    /// <summary>
    /// A colour for each player of a hole, for those without a picture. The game has none, as it tells players apart by their pictures.
    /// </summary>
    internal static class PlayerColours
    {
        /// <summary>From one hue to the next, as a part of the circle: neighbours are far apart, and none comes again.</summary>
        private const double Step = .61803398875;

        /// <param name="number">The player's place in the hole's list.</param>
        internal static Color Of(int number)
        {
            double hue = (.58 + number * Step) % 1 * 6;
            float strength = number / 8 % 2 == 0 ? .75f : .5f;
            float Part(double from)
            {
                double away = System.Math.Abs((hue - from + 9) % 6 - 3);
                return 1 - strength * (1 - Mathf.Clamp01((float)(2 - away)));
            }
            return new Color(Part(0), Part(2), Part(4));
        }
    }
}
