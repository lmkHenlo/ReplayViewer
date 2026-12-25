using System;
using System.Collections.Generic;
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
        /// <summary>Which child of that part it is.</summary>
        internal int Child;
        /// <summary>Where the next part that isn't below it is in the list.</summary>
        internal int End;
        internal Placing Placing;
        /// <summary>It is below an animator of the thing, which can move it, switch it on or off and change how it looks.</summary>
        internal bool IsAnimated;

        internal Transform Transform;
        internal GameObject Object;
        // Null when it has none.
        internal Renderer Renderer;
        internal Light Light;
        internal DecalProjector Decal;
        internal ParticleSystem Particles;
        /// <summary>An AraTrail, but as a component only: if that type were gone, no part at all could be made.</summary>
        internal Component Trail;
        internal TrailRenderer PlainTrail;
        internal LineRenderer Line;
        internal Animator Animator;

        /// <summary>Something of it shows whenever it is on, unlike particles and trails.</summary>
        internal bool IsSolid;
        /// <summary>The game switches its renderer: off while it is far from your camera or outside its view.</summary>
        internal bool HidesByCamera;
        /// <summary>
        /// Whether its renderer is on says nothing about the thing, only where your camera is: so with particles that the game
        /// hides. A model has no such script, so on one it says how the thing was made.
        /// </summary>
        internal readonly bool IsUpToCamera => HidesByCamera && Renderer is ParticleSystemRenderer;
        /// <summary>Its particles are joined to a ribbon that hangs on it while it emits.</summary>
        internal bool IsRibbon;
        /// <summary>The rows of <see cref="RigTables"/> that can be on it, a bit for each.</summary>
        internal uint Rows;
    }

    /// <summary>A script on a thing that the game tells something, see <see cref="RigTables.Calls"/>.</summary>
    internal readonly struct ToldScript
    {
        internal readonly byte Call;
        internal readonly Component Script;

        internal ToldScript(byte call, Component script)
        {
            Call = call;
            Script = script;
        }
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
            internal bool Animator, HidesByCamera;
            internal uint Rows;
        }

        // Kept from one shape to the next.
        private static readonly List<Component> _found = new List<Component>();
        private static readonly List<RigPart> _parts = new List<RigPart>();
        private static readonly List<bool> _facing = new List<bool>();
        private static readonly List<Transform> _containers = new List<Transform>(), _shaken = new List<Transform>(), _scaled = new List<Transform>(), _others = new List<Transform>();
        private static readonly List<ParticleSystem> _ribbons = new List<ParticleSystem>();
        private static readonly List<string> _names = new List<string>();
        private static readonly List<ToldScript> _told = new List<ToldScript>();
        private static uint _everywhere;

        /// <summary>From the top down; the first is the thing itself, and a part's own parts follow it.</summary>
        internal readonly RigPart[] Parts;
        internal readonly Transform Root;
        /// <summary>How many transforms there were in the whole tree the thing is in.</summary>
        internal readonly int Transforms;
        /// <summary>
        /// What hangs on the thing but is no part of it, as it is recorded on its own or not at all. Null when there is none.
        /// </summary>
        internal readonly Transform[] Others;
        /// <summary>
        /// The scripts that the game tells something, one for each call: several of a kind are told the same. Null when there is
        /// none, and for a copy.
        /// </summary>
        internal readonly ToldScript[] Told;

        private RigShape(Transform root)
        {
            Root = root;
            Transforms = root.hierarchyCount;
            Parts = _parts.ToArray();
            for (int i = 0; i < Parts.Length; i++)
                Finish(ref Parts[i], i);
            Others = _others.Count == 0 ? null : _others.ToArray();
            Told = _told.Count == 0 ? null : _told.ToArray();
            Name();
        }

        private RigShape(RigShape of, Transform root)
        {
            Root = root;
            Transforms = of.Transforms;
            Parts = (RigPart[])of.Parts.Clone();
            for (int i = 0; i < Parts.Length; i++)
            {
                ref RigPart part = ref Parts[i];
                part.Transform = i == 0 ? root : Parts[part.Up].Transform.GetChild(part.Child);
                part.Object = part.Transform.gameObject;
                part.Renderer = Same(part.Renderer, part.Transform);
                part.PlainTrail = part.Renderer as TrailRenderer;
                part.Line = part.Renderer as LineRenderer;
                part.Light = Same(part.Light, part.Transform);
                part.Decal = Same(part.Decal, part.Transform);
                part.Particles = Same(part.Particles, part.Transform);
                part.Trail = Same(part.Trail, part.Transform);
                part.Animator = Same(part.Animator, part.Transform);
            }
        }

        internal static RigShape Of(Transform root)
        {
            Clear();
            try
            {
                Walk(root, -1, 0, default);
                return new RigShape(root);
            }
            finally
            {
                // Nothing of the game's is held on to.
                Clear();
            }
        }

        /// <summary>
        /// The same for a copy of the thing. The copy may have lost its scripts, and with them what they say about its parts.
        /// </summary>
        internal RigShape For(Transform root) => new RigShape(this, root);

        /// <summary>What a copy has where the original has this.</summary>
        private static T Same<T>(T part, Transform place) where T : Component => part is null ? null : (T)place.GetComponent(part.GetType());

        private static void Clear()
        {
            _found.Clear();
            _parts.Clear();
            _facing.Clear();
            _containers.Clear();
            _shaken.Clear();
            _scaled.Clear();
            _others.Clear();
            _ribbons.Clear();
            _names.Clear();
            _told.Clear();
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
        private static void Walk(Transform place, int up, int child, Above above)
        {
            var part = new RigPart { Up = up, Child = child, Transform = place, IsAnimated = above.Animator };
            bool facing = false, pooled = false;
            // What is told to the scripts of something else isn't told to the thing.
            int told = _told.Count;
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
                        {
                            _others.Add(place);
                            return;
                        }
                        break;
                    case DecalProjector decal:
                        part.Decal = decal;
                        part.IsSolid = true;
                        break;
                    case MonoBehaviour script:
                        RigScript known = RigScripts.Of(script.GetType());
                        if (up >= 0 && (known.Means & Meaning.SomethingElse) != 0)
                        {
                            _others.Add(place);
                            _told.RemoveRange(told, _told.Count - told);
                            return;
                        }
                        facing |= (known.Means & Meaning.Turns) != 0;
                        pooled |= (known.Means & Meaning.Pooled) != 0;
                        above.HidesByCamera |= (known.Means & Meaning.HidesByCamera) != 0;
                        above.Rows |= known.Rows;
                        _everywhere |= known.Everywhere;
                        if ((known.Means & Meaning.Trail) != 0)
                            part.Trail = script;
                        if (known.Call != 0 && !IsTold(known.Call))
                            _told.Add(new ToldScript(known.Call, script));
                        if ((known.Means & (Meaning.Corrects | Meaning.Shakes | Meaning.Scales | Meaning.Ribbons)) != 0)
                            NoteOthers(known, script);
                        break;
                }
            if (up >= 0 && (pooled && NodePath.IsPooled(place.name) || !(part.Renderer is null) && NodePath.IsSmokeCopy(place.name)))
            {
                _told.RemoveRange(told, _told.Count - told);
                return;
            }

            part.HidesByCamera = above.HidesByCamera;
            part.Rows = above.Rows;
            int at = _parts.Count;
            _parts.Add(part);
            _facing.Add(facing);
            int children = place.childCount;
            for (int i = 0; i < children; i++)
                Walk(place.GetChild(i), at, i, above);

            bool shows = !(part.Renderer is null && part.Particles is null && part.Light is null && part.Decal is null && part.Trail is null);
            if (up >= 0 && !shows && _parts.Count == at + 1)
            {
                _parts.RemoveAt(at);
                _facing.RemoveAt(at);
                return;
            }
            part.End = _parts.Count;
            part.Object = place.gameObject;
            _parts[at] = part;
        }

        private static bool IsTold(byte call)
        {
            foreach (ToldScript one in _told)
                if (one.Call == call)
                    return true;
            return false;
        }

        /// <summary>Notes the transforms that a script moves, or the particles that it does something to.</summary>
        private static void NoteOthers(RigScript known, MonoBehaviour script)
        {
            object found = known.Field.GetValue(script);
            if ((known.Means & Meaning.Corrects) != 0)
                _containers.AddRange((Transform[])found);
            else if ((known.Means & Meaning.Ribbons) != 0)
                _ribbons.AddRange((ParticleSystem[])found);
            else
                ((known.Means & Meaning.Shakes) != 0 ? _shaken : _scaled).Add((Transform)found);
        }

        /// <summary>What can only be told once all of the thing is known.</summary>
        private static void Finish(ref RigPart part, int at)
        {
            part.Placing = PlacingOf(part.Transform, part.IsAnimated, _facing[at]);
            if (!(part.Particles is null))
                foreach (ParticleSystem ribbon in _ribbons)
                    part.IsRibbon |= ReferenceEquals(ribbon, part.Particles);
            uint rows = part.Rows;
            if (part.Renderer is MeshRenderer)
                rows |= _everywhere;
            part.Rows = 0;
            foreach (RigTables.Row row in RigTables.Rows)
            {
                uint bit = RigTables.Bit(row.Number);
                if (RigTables.IsRenderers(row) ? part.Renderer is null : part.Decal is null)
                    continue;
                if ((rows & bit) != 0 || row.From == RigTables.Source.DecalFade)
                    part.Rows |= bit;
            }
        }

        private static Placing PlacingOf(Transform place, bool animated, bool facing)
        {
            // What shakes when it is hit isn't part of any animation, even below an animator.
            if (Has(_shaken, place))
                return Placing.All;
            // The animator's state says it.
            if (animated)
                return Placing.Nothing;
            // The game moves these to hide corrections, and the thing's own place has that already.
            if (Has(_containers, place))
                return Placing.Size;
            Placing placing = Placing.All;
            if (facing)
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
