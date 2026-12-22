using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// One value over a whole hole: its samples in order of time, no two at the same moment. Only the first
    /// <see cref="Count"/> of each array are in use.
    /// </summary>
    internal abstract class Track<T>
    {
        internal int Count;
        internal int[] Times = new int[4];
        internal T[] Values = new T[4];

        /// <summary>The last sample at or before a time, or -1 when the track starts later.</summary>
        internal int Find(int time)
        {
            int low = 0, high = Count - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (Times[middle] <= time)
                    low = middle + 1;
                else
                    high = middle - 1;
            }
            return high;
        }

        /// <summary>
        /// Adds a sample. One from before the last is left out, and of two at the same moment the later one added
        /// counts, unless it comes from an opening: that only knows what the track may have missed.
        /// </summary>
        internal void Add(int time, T value, bool opening)
        {
            if (Count > 0 && time <= Times[Count - 1])
            {
                if (time == Times[Count - 1] && !opening)
                    Values[Count - 1] = value;
                return;
            }
            if (Count == Times.Length)
            {
                Array.Resize(ref Times, Count * 2);
                Array.Resize(ref Values, Count * 2);
            }
            Times[Count] = time;
            Values[Count++] = value;
        }
    }

    /// <summary>Whether something is there.</summary>
    internal sealed class HereTrack : Track<bool> { }

    internal sealed class PoseTrack : Track<PoseSample> { }

    internal sealed class AnimTrack : Track<AnimSample>
    {
        internal uint Node;
        internal int Layer;
    }

    internal sealed class NumberTrack : Track<float>
    {
        internal int Slot;
    }

    internal sealed class StepTrack : Track<StepSample>
    {
        internal StepKind Kind;
        internal uint Node;
    }

    internal sealed class NodeTrack : Track<NodeSample>
    {
        internal uint Node;
    }

    internal sealed class ShaderTrack : Track<Vector4>
    {
        internal uint Node;
        internal byte Property;
    }

    internal sealed class PointTrack : Track<LineSample>
    {
        internal byte Point;
    }

    /// <summary>A line, each of its points moving on its own.</summary>
    internal sealed class LineTrack
    {
        internal uint Node;
        /// <summary>In the order of the line.</summary>
        internal readonly List<PointTrack> Points = new List<PointTrack>();
    }

    internal sealed class CallTrack : Track<CallSample>
    {
        internal byte Call;
    }

    internal sealed class CameraTrack : Track<CameraSample> { }

    /// <summary>The effects that cover the recording player's screen, one track for each slot that was saved.</summary>
    internal sealed class ScreenTrack
    {
        internal readonly List<NumberTrack> Slots = new List<NumberTrack>();

        /// <summary>Null when nothing was saved.</summary>
        internal NumberTrack Slot(int slot)
        {
            foreach (NumberTrack track in Slots)
                if (track.Slot == slot)
                    return track;
            return null;
        }
    }

    /// <summary>
    /// Everything saved about one thing on the hole. Its tracks can be listed, or looked up; looking up gives null when
    /// nothing was saved.
    /// </summary>
    internal sealed class EntityTrack
    {
        internal readonly int Id;
        internal readonly EntityKind Kind;
        /// <summary>The name of its model.</summary>
        internal string Key = "";
        /// <summary>The player it belongs to, or 0.</summary>
        internal int Owner;
        /// <summary>When it was there: each time it came or left.</summary>
        internal readonly HereTrack Presence = new HereTrack();
        internal PoseTrack Pose;

        internal readonly List<AnimTrack> Anims = new List<AnimTrack>();
        internal readonly List<NumberTrack> Numbers = new List<NumberTrack>();
        internal readonly List<StepTrack> Steps = new List<StepTrack>();
        internal readonly List<NodeTrack> Nodes = new List<NodeTrack>();
        internal readonly List<ShaderTrack> Shaders = new List<ShaderTrack>();
        internal readonly List<LineTrack> Lines = new List<LineTrack>();
        internal readonly List<CallTrack> Calls = new List<CallTrack>();

        /// <summary>Whether the hole began with it.</summary>
        internal readonly bool FromStart;
        /// <summary>The number of the last opening that listed it.</summary>
        internal int LastOpening;

        private readonly HoleTracks _hole;

        internal EntityTrack(HoleTracks hole, int id, EntityKind kind, bool fromStart)
        {
            _hole = hole;
            Id = id;
            Kind = kind;
            FromStart = fromStart;
        }

        internal bool Here(int time)
        {
            int at = Presence.Find(time);
            return at >= 0 && Presence.Values[at];
        }

        internal AnimTrack Anim(uint node, int layer) => Get(_hole.Anims, node, layer);

        internal NumberTrack Number(int slot) => Get(_hole.Numbers, 0, slot);

        internal StepTrack Step(StepKind kind, uint node) => Get(_hole.Steps, node, (byte)kind);

        internal NodeTrack Node(uint node) => Get(_hole.Nodes, node, 0);

        internal ShaderTrack Shader(uint node, byte property) => Get(_hole.Shaders, node, property);

        internal LineTrack Line(uint node) => Get(_hole.Lines, node, 0);

        internal CallTrack Call(byte call) => Get(_hole.Calls, 0, call);

        private T Get<T>(Dictionary<TrackKey, T> tracks, uint node, int part) where T : class =>
            part >= 0 && part <= byte.MaxValue && tracks.TryGetValue(new TrackKey(Id, node, (byte)part), out T track) ? track : null;
    }

    /// <summary>All of a hole's tracks, by key.</summary>
    internal sealed class HoleTracks
    {
        internal readonly Dictionary<TrackKey, EntityTrack> Entities = new Dictionary<TrackKey, EntityTrack>();
        internal readonly Dictionary<TrackKey, AnimTrack> Anims = new Dictionary<TrackKey, AnimTrack>();
        internal readonly Dictionary<TrackKey, NumberTrack> Numbers = new Dictionary<TrackKey, NumberTrack>();
        internal readonly Dictionary<TrackKey, StepTrack> Steps = new Dictionary<TrackKey, StepTrack>();
        internal readonly Dictionary<TrackKey, NodeTrack> Nodes = new Dictionary<TrackKey, NodeTrack>();
        internal readonly Dictionary<TrackKey, ShaderTrack> Shaders = new Dictionary<TrackKey, ShaderTrack>();
        internal readonly Dictionary<TrackKey, LineTrack> Lines = new Dictionary<TrackKey, LineTrack>();
        internal readonly Dictionary<TrackKey, PointTrack> Points = new Dictionary<TrackKey, PointTrack>();
        internal readonly Dictionary<TrackKey, CallTrack> Calls = new Dictionary<TrackKey, CallTrack>();
    }
}
