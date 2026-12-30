using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>The materials that the parts of a model come with, and what a recording would call them. All copies share it.</summary>
    internal sealed class FirstMaterials
    {
        /// <summary>By part. Null for one that nothing draws.</summary>
        internal readonly Material[][] Of;
        internal readonly string[] Names;

        internal FirstMaterials(RigShape shape, MaterialBook book)
        {
            Of = new Material[shape.Parts.Length][];
            Names = new string[Of.Length];
            for (int i = 0; i < Of.Length; i++)
                if (!(shape.Parts[i].Renderer is null))
                    Names[i] = book.NamesOf(Of[i] = shape.Parts[i].Renderer.sharedMaterials);
        }
    }

    /// <summary>
    /// Makes a model look like a recorded thing at any moment: which parts are on, where they are inside it, their materials,
    /// shader values, lines, animations, particles and trails. It is the counterpart of <see cref="RigCapture"/>. One model
    /// shows many things, one after another.
    /// </summary>
    internal sealed class RigPlayer
    {
        /// <summary>The number of the row that says how faint something is.</summary>
        private const byte DitherRow = 4;
        private const string DitherKeyword = "_DITHERALPHA_ON";
        private const int Unknown = -1;

        /// <summary>What a part was given last, or was seen to have.</summary>
        private struct Given
        {
            internal int Shown, Drawn;
            internal bool IsPlaced;
            internal NodePose Place;
            /// <summary>Whether it has the values below, and nothing else.</summary>
            internal bool IsShaded;
            /// <summary>Shader values by the rows of <see cref="RigTables"/>. Null until it is given any.</summary>
            internal Vector4[] Values;
            /// <summary>Which of them it has, a bit for each row.</summary>
            internal uint Set;
            internal string Materials;
            /// <summary>Copies of its materials that are this model's own, or null while it has shared ones.</summary>
            internal Material[] Own;
            internal bool IsFaint;
            internal bool HasBlock;
            /// <summary>A decal's own material: it has no other way to have values of its own.</summary>
            internal Material Decal;
        }

        /// <summary>Kept, as each would be garbage. Made when first needed: not before the engine runs.</summary>
        private static MaterialPropertyBlock _block;
        /// <summary>For looking for parts, and empty but for that.</summary>
        private static readonly List<Renderer> Found = new List<Renderer>();

        private readonly RigShape _shape;
        private readonly MaterialBook _book;
        private readonly FirstMaterials _first;
        private readonly Vector3 _scale;
        private readonly Given[] _given;
        private readonly List<RigAnimator> _animators = new List<RigAnimator>();
        /// <summary>The four are null for a model without any.</summary>
        private readonly RigParticles _particles;
        private readonly RigTrails _trails;
        private readonly ScorchMarks _marks;
        private readonly RigCalls _calls;
        private RigTracks _thing;
        private uint _seed;
        private int _time;
        private Vector3 _p;
        private Quaternion _r;
        /// <summary>Whether it was put somewhere for the thing it follows. What is carried by what it hangs on never is.</summary>
        private bool _isPlaced;
        private bool _on;
        /// <summary>All of it was brought to the time it was moved to last.</summary>
        private bool _isDone;
        /// <summary>That is the time asked for again: only what animations change has to be put right.</summary>
        private bool _again;
        /// <summary>None of it is drawn, though it goes on as ever.</summary>
        private bool _isHidden;
        /// <summary>What isn't drawn through the scope of the railgun that this charges. Null until somebody looked through it.</summary>
        private List<Renderer> _outside;
        private bool _isInScope;

        /// <param name="book">Null when the materials are left alone, as is <paramref name="first"/>.</param>
        /// <param name="scale">The size of what the thing was in when it was recorded, as its own size is inside that.</param>
        /// <param name="systems">Its particle systems. All models with a key share this.</param>
        /// <param name="marks">Null for a model without scorch marks.</param>
        /// <param name="calls">Null for a model whose scripts are told nothing.</param>
        internal RigPlayer(RigShape shape, MaterialBook book, FirstMaterials first, Vector3 scale, Gaps gaps, EffectPlayer effects, RigSystems systems,
            ScorchMarks marks = null, RigCalls calls = null)
        {
            _shape = shape;
            _book = book;
            _first = first;
            _scale = scale;
            _marks = marks;
            _calls = calls;
            _particles = systems.Nodes.Length == 0 ? null : new RigParticles(shape, systems, effects);
            _trails = RigTrails.Of(shape, effects);
            _given = new Given[shape.Parts.Length];
            for (int i = 0; i < _given.Length; i++)
            {
                _given[i].Materials = first?.Names[i];
                if (!(shape.Parts[i].Animator is null))
                    _animators.Add(new RigAnimator(shape.Parts[i].Animator, i, gaps.NoState));
            }
        }

        internal GameObject Body => _shape.Parts[0].Object;

        /// <summary>See <see cref="RigCalls.NewFor"/>.</summary>
        internal int NewFor(RigTracks thing) => _calls == null ? 0 : _calls.NewFor(thing);

        /// <summary>Shows another thing from now on, or the same one again after it was away.</summary>
        /// <param name="time">The moment that is shown first.</param>
        /// <param name="seed">Says how what is left to chance turns out, so that it is the same each time.</param>
        /// <param name="mover">Whose way it goes: its own, or that of the player it is on.</param>
        /// <param name="who">See <see cref="RigParticles.Follow"/>.</param>
        internal void Follow(RigTracks thing, int time, uint seed, EntityTrack mover, long who = 0)
        {
            HideDrawing(false);
            ShowThroughScope(false);
            _thing = thing;
            _seed = seed;
            _isPlaced = false;
            _isDone = false;
            int next = 0;
            foreach (RigAnimator animator in _animators)
            {
                while (thing.Parts[next].At != animator.At)
                    next++;
                animator.Follow(thing.Parts[next].Layers);
            }
            // Before anything of it plays: that is when the game does it, too.
            _particles?.Leave();
            _calls?.Tell(thing.Told, time, null);
            StartAnew();
            _particles?.Follow(thing.Particles, seed, mover, 0, who);
            _trails?.Follow(thing);
        }

        /// <summary>
        /// Shows an effect that only plays once where it is. After this, <see cref="ShowParticles"/> is all there is to call.
        /// </summary>
        /// <param name="look">How its model looks: always the same.</param>
        internal void Play(RigTracks look, in Burst burst, uint seed, long who)
        {
            if (!ReferenceEquals(_thing, look))
            {
                Follow(look, 0, seed, null);
                Move(0);
                Finish();
                _isDone = false;
            }
            _on = true;
            _shape.Root.SetPositionAndRotation(burst.P, burst.R);
            _shape.Root.localScale = burst.S;
            Body.SetActive(true);
            _particles?.Follow(look.Particles, seed, null, burst.Time, who);
        }

        internal void ShowParticles() => _particles?.Show();

        /// <summary>To be called before the animations run.</summary>
        internal void Move(int time, Vector3 p, Quaternion r)
        {
            if (!_isPlaced || !p.Equals(_p) || !r.Equals(_r))
                _shape.Root.SetPositionAndRotation(p, r);
            _isPlaced = true;
            _p = p;
            _r = r;
            Move(time);
        }

        /// <summary>The same for something that is carried by what it hangs on.</summary>
        internal void Move(int time)
        {
            _again = _isDone && time == _time;
            _isDone = false;
            _time = time;
            RigTracks.Part[] parts = _thing.Parts;
            _on = Standard.Step(StepKind.Shown, parts.Length > 0 && parts[0].At == 0 ? parts[0].Shown : null, time) != 0;
            // While it is off there is nothing for them to show, and they have to hear that before it goes.
            if (!_on)
                _particles?.Show();
            if (Body.activeSelf != _on)
            {
                Body.SetActive(_on);
                foreach (RigAnimator animator in _animators)
                    animator.Forget();
                _again = false;
                if (_on)
                    StartAnew();
            }
            if (!_on)
                return;
            _calls?.Tell(_thing.Told, time, _particles);
            if (!_again)
                for (int i = 0; i < parts.Length; i++)
                {
                    int at = parts[i].At;
                    if (at == 0 || parts[i].Shown == null)
                        continue;
                    Switch(at, Standard.Step(StepKind.Shown, parts[i].Shown, time));
                    if (_given[at].Shown == 0)
                        SkipBelow(ref i);
                }
            foreach (RigAnimator animator in _animators)
                animator.Show(time);
            _particles?.Show();
            _trails?.Show(time);
        }

        /// <summary>To be called every frame once the animations have run, which change some parts too.</summary>
        internal void Finish()
        {
            if (!_on)
                return;
            RigTracks.Part[] parts = _thing.Parts;
            for (int i = 0; i < parts.Length; i++)
            {
                ref RigTracks.Part recorded = ref parts[i];
                int at = recorded.At;
                ref RigPart part = ref _shape.Parts[at];
                // An animator can change what it is on as well.
                bool isAnimated = part.IsAnimated || recorded.Layers != null;
                if (part.IsAnimated)
                    Switch(at, Standard.Step(StepKind.Shown, recorded.Shown, _time));
                if (_given[at].Shown == 0)
                {
                    SkipBelow(ref i);
                    continue;
                }
                if (_again && !isAnimated)
                    continue;
                if (isAnimated || recorded.Drawn != null)
                    Draw(at, Standard.Step(StepKind.Drawn, recorded.Drawn, _time));
                bool force = isAnimated;
                if (!_again && recorded.Materials != null && _book != null)
                    force |= Dress(at, Standard.Materials(recorded.Materials, _time));
                if (recorded.Shaders != null)
                    Shade(at, recorded.Shaders, force);
                if (isAnimated || recorded.Place != null)
                {
                    Standard.Place(recorded.Place, _time, out NodePose place);
                    Put(at, place);
                }
                if (!_again && recorded.Line != null)
                    PutLine(part.Line, recorded.Line);
            }
            if (_isPlaced && _animators.Count > 0 && _animators[0].At == 0)
                _shape.Root.SetPositionAndRotation(_p, _r);
            _isDone = true;
        }

        /// <summary>
        /// None of it is drawn, or all of it is again. Its particles and animations run on, so nothing begins anew when it comes back.
        /// While it is hidden it has to be told so in every frame, as its scripts can add parts.
        /// </summary>
        internal void HideDrawing(bool isHidden)
        {
            if (!isHidden && !_isHidden)
                return;
            _isHidden = isHidden;
            Body.GetComponentsInChildren(true, Found);
            foreach (Renderer one in Found)
                if (one.forceRenderingOff != isHidden)
                    one.forceRenderingOff = isHidden;
            Found.Clear();
        }

        /// <summary>
        /// Through a railgun's scope the game draws other particles of its charge than for everyone else (RailgunChargeUpVfx). Only
        /// those that it drew were recorded, so what has no counterpart among the others isn't drawn: rings and spikes around the barrel.
        /// </summary>
        internal void ShowThroughScope(bool isInScope)
        {
            if (isInScope == _isInScope)
                return;
            _isInScope = isInScope;
            _outside ??= FindOutside();
            foreach (Renderer one in _outside)
                if (one != null)
                    one.forceRenderingOff = isInScope;
        }

        private List<Renderer> FindOutside()
        {
            var found = new List<Renderer>();
            Transform outside = Body.transform.Find("Pivot/Third Person"), inside = Body.transform.Find("Pivot/First Person");
            // Another version of the game may have it otherwise. Then all of it stays.
            if (outside == null || inside == null)
                return found;
            for (int i = 0; i < outside.childCount; i++)
            {
                Transform part = outside.GetChild(i);
                if (inside.Find(part.name) == null && part.TryGetComponent(out Renderer drawn))
                    found.Add(drawn);
            }
            return found;
        }

        /// <summary>For the check report: compares what it shows with what was recorded.</summary>
        internal void Check(WatchReport report)
        {
            if (!_on)
                return;
            foreach (RigAnimator animator in _animators)
                animator.Check(report.Animations);
            if (_isPlaced)
                report.Place(Vector3.Distance(_shape.Root.position, _p), EntityKind.Spawned);
        }

        /// <summary>
        /// Its particles are gone and cost nothing more until it follows something again. For one that is let go of or goes
        /// off with what it hangs on, and isn't used for another thing.
        /// </summary>
        internal void LeaveParticles() => _particles?.Leave();

        /// <summary>It shows nothing until it follows another thing.</summary>
        internal void Leave()
        {
            _on = false;
            HideDrawing(false);
            ShowThroughScope(false);
            _particles?.Leave();
            _trails?.Leave();
            Body.SetActive(false);
        }

        /// <summary>To be called while the hole's scene is still there.</summary>
        internal void LetGo()
        {
            _on = false;
            for (int i = 0; i < _given.Length; i++)
            {
                LetGoOfOwn(ref _given[i]);
                if (_given[i].Decal != null)
                    Object.Destroy(_given[i].Decal);
            }
            if (Body == null)
                return;
            HideDrawing(false);
            ShowThroughScope(false);
            _particles?.Leave();
            Object.Destroy(Body);
        }

        /// <summary>
        /// Brings about at once all that is standard about the thing. What the parts were given before counts for nothing:
        /// another thing may have had the model since, and the game's scripts on an item change some parts whenever it comes
        /// on or goes off.
        /// </summary>
        private void StartAnew()
        {
            RigTracks.Part[] parts = _thing.Parts;
            int next = 0;
            for (int i = 0; i < _given.Length; i++)
            {
                _given[i].Shown = _given[i].Drawn = Unknown;
                _given[i].IsPlaced = _given[i].IsShaded = false;
                if (_given[i].Decal != null)
                    _marks?.Begin(i, _given[i].Decal, _seed);
                if (next < parts.Length && parts[next].At == i)
                    SetStandard(i, parts[next++]);
                else
                    SetStandard(i, default);
            }
        }

        /// <summary>
        /// Brings a part to its standard in all that wasn't recorded of it. The thing before may have left something else
        /// there, and the model may come with it.
        /// </summary>
        private void SetStandard(int at, in RigTracks.Part recorded)
        {
            // When the whole thing shows is told in every frame.
            if (at > 0 && recorded.Shown == null)
                Switch(at, Standard.Step(StepKind.Shown, null, 0));
            if (recorded.Drawn == null)
                Draw(at, Standard.Step(StepKind.Drawn, null, 0));
            if (recorded.Place == null)
            {
                Standard.Place(null, 0, out NodePose place);
                Put(at, place);
            }
            if (_first?.Names[at] != null && recorded.Materials == null)
                Dress(at, _first.Names[at]);
            if (recorded.Shaders != null)
                return;
            if (_given[at].HasBlock)
                _shape.Parts[at].Renderer.SetPropertyBlock(null);
            _given[at].HasBlock = false;
            Fade(at, false);
        }

        /// <summary>Goes past the parts below one that is off.</summary>
        private void SkipBelow(ref int i)
        {
            int end = _shape.Parts[_thing.Parts[i].At].End;
            while (i + 1 < _thing.Parts.Length && _thing.Parts[i + 1].At < end)
                i++;
        }

        private void Switch(int at, int on)
        {
            ref RigPart part = ref _shape.Parts[at];
            if (part.IsAnimated ? part.Object.activeSelf != (on != 0) : _given[at].Shown != on)
                part.Object.SetActive(on != 0);
            _given[at].Shown = on;
        }

        private void Draw(int at, int on)
        {
            ref RigPart part = ref _shape.Parts[at];
            if (_given[at].Drawn == on && !part.IsAnimated)
                return;
            _given[at].Drawn = on;
            bool drawn = on != 0;
            if (!(part.Renderer is null))
            {
                // Trails are left alone, and so are particles that the game hides by where the camera is.
                if (part.PlainTrail is null && !part.IsUpToCamera && part.Renderer.enabled != drawn)
                    part.Renderer.enabled = drawn;
            }
            else if (!(part.Light is null))
                part.Light.enabled = drawn;
            else if (!(part.Decal is null))
                part.Decal.enabled = drawn;
        }

        /// <summary>Puts a part where it is inside the thing, as far as that counts.</summary>
        private void Put(int at, in NodePose place)
        {
            ref RigPart part = ref _shape.Parts[at];
            ref Given given = ref _given[at];
            // Where the whole thing is, is not said here.
            Placing placing = at == 0 ? part.Placing & Placing.Size : part.Placing;
            bool isAnimated = part.IsAnimated || !(part.Animator is null);
            if (placing == Placing.Nothing || !isAnimated && given.IsPlaced && place.P.Equals(given.Place.P) && place.R.Equals(given.Place.R) && place.S.Equals(given.Place.S))
                return;
            given.IsPlaced = true;
            given.Place = place;
            if ((placing & Placing.Turn) != 0)
                part.Transform.SetLocalPositionAndRotation(place.P, place.R);
            else if ((placing & Placing.Place) != 0)
                part.Transform.localPosition = place.P;
            if ((placing & Placing.Size) != 0)
                part.Transform.localScale = at == 0 ? Vector3.Scale(_scale, place.S) : place.S;
        }

        /// <summary>Gives a part its materials, unless it has some with these names already. Whether it got others.</summary>
        private bool Dress(int at, string names)
        {
            ref Given given = ref _given[at];
            if (names == given.Materials || _first.Of[at] == null)
                return false;
            LetGoOfOwn(ref given);
            given.Materials = names;
            _shape.Parts[at].Renderer.sharedMaterials = names == _first.Names[at] ? _first.Of[at] : _book.Find(names, _first.Of[at]);
            return true;
        }

        /// <summary>
        /// Gives a part its shader values, all in one property block, also those that the game changes in a material: a block
        /// wins over the material, which stays the game's own.
        /// </summary>
        private void Shade(int at, ShaderTrack[] recorded, bool force)
        {
            if (!(_shape.Parts[at].Decal is null))
            {
                ShadeDecal(at, recorded);
                return;
            }
            ref Given given = ref _given[at];
            given.Values ??= new Vector4[RigTables.Rows.Length];
            uint set = 0;
            foreach (ShaderTrack track in recorded)
            {
                ref readonly RigTables.Row row = ref RigTables.Rows[track.Property - 1];
                // The game gives something a block when it first needs one: a cart has none until it burns.
                if (row.From == RigTables.Source.Block && track.Find(_time) < 0)
                    continue;
                set |= RigTables.Bit(row.Number);
                // A switch is on or off, and never in between.
                Vector4 now = row.Form == RigTables.Form.Whole ? track.SetAt(_time) : track.At(_time);
                if (now.Equals(given.Values[track.Property - 1]))
                    continue;
                given.Values[track.Property - 1] = now;
                force = true;
            }
            if (!force && given.IsShaded && set == given.Set)
                return;
            given.IsShaded = true;
            given.Set = set;

            Renderer renderer = _shape.Parts[at].Renderer;
            _block ??= new MaterialPropertyBlock();
            _block.Clear();
            bool faint = false;
            foreach (ShaderTrack track in recorded)
            {
                ref readonly RigTables.Row row = ref RigTables.Rows[track.Property - 1];
                if ((set & RigTables.Bit(row.Number)) == 0)
                    continue;
                Vector4 value = given.Values[track.Property - 1];
                int property = RigTables.PropertyOf(row);
                switch (row.Form)
                {
                    case RigTables.Form.Whole:
                        _block.SetInteger(property, (int)value.x);
                        break;
                    case RigTables.Form.Colour when !IsBright(renderer, row):
                        _block.SetColor(property, value);
                        break;
                    case RigTables.Form.Colour:
                    case RigTables.Form.Vector:
                        _block.SetVector(property, value);
                        break;
                    default:
                        _block.SetFloat(property, value.x);
                        break;
                }
                faint |= row.Number == DitherRow && value.x < 1;
            }
            renderer.SetPropertyBlock(_block);
            given.HasBlock = true;
            Fade(at, faint);
        }

        private void ShadeDecal(int at, ShaderTrack[] recorded)
        {
            ref Given given = ref _given[at];
            DecalProjector decal = _shape.Parts[at].Decal;
            foreach (ShaderTrack track in recorded)
            {
                ref readonly RigTables.Row row = ref RigTables.Rows[track.Property - 1];
                Vector4 now = track.At(_time);
                if (row.From == RigTables.Source.DecalFade)
                {
                    decal.fadeFactor = now.x;
                    continue;
                }
                if (given.Decal == null)
                {
                    decal.material = given.Decal = new Material(decal.material);
                    _marks?.Begin(at, given.Decal, _seed);
                }
                if (row.Form == RigTables.Form.Colour)
                    given.Decal.SetColor(RigTables.PropertyOf(row), now);
                else
                    given.Decal.SetFloat(RigTables.PropertyOf(row), now.x);
            }
        }

        /// <summary>What was read from a block is given back the same way. What was read from a material depends on that.</summary>
        private static bool IsBright(Renderer renderer, in RigTables.Row row) =>
            row.From == RigTables.Source.Material && MaterialBook.IsBright(renderer.sharedMaterial, row);

        /// <summary>
        /// The shaders only look at how faint something is with a keyword, which a property block can't set. So a part that
        /// was ever faint has materials of its own.
        /// </summary>
        private void Fade(int at, bool faint)
        {
            ref Given given = ref _given[at];
            if (given.IsFaint == faint)
                return;
            given.IsFaint = faint;
            given.Own ??= _shape.Parts[at].Renderer.materials;
            foreach (Material material in given.Own)
            {
                if (material == null)
                    continue;
                if (faint)
                    material.EnableKeyword(DitherKeyword);
                else
                    material.DisableKeyword(DitherKeyword);
            }
        }

        private static void LetGoOfOwn(ref Given given)
        {
            if (given.Own == null)
                return;
            foreach (Material material in given.Own)
                if (material != null)
                    Object.Destroy(material);
            given.Own = null;
            given.IsFaint = false;
        }

        private void PutLine(LineRenderer line, LineTrack recorded)
        {
            int count = recorded.Points.Count;
            if (line.positionCount != count)
                line.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                line.SetPosition(i, recorded.Points[i].At(_time, out float width));
                // The line's width is that of its first point.
                if (i == 0)
                    line.widthMultiplier = width;
            }
        }
    }
}
