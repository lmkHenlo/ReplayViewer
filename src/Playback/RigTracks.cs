using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// What was recorded of one thing, sorted by the parts of its model, so that a frame only goes through what there is.
    /// Worked out once for each thing, before it is shown, and never changed: what a model was given of it is the model's.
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
            internal StepTrack Shown, Drawn, Materials, Trail;
            internal NodeTrack Place;
            internal LineTrack Line;
            /// <summary>Null when there is none.</summary>
            internal ShaderTrack[] Shaders;
            /// <summary>By layer. Null when the part has no animator.</summary>
            internal AnimTrack[] Layers;
        }

        private static readonly AnimTrack[] NoLayers = Array.Empty<AnimTrack>();
        private static readonly ParticleUnit[] NoParticles = Array.Empty<ParticleUnit>();

        internal readonly EntityTrack Thing;
        /// <summary>In the order of the shape, so from the top down.</summary>
        internal readonly Part[] Parts;
        /// <summary>What of its particles plays together, and when.</summary>
        internal readonly ParticleUnit[] Particles;
        /// <summary>What each of the model's scripts was told. Null when there are none, or nothing is known.</summary>
        internal readonly ToldTrack[] Told;
        /// <summary>Which of them the recording has, a bit for each.</summary>
        internal readonly uint Known;
        /// <summary>
        /// How many parts were recorded that the model doesn't have, and how many of those had particles. In older recordings
        /// those can be effects that hung on the thing: they were saved as parts of it, and no model has them.
        /// </summary>
        internal readonly int NotFound, NotFoundWithParticles;
        /// <summary>One of its systems started more often than can be shown.</summary>
        internal readonly bool HasTooMany;

        /// <summary>For a model that always looks the same but for its particles.</summary>
        internal RigTracks(Part[] parts, ParticleUnit[] particles)
        {
            Parts = parts;
            Particles = particles;
        }

        /// <param name="shape">The parts of the model.</param>
        /// <param name="places">Where each of them is, by its number, see <see cref="PlacesOf"/>.</param>
        /// <param name="systems">Its particle systems, without when they played. Null when it has none.</param>
        /// <param name="told">Where the recording has what its scripts are told. Null when it has none that are.</param>
        internal RigTracks(EntityTrack thing, RigPart[] shape, Dictionary<uint, int> places, ParticleNode[] systems, ToldBy[] told = null)
        {
            Thing = thing;
            var parts = new Part[shape.Length];
            var used = new bool[shape.Length];
            var lost = new HashSet<uint>();
            var particles = new StepTrack[shape.Length];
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
                else if (track.Kind == StepKind.Trail)
                    parts[at].Trail = track;
                else
                {
                    if (track.Kind == StepKind.Particles)
                        particles[at] = track;
                    continue;
                }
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
                if (at < 0 || track.Property < 1 || track.Property > RigTables.Rows.Length
                    || (RigTables.IsRenderers(RigTables.Rows[track.Property - 1]) ? shape[at].Renderer is null : shape[at].Decal is null))
                    continue;
                ref Part part = ref parts[at];
                int count = part.Shaders?.Length ?? 0;
                Array.Resize(ref part.Shaders, count + 1);
                part.Shaders[count] = track;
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
            foreach (StepTrack track in thing.Steps)
                if (track.Kind == StepKind.Particles && lost.Contains(track.Node))
                    NotFoundWithParticles++;
            if (told != null)
                Told = Array.ConvertAll(told, by => by.Call != 0 ? new ToldTrack(thing.Call(by.Call)) : new ToldTrack(parts[by.Part].Place));
            for (int i = 0; i < Told?.Length; i++)
                if (!Told[i].IsUnknown)
                    Known |= 1u << i;
            ParticleNode[] played = systems == null || systems.Length == 0 ? null : Played(thing, systems, shape, parts, particles);
            Particles = played == null ? NoParticles : ParticleUnit.Of(played);
            HasTooMany = played != null && Array.Exists(played, system => system.Runs.Length == ParticleRun.Most);
            var kept = new List<Part>();
            for (int i = 0; i < parts.Length; i++)
                if (used[i])
                    kept.Add(parts[i]);
            Parts = kept.ToArray();
        }

        /// <summary>The systems with when each of them played.</summary>
        private static ParticleNode[] Played(EntityTrack thing, ParticleNode[] systems, RigPart[] shape, Part[] parts, StepTrack[] particles)
        {
            int came = thing.Presence.Count == 0 ? 0 : thing.Presence.Times[0];
            var played = (ParticleNode[])systems.Clone();
            var shown = new List<StepTrack>();
            for (int i = 0; i < played.Length; i++)
            {
                ref ParticleNode system = ref played[i];
                shown.Clear();
                for (int at = system.At; at >= 0; at = at == 0 ? -1 : shape[at].Up)
                    if (parts[at].Shown != null)
                    {
                        shown.Add(parts[at].Shown);
                        system.IsOff |= IsNever(parts[at].Shown, came);
                    }
                // What the game hides by where the camera is, isn't recorded.
                system.Facts.Draws &= shape[system.At].IsUpToCamera ? shape[system.At].Renderer.enabled : system.IsInScope || !IsNever(parts[system.At].Drawn, came);
                system.Shown = shown.ToArray();
                system.Runs = ParticleRun.Of(particles[system.At], system.Facts, shown, system.Above < 0 ? null : played[system.Above].Runs);
            }
            return played;
        }

        /// <summary>Whether a part was off, or not drawn, from the moment its thing came. Until it is first said, it is on.</summary>
        private static bool IsNever(StepTrack track, int came)
        {
            if (track == null || track.Count == 0 || track.Times[0] > came)
                return false;
            for (int i = 0; i < track.Count; i++)
                if (track.Values[i].Value != 0)
                    return false;
            return true;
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
