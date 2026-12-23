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
            /// <summary>The size of what the original is in.</summary>
            internal Vector3 Scale = Vector3.one;
            /// <summary>The level has one of it, so what was copied is the model itself.</summary>
            internal bool IsOnly;
            internal bool IsGiven;
            /// <summary>Models that nothing needs now. They are off.</summary>
            internal readonly Stack<RigPlayer> Spare = new Stack<RigPlayer>();
        }

        /// <summary>
        /// The scripts that stay on a model. Those of the game follow the camera, spin, or pass on to a material what an
        /// animation changes; the last three belong to lights, decals and trails. By name, as an update can remove one.
        /// </summary>
        private static readonly HashSet<string> Kept = new HashSet<string>
        {
            "JumpPadVfx", "VfxDistanceScaler", "ForceRotation", "LookAtCamera", "Rotator", "SsprPlaneObject",
            "UniversalAdditionalLightData", "DecalProjector", "AraTrail",
        };

        private readonly HoleInfo _hole;
        /// <summary>The level's things, by the keys that the recording has for them.</summary>
        private readonly Dictionary<string, GameObject> _level;
        private readonly MaterialBook _book;
        private readonly Gaps _gaps;
        /// <summary>Null when reports are off.</summary>
        private readonly WatchReporter _reporter;
        private readonly ModelHolder _holder = new ModelHolder();
        /// <summary>Null for one there is no model for.</summary>
        private readonly Dictionary<(EntityKind Kind, string Key), Template> _templates = new Dictionary<(EntityKind, string), Template>();
        private readonly List<RigPlayer> _made = new List<RigPlayer>();

        internal ThingModels(HoleInfo hole, Dictionary<string, GameObject> level, MaterialBook book, Gaps gaps, WatchReporter reporter)
        {
            _hole = hole;
            _level = level;
            _book = book;
            _gaps = gaps;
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
            return new RigTracks(thing, template.Shape.Parts, template.Places, null);
        }

        /// <summary>A model that is off, one that was given back if there is one. Null when there is none to give.</summary>
        internal RigPlayer Take(EntityKind kind, string key)
        {
            Template template = Find(kind, key);
            return template == null ? null : template.Spare.Count > 0 ? template.Spare.Pop() : Make(template);
        }

        internal void Return(EntityKind kind, string key, RigPlayer model)
        {
            model.Leave();
            Find(kind, key).Spare.Push(model);
        }

        /// <summary>Makes one more to have ready, if there can be another. Only for a key that has a model.</summary>
        internal void Prepare(EntityKind kind, string key)
        {
            Template template = Find(kind, key);
            RigPlayer model = Make(template);
            if (model != null)
                template.Spare.Push(model);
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
            var model = new RigPlayer(shape, _book, template.Materials, template.Scale, _gaps);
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
            if (source != null)
                _templates[(kind, key)] = template = Copy(kind, source);
            return template;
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
                default:
                    return null;
            }
        }

        private Template Copy(EntityKind kind, GameObject source)
        {
            GameObject copy = _holder.Copy(source);
            var template = new Template { IsOnly = kind == EntityKind.Level };
            if (template.IsOnly && source.transform.parent != null)
                template.Scale = source.transform.parent.lossyScale;
            if (kind == EntityKind.Spawned && ThingSources.IsWall(source))
                DressWall(copy);

            // Before anything is taken off: scripts say what is a part, and what of its place counts.
            template.Shape = RigShape.Of(copy.transform);
            template.Places = RigTracks.PlacesOf(template.Shape.Parts);
            template.Materials = new FirstMaterials(template.Shape, _book);
            if (template.Shape.Others != null)
                foreach (Transform other in template.Shape.Others)
                    other.gameObject.SetActive(false);
            Strip.Scripts(copy, type => Kept.Contains(type.Name));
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

        /// <summary>Particles and trails don't start by themselves.</summary>
        private static void Quiet(RigShape shape)
        {
            foreach (RigPart part in shape.Parts)
            {
                if (!(part.Particles is null))
                {
                    ParticleSystem.MainModule main = part.Particles.main;
                    main.playOnAwake = false;
                    part.Particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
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
