using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Makes an animator show exactly what was recorded, at any moment: it stands still, and is told each time which state
    /// it is in, how far through, and what it is changing to.
    /// </summary>
    internal sealed class AnimatorDriver
    {
        /// <summary>How far off, in rounds, what it is changing to may be.</summary>
        private const float Close = .001f;

        private struct Layer
        {
            /// <summary>Null when nothing was recorded.</summary>
            internal AnimTrack Track;
            /// <summary>What it shows. State is 0 when it is left alone, and Next is 0 when it isn't changing.</summary>
            internal AnimPose Now;
            /// <summary>
            /// How much further, in rounds, the engine puts what it is changing to than it was told: it counts the part of
            /// the change that is behind as played. That is only known from trying.
            /// </summary>
            internal float MovedOn;
            /// <summary>The same for a whole change, from one state to the other, to get it right at once next time.</summary>
            internal float MovesOn;
            internal int From, To;
            internal bool Again;
        }

        private readonly Animator _animator;
        private readonly AnimationSets _sets;
        private readonly Layer[] _layers = new Layer[AnimationCapture.Layers];
        /// <summary>By slot. Null when nothing was recorded.</summary>
        private readonly NumberTrack[] _numbers = new NumberTrack[PlayerNumbers.Slots.Length];
        private RuntimeAnimatorController _set;
        private string _setName = "";
        private int _time;
        private bool _current;

        internal AnimatorDriver(Animator animator, EntityTrack player, AnimationSets sets)
        {
            _animator = animator;
            _sets = sets;
            _set = animator.runtimeAnimatorController;
            for (int i = 0; i < _layers.Length; i++)
                _layers[i].Track = player.Anim(0, i);
            for (int i = 0; i < _numbers.Length; i++)
                _numbers[i] = player.Number(i);
            StandStill();
        }

        /// <summary>To be called when the animator was switched off: it has lost all it was told.</summary>
        internal void Forget() => _current = false;

        /// <param name="set">The name of the set of animations.</param>
        internal void Show(int time, string set)
        {
            Use(set);
            if (_current && time == _time)
                return;
            _time = time;
            _current = true;

            int[] hashes = PlayerNumbers.Hashes;
            for (int i = 0; i < _numbers.Length; i++)
                if (_numbers[i] != null)
                    _animator.SetFloat(hashes[i], _numbers[i].At(time));
            for (int i = 0; i < _layers.Length; i++)
                Read(i, time);
            AnimatorHold.Set(_animator, _layers[0].Now, _layers[1].Now);
            // The first layer's is always 1.
            if (_layers[1].Track != null)
                _animator.SetLayerWeight(1, _layers[1].Now.Weight);

            bool changing = false;
            for (int i = 0; i < _layers.Length; i++)
            {
                ref AnimPose now = ref _layers[i].Now;
                if (now.State != 0)
                    _animator.Play(now.State, i, now.Phase);
                changing |= now.Next != 0;
            }
            if (changing)
                Change();
        }

        /// <summary>For the check report: compares what it shows, once it has run, with what it was told.</summary>
        internal void Check(AnimatorChecks checks)
        {
            for (int i = 0; i < _layers.Length; i++)
            {
                AnimPose now = _layers[i].Now;
                if (now.State == 0)
                    continue;
                AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(i);
                checks.State(now.State, now.Phase, state.fullPathHash, state.normalizedTime, _setName);
                if (now.Next != 0)
                    checks.Change(now.Next, now.Blend, _animator.GetNextAnimatorStateInfo(i).fullPathHash, _animator.GetAnimatorTransitionInfo(i).normalizedTime, _setName);
            }
        }

        private void Use(string name)
        {
            if (name == _setName)
                return;
            _setName = name;
            RuntimeAnimatorController set = _sets.Get(name);
            if (ReferenceEquals(set, _set))
                return;
            _set = set;
            // It starts anew with it, so never the same one again.
            _animator.runtimeAnimatorController = set;
            _current = false;
            StandStill();
        }

        /// <summary>Also after each new set: Unity doesn't say what of this one that starts anew keeps.</summary>
        private void StandStill()
        {
            _animator.speed = 0;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // Its events call the scripts of a real player, and the place comes from the recording.
            _animator.fireEvents = false;
            _animator.applyRootMotion = false;
            // It would warn of each number that an update has removed, every frame.
            _animator.logWarnings = false;
        }

        /// <summary>Works out what a layer shows at a time, of what this version of the game has.</summary>
        private void Read(int i, int time)
        {
            ref Layer layer = ref _layers[i];
            if (layer.Track == null)
                return;
            layer.Track.At(time, out AnimPose now);
            if (now.State == 0 || now.Next != 0 && !Has(i, now.Next))
                now.Next = 0;
            // The change is over.
            if (now.Next != 0 && now.Blend >= 1)
            {
                now.State = now.Next;
                now.Phase = now.NextPhase;
                now.Next = 0;
            }
            if (now.State != 0 && !Has(i, now.State))
                now.State = now.Next = 0;
            layer.Now = now;
            if (now.State == layer.From && now.Next == layer.To)
                return;
            layer.From = now.State;
            layer.To = now.Next;
            layer.MovesOn = 0;
        }

        private bool Has(int layer, int state)
        {
            if (_animator.HasState(layer, state))
                return true;
            _sets.Misses(state);
            return false;
        }

        /// <summary>Puts the layers that are changing in the middle of their change. Each has to be in its state for that first.</summary>
        private void Change()
        {
            _animator.Update(0);
            for (int i = 0; i < _layers.Length; i++)
                if (_layers[i].Now.Next != 0)
                {
                    _layers[i].MovedOn = _layers[i].MovesOn * _layers[i].Now.Blend;
                    Fade(i);
                }
            _animator.Update(0);

            bool again = false;
            for (int i = 0; i < _layers.Length; i++)
            {
                ref Layer layer = ref _layers[i];
                layer.Again = layer.Now.Next != 0 && IsOff(i);
                if (!layer.Again)
                    continue;
                again = true;
                _animator.Play(layer.Now.State, i, layer.Now.Phase);
            }
            if (!again)
                return;
            _animator.Update(0);
            for (int i = 0; i < _layers.Length; i++)
                if (_layers[i].Again)
                    Fade(i);
            _animator.Update(0);
        }

        private void Fade(int i)
        {
            ref Layer layer = ref _layers[i];
            _animator.CrossFade(layer.Now.Next, 1, i, layer.Now.NextPhase - layer.MovedOn, layer.Now.Blend);
        }

        /// <summary>Whether what a layer is changing to isn't where it should be. By how much counts for the next try.</summary>
        private bool IsOff(int i)
        {
            ref Layer layer = ref _layers[i];
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(i);
            float off = next.normalizedTime - layer.Now.NextPhase;
            if (next.fullPathHash != layer.Now.Next || !(Math.Abs(off) > Close))
                return false;
            layer.MovedOn += off;
            if (layer.Now.Blend > 0)
                layer.MovesOn = layer.MovedOn / layer.Now.Blend;
            return true;
        }
    }

    /// <summary>
    /// Keeps the player's animator in the state it is put in. Its states have changes of their own, which the engine looks
    /// at even while it stands still. One that takes time is only at its beginning then, and doesn't show. One that happens
    /// at once would show another state, so the parameters are set to where none of those can happen.
    /// <para>Every other parameter can stay at its default for that: no triggers, all else off or 0.</para>
    /// </summary>
    internal static class AnimatorHold
    {
        /// <summary>Off, it leaves every state of riding in a golf cart. On, it does nothing at once.</summary>
        private static readonly int InGolfCart = Animator.StringToHash("Is in golf cart");
        /// <summary>Off, the upper body leaves the states of charging a swing. On, it leaves the empty one.</summary>
        private static readonly int ChargingSwing = Animator.StringToHash("Is charging swing");
        /// <summary>
        /// At 4 it stays in the states of holding a charged item, at 3 in those that lead there, and at both in all others.
        /// At 0, 1 and 2 other states of using an item begin or end.
        /// </summary>
        private static readonly int ItemUse = Animator.StringToHash("Item use type");
        private const int ChargedItem = 4, AnyOther = 3;

        private static readonly int[] SwingCharges =
        {
            Animator.StringToHash("Upper body.Swing.Charge swing.Charge regular swing"),
            Animator.StringToHash("Upper body.Swing.Charge swing.Charge putt"),
            Animator.StringToHash("Upper body.Swing.Fully charged swing cycle.Fully charged regular swing"),
            Animator.StringToHash("Upper body.Swing.Fully charged swing cycle.Fully charged putt"),
        };

        private static readonly int[] ItemCharges =
        {
            Animator.StringToHash("Base Layer.Grounded.Use item.Item charge.Charge item cycle"),
            Animator.StringToHash("Upper body.Items.Railgun.Railgun charge.Railgun charge cycle"),
        };

        internal static void Set(Animator animator, in AnimPose body, in AnimPose upperBody)
        {
            animator.SetBool(InGolfCart, true);
            animator.SetBool(ChargingSwing, IsIn(upperBody, SwingCharges));
            animator.SetInteger(ItemUse, IsIn(body, ItemCharges) || IsIn(upperBody, ItemCharges) ? ChargedItem : AnyOther);
        }

        private static bool IsIn(in AnimPose pose, int[] states) =>
            Array.IndexOf(states, pose.State) >= 0 || pose.Next != 0 && Array.IndexOf(states, pose.Next) >= 0;
    }
}
