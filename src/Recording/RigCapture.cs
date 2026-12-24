using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Ara;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records what shows of one thing: which parts are on, how they moved inside it, their materials, animations,
    /// particles, trails and lines, and what the game tells its scripts. Nothing about the thing itself has to be known. The first visit saves all that isn't
    /// standard, later ones what changed. Where the thing is, is the caller's to save.
    /// </summary>
    /// <remarks>
    /// Standard is: on, drawn, no particles or trail yet, and a part exactly at its parent's place, not turned, size 1.
    /// Whoever plays a replay takes a value that was never saved, or not yet, for that. Materials, shader values and
    /// animations have no standard and are always saved the first time.
    /// </remarks>
    internal sealed class RigCapture
    {
        /// <summary>A millimetre, squared.</summary>
        private const float Moved = 1e-6f;
        private const double Turned = .1;
        private const float Grown = 1f / SegmentCodec.NumberSteps;

        /// <summary>What was last saved of a part.</summary>
        private struct Saved
        {
            internal uint Node;
            internal int Shown, Drawn, Trail;
            internal ParticleState Particles;
            internal Vector3 P, S;
            internal Quaternion R;
            /// <summary>The materials that were looked at last, and their names as saved.</summary>
            internal Material[] Materials;
            internal string Names;
            internal AnimGate[] Layers;
            internal ShaderCapture Shaders;
            internal Vector3[] Points;
            internal float Width;
            /// <summary>The last visit in which something in or below it showed.</summary>
            internal int Live;

            internal static readonly Saved Standard = new Saved { Shown = 1, Drawn = 1, S = Vector3.one, R = Quaternion.identity };
        }

        // Kept, as each would be garbage.
        private static readonly List<Material> _materials = new List<Material>();
        private static readonly List<string> _names = new List<string>();
        private static Vector3[] _points = new Vector3[8];

        private readonly int _id;
        private readonly bool _savesLook, _watchesTree, _isEffect;
        private RigShape _shape;
        private Saved[] _saved;
        /// <summary>Parts that are gone but were there.</summary>
        private List<Saved> _gone;
        /// <summary>For each of the calls in <see cref="RigTables"/>. Null when nothing of the thing is told anything.</summary>
        private ValueGate[] _told;
        private bool _stale;
        private int _visit, _time;
        private SegmentData _to;

        /// <param name="savesLook">
        /// Saves materials and what scripts are told. Not for what a player wears or holds: their outfit and team say that.
        /// </param>
        /// <param name="watchesTree">
        /// Looks at every visit whether parts came or went. Only for a thing at the top of its tree, as all of the tree is
        /// counted.
        /// </param>
        /// <param name="isEffect">
        /// Its size is that in the world, as what it hangs on can be a giant, and the materials of its particles never change
        /// but for the team, which isn't told by them.
        /// </param>
        internal RigCapture(int id, RigShape shape, bool savesLook = true, bool watchesTree = false, bool isEffect = false)
        {
            _id = id;
            _savesLook = savesLook;
            _watchesTree = watchesTree;
            _isEffect = isEffect;
            _shape = shape;
            _saved = new Saved[shape.Parts.Length];
            for (int i = 0; i < _saved.Length; i++)
                _saved[i] = New(shape.Parts[i]);
        }

        private static Saved New(in RigPart part)
        {
            Saved saved = Saved.Standard;
            saved.Node = part.Node;
            return Watching(saved, part);
        }

        /// <summary>Other scripts on a thing change other values.</summary>
        private static Saved Watching(Saved saved, in RigPart part)
        {
            if ((saved.Shaders?.Rows ?? 0) != part.Rows)
                saved.Shaders = part.Rows == 0 ? null : new ShaderCapture(part.Rows);
            return saved;
        }

        /// <summary>When any of its particles started last, or -1.</summary>
        internal int StartedAt { get; private set; } = -1;

        /// <summary>Looks at all of it and saves what changed. Does nothing once it is destroyed.</summary>
        internal void Sample(int time, SegmentData to)
        {
            if (_shape.Root == null)
                return;
            _time = time;
            _to = to;
            if (_stale || _watchesTree && _shape.Root.hierarchyCount != _shape.Transforms)
                Renew();
            _visit++;
            RigPart[] parts = _shape.Parts;
            for (int i = 0; i < parts.Length;)
                i = SampleLook(ref parts[i], ref _saved[i], i) ? i + 1 : parts[i].End;
            // From the last to the first, so that a part has heard from all below it when its turn comes.
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                if (_saved[i].Live != _visit)
                    continue;
                if (i > 0)
                    _saved[parts[i].Up].Live = _visit;
                SamplePlace(parts[i], ref _saved[i], i == 0);
            }
            if (_shape.Told != null && _savesLook)
                SampleTold();
            _to = null;
        }

        /// <summary>The thing is leaving, or the hole ends: saves what its animations have pending. Asks the game nothing.</summary>
        internal void Finish(SegmentData to)
        {
            for (int i = 0; i < _saved.Length; i++)
                Finish(_saved[i].Layers, to);
        }

        private static void Finish(AnimGate[] layers, SegmentData to)
        {
            for (int i = 0; i < layers?.Length; i++)
                layers[i].Finish(to.Anims);
        }

        /// <summary>A part was switched off, and with it all that is below it: animations stop, and particles are gone.</summary>
        private void SwitchOff(int from, int end)
        {
            for (int i = from; i < end; i++)
            {
                Finish(_saved[i].Layers, _to);
                _saved[i].Particles.SwitchOff();
            }
        }

        /// <summary>Everything of a part but its place. False when it is off: then nothing on it or below it is looked at.</summary>
        private bool SampleLook(ref RigPart part, ref Saved saved, int at)
        {
            if (part.Object == null)
            {
                _stale = true;
                return false;
            }
            bool on = at == 0 ? part.Object.activeInHierarchy : part.Object.activeSelf;
            if (Step(part.Node, StepKind.Shown, ref saved.Shown, on ? 1 : 0) && !on)
                SwitchOff(at, part.End);
            if (!on)
                return false;

            bool live = part.IsSolid;
            if (part.Renderer != null)
            {
                if (!part.IsUpToCamera)
                    Step(part.Node, StepKind.Drawn, ref saved.Drawn, part.Renderer.enabled ? 1 : 0);
                if (_savesLook && !(_isEffect && part.Renderer is ParticleSystemRenderer))
                    SampleMaterials(part, ref saved);
                if (part.Line != null)
                    SampleLine(part, ref saved);
            }
            else if (part.Light != null)
                Step(part.Node, StepKind.Drawn, ref saved.Drawn, part.Light.enabled ? 1 : 0);
            else if (part.Decal != null)
                Step(part.Node, StepKind.Drawn, ref saved.Drawn, part.Decal.enabled ? 1 : 0);
            if (saved.Shaders != null && (part.Renderer != null || part.Decal != null))
                saved.Shaders.Sample(part, _id, _time, _to.Shaders);
            if (part.Particles != null)
                live |= SampleParticles(part, ref saved);
            if (part.Trail != null || part.PlainTrail != null)
            {
                bool emits = part.Trail != null ? Emits(part.Trail) : part.PlainTrail.emitting;
                Step(part.Node, StepKind.Trail, ref saved.Trail, emits ? 1 : 0);
                live |= emits;
            }
            if (part.Animator != null)
                SampleAnimator(part, ref saved);
            if (live)
                saved.Live = _visit;
            return true;
        }

        private void SampleTold()
        {
            _told ??= new ValueGate[RigTables.Calls.Length];
            foreach (ToldScript one in _shape.Told)
                if (CallLog.TryGet(one.Script, out Vector3 told) && _told[RigTables.PlaceOf(one.Call)].Visit(told, RigTables.Enough))
                    _to.Calls.Add(new CallSample { Id = _id, Time = _time, Call = one.Call, X = told.x, Y = told.y, Z = told.z });
        }

        /// <summary>A method of its own: one that names a type that is gone can't run, and no part would be looked at.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Emits(Component trail) => ((AraTrail)trail).emit;

        private bool Step(uint node, StepKind kind, ref int last, int value)
        {
            if (value == last)
                return false;
            last = value;
            _to.Steps.Add(new StepSample { Id = _id, Time = _time, Kind = kind, Node = node, Value = value });
            return true;
        }

        private void SampleMaterials(in RigPart part, ref Saved saved)
        {
            part.Renderer.GetSharedMaterials(_materials);
            bool same = saved.Materials != null && saved.Materials.Length == _materials.Count;
            for (int i = 0; same && i < _materials.Count; i++)
                same = ReferenceEquals(saved.Materials[i], _materials[i]);
            if (same)
                return;
            saved.Materials = _materials.ToArray();
            // A name is a new text each time it is asked for.
            _names.Clear();
            foreach (Material material in _materials)
                _names.Add(material == null ? "" : material.name);
            string names = MaterialNames.Join(_names);
            if (names == saved.Names)
                return;
            saved.Names = names;
            _to.Steps.Add(new StepSample { Id = _id, Time = _time, Kind = StepKind.Material, Node = part.Node, Text = names });
        }

        /// <summary>True while something of it can be seen, by you or by someone who is there.</summary>
        private bool SampleParticles(in RigPart part, ref Saved saved)
        {
            ParticleSystem system = part.Particles;
            bool playing = system.isPlaying, emitting = system.isEmitting;
            // Most systems do nothing most of the time, and the rest needn't be asked then.
            bool paused = !playing && !emitting && (saved.Particles.Emitting || saved.Particles.AwaitsStart) && system.isPaused;
            int starts = saved.Particles.Starts;
            if ((emitting || paused || saved.Particles.Emitting)
                && saved.Particles.Visit(emitting, playing, paused, !emitting || system.main.loop, emitting ? system.time : 0))
                _to.Steps.Add(new StepSample { Id = _id, Time = _time, Kind = StepKind.Particles, Node = part.Node, Value = saved.Particles.Value });
            if (saved.Particles.Starts != starts)
                StartedAt = _time;
            return playing || saved.Particles.Emitting;
        }

        private void SampleLine(in RigPart part, ref Saved saved)
        {
            int count = Math.Min(part.Line.positionCount, byte.MaxValue + 1);
            if (count > _points.Length)
                _points = new Vector3[count];
            count = Math.Min(part.Line.GetPositions(_points), count);
            float width = part.Line.widthMultiplier;
            bool first = saved.Points == null || saved.Points.Length != count, wider = Math.Abs(width - saved.Width) >= Grown;
            if (first)
                saved.Points = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                // The line's width is that of its first point.
                if (!first && !(wider && i == 0) && (_points[i] - saved.Points[i]).sqrMagnitude < Moved)
                    continue;
                saved.Points[i] = _points[i];
                _to.Lines.Add(new LineSample { Id = _id, Time = _time, Node = part.Node, Point = (byte)i, P = _points[i], Width = width });
            }
            if (first || wider)
                saved.Width = width;
        }

        private void SampleAnimator(in RigPart part, ref Saved saved)
        {
            Animator animator = part.Animator;
            // Asking one that doesn't run only makes Unity complain.
            if (!animator.isActiveAndEnabled || !animator.isInitialized)
            {
                Finish(saved.Layers, _to);
                return;
            }
            saved.Layers ??= new AnimGate[animator.layerCount];
            for (int layer = 0; layer < saved.Layers.Length; layer++)
            {
                AnimSample now = AnimationCapture.Read(animator, layer);
                now.Id = _id;
                now.Node = part.Node;
                now.Time = _time;
                saved.Layers[layer].Visit(now, _to.Anims);
            }
        }

        private void SamplePlace(in RigPart part, ref Saved saved, bool isRoot)
        {
            Placing placing = isRoot ? part.Placing & Placing.Size : part.Placing;
            if (placing == Placing.Nothing)
                return;
            Vector3 p = Vector3.zero, s = Vector3.one;
            Quaternion r = Quaternion.identity;
            if ((placing & (Placing.Place | Placing.Turn)) != 0)
            {
                part.Transform.GetLocalPositionAndRotation(out p, out r);
                if ((placing & Placing.Turn) == 0)
                    r = Quaternion.identity;
            }
            if ((placing & Placing.Size) != 0)
                s = isRoot && _isEffect ? part.Transform.lossyScale : part.Transform.localScale;
            if ((p - saved.P).sqrMagnitude < Moved && !IsGrown(s, saved.S) && Rotation.Angle(r, saved.R) < Turned)
                return;
            saved.P = p;
            saved.R = r;
            saved.S = s;
            _to.Nodes.Add(new NodeSample { Id = _id, Time = _time, Node = part.Node, P = p, R = r, S = s });
        }

        private static bool IsGrown(Vector3 a, Vector3 b) => Math.Abs(a.x - b.x) >= Grown || Math.Abs(a.y - b.y) >= Grown || Math.Abs(a.z - b.z) >= Grown;

        // Parts that come and go

        /// <summary>Makes the shape anew. What was saved of a part goes with its number.</summary>
        private void Renew()
        {
            _stale = false;
            Saved[] before = _saved;
            _shape = RigShape.Of(_shape.Root);
            _saved = new Saved[_shape.Parts.Length];
            // They are nearly all where they were.
            int from = 0;
            for (int i = 0; i < _saved.Length; i++)
            {
                ref RigPart part = ref _shape.Parts[i];
                Saved? known = Take(before, part.Node, ref from) ?? Returned(part.Node);
                _saved[i] = known == null ? New(part) : Watching(known.Value, part);
            }
            foreach (Saved gone in before)
                if (gone.Node != Taken)
                    Leave(gone);
        }

        /// <summary>Marks what was carried over. No part has this number.</summary>
        private const uint Taken = PlayerNodes.Spine;

        private static Saved? Take(Saved[] before, uint node, ref int from)
        {
            for (int i = 0; i < before.Length; i++)
            {
                int at = (from + i) % before.Length;
                if (before[at].Node != node)
                    continue;
                Saved found = before[at];
                before[at].Node = Taken;
                from = at + 1;
                return found;
            }
            return null;
        }

        private Saved? Returned(uint node)
        {
            for (int i = 0; i < _gone?.Count; i++)
                if (_gone[i].Node == node)
                {
                    Saved found = _gone[i];
                    _gone.RemoveAt(i);
                    return found;
                }
            return null;
        }

        /// <summary>A part that is gone doesn't show, and stays known in case it comes back.</summary>
        private void Leave(Saved gone)
        {
            Finish(gone.Layers, _to);
            gone.Particles.SwitchOff();
            Step(gone.Node, StepKind.Shown, ref gone.Shown, 0);
            // Another copy of it has other materials.
            gone.Materials = null;
            (_gone ??= new List<Saved>()).Add(gone);
        }
    }
}
