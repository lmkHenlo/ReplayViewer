using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// One of the animators of a cart, an item or a hazard. They are far simpler than a player's: nearly every change waits
    /// for a trigger, which nobody pulls here, or for the end of an animation. Only a few states need a parameter to stay.
    /// </summary>
    internal sealed class RigAnimator
    {
        /// <summary>What keeps an animator in a state. All these parameters are 0 or false for every other state.</summary>
        private readonly struct Hold
        {
            internal readonly int Parameter, Value;
            internal readonly bool IsBool;

            internal Hold(string parameter, bool isBool, int value)
            {
                Parameter = Animator.StringToHash(parameter);
                IsBool = isBool;
                Value = value;
            }
        }

        private static readonly Dictionary<int, Hold> Holds = new Dictionary<int, Hold>
        {
            // The railgun.
            [Animator.StringToHash("Base Layer.Aim")] = new Hold("Is aiming", true, 1),
            [Animator.StringToHash("Base Layer.Charge.Charge into")] = new Hold("Use type", false, 3),
            [Animator.StringToHash("Base Layer.Charge.Charge cycle")] = new Hold("Use type", false, 3),
            // The camera of someone who watches.
            [Animator.StringToHash("Mouth Layer.Mouth Talking")] = new Hold("talking", true, 1),
        };

        private readonly Animator _animator;
        private readonly LayerDriver _layers;
        /// <summary>Its parameter is 0 when nothing is held.</summary>
        private Hold _held;
        private int _time;
        /// <summary>Whether the animator still has what it was told last.</summary>
        private bool _current;
        private string _name;

        /// <summary>Which part of the thing it is on.</summary>
        internal readonly int At;

        /// <param name="misses">Is told of states that this version of the game doesn't have.</param>
        internal RigAnimator(Animator animator, int at, Action<int> misses)
        {
            _animator = animator;
            At = at;
            _layers = new LayerDriver(animator, misses);
        }

        /// <summary>Shows other recordings from now on.</summary>
        internal void Follow(AnimTrack[] tracks)
        {
            _layers.Follow(tracks);
            _current = false;
        }

        /// <summary>To be called when it was switched off: it has lost all it was told.</summary>
        internal void Forget() => _current = false;

        internal void Show(int time)
        {
            if (!_animator.isActiveAndEnabled)
            {
                _current = false;
                return;
            }
            if (_current && time == _time)
                return;
            if (!_current)
            {
                _layers.StandStill();
                _layers.MakeReady();
                Keep(default);
            }
            _time = time;
            _current = true;
            _layers.Read(time);
            Keep(Wanted());
            _layers.Put();
        }

        /// <summary>For the check report: compares what it shows, once it has run, with what it was told.</summary>
        internal void Check(AnimatorChecks checks)
        {
            if (!_current)
                return;
            _name ??= _animator.runtimeAnimatorController == null ? "" : _animator.runtimeAnimatorController.name;
            _layers.Check(checks, _name);
        }

        /// <summary>No animator has two layers that need something.</summary>
        private Hold Wanted()
        {
            for (int i = 0; i < _layers.Count; i++)
                if (Holds.TryGetValue(_layers.StateOf(i), out Hold wanted))
                    return wanted;
            return default;
        }

        private void Keep(Hold wanted)
        {
            if (wanted.Parameter == _held.Parameter && wanted.Value == _held.Value)
                return;
            if (_held.Parameter != 0 && _held.Parameter != wanted.Parameter)
                Set(_held, 0);
            if (wanted.Parameter != 0)
                Set(wanted, wanted.Value);
            _held = wanted;
        }

        private void Set(in Hold hold, int value)
        {
            if (hold.IsBool)
                _animator.SetBool(hold.Parameter, value != 0);
            else
                _animator.SetInteger(hold.Parameter, value);
        }
    }
}
