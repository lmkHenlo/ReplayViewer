using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The game's effects that go with a player's head. Through that player's own eyes they would be right in front of the camera,
    /// where the game never shows them.
    /// </summary>
    internal static class HeadEffects
    {
        /// <summary>The game's names (VfxType) of those that hang on the head: stars, being blinded, startled or eating.</summary>
        internal static readonly string[] OnHead = { "KnockedOut", "KnockedOutEnd", "CharacterFlashed", "AirhornPlayerTriggered", "JumboBurgerEat" };
        /// <summary>And of those over it, which follow it without hanging on anything, so that a recording doesn't say whose they are.</summary>
        internal static readonly string[] OverHead = { "FirstPlaceCrown", "Dominated", "Rivalry" };
        /// <summary>How far from the head they are at most, for somebody of the usual size, in metres: to the side, and over the eyes.</summary>
        private const float Beside = .5f, Over = 1.5f;

        internal static bool Concerns(string key) => Array.IndexOf(OnHead, key) >= 0 || Array.IndexOf(OverHead, key) >= 0;

        /// <summary>Whether an effect would be in the way of a player's own eyes.</summary>
        /// <param name="head">Where that player's head is.</param>
        /// <param name="size">How many times as big as others they are.</param>
        internal static bool Hides(HoleTimeline hole, EntityTrack effect, int time, int player, Vector3 head, float size)
        {
            if (!effect.HasPlace)
                return false;
            effect.Pose.At(time, out _, out _, out int carrier, out _);
            if (Array.IndexOf(OnHead, effect.Key) >= 0)
                return carrier == player;
            if (Array.IndexOf(OverHead, effect.Key) < 0 || carrier != 0 || !hole.PlaceOf(effect, time, out Vector3 at, out _))
                return false;
            Vector3 off = (at - head) / size;
            return off.x * off.x + off.z * off.z <= Beside * Beside && off.y >= 0 && off.y <= EyeLook.Height - HeadNames.HeadHeight + Over;
        }
    }
}
