using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What was last saved of a player's animation, in the steps it is saved in.</summary>
    internal sealed class SeenAnimation
    {
        internal struct Layer
        {
            internal bool Saved;
            internal int State, Phase, Next, NextPhase, Blend, Weight;
        }

        /// <summary>Null until the player's animator runs.</summary>
        internal Animator Animator;
        internal readonly Layer[] Layers = new Layer[AnimationCapture.Layers];
        internal readonly int[] Numbers = new int[PlayerNumbers.Slots.Length];
        internal int SpineShown = SeenPlayer.Nothing;
        internal ulong Spine;
        internal int SizeX = SeenPlayer.Nothing, SizeY, SizeZ;
        /// <summary>The set of animations that was looked at last, and the name that was saved last: null when none was.</summary>
        internal RuntimeAnimatorController Set;
        internal string SetName;

        internal SeenAnimation() => Array.Fill(Numbers, SeenPlayer.Nothing);
    }

    /// <summary>
    /// Records how the players' bodies move: which set of animations they use, their animator's states and numbers, the
    /// straightened spine and their size.
    /// </summary>
    internal sealed class AnimationCapture
    {
        /// <summary>The whole body, and the upper body over it.</summary>
        internal const int Layers = 2;

        private readonly Recorder _to;
        private readonly PlayerCapture _players;
        /// <summary>The slots of the numbers the animator has. Null until one has been seen running.</summary>
        private int[] _slots;

        internal AnimationCapture(Recorder to, PlayerCapture players)
        {
            _to = to;
            _players = players;
        }

        internal void Save()
        {
            foreach (SeenPlayer seen in _players.All)
            {
                SeenAnimation last = seen.Animation;
                SaveSize(seen.Id, last, seen.Player.BonesParent.localScale);
                SaveSpine(seen.Id, last, seen.Player);
                if (last.Animator == null)
                    last.Animator = GameAccess.PlayerFields.Animator(seen.Player.AnimatorIo);
                Animator animator = last.Animator;
                // Asking one that doesn't run only makes Unity complain.
                if (animator == null || !animator.isInitialized)
                    continue;
                SaveSet(seen.Id, last, animator.runtimeAnimatorController);
                _slots ??= FindSlots(animator);
                for (int i = 0; i < Layers && i < animator.layerCount; i++)
                    SaveLayer(seen.Id, i, ref last.Layers[i], animator);
                SaveNumbers(seen.Id, last.Numbers, animator);
            }
        }

        /// <summary>
        /// The game swaps the whole set with what a player holds or suffers from. The states keep their hashes, so without
        /// this someone with a gun would swing a club. A name is a new text each time it is asked for, so that only happens
        /// for another set.
        /// </summary>
        private void SaveSet(int id, SeenAnimation last, RuntimeAnimatorController set)
        {
            if (last.SetName != null && ReferenceEquals(set, last.Set))
                return;
            last.Set = set;
            _to.SaveStep(id, StepKind.Animations, ref last.SetName, set == null ? "" : set.name);
        }

        private void SaveLayer(int id, int layer, ref SeenAnimation.Layer last, Animator animator)
        {
            AnimSample now = Read(animator, layer);
            now.Id = id;
            now.Time = _to.Now;
            var steps = new SeenAnimation.Layer
            {
                Saved = true, State = now.State, Phase = Phase(now.Phase), Next = now.Next,
                NextPhase = Phase(now.NextPhase), Blend = Phase(now.Blend), Weight = Phase(now.Weight),
            };
            if (last.Saved && steps.State == last.State && steps.Phase == last.Phase && steps.Next == last.Next
                && steps.NextPhase == last.NextPhase && steps.Blend == last.Blend && steps.Weight == last.Weight)
                return;
            last = steps;
            _to.Out.Anims.Add(now);
        }

        /// <summary>What a layer of an animator plays now, and what it is changing to.</summary>
        internal static AnimSample Read(Animator animator, int layer)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
            var now = new AnimSample
            {
                Layer = (byte)layer, State = state.fullPathHash, Phase = state.normalizedTime,
                Weight = layer == 0 ? 1 : animator.GetLayerWeight(layer),
            };
            if (animator.IsInTransition(layer))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(layer);
                now.Next = next.fullPathHash;
                now.NextPhase = next.normalizedTime;
                now.Blend = animator.GetAnimatorTransitionInfo(layer).normalizedTime;
            }
            return now;
        }

        private void SaveNumbers(int id, int[] last, Animator animator)
        {
            int[] hashes = PlayerNumbers.Hashes;
            foreach (int slot in _slots)
            {
                float value = animator.GetFloat(hashes[slot]);
                int steps = Number(value);
                if (steps == last[slot])
                    continue;
                last[slot] = steps;
                _to.Out.Numbers.Add(new NumberSample { Id = id, Time = _to.Now, Slot = (byte)slot, Value = value });
            }
        }

        private void SaveSpine(int id, SeenAnimation last, PlayerInfo player)
        {
            bool shown = player.AnimatorIo.SpineStraighteningWeight > 0;
            bool started = shown && last.SpineShown != 1;
            _to.SaveStep(id, StepKind.Shown, ref last.SpineShown, shown ? 1 : 0, PlayerNodes.Spine);
            if (!shown)
                return;
            Quaternion turn = player.Spine1Bone.localRotation;
            ulong packed = Rotation.Pack(turn);
            if (packed == last.Spine && !started)
                return;
            last.Spine = packed;
            _to.Out.Nodes.Add(new NodeSample { Id = id, Time = _to.Now, Node = PlayerNodes.Spine, R = turn, S = Vector3.one });
        }

        private void SaveSize(int id, SeenAnimation last, Vector3 size)
        {
            int x = Number(size.x), y = Number(size.y), z = Number(size.z);
            if (x == last.SizeX && y == last.SizeY && z == last.SizeZ)
                return;
            last.SizeX = x;
            last.SizeY = y;
            last.SizeZ = z;
            _to.Out.Nodes.Add(new NodeSample { Id = id, Time = _to.Now, Node = PlayerNodes.Bones, R = Quaternion.identity, S = size });
        }

        /// <summary>All players have the same animator, so this is asked once.</summary>
        private int[] FindSlots(Animator animator)
        {
            AnimatorControllerParameter[] there = animator.parameters;
            var slots = new List<int>();
            for (int i = 0; i < PlayerNumbers.Slots.Length; i++)
            {
                string name = PlayerNumbers.Slots[i].Name;
                if (Array.Exists(there, p => p.type == AnimatorControllerParameterType.Float && p.name == name))
                    slots.Add(i);
                else
                    _to.Note($"The players' animator has no number \"{name}\" in this version of the game, so it isn't recorded.");
            }
            return slots.ToArray();
        }

        private static int Phase(float value) => SegmentCodec.InSteps(value, SegmentCodec.PhaseSteps, SegmentCodec.MaxPhase);

        private static int Number(float value) => SegmentCodec.InSteps(value, SegmentCodec.NumberSteps, SegmentCodec.MaxNumber);
    }
}
