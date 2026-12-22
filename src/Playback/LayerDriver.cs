using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Puts the layers of an animator where they were recorded, at any moment: the animator stands still, and is told each
    /// time which state each layer is in, how far through, and what it is changing to. What keeps it there, its parameters,
    /// is for the owner to set in between.
    /// </summary>
    internal sealed class LayerDriver
    {
        /// <summary>
        /// How long a change is, as a part of the state it leaves. The animator stands still, so how far through it is comes
        /// from where it is put; a short one moves what comes on by almost nothing.
        /// </summary>
        private const float ShortChange = .01f;
        /// <summary>How far off, in rounds, what it is changing to may be.</summary>
        private const float Close = .005f;

        private struct Layer
        {
            /// <summary>Null when nothing was recorded.</summary>
            internal AnimTrack Track;
            /// <summary>What it shows. State is 0 when it is left alone, and Next is 0 when it isn't changing.</summary>
            internal AnimPose Now;
            /// <summary>The state it was put in last. It stays there while it is left alone.</summary>
            internal int Stays;
            /// <summary>
            /// How much further, in rounds, the engine puts what it is changing to than it was told: it counts the part of
            /// the change that is behind as played. That is only known from trying.
            /// </summary>
            internal float MovedOn;
            /// <summary>The offset that was asked for last.</summary>
            internal float Asked;
            internal int From, To;
            internal bool Again;
        }

        private readonly Animator _animator;
        /// <summary>Is told of each state that this version of the game doesn't have, every time.</summary>
        private readonly Action<int> _misses;
        private Layer[] _layers = Array.Empty<Layer>();
        private int _count;

        internal LayerDriver(Animator animator, Action<int> misses)
        {
            _animator = animator;
            _misses = misses;
        }

        /// <summary>How many layers the animator has, of those that are followed. 0 until it was made ready.</summary>
        internal int Count => _count;

        /// <summary>Shows other recordings from now on. It has to be made ready for them.</summary>
        /// <param name="tracks">By layer. One that is null leaves its layer alone.</param>
        internal void Follow(AnimTrack[] tracks)
        {
            if (_layers.Length < tracks.Length)
                _layers = new Layer[tracks.Length];
            Array.Clear(_layers, 0, _layers.Length);
            for (int i = 0; i < tracks.Length; i++)
                _layers[i].Track = tracks[i];
            _count = 0;
        }

        /// <summary>Also after another controller: Unity doesn't say what of this one that starts anew keeps.</summary>
        internal void StandStill()
        {
            _animator.speed = 0;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // Its events call the game's scripts, and the place comes from the recording.
            _animator.fireEvents = false;
            _animator.applyRootMotion = false;
            // When the animator comes on again, Unity takes how its parts are then for how they are without an animation. So
            // no animation may leave anything behind when it goes off.
            _animator.writeDefaultValuesOnDisable = true;
            // It would warn of each number that an update has removed, every frame.
            _animator.logWarnings = false;
        }

        /// <summary>
        /// One just switched on, or given another controller, may not be ready in the same frame, and says then that it has
        /// none of its states. It is in the states it begins with after this, and its parameters are at their defaults.
        /// </summary>
        internal void MakeReady()
        {
            _animator.Update(0);
            if (!_animator.isInitialized)
                _animator.Rebind();
            _count = Math.Min(_layers.Length, _animator.layerCount);
            for (int i = 0; i < _layers.Length; i++)
                _layers[i].Stays = 0;
        }

        /// <summary>Works out what each layer shows at a time, of what this version of the game has.</summary>
        internal void Read(int time)
        {
            for (int i = 0; i < _count; i++)
                Read(i, time);
        }

        /// <summary>The state a layer is in once it is put there, or 0 for the one it begins with.</summary>
        internal int StateOf(int layer) => layer < _count ? _layers[layer].Stays : 0;

        /// <summary>Puts all layers where they were read to be.</summary>
        internal void Put()
        {
            // The first layer's weight is always 1.
            for (int i = 1; i < _count; i++)
                if (_layers[i].Track != null)
                    _animator.SetLayerWeight(i, _layers[i].Now.Weight);
            bool changing = false;
            for (int i = 0; i < _count; i++)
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
        /// <param name="set">What to call the animations.</param>
        internal void Check(AnimatorChecks checks, string set)
        {
            for (int i = 0; i < _count; i++)
            {
                AnimPose now = _layers[i].Now;
                if (i > 0 && _layers[i].Track != null)
                    checks.Weight(now.State, _animator.GetCurrentAnimatorStateInfo(i).fullPathHash, now.Weight, _animator.GetLayerWeight(i), set);
                if (now.State == 0)
                    continue;
                AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(i);
                checks.State(now.State, now.Phase, state.fullPathHash, state.normalizedTime, set);
                if (now.Next != 0)
                {
                    AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(i);
                    checks.Change(now.Next, now.NextPhase, now.Blend, next.fullPathHash, next.normalizedTime, _animator.GetAnimatorTransitionInfo(i).normalizedTime, set);
                }
                else if (_animator.IsInTransition(i))
                    checks.Unasked(now.State, _animator.GetNextAnimatorStateInfo(i).fullPathHash, _animator.GetAnimatorTransitionInfo(i).normalizedTime, set);
            }
        }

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
            if (now.State != 0)
                layer.Stays = now.State;
            if (now.State == layer.From && now.Next == layer.To)
                return;
            layer.From = now.State;
            layer.To = now.Next;
            layer.MovedOn = 0;
        }

        private bool Has(int layer, int state)
        {
            if (_animator.HasState(layer, state))
                return true;
            _misses(state);
            return false;
        }

        /// <summary>Puts the layers that are changing in the middle of their change. Each has to be in its state for that first.</summary>
        private void Change()
        {
            _animator.Update(0);
            for (int i = 0; i < _count; i++)
                if (_layers[i].Now.Next != 0)
                    Fade(i);
            _animator.Update(0);

            bool again = false;
            for (int i = 0; i < _count; i++)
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
            for (int i = 0; i < _count; i++)
                if (_layers[i].Again)
                    Fade(i);
            _animator.Update(0);
        }

        private void Fade(int i)
        {
            ref Layer layer = ref _layers[i];
            layer.Asked = Offset(layer);
            _animator.CrossFade(layer.Now.Next, ShortChange, i, layer.Asked, layer.Now.Blend);
        }

        /// <summary>Where to tell the engine to start what a layer is changing to. It may not take one before the start.</summary>
        private static float Offset(in Layer layer)
        {
            float offset = layer.Now.NextPhase - layer.MovedOn;
            return offset < 0 && layer.Now.NextPhase >= 0 ? 0 : offset;
        }

        /// <summary>
        /// Whether what a layer is changing to isn't where it should be, and asking for another offset would help. By how
        /// much the engine moved it counts for that.
        /// </summary>
        private bool IsOff(int i)
        {
            ref Layer layer = ref _layers[i];
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(i);
            if (next.fullPathHash != layer.Now.Next || !(Math.Abs(next.normalizedTime - layer.Now.NextPhase) > Close))
                return false;
            layer.MovedOn = next.normalizedTime - layer.Asked;
            return Offset(layer) != layer.Asked;
        }
    }
}
