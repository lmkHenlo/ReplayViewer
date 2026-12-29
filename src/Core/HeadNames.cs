using UnityEngine;

namespace ReplayViewer
{
    /// <summary>How the game shows a name over a head (NameTagUiSettings, UiSettings). All in metres but the size.</summary>
    internal struct NameStyle
    {
        /// <summary>Further from the camera than the first it fades, and at the second it is gone.</summary>
        internal float FadeStart, FadeEnd;
        /// <summary>How big it is from far away, next to 1 from near.</summary>
        internal float MinScale, MinSizeDistance, MaxSizeDistance;
        /// <summary>From a player's feet: as they are turned, and as the world is.</summary>
        internal Vector3 Local, World;
    }

    /// <summary>A name over a head at a moment, as the game works it out (NameTagUi).</summary>
    internal struct NameState
    {
        internal float Scale, Alpha;

        /// <param name="distance">From the camera, in metres.</param>
        internal static NameState At(in NameStyle style, float distance) => new NameState
        {
            Scale = Mathf.Lerp(1, style.MinScale, MarkerState.Part(style.MaxSizeDistance, style.MinSizeDistance, distance)),
            Alpha = 1 - MarkerState.Part(style.FadeStart, style.FadeEnd, distance),
        };
    }

    /// <summary>Whose names there are at a time, and where. It depends on the time alone.</summary>
    internal static class HeadNames
    {
        /// <summary>How high a head is, for a player who has no double.</summary>
        internal const float HeadHeight = 1.28f;

        /// <param name="own">The player whose own view it is, or null.</param>
        internal static bool Shows(EntityTrack player, EntityTrack own, int time) => !ReferenceEquals(player, own) && LastSeen.Shows(player, time);

        /// <summary>Whether a player sits in a cart. Only then is it of any use to know where the head of their double is.</summary>
        internal static bool Rides(EntityTrack player, int time)
        {
            if (!player.HasPlace)
                return false;
            player.Pose.At(time, out _, out _, out int cart, out _);
            return cart != 0;
        }

        /// <param name="head">Where the head of the player's double is, or null without one.</param>
        /// <returns>False for one who isn't anywhere.</returns>
        internal static bool StandsAt(HoleTimeline hole, EntityTrack player, int time, Vector3? head, in NameStyle style, out Vector3 place)
        {
            float size = Followed.SizeOf(player, time);
            bool isSomewhere = hole.PlaceOf(player, time, out place, out Quaternion turn);
            if (Rides(player, time))
            {
                // Whoever sits is lower, so there the game goes by the head.
                place = (head ?? place + size * HeadHeight * Vector3.up) + size * style.World;
                return isSomewhere || head != null;
            }
            place += size * style.World + turn * (size * style.Local);
            return isSomewhere;
        }

        /// <summary>The game's number of the team that a name has the colour of. 0 for none, and that is white.</summary>
        internal static int TeamOf(HoleTimeline hole, PlayerRecord player, EntityTrack track, int time) =>
            hole.Info.Mode != HoleInfo.Teams || player.Spectator ? 0 : ScreenTints.TeamOf(track.Step(StepKind.Team, 0)?.At(time) ?? 0);
    }
}
