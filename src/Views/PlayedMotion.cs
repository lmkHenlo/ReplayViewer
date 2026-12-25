using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The animations of a copy of the display. Each animator there plays one state in each layer from when it comes on, so how
    /// long ago that was says all of how it looks.
    /// </summary>
    internal sealed class PlayedMotion
    {
        private struct Layer
        {
            internal Animator Animator;
            internal int Index, State;
            /// <summary>In seconds.</summary>
            internal float Length;
            internal bool Loops;
        }

        private readonly List<Layer> _layers = new List<Layer>();
        private readonly List<Animator> _animators = new List<Animator>();

        /// <param name="shown">Has to be on, as only then an animator knows its states.</param>
        internal PlayedMotion(GameObject shown)
        {
            foreach (Animator animator in shown.GetComponentsInChildren<Animator>(true))
            {
                if (animator.runtimeAnimatorController == null || !animator.isActiveAndEnabled)
                    continue;
                animator.Rebind();
                animator.Update(0);
                _animators.Add(animator);
                for (int i = 0; i < animator.layerCount; i++)
                {
                    AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(i);
                    _layers.Add(new Layer { Animator = animator, Index = i, State = state.fullPathHash, Length = state.length, Loops = state.loop });
                }
                // Only what is played here counts.
                animator.speed = 0;
            }
        }

        /// <param name="since">Seconds since it came on. Endless when that isn't known.</param>
        internal void Show(float since)
        {
            foreach (Layer layer in _layers)
                layer.Animator.Play(layer.State, layer.Index, PhaseOf(since, layer.Length, layer.Loops));
        }

        /// <summary>
        /// Plays another state than the usual, for those that react to something. Some have it in a layer of its own, and some
        /// beside the usual one.
        /// </summary>
        internal static void Show(Animator animator, string state, float since, float length)
        {
            int hash = Animator.StringToHash(state);
            for (int i = 0; i < animator.layerCount; i++)
                if (animator.HasState(i, hash))
                {
                    animator.Play(hash, i, PhaseOf(since, length, false));
                    return;
                }
        }

        /// <summary>To be called once all states are set: the parts have to be in place in this frame.</summary>
        internal void Apply()
        {
            foreach (Animator animator in _animators)
                animator.Update(0);
        }

        private static float PhaseOf(float since, float length, bool loops)
        {
            if (length <= 0)
                return 0;
            if (loops)
                return float.IsInfinity(since) ? 0 : since / length;
            return Mathf.Clamp01(since / length);
        }
    }
}
