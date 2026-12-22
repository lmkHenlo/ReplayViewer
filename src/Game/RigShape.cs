using System;
using System.Collections.Generic;
using Ara;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ReplayViewer
{
    /// <summary>
    /// What counts of a part's place inside its thing. What doesn't is left as it is: something else moves it, in a replay
    /// too.
    /// </summary>
    [Flags]
    internal enum Placing : byte { Nothing = 0, Place = 1, Turn = 2, Size = 4, All = Place | Turn | Size }

    /// <summary>A transform of a thing that is drawn itself or has something drawn below it, and what is on it.</summary>
    internal struct RigPart
    {
        /// <summary>Its number in the files, see <see cref="NodePath"/>.</summary>
        internal uint Node;
        /// <summary>Where the part it is in is in the list; -1 for the thing itself.</summary>
        internal int Up;
        /// <summary>Where the next part that isn't below it is in the list.</summary>
        internal int End;
        internal Placing Placing;

        internal Transform Transform;
        internal GameObject Object;
        // Null when it has none.
        internal Renderer Renderer;
        internal Light Light;
        internal DecalProjector Decal;
        internal ParticleSystem Particles;
        internal AraTrail Trail;
        internal TrailRenderer PlainTrail;
        internal LineRenderer Line;
        internal Animator Animator;

        /// <summary>Something of it shows whenever it is on, unlike particles and trails.</summary>
        internal bool IsSolid;
        /// <summary>The game switches its renderer by how far away your camera is.</summary>
        internal bool HidesByDistance;
        /// <summary>The rows of <see cref="RigTables"/> that can be on it, a bit for each.</summary>
        internal uint Rows;
    }

    /// <summary>
    /// The parts of a thing that a replay needs: which transforms show, what they are called and what is on them. Worked out
    /// the same way when a hole is recorded and when it is played back, on the same prefabs, so that both give every part
    /// the same number.
    /// </summary>
    internal sealed class RigShape
    {
        /// <summary>What is found on the way down and holds for all that is below.</summary>
        private struct Above
        {
            internal bool Animator, HidesByDistance;
            internal uint Rows;
        }

        // Kept from one shape to the next.
        private static readonly List<Component> _found = new List<Component>();
        private static readonly List<RigPart> _parts = new List<RigPart>();
        private static readonly List<bool> _animated = new List<bool>(), _facing = new List<bool>();
        private static readonly List<Transform> _containers = new List<Transform>(), _shaken = new List<Transform>(), _scaled = new List<Transform>();
        private static readonly List<string> _names = new List<string>();
        private static uint _everywhere;

        /// <summary>From the top down; the first is the thing itself, and a part's own parts follow it.</summary>
        internal readonly RigPart[] Parts;
        internal readonly Transform Root;
        /// <summary>How many transforms there were in the whole tree the thing is in.</summary>
        internal readonly int Transforms;

        private RigShape(Transform root)
        {
            Root = root;
            Transforms = root.hierarchyCount;
            Parts = _parts.ToArray();
            for (int i = 0; i < Parts.Length; i++)
                Finish(ref Parts[i], i);
            Name();
        }

        internal static RigShape Of(Transform root)
        {
            Clear();
            try
            {
                Walk(root, -1, default);
                return new RigShape(root);
            }
            finally
            {
                // Nothing of the game's is held on to.
                Clear();
            }
        }

        private static void Clear()
        {
            _found.Clear();
            _parts.Clear();
            _animated.Clear();
            _facing.Clear();
            _containers.Clear();
            _shaken.Clear();
            _scaled.Clear();
            _names.Clear();
            _everywhere = 0;
        }

        /// <summary>
        /// Only the thing itself shows, as a mesh, and nothing on it can change how: a club, a pistol or a burger.
        /// </summary>
        internal bool IsPlain
        {
            get
            {
                ref RigPart root = ref Parts[0];
                return Parts.Length == 1 && root.Renderer is MeshRenderer && root.Animator is null && root.Particles is null && root.Trail is null
                       && root.Light is null && root.Decal is null && root.Rows == 0;
            }
        }

        /// <summary>The number that a transform has as a part of a thing; 0 for the thing itself.</summary>
        internal static uint NodeOf(Transform node, Transform root) => NodePath.Hash(PathOf(node, root));

        private static string PathOf(Transform node, Transform root)
        {
            if (ReferenceEquals(node, root))
                return "";
            Transform up = node.parent;
            if (up == null)
                throw new ArgumentException("It isn't a part of that.");
            string name = NodePath.Plain(node.name);
            int number = 0;
            for (int i = 0; !ReferenceEquals(up.GetChild(i), node); i++)
                if (NodePath.Plain(up.GetChild(i).name) == name)
                    number++;
            return NodePath.Below(PathOf(up, root), name, number);
        }

        /// <summary>Adds a transform and what is below it, unless nothing there shows or it belongs to something else.</summary>
        private static void Walk(Transform place, int up, Above above)
        {
            var part = new RigPart { Up = up, Transform = place, HidesByDistance = above.HidesByDistance };
            bool animated = above.Animator, facing = false, pooled = false;
            // One question for everything that is on it: far cheaper than one for each type.
            place.GetComponents(_found);
            foreach (Component one in _found)
                switch (one)
                {
                    case null:
                    case Transform _:
                        break;
                    case Renderer renderer:
                        part.Renderer = renderer;
                        part.PlainTrail = renderer as TrailRenderer;
                        part.Line = renderer as LineRenderer;
                        part.IsSolid |= !(renderer is ParticleSystemRenderer || renderer is TrailRenderer);
                        break;
                    case ParticleSystem particles:
                        part.Particles = particles;
                        break;
                    case Light light:
                        part.Light = light;
                        part.IsSolid = true;
                        break;
                    case Animator animator:
                        part.Animator = animator;
                        above.Animator = true;
                        break;
                    case Canvas _:
                        if (up >= 0)
                            return;
                        break;
                    case MonoBehaviour script:
                        if (up >= 0 && IsSomethingElse(script))
                            return;
                        Note(script, ref part, ref above, ref facing, ref pooled);
                        break;
                }
            // The game hangs effects from its pool on things. Those that are built into a prefab aren't called copies.
            if (pooled && up >= 0 && place.name.EndsWith("(Clone)", StringComparison.Ordinal))
                return;

            part.HidesByDistance = above.HidesByDistance;
            part.Rows = above.Rows;
            int at = _parts.Count;
            _parts.Add(part);
            _animated.Add(animated);
            _facing.Add(facing);
            int children = place.childCount;
            for (int i = 0; i < children; i++)
                Walk(place.GetChild(i), at, above);

            bool shows = !(part.Renderer is null && part.Particles is null && part.Light is null && part.Decal is null && part.Trail is null);
            if (up >= 0 && !shows && _parts.Count == at + 1)
            {
                _parts.RemoveAt(at);
                _animated.RemoveAt(at);
                _facing.RemoveAt(at);
                return;
            }
            part.End = _parts.Count;
            part.Object = place.gameObject;
            _parts[at] = part;
        }

        /// <summary>What is recorded on its own, or as an effect: riders in a cart, ice, a storm's clouds.</summary>
        private static bool IsSomethingElse(MonoBehaviour script) =>
            script is NetworkIdentity || script is PlayerInfo || script is FreezeBombIceBlock || script is ThunderstormSpiritVfx || script is ThunderstormCloudVfx;

        private static void Note(MonoBehaviour script, ref RigPart part, ref Above above, ref bool facing, ref bool pooled)
        {
            switch (script)
            {
                case AraTrail trail:
                    part.Trail = trail;
                    break;
                case DecalProjector decal:
                    part.Decal = decal;
                    part.IsSolid = true;
                    break;
                case LookAtCamera _:
                case ForceRotation _:
                    facing = true;
                    break;
                case PoolableParticleSystem _:
                    pooled = true;
                    break;
                case BLevelOfDetailParticles _:
                    above.HidesByDistance = true;
                    break;
                case BPredictedRigidbody body:
                    _containers.AddRange(GameAccess.RigFields.Containers(body));
                    break;
                case Shake shake:
                    _shaken.Add(GameAccess.RigFields.Shaken(shake));
                    break;
                case VfxDistanceScaler scaler:
                    _scaled.Add(GameAccess.RigFields.Scaled(scaler));
                    break;
            }
            RigTables.RowsOf(script.GetType(), out uint rows, out uint everywhere);
            above.Rows |= rows;
            _everywhere |= everywhere;
        }

        /// <summary>What can only be told once all of the thing is known.</summary>
        private static void Finish(ref RigPart part, int at)
        {
            part.Placing = PlacingOf(part.Transform, at);
            uint rows = part.Rows;
            if (part.Renderer is MeshRenderer)
                rows |= _everywhere;
            part.Rows = 0;
            foreach (RigTables.Row row in RigTables.Rows)
            {
                bool isDecals = row.From == RigTables.Source.DecalFade || row.From == RigTables.Source.DecalMaterial;
                uint bit = RigTables.Bit(row.Number);
                if (isDecals ? part.Decal is null : part.Renderer is null)
                    continue;
                if ((rows & bit) != 0 || row.From == RigTables.Source.DecalFade)
                    part.Rows |= bit;
            }
        }

        private static Placing PlacingOf(Transform place, int at)
        {
            // What shakes when it is hit isn't part of any animation, even below an animator.
            if (Has(_shaken, place))
                return Placing.All;
            // The animator's state says it.
            if (_animated[at])
                return Placing.Nothing;
            // The game moves these to hide corrections, and the thing's own place has that already.
            if (Has(_containers, place))
                return Placing.Size;
            Placing placing = Placing.All;
            if (_facing[at])
                placing &= ~Placing.Turn;
            // By how far away your camera is.
            if (Has(_scaled, place))
                placing &= ~Placing.Size;
            return placing;
        }

        private static bool Has(List<Transform> list, Transform place)
        {
            foreach (Transform one in list)
                if (ReferenceEquals(one, place))
                    return true;
            return false;
        }

        /// <summary>
        /// Gives every part its number. Children of one name are counted whether they show or not, so that taking something
        /// off them changes nothing.
        /// </summary>
        private void Name()
        {
            var paths = new string[Parts.Length];
            paths[0] = "";
            for (int i = 0; i < Parts.Length; i++)
            {
                _names.Clear();
                Transform up = Parts[i].Transform;
                int next = i + 1;
                for (int child = 0; next < Parts[i].End; child++)
                {
                    Transform place = up.GetChild(child);
                    string name = NodePath.Plain(place.name);
                    int number = 0;
                    foreach (string before in _names)
                        if (before == name)
                            number++;
                    _names.Add(name);
                    if (!ReferenceEquals(place, Parts[next].Transform))
                        continue;
                    paths[next] = NodePath.Below(paths[i], name, number);
                    Parts[next].Node = NodePath.Hash(paths[next]);
                    next = Parts[next].End;
                }
            }
        }
    }
}
