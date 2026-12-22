using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What the engine knows the animator's numbers by.</summary>
    internal static partial class PlayerNumbers
    {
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
