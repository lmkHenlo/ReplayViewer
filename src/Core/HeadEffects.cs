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
        /// <summary>How far from the head those over it are at most, for somebody of the usual size, in metres: to the side, over the eyes, and below the head, as some may hang
        /// where it is and only draw higher up.</summary>
        private const float Beside = .5f, Over = 1.5f, Below = .4f;
        /// <summary>What isn't further from the eyes than this is near them.</summary>
        private const float Near = 1;

        internal static bool Concerns(string key) => Array.IndexOf(OnHead, key) >= 0 || Array.IndexOf(OverHead, key) >= 0;

        /// <summary>Whether an effect would be in the way of a player's own eyes.</summary>
        /// <param name="head">Where that player's head is.</param>
        /// <param name="size">How many times as big as others they are.</param>
        internal static bool Hides(HoleTimeline hole, EntityTrack effect, int time, int player, Vector3 head, float size)
        {
            int carrier = CarrierOf(effect, time);
            if (Array.IndexOf(OnHead, effect.Key) >= 0)
                return carrier == player;
            if (Array.IndexOf(OverHead, effect.Key) < 0 || carrier != 0 || !hole.PlaceOf(effect, time, out Vector3 at, out _))
                return false;
            Vector3 off = (at - head) / size;
            return off.x * off.x + off.z * off.z <= Beside * Beside && off.y >= -Below && off.y <= EyeLook.Height - HeadNames.HeadHeight + Over;
        }

        /// <summary>For the check report: whether an effect that is drawn is near a player's eyes and may be theirs.</summary>
        internal static bool IsNear(HoleTimeline hole, EntityTrack effect, int time, int player, Vector3 eyes, float size)
        {
            int carrier = CarrierOf(effect, time);
            return (carrier == player || carrier == 0) && hole.PlaceOf(effect, time, out Vector3 at, out _) && (at - eyes).magnitude <= Near * size;
        }

        /// <summary>Whom an effect hangs on: 0 for nobody, and for what is nowhere.</summary>
        internal static int CarrierOf(EntityTrack effect, int time)
        {
            if (!effect.HasPlace)
                return 0;
            effect.Pose.At(time, out _, out _, out int carrier, out _);
            return carrier;
        }
    }
}
