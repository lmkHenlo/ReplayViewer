using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The numbers of the player's animator that a replay holds, by the animator's own names. A number's place here is its
    /// slot in the files: add new ones at the end only.
    /// </summary>
    internal static class PlayerNumbers
    {
        /// <summary>Wraps: an angle that goes on at -180 after 180.</summary>
        internal static readonly (string Name, bool Wraps)[] Slots =
        {
            ("Item aim pitch", false),
            ("Golf cart forward acceleration", false),
            ("Golf cart right acceleration", false),
            ("Golf cart steering", false),
            ("Smooth input forward", false),
            ("Smooth input right", false),
            ("Smoothed horizontal speed", false),
            ("Movement local yaw", true),
            ("Last grounded leading foot float", false),
            ("Strafe strength", false),
            ("Wading in water float", false),
            ("Water wading speed", false),
            ("Knockout hit flinch", false),
            ("Knockout roll normalized yaw", false),
            ("Knockout groundedness", false),
            ("Is grounded float", false),
            ("Swing charge", false),
        };

        private static int[] _hashes;

        /// <summary>The animator's hash of each name.</summary>
        internal static int[] Hashes
        {
            get
            {
                if (_hashes == null)
                {
                    var hashes = new int[Slots.Length];
                    for (int i = 0; i < hashes.Length; i++)
                        hashes[i] = Animator.StringToHash(Slots[i].Name);
                    _hashes = hashes;
                }
                return _hashes;
            }
        }
    }

    /// <summary>The parts of a player that a replay moves by themselves. The numbers are in the files.</summary>
    internal static class PlayerNodes
    {
        /// <summary>
        /// The lowest bone of the spine while the game straightens it. Only the sample's turn counts, and only while the
        /// part's <see cref="StepKind.Shown"/> is 1; otherwise the animation moves the bone.
        /// </summary>
        internal const uint Spine = 1;
        /// <summary>The parent of all bones. Only the sample's size counts: it is the player's.</summary>
        internal const uint Bones = 2;
    }
}
