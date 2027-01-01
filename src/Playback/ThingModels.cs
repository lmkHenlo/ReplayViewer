using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Gives out the models of carts, items and hazards, and takes them back: most things come and go, so a model shows one
    /// after another. All are copies, without scripts, that never woke up while they had them; also those of the level's own
    /// things, as taking the scripts off the originals would break the ice and take the carts off the game's lists.
    /// </summary>
    internal sealed class ThingModels
    {
        /// <summary>What all models with a key are copied from.</summary>
        private sealed class Template
        {
            internal RigShape Shape;
            /// <summary>Where each part is in it, by its number.</summary>
            internal Dictionary<uint, int> Places;
            internal FirstMaterials Materials;
            internal RigSystems Systems;
            /// <summary>Null when it has none.</summary>
            internal ScorchMarks Marks;
            /// <summary>The same for scripts that are told something.</summary>
            internal RigCalls.Places Calls;
            /// <summary>What changes when somebody looks through the scope. Null for all but a charging railgun.</summary>
            internal ScopeParts Scope;
            /// <summary>How it looks when nothing else is said of it, and how long its particles then last, in ticks. Null until it is asked for.</summary>
            internal RigTracks AsMade;
            internal int Length;
            /// <summary>The size of what the original is in.</summary>
            internal Vector3 Scale = Vector3.one;
            /// <summary>The level has one of it, so what was copied is the model itself.</summary>
            internal bool IsOnly;
            internal bool IsGiven;
            /// <summary>Models that nothing needs now. They are off.</summary>
            internal readonly List<RigPlayer> Spare = new List<RigPlayer>();
        }

        /// <summary>
        /// The scripts that stay on a model. Those of the game follow the camera, spin, or pass on to a mesh or a material what
        /// an animation changes; the last three belong to lights, decals and trails. By name, as an update can remove one.
        /// </summary>
        private static readonly HashSet<string> Kept = new HashSet<string>
        {
            "JumpPadVfx", "VfxDistanceScaler", "ForceRotation", "LookAtCamera", "Rotator", "SsprPlaneObject",
            "BubbleVfxMaterialHandler", "SpringBootsSpringVfx", "ThunderstormCloudVfx", "ThunderstormSpiritVfx",
            "UniversalAdditionalLightData", "DecalProjector", "AraTrail",
        };

        /// <summary>
        /// Kinds of things that models are made for, beside the level's own: several times what the game has. A key can name one of
        /// them by its number with any words before it.
        /// </summary>
        private const int MostKinds = 500;

        private readonly HoleInfo _hole;
        /// <summary>The level's things, by the keys that the recording has for them.</summary>
        private readonly Dictionary<string, GameObject> _level;
        private readonly MaterialBook _book;
        private readonly Gaps _gaps;
        private readonly EffectPlayer _effects;
        /// <summary>Null when the hole has none.</summary>
        private readonly CelebrationModels _celebrations;
        /// <summary>Null when reports are off.</summary>
        private readonly WatchReporter _reporter;
        private readonly ModelHolder _holder = new ModelHolder();
        /// <summary>Null for one there is no model for.</summary>
        private readonly Dictionary<(EntityKind Kind, string Key), Template> _templates = new Dictionary<(EntityKind, string), Template>(FileText.Keys);
        /// <summary>How many of them came with the recording.</summary>
        private int _kinds;
        private readonly List<RigPlayer> _made = new List<RigPlayer>();
        /// <summary>It was said that scorch marks aren't as they were.</summary>
        private bool _toldOfMarks;

        internal ThingModels(HoleInfo hole, Dictionary<string, GameObject> level, MaterialBook book, Gaps gaps, EffectPlayer effects, CelebrationModels celebrations,
            WatchReporter reporter)
        {
            _hole = hole;
            _level = level;
            _book = book;
            _gaps = gaps;
            _effects = effects;
            _celebrations = celebrations;
            _reporter = reporter;
        }

        /// <summary>How many there are, in use or not.</summary>
        internal int Count => _made.Count;

        /// <summary>Whether there is a model for something. The first time this makes what all of its models come from.</summary>
        internal bool Has(EntityKind kind, string key) => Find(kind, key) != null;

        /// <summary>Sorts what was recorded of a thing by the parts of its model. Only for one that has a model.</summary>
        internal RigTracks Sort(EntityTrack thing)
        {
            Template template = Find(thing.Kind, thing.Key);
            RigCalls.Check(thing);
            return new RigTracks(thing, template.Shape.Parts, template.Places, template.Systems.Nodes, template.Calls?.Sources);
        }

        /// <summary>How something looks of which only its key was recorded. Only for a key that has a model.</summary>
        /// <param name="length">How long after its start nothing of its particles is left, in ticks.</param>
        internal RigTracks AsMade(EntityKind kind, string key, out int length)
        {
            Template template = Find(kind, key);
            template.AsMade ??= AsMade(template);
            length = template.Length;
            return template.AsMade;
        }

        /// <summary>
        /// A model that is off, one that was given back if there is one. Null when there is none to give. Of those that were
        /// given back, one whose scripts were told most already: one that was told less can also show things of which less is
        /// known, and would be missed there.
        /// </summary>
        /// <param name="look">What it will show.</param>
        internal RigPlayer Take(EntityKind kind, string key, RigTracks look)
        {
            Template template = Find(kind, key);
            if (template == null)
                return null;
            int best = -1, least = int.MaxValue;
            for (int i = template.Spare.Count - 1; i >= 0 && least > 0; i--)
            {
                int isNew = template.Spare[i].NewFor(look);
                if (isNew < 0 || isNew >= least)
                    continue;
                best = i;
                least = isNew;
            }
            if (best < 0)
                return Make(template);
            RigPlayer model = template.Spare[best];
            template.Spare.RemoveAt(best);
            return model;
        }

        internal void Return(EntityKind kind, string key, RigPlayer model)
        {
            model.Leave();
            Find(kind, key).Spare.Add(model);
        }

        /// <summary>Makes one more to have ready, if there can be another. Only for a key that has a model.</summary>
        internal void Prepare(EntityKind kind, string key)
        {
            Template template = Find(kind, key);
            RigPlayer model = Make(template);
            if (model != null)
                template.Spare.Add(model);
        }

        /// <summary>To be called while the hole's scene is still there.</summary>
        internal void Clear()
        {
            foreach (RigPlayer model in _made)
                new GuardedStep("letting go of a model", model.LetGo).Run();
            _made.Clear();
            _templates.Clear();
            _holder.Clear();
        }

        private RigPlayer Make(Template template)
        {
            RigShape shape = template.Shape;
            if (!template.IsOnly)
                shape = shape.For(Object.Instantiate(shape.Root.gameObject).transform);
            else if (template.IsGiven)
                return null;
            else
            {
                template.IsGiven = true;
                shape.Root.SetParent(null, false);
            }
            var model = new RigPlayer(shape, _book, template.Materials, template.Scale, _gaps, _effects, template.Systems, template.Marks,
                RigCalls.Of(shape, template.Calls, _gaps, _effects.Report), template.Scope);
            _made.Add(model);
            _reporter?.Made(model.Body);
            return model;
        }

        private Template Find(EntityKind kind, string key)
        {
            if (_templates.TryGetValue((kind, key), out Template template))
                return template;
            // One that can't be made isn't tried again.
            _templates.Add((kind, key), null);
            GameObject source = Source(kind, key);
            if (source == null)
                return null;
            if (kind != EntityKind.Level && ++_kinds > MostKinds)
            {
                Notices.SayTooMany();
                return null;
            }
            return _templates[(kind, key)] = Copy(kind, key, source);
        }

        private GameObject Source(EntityKind kind, string key)
        {
            switch (kind)
            {
                case EntityKind.Spawned:
                    return ThingSources.Spawned(key);
                case EntityKind.Level:
                    return _level.TryGetValue(key, out GameObject own) ? own : null;
                case EntityKind.Thrown when key == ThingKey.HitTee:
                    return ThingSources.HitTee();
                case EntityKind.Thrown:
                    return ThingSources.Thrown(key);
                case EntityKind.Ice:
                    return ThingSources.Ice();
                case EntityKind.PlayerExtras:
                    return ThingSources.Extras();
                case EntityKind.Effect when ThingKey.ReadCelebration(key, out string cosmetic):
                    return _celebrations?.Find(cosmetic);
                case EntityKind.Effect:
                    return ThingSources.Effect(key);
                case EntityKind.Cloud:
                    return ThingSources.Storm(key);
                default:
                    return null;
            }
        }

        private Template Copy(EntityKind kind, string key, GameObject source)
        {
            GameObject copy = _holder.Copy(source);
            var template = new Template { IsOnly = kind == EntityKind.Level };
            if (template.IsOnly && source.transform.parent != null)
                template.Scale = source.transform.parent.lossyScale;
            if (kind == EntityKind.Spawned && ThingSources.IsWall(source))
                DressWall(copy);
            if (kind == EntityKind.Effect && !ThingKey.ReadCelebration(key, out _))
            {
                // The game's own are kept from being saved with a scene and from being seen in it. This one goes with it.
                copy.hideFlags = HideFlags.None;
                _gaps.Try("putting effects where the game draws them", () => ThingSources.PutInLayer(copy));
            }

            if (StarModels.AreOn(copy) && !(GameAccess.Works(GameAccess.ShowStars) && _gaps.Try(GameAccess.ShowStars, () => StarModels.Add(copy))))
                Notices.ShowMissing(GameAccess.ShowStars);

            // Before anything is taken off: scripts say what is a part, and what of its place counts.
            template.Shape = RigShape.Of(copy.transform);
            template.Places = RigTracks.PlacesOf(template.Shape.Parts);
            template.Materials = new FirstMaterials(template.Shape, _book);
            ParticleNode[] systems = ParticleReader.SystemsOf(template.Shape);
            _gaps.Try("showing what a railgun charges with through its scope", () => template.Scope = ScopeParts.Of(template.Shape));
            template.Scope?.Mark(systems);
            template.Systems = new RigSystems(key, template.Shape, systems);
            if (GameAccess.Works(GameAccess.ShowScorches))
                template.Marks = ScorchMarks.Of(template.Shape);
            else if (!_toldOfMarks && Array.Exists(template.Shape.Parts, part => !(part.Decal is null)))
            {
                _toldOfMarks = true;
                Notices.ShowMissing(GameAccess.ShowScorches);
            }
            template.Calls = RigCalls.Find(template.Shape, _gaps);
            if (template.Shape.Others != null)
                foreach (Transform other in template.Shape.Others)
                    other.gameObject.SetActive(false);
            Strip.Scripts(copy, type => Kept.Contains(type.Name) || RigCalls.Keeps(type));
            foreach (MonoBehaviour script in copy.GetComponentsInChildren<MonoBehaviour>(true))
                if (script != null && !Kept.Contains(script.GetType().Name))
                    script.enabled = false;
            Quiet(template.Shape);
            // The level's own with a network number are off, as no match switches them on. The others move by themselves.
            if (template.IsOnly && source.activeSelf)
                source.SetActive(false);
            return template;
        }

        /// <summary>A wall has nothing to draw until it has the look of its course.</summary>
        private void DressWall(GameObject wall)
        {
            if (!GameAccess.Works(GameAccess.ShowWalls) || !_gaps.Try(GameAccess.ShowWalls, () => ThingSources.DressWall(wall, _hole)))
                Notices.ShowMissing(GameAccess.ShowWalls);
        }

        /// <summary>Notes what of a model isn't standard, as the recorder does with a thing, and that all its particles start at once.</summary>
        private static RigTracks AsMade(Template template)
        {
            var budget = new MemoryBudget();
            var parts = new List<RigTracks.Part>();
            RigPart[] shape = template.Shape.Parts;
            StepTrack Off(StepKind kind, uint node)
            {
                var track = new StepTrack { Kind = kind, Node = node };
                track.Add(0, new StepSample { Kind = kind, Node = node }, budget);
                return track;
            }
            for (int i = 0; i < shape.Length; i++)
            {
                var part = new RigTracks.Part { At = i };
                // Where the whole of it is and whether it is on is told each time.
                if (i > 0)
                {
                    shape[i].Transform.GetLocalPositionAndRotation(out Vector3 p, out Quaternion r);
                    part.Place = new NodeTrack { Node = shape[i].Node };
                    part.Place.Add(0, new NodeSample { Node = shape[i].Node, P = p, R = r, S = shape[i].Transform.localScale }, budget);
                    if (!shape[i].Object.activeSelf)
                        part.Shown = Off(StepKind.Shown, shape[i].Node);
                }
                if (shape[i].Renderer != null && !shape[i].Renderer.enabled)
                    part.Drawn = Off(StepKind.Drawn, shape[i].Node);
                parts.Add(part);
            }
            ParticleNode[] systems = ParticleReader.SystemsAsMade(template.Shape);
            for (int i = 0; i < systems.Length; i++)
                if (!systems[i].IsOff)
                    systems[i].Runs = new[] { new ParticleRun(0, ParticleRun.Never, ParticleRun.OverAt(0, ParticleRun.Never, systems[i].Facts)) };
            ParticleUnit[] units = ParticleUnit.Of(systems);
            foreach (ParticleUnit unit in units)
                template.Length = Math.Max(template.Length, Math.Min(unit.Runs[0].End, Ticks.From(EffectTraits.Longest)));
            return new RigTracks(parts.ToArray(), units);
        }

        /// <summary>Trails don't start by themselves. Neither do particles: <see cref="RigSystems"/> has seen to that.</summary>
        private static void Quiet(RigShape shape)
        {
            foreach (RigPart part in shape.Parts)
            {
                if (!(part.PlainTrail is null))
                {
                    part.PlainTrail.emitting = false;
                    part.PlainTrail.enabled = false;
                }
                if (part.Trail is Behaviour trail)
                    trail.enabled = false;
            }
        }
    }
}
