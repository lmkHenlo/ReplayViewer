using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// What was recorded of one thing, sorted by the parts of its model, so that a frame only goes through what there is.
    /// Worked out once for each thing, before it is shown.
    /// </summary>
    internal sealed class RigTracks
    {
        /// <summary>Twice what any of the game's things has. A file can claim more.</summary>
        private const int MostLayers = 8;

        /// <summary>A part that something was recorded of, or that an animation can change. A track is null when it wasn't saved.</summary>
        internal struct Part
        {
            /// <summary>Where it is in the shape.</summary>
            internal int At;
            internal StepTrack Shown, Drawn, Materials;
            internal NodeTrack Place;
            internal LineTrack Line;
            /// <summary>Null when there is none.</summary>
            internal ShaderTrack[] Shaders;
            /// <summary>What the part was given of those last.</summary>
            internal Vector4[] Given;
            /// <summary>Which of them it has, a bit for each row of <see cref="RigTables"/>.</summary>
            internal uint Set;
            /// <summary>By layer. Null when the part has no animator.</summary>
            internal AnimTrack[] Layers;
        }

        private static readonly AnimTrack[] NoLayers = Array.Empty<AnimTrack>();

        internal readonly EntityTrack Thing;
        /// <summary>In the order of the shape, so from the top down.</summary>
        internal readonly Part[] Parts;
        /// <summary>How many parts were recorded that the model doesn't have.</summary>
        internal readonly int NotFound;

        /// <param name="shape">The parts of the model.</param>
        /// <param name="places">Where each of them is, by its number, see <see cref="PlacesOf"/>.</param>
        internal RigTracks(EntityTrack thing, RigPart[] shape, Dictionary<uint, int> places)
        {
            Thing = thing;
            var parts = new Part[shape.Length];
            var used = new bool[shape.Length];
            var lost = new HashSet<uint>();
            for (int i = 0; i < shape.Length; i++)
            {
                parts[i].At = i;
                bool isAnimator = !(shape[i].Animator is null);
                used[i] = shape[i].IsAnimated || isAnimator;
                if (isAnimator)
                    parts[i].Layers = NoLayers;
            }

            // Where the part with a number is, or -1, which is counted.
            int Find(uint node)
            {
                if (places.TryGetValue(node, out int at))
                    return at;
                lost.Add(node);
                return -1;
            }

            foreach (StepTrack track in thing.Steps)
            {
                int at = Find(track.Node);
                if (at < 0)
                    continue;
                if (track.Kind == StepKind.Shown)
                    parts[at].Shown = track;
                else if (track.Kind == StepKind.Drawn)
                    parts[at].Drawn = track;
                else if (track.Kind == StepKind.Material)
                    parts[at].Materials = track;
                else
                    continue;
                used[at] = true;
            }
            foreach (NodeTrack track in thing.Nodes)
            {
                int at = Find(track.Node);
                if (at < 0)
                    continue;
                parts[at].Place = track;
                used[at] = true;
            }
            foreach (LineTrack track in thing.Lines)
            {
                int at = Find(track.Node);
                if (at < 0 || shape[at].Line is null)
                    continue;
                parts[at].Line = track;
                used[at] = true;
            }
            foreach (ShaderTrack track in thing.Shaders)
            {
                int at = Find(track.Node);
                if (at < 0 || shape[at].Renderer is null || track.Property < 1 || track.Property > RigTables.Rows.Length || !RigTables.IsRenderers(RigTables.Rows[track.Property - 1]))
                    continue;
                ref Part part = ref parts[at];
                int count = part.Shaders?.Length ?? 0;
                Array.Resize(ref part.Shaders, count + 1);
                part.Shaders[count] = track;
                part.Given = new Vector4[count + 1];
                used[at] = true;
            }
            foreach (AnimTrack track in thing.Anims)
            {
                int at = Find(track.Node);
                if (at < 0 || parts[at].Layers == null || track.Layer >= MostLayers)
                    continue;
                if (parts[at].Layers.Length <= track.Layer)
                    Array.Resize(ref parts[at].Layers, track.Layer + 1);
                parts[at].Layers[track.Layer] = track;
            }

            NotFound = lost.Count;
            var kept = new List<Part>();
            for (int i = 0; i < parts.Length; i++)
                if (used[i])
                    kept.Add(parts[i]);
            Parts = kept.ToArray();
        }

        /// <summary>Where each part is in a shape, by its number.</summary>
        internal static Dictionary<uint, int> PlacesOf(RigPart[] shape)
        {
            var places = new Dictionary<uint, int>();
            for (int i = 0; i < shape.Length; i++)
                places.TryAdd(shape[i].Node, i);
            return places;
        }
    }
}
