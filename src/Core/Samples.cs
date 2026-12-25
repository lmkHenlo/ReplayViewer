using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    // These numbers are in the files: never change or reuse one. A file from a newer version may hold others.

    internal enum EntityKind : byte { Player = 1, Ball, Spawned, Level, Thrown, Ice, Held, PlayerExtras, Effect, Cloud }

    /// <summary>Corner: a hit or bounce, so the path isn't smooth there. Jump: a teleport, never smoothed over.</summary>
    [Flags]
    internal enum Mark : byte { None = 0, Corner = 1, Jump = 2 }

    /// <summary>The value of a <see cref="StepKind.Look"/> step.</summary>
    [Flags]
    internal enum Look { Visible = 1, SmokeHidden = 2, Blinded = 4, KnockedOut = 8, SpringBoots = 16, AimingSwing = 32, AimingItem = 64 }

    /// <summary>
    /// Animations: which set of them a body uses, by its name, in the text. Slot: what a player has in one of their item slots
    /// (see <see cref="ItemSlot"/>); the node is its place, from 1, as the club has 0. Selected: the place of what is in their
    /// hands, or -1.
    /// </summary>
    internal enum StepKind : byte { Shown = 1, Drawn, Material, Particles, Trail, RightHand, LeftHand, Look, Team, Strokes, Score, Result, Animations, Slot, Selected }

    internal enum EventKind : byte
    {
        ItemHit = 1, Knockout, SelfKnockout, Elimination, SelfElimination, Finished, Domination, Revenge, Deflection, SelfDeflection,
        QuickChat, Popup, Joined, Left,
    }

    // In every sample Id is the entity it belongs to and Time is in ticks. Node is a part inside the entity: the hash of
    // its path, or 0 for the whole.

    /// <summary>Something appears or leaves. Key names its model, Owner is its player's entity.</summary>
    internal struct EntitySample
    {
        internal int Id, Time;
        internal EntityKind Kind;
        internal bool Here;
        internal string Key;
        internal int Owner;
    }

    /// <summary>Where an entity is: relative to a part of its carrier when it has one, else in the world.</summary>
    internal struct PoseSample
    {
        internal int Id, Time;
        internal Vector3 P;
        internal Quaternion R;
        internal Mark Mark;
        internal int Carrier;
        internal uint CarrierNode;
    }

    /// <summary>What one layer of an animator plays, and what it is changing to.</summary>
    internal struct AnimSample
    {
        internal int Id, Time;
        internal uint Node;
        internal byte Layer;
        internal int State;
        internal float Phase;
        internal int Next;
        internal float NextPhase, Blend, Weight;
    }

    /// <summary>One of the player animator's numbers.</summary>
    internal struct NumberSample
    {
        internal int Id, Time;
        internal byte Slot;
        internal float Value;
    }

    /// <summary>Something that changes at once, such as a part switched on or a stroke counted.</summary>
    internal struct StepSample
    {
        internal int Id, Time;
        internal StepKind Kind;
        internal uint Node;
        internal int Value;
        internal string Text;
    }

    /// <summary>A part moved inside its entity.</summary>
    internal struct NodeSample
    {
        internal int Id, Time;
        internal uint Node;
        internal Vector3 P;
        internal Quaternion R;
        internal Vector3 S;
    }

    internal struct ShaderSample
    {
        internal int Id, Time;
        internal uint Node;
        internal byte Property;
        internal Vector4 V;
    }

    /// <summary>One point of a line.</summary>
    internal struct LineSample
    {
        internal int Id, Time;
        internal uint Node;
        internal byte Point;
        internal Vector3 P;
        internal float Width;
    }

    /// <summary>
    /// The game told an effect something. What the numbers mean depends on the call, see RigTables.Calls. A and B are free.
    /// </summary>
    internal struct CallSample
    {
        internal int Id, Time;
        internal byte Call;
        internal Vector3 A, B;
        internal float X, Y, Z;
    }

    /// <summary>
    /// An effect that only plays once where it is, such as a footstep. It is nothing that is there or has an id: when, what
    /// and where is all there is to say. Key names its model, S is its size in the world.
    /// </summary>
    internal struct BurstSample
    {
        internal int Time;
        internal string Key;
        internal Vector3 P;
        internal Quaternion R;
        internal Vector3 S;
    }

    /// <summary>The recording player's own view.</summary>
    internal struct CameraSample
    {
        internal int Time;
        internal Vector3 P;
        internal Quaternion R;
        internal float Fov;
        internal Mark Mark;
        internal bool FirstPerson;
    }

    /// <summary>A value of something on the recording player's screen, see <see cref="ScreenSlots"/>.</summary>
    internal struct ScreenSample
    {
        internal int Time;
        internal byte Slot;
        internal float Value;
    }

    internal struct MatchEvent
    {
        internal int Time;
        internal EventKind Kind;
        internal int Actor, Target, Icon, Number;
        internal string Text;
    }

    /// <summary>
    /// Says which value a sample is of: an entity's part's layer, slot, kind, property, point or call. The samples with
    /// one key, in order of time, are a track.
    /// </summary>
    internal readonly struct TrackKey : IEquatable<TrackKey>
    {
        internal readonly int Id;
        internal readonly uint Node;
        internal readonly byte Part;

        internal TrackKey(int id, uint node = 0, byte part = 0)
        {
            Id = id;
            Node = node;
            Part = part;
        }

        public bool Equals(TrackKey other) => Id == other.Id && Node == other.Node && Part == other.Part;

        public override bool Equals(object other) => other is TrackKey key && Equals(key);

        // HashCode mixes in a number that differs every run, so no file can hold keys that all land in one place.
        public override int GetHashCode() => HashCode.Combine(Id, Node, Part);
    }

    /// <summary>
    /// What happened from <see cref="Start"/> to <see cref="End"/>. Add samples as they happen: within a list, times
    /// never go back. The lists are for reuse.
    /// </summary>
    internal sealed class SegmentData
    {
        internal int Start, End;

        /// <summary>
        /// How things stood at the start, where that differs from the hole's first state: one sample for each value, with
        /// the time it is from. Null when there is none.
        /// </summary>
        internal SegmentData Opening;

        internal readonly List<EntitySample> Entities = new List<EntitySample>();
        internal readonly List<PoseSample> Poses = new List<PoseSample>();
        internal readonly List<AnimSample> Anims = new List<AnimSample>();
        internal readonly List<NumberSample> Numbers = new List<NumberSample>();
        internal readonly List<StepSample> Steps = new List<StepSample>();
        internal readonly List<NodeSample> Nodes = new List<NodeSample>();
        internal readonly List<ShaderSample> Shaders = new List<ShaderSample>();
        internal readonly List<LineSample> Lines = new List<LineSample>();
        internal readonly List<CallSample> Calls = new List<CallSample>();
        internal readonly List<CameraSample> Camera = new List<CameraSample>();
        internal readonly List<ScreenSample> Screen = new List<ScreenSample>();
        internal readonly List<MatchEvent> Events = new List<MatchEvent>();
        /// <summary>These are saved in a block of their own, and their times can go back a little.</summary>
        internal readonly List<BurstSample> Bursts = new List<BurstSample>();
        /// <summary>Players who are new or whose record changed. A record isn't changed once it is in here.</summary>
        internal readonly List<PlayerRecord> Players = new List<PlayerRecord>();

        /// <summary>All samples of the segment itself: without the opening's and the bursts.</summary>
        internal int Count => Entities.Count + Poses.Count + Anims.Count + Numbers.Count + Steps.Count + Nodes.Count + Shaders.Count
                              + Lines.Count + Calls.Count + Camera.Count + Screen.Count + Events.Count;

        internal void Clear()
        {
            Start = End = 0;
            Opening = null;
            Entities.Clear();
            Poses.Clear();
            Anims.Clear();
            Numbers.Clear();
            Steps.Clear();
            Nodes.Clear();
            Shaders.Clear();
            Lines.Clear();
            Calls.Clear();
            Camera.Clear();
            Screen.Clear();
            Events.Clear();
            Bursts.Clear();
            Players.Clear();
        }
    }
}
