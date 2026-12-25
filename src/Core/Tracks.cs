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
        internal int[] Times = Array.Empty<int>();
        internal T[] Values = Array.Empty<T>();

        /// <summary>What a sample takes in both arrays.</summary>
        private readonly int _bytes;
        /// <summary>What <see cref="Find(int)"/> found last, on whichever thread. It is only where to look first.</summary>
        private int _last = -1;

        protected Track(int bytes) => _bytes = bytes;

        /// <summary>
        /// The last sample at or before a time, or -1 when the track starts later. It remembers where it was, so times
        /// that follow each other cost no search. Several threads can ask once nothing is added any more: each reads what is
        /// remembered only once, and checks it.
        /// </summary>
        internal int Find(int time)
        {
            int last = _last;
            if (Holds(last, time))
                return last;
            if (Holds(last + 1, time))
                return _last = last + 1;
            if (Holds(last - 1, time))
                return _last = last - 1;
            int low = 0, high = Count - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                if (Times[middle] <= time)
                    low = middle + 1;
                else
                    high = middle - 1;
            }
            return _last = high;
        }

        /// <summary>Whether a time comes after a sample, or before all of them for -1, and before the next.</summary>
        private bool Holds(int i, int time) =>
            i >= -1 && i < Count && (i < 0 || Times[i] <= time) && (i + 1 == Count || time < Times[i + 1]);

        /// <summary>
        /// The sample to start from for a time, and how much of the way to the next is behind: 0 when the answer is that
        /// sample itself. For a track that isn't empty.
        /// </summary>
        /// <param name="interval">The ticks between two of its samples while it changes.</param>
        protected int Find(int time, int interval, out float fraction)
        {
            int i = Find(time);
            fraction = i >= 0 && i + 1 < Count ? Stretch.Fraction(Times[i], Times[i + 1], time, interval) : 0;
            return Math.Max(i, 0);
        }

        /// <summary>
        /// Adds a sample, and says whether it counts. One from before the last doesn't, and at the same moment the new
        /// one replaces it. So a sample the track has already changes nothing, and an opening can be added as it is.
        /// </summary>
        internal bool Add(int time, T value, MemoryBudget budget)
        {
            if (Count > 0 && time <= Times[Count - 1])
            {
                if (time < Times[Count - 1])
                    return false;
                Values[Count - 1] = value;
                return true;
            }
            if (Count == Times.Length)
            {
                int length = Math.Max(MemoryBudget.Bigger(Count), 4);
                budget.Take((long)(length - Count) * _bytes);
                Array.Resize(ref Times, length);
                Array.Resize(ref Values, length);
                budget.LetGo((long)Count * _bytes);
            }
            Times[Count] = time;
            Values[Count++] = value;
            return true;
        }
    }

    /// <summary>Whether something is there.</summary>
    internal sealed class HereTrack : Track<bool>
    {
        internal HereTrack() : base(4 + 1) { }
    }

    internal sealed class NumberTrack : Track<float>
    {
        internal int Slot;
        /// <summary>For an angle, half of a whole turn in its own measure; 0 for a plain number.</summary>
        internal float HalfTurn;

        internal NumberTrack() : base(4 + 4) { }

        internal float At(int time) => At(time, Stretch.Interval);

        internal float At(int time, int interval)
        {
            if (Count == 0)
                return 0;
            int i = Find(time, interval, out float fraction);
            if (fraction == 0)
                return Values[i];
            return HalfTurn == 0 ? Stretch.Blend(Values[i], Values[i + 1], fraction) : Turned(Values[i], Values[i + 1], fraction);
        }

        /// <summary>Goes the short way round from one angle to another, and stays within half a turn of 0.</summary>
        private float Turned(float from, float to, float fraction)
        {
            double turn = 2.0 * HalfTurn, angle = from + Math.IEEERemainder((double)to - from, turn) * fraction;
            return (float)(Math.Abs(angle) > HalfTurn ? Math.IEEERemainder(angle, turn) : angle);
        }

        /// <summary>For a number that is a switch: what it was last set to.</summary>
        internal float SetAt(int time) => Count == 0 ? 0 : Values[Math.Max(Find(time), 0)];
    }

    internal sealed class StepTrack : Track<StepSample>
    {
        internal const int Bytes = 4 + 32;
        internal StepKind Kind;
        internal uint Node;

        internal StepTrack() : base(Bytes) { }

        /// <summary>0 before the first sample.</summary>
        internal int At(int time)
        {
            int i = Find(time);
            return i < 0 ? 0 : Values[i].Value;
        }

        /// <summary>Empty before the first sample.</summary>
        internal string TextAt(int time)
        {
            int i = Find(time);
            return i < 0 ? "" : Values[i].Text;
        }
    }

    /// <summary>Where a part is inside its entity at a moment.</summary>
    internal struct NodePose
    {
        internal Vector3 P;
        internal Quaternion R;
        internal Vector3 S;
    }

    internal sealed class NodeTrack : Track<NodeSample>
    {
        internal const int Bytes = 4 + 52;
        internal uint Node;

        internal NodeTrack() : base(Bytes) { }

        internal void At(int time, out NodePose pose)
        {
            if (Count == 0)
            {
                pose = new NodePose { R = Quaternion.identity, S = Vector3.one };
                return;
            }
            int i = Find(time, Stretch.Interval, out float fraction);
            ref NodeSample from = ref Values[i];
            pose = new NodePose { P = from.P, R = from.R, S = from.S };
            if (fraction == 0)
                return;
            ref NodeSample to = ref Values[i + 1];
            pose.P = Stretch.Blend(from.P, to.P, fraction);
            pose.R = Rotation.Slerp(from.R, to.R, fraction);
            pose.S = Stretch.Blend(from.S, to.S, fraction);
        }
    }

    internal sealed class ShaderTrack : Track<Vector4>
    {
        internal uint Node;
        internal byte Property;

        internal ShaderTrack() : base(4 + 16) { }

        internal Vector4 At(int time)
        {
            if (Count == 0)
                return Vector4.zero;
            int i = Find(time, Stretch.Interval, out float fraction);
            return fraction == 0 ? Values[i] : Stretch.Blend(Values[i], Values[i + 1], fraction);
        }

        /// <summary>For a value that is a switch: what it was last set to.</summary>
        internal Vector4 SetAt(int time) => Count == 0 ? Vector4.zero : Values[Math.Max(Find(time), 0)];
    }

    internal sealed class PointTrack : Track<LineSample>
    {
        internal const int Bytes = 4 + 32;
        internal byte Point;

        internal PointTrack() : base(Bytes) { }

        internal Vector3 At(int time, out float width)
        {
            width = 0;
            if (Count == 0)
                return Vector3.zero;
            int i = Find(time, Stretch.Interval, out float fraction);
            ref LineSample from = ref Values[i];
            width = from.Width;
            if (fraction == 0)
                return from.P;
            width = Stretch.Blend(width, Values[i + 1].Width, fraction);
            return Stretch.Blend(from.P, Values[i + 1].P, fraction);
        }
    }

    /// <summary>A line, each of its points moving on its own.</summary>
    internal sealed class LineTrack
    {
        internal uint Node;
        /// <summary>In the order of the line.</summary>
        internal readonly List<PointTrack> Points = new List<PointTrack>();

        /// <summary>Fills the list with where the points are, in order, and gives the line's width: that of its first point.</summary>
        internal float At(int time, List<Vector3> points)
        {
            points.Clear();
            float width = 0;
            for (int i = 0; i < Points.Count; i++)
            {
                points.Add(Points[i].At(time, out float own));
                if (i == 0)
                    width = own;
            }
            return width;
        }
    }

    internal sealed class CallTrack : Track<CallSample>
    {
        internal const int Bytes = 4 + 48;
        internal byte Call;

        internal CallTrack() : base(Bytes) { }

        /// <summary>The last call made by then; false when there was none yet.</summary>
        internal bool At(int time, out CallSample call)
        {
            int i = Find(time);
            call = i < 0 ? default : Values[i];
            return i >= 0;
        }

        /// <summary>
        /// What a thing's script has been told by then. Before the first call that one counts: it was made just before the
        /// thing was first seen, or just after.
        /// </summary>
        internal Vector3 Told(int time)
        {
            if (Count == 0)
                return Vector3.zero;
            ref CallSample call = ref Values[Math.Max(Find(time), 0)];
            return new Vector3(call.X, call.Y, call.Z);
        }
    }

    /// <summary>What was on the recording player's screen, one track for each slot that was saved.</summary>
    internal sealed class ScreenTrack
    {
        internal readonly List<NumberTrack> Slots = new List<NumberTrack>();
        private readonly NumberTrack[] _bySlot = new NumberTrack[byte.MaxValue + 1];

        /// <summary>Null when nothing was saved.</summary>
        internal NumberTrack Slot(int slot) => slot >= 0 && slot < _bySlot.Length ? _bySlot[slot] : null;

        /// <summary>
        /// Whether a slot is known by then. One that the first state doesn't have wasn't there yet, or was in a lost block.
        /// </summary>
        internal bool Has(int time, byte slot) => _bySlot[slot] != null && _bySlot[slot].Find(time) >= 0;

        /// <summary>A slot's value within limits, as a whole number.</summary>
        internal int Whole(int time, int slot, int min, int max) => (int)Mathf.Clamp(At(time, (byte)slot), min, max);

        /// <summary>A slot's value; 0 when nothing was saved. The screen is saved together with the camera.</summary>
        internal float At(int time, byte slot)
        {
            NumberTrack track = _bySlot[slot];
            if (track == null)
                return 0;
            return ScreenSlots.IsSmooth(slot) ? track.At(time, Stretch.CameraInterval) : track.SetAt(time);
        }

        internal void Add(ScreenSample s, MemoryBudget budget)
        {
            NumberTrack track = _bySlot[s.Slot];
            if (track == null)
                Slots.Add(_bySlot[s.Slot] = track = new NumberTrack { Slot = s.Slot, HalfTurn = s.Slot == ScreenSlots.PreviewYaw ? 180 : 0 });
            track.Add(s.Time, s.Value, budget);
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
        /// <summary>The number of the last opening that listed it, and whether the openings are being watched for it.</summary>
        internal int LastOpening;
        internal bool Watched;

        private readonly HoleTracks _hole;

        internal EntityTrack(HoleTracks hole, int id, EntityKind kind, bool fromStart)
        {
            _hole = hole;
            Id = id;
            Kind = kind;
            FromStart = fromStart;
        }

        /// <summary>Whether it was ever anywhere. Someone who joined to watch was in the match without a body.</summary>
        internal bool HasPlace => Pose != null && Pose.Count > 0;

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
