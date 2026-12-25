using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Where a recording has what a script of a model is told.</summary>
    internal readonly struct ToldBy
    {
        /// <summary>The number of the call, see <see cref="RigTables.Calls"/>, or 0 when the size of a part says it.</summary>
        internal readonly byte Call;
        /// <summary>Where that part is in the shape.</summary>
        internal readonly int Part;

        internal ToldBy(byte call, int part)
        {
            Call = call;
            Part = part;
        }
    }

    /// <summary>What one script of a model is told while it shows a thing.</summary>
    internal readonly struct ToldTrack
    {
        /// <summary>One of the two is null. Both are when a part always had its standard size, or nothing is known.</summary>
        internal readonly CallTrack Calls;
        internal readonly NodeTrack Size;
        /// <summary>The recording doesn't have it: it was made before this was saved, or the game never told it anything.</summary>
        internal readonly bool IsUnknown;

        internal ToldTrack(CallTrack calls)
        {
            Calls = calls;
            Size = null;
            IsUnknown = calls == null;
        }

        internal ToldTrack(NodeTrack size)
        {
            Calls = null;
            Size = size;
            IsUnknown = false;
        }

        internal Vector3 At(int time)
        {
            if (Calls != null)
                return RigTables.Clean(Calls.Call, Calls.Told(time));
            Standard.Place(Size, time, out NodePose place);
            return place.S;
        }
    }

    /// <summary>
    /// Tells the scripts of one model what the game told them: which team, how strong a swing was, how far a shot went. They
    /// change how particles are coloured and emitted, and are kept for that alone: they are switched off, so that they do
    /// nothing by themselves. Most of it was saved as calls. Where the size of a part says the same, that is used, and so
    /// older recordings have it as well.
    /// </summary>
    internal sealed class RigCalls
    {
        /// <summary>
        /// The longest shot or tether and the widest shield, in metres, the largest hole in the ice, in square metres, and the
        /// sizes of giants. A file can claim more.
        /// </summary>
        private const float Longest = 1000, Widest = 50, Largest = 10_000, Smallest = .1f, Highest = 10;

        /// <summary>One of the game's scripts that is told something.</summary>
        private readonly struct Kind
        {
            internal readonly string Script, Feature;
            internal readonly byte Call;
            /// <summary>Finds out how to tell it.</summary>
            internal readonly Func<Component, Ear> Listen;

            internal Kind(string script, string feature, byte call, Func<Component, Ear> listen)
            {
                Script = script;
                Feature = feature;
                Call = call;
                Listen = listen;
            }
        }

        /// <summary>How to tell a script something, and which transform's size says what, unless a call does.</summary>
        private readonly struct Ear
        {
            internal readonly Action<Vector3> Tell;
            internal readonly Transform Size;

            internal Ear(Action<Vector3> tell, Transform size = null)
            {
                Tell = tell;
                Size = size;
            }
        }

        private static readonly Kind[] Kinds =
        {
            new Kind("TeamColorVfxHandler", GameAccess.ShowTeams, RigTables.Team, Team),
            new Kind("SwingSlashVfx", GameAccess.ShowSlashes, RigTables.Slash, Slash),
            new Kind("KnockOutVfxVisuals", GameAccess.ShowKnockoutColours, RigTables.KnockoutColour, KnockoutColour),
            new Kind("FireballVfx", GameAccess.ShowFireballs, RigTables.FireballProgress, Fireball),
            new Kind("BurningIdleVfx", GameAccess.ShowFlames, RigTables.BurningProgress, Flames),
            new Kind("ThunderstormLightningSizeAdjustment", GameAccess.ShowLightning, RigTables.LightningLength, Lightning),
            new Kind("RailgunShootVfx", GameAccess.ShowShots, 0, Shot),
            new Kind("ElectromagnetShieldBreakVfx", GameAccess.ShowShieldBreaks, 0, ShieldBreak),
            new Kind("JumboBurgerFootstepVfx", GameAccess.ShowGiantSteps, 0, GiantStep),
            new Kind("IceBreakableFloorVfx", GameAccess.ShowIceFloors, 0, IceFloor),
            new Kind("SwitcherooTetherVfx", GameAccess.ShowTethers, 0, Tether),
            new Kind("SwitcherooTetherBreakVfx", GameAccess.ShowTethers, 0, TetherBreak),
            new Kind("SwitcherooTetherSuccessVfx", GameAccess.ShowTethers, 0, TetherSuccess),
            new Kind("PlayerStateVfx", GameAccess.ShowGiantExtras, 0, GiantExtras),
            new Kind("PlayerMovementVfx", GameAccess.ShowGiantExtras, 0, GiantRings),
        };

        /// <summary>What those need: the first changes particles by itself, the second shakes a fireball, which is recorded.</summary>
        private static readonly string[] Helpers = { "TeamColorVfxAdjustment", "Shake" };

        /// <summary>The scripts of all models with a key: which part each is on, and which kind it is.</summary>
        internal sealed class Places
        {
            internal readonly List<(int Part, int Kind)> Scripts = new List<(int, int)>();
            internal ToldBy[] Sources;
        }

        /// <summary>How many scripts of a model are told something at most, as there is a bit for each. The game's have two.</summary>
        private const int MostScripts = 32;

        private readonly Action<Vector3>[] _tell;
        private readonly ToldBy[] _sources;
        private readonly Vector3[] _told;
        private readonly Gaps _gaps;
        /// <summary>Null when reports are off.</summary>
        private readonly EffectReport _report;
        /// <summary>Which ones were ever told anything, a bit for each.</summary>
        private uint _has;

        private RigCalls(RigShape shape, Places places, Gaps gaps, EffectReport report)
        {
            _gaps = gaps;
            _report = report;
            _sources = places.Sources;
            _told = new Vector3[_sources.Length];
            _tell = new Action<Vector3>[_sources.Length];
            for (int i = 0; i < _tell.Length; i++)
                _tell[i] = EarOf(shape, places.Scripts[i]).Tell;
        }

        /// <summary>Whether a script stays on models for this. It has to be switched off.</summary>
        internal static bool Keeps(Type script)
        {
            foreach (Kind kind in Kinds)
                if (Is(script, kind.Script))
                    return true;
            foreach (string helper in Helpers)
                if (Is(script, helper))
                    return true;
            return false;
        }

        private static bool Is(Type script, string name) => GameAccess.TypeOf(name)?.IsAssignableFrom(script) == true;

        /// <summary>The scripts on what models are copied from. Null when there are none. To be asked before any is taken off.</summary>
        internal static Places Find(RigShape shape, Gaps gaps)
        {
            var places = new Places();
            var sources = new List<ToldBy>();
            for (int kind = 0; kind < Kinds.Length; kind++)
            {
                Type script = GameAccess.TypeOf(Kinds[kind].Script);
                if (script == null)
                    continue;
                for (int part = 0; part < shape.Parts.Length && sources.Count < MostScripts; part++)
                {
                    if (!shape.Parts[part].Object.TryGetComponent(script, out Component _))
                        continue;
                    string feature = Kinds[kind].Feature;
                    if (!GameAccess.Works(feature))
                    {
                        Notices.ShowMissing(feature);
                        break;
                    }
                    if (!gaps.Try(feature, () => sources.Add(SourceOf(shape, (part, kind)))))
                        continue;
                    places.Scripts.Add((part, kind));
                }
            }
            places.Sources = sources.ToArray();
            return sources.Count == 0 ? null : places;
        }

        /// <summary>Says what a thing was told that this version of the game has nothing for. Its models can't tell: they lack the script.</summary>
        internal static void Check(EntityTrack thing)
        {
            foreach (CallTrack track in thing.Calls)
                foreach (Kind kind in Kinds)
                    if (kind.Call == track.Call && !GameAccess.Works(kind.Feature))
                        Notices.ShowMissing(kind.Feature);
        }

        /// <summary>The same scripts on a model.</summary>
        internal static RigCalls Of(RigShape shape, Places places, Gaps gaps, EffectReport report) => places == null ? null : new RigCalls(shape, places, gaps, report);

        private static Ear EarOf(RigShape shape, (int Part, int Kind) place) =>
            Kinds[place.Kind].Listen(shape.Parts[place.Part].Transform.GetComponent(GameAccess.TypeOf(Kinds[place.Kind].Script)));

        private static ToldBy SourceOf(RigShape shape, (int Part, int Kind) place)
        {
            Ear ear = EarOf(shape, place);
            if (Kinds[place.Kind].Call != 0)
                return new ToldBy(Kinds[place.Kind].Call, place.Part);
            for (int i = 0; i < shape.Parts.Length; i++)
                if (ReferenceEquals(shape.Parts[i].Transform, ear.Size))
                    return new ToldBy(0, i);
            throw new MissingFieldException("the part whose size tells it");
        }

        /// <summary>
        /// How many of its scripts would be told something for the first time to show a thing. -1 when it can't show it, as it
        /// would be left with what another thing's scripts were told: nothing can take that back.
        /// </summary>
        internal int NewFor(RigTracks thing)
        {
            if ((_has & ~thing.Known) != 0)
                return -1;
            int count = 0;
            for (uint left = thing.Known & ~_has; left != 0; left &= left - 1)
                count++;
            return count;
        }

        /// <summary>
        /// Tells the scripts what counts at a time, as far as that is something else than before.
        /// </summary>
        /// <param name="particles">What the model plays, or null when nothing of it does yet.</param>
        internal void Tell(ToldTrack[] thing, int time, RigParticles particles)
        {
            for (int i = 0; i < thing?.Length; i++)
            {
                if (thing[i].IsUnknown || _tell[i] == null)
                    continue;
                Vector3 now = thing[i].At(time);
                bool has = (_has & 1u << i) != 0;
                if (has && now.Equals(_told[i]))
                    continue;
                _has |= 1u << i;
                _told[i] = now;
                byte call = _sources[i].Call;
                // Some of its particles start over when their team changes. All of them are built anew after that instead.
                if (call == RigTables.Team)
                    particles?.StartOver();
                try
                {
                    _tell[i](now);
                    _report?.Told(call);
                }
                catch (Exception e)
                {
                    _tell[i] = null;
                    _gaps.Add($"Not working in this hole: telling an effect how it was ({MessageTally.Causes(e)}).");
                }
            }
        }

        // Each has a method of its own: one that names a type that is gone can't run.

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear Team(Component script)
        {
            var handler = (TeamColorVfxHandler)script;
            return new Ear(told => handler.SetTeam((Team)(int)told.x));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear Slash(Component script)
        {
            var slash = (SwingSlashVfx)script;
            return new Ear(told => slash.SetData(told.x, told.y != 0, told.z != 0));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear KnockoutColour(Component script)
        {
            var visuals = (KnockOutVfxVisuals)script;
            return new Ear(told => visuals.SetColor((KnockOutVfxColor)(int)told.x));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear Fireball(Component script)
        {
            var fireball = (FireballVfx)script;
            return new Ear(told => fireball.SetProgress(told.x));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear Flames(Component script)
        {
            var flames = (BurningIdleVfx)script;
            return new Ear(told => flames.SetProgress(told.x));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear Lightning(Component script)
        {
            var lightning = (ThunderstormLightningSizeAdjustment)script;
            return new Ear(told => lightning.SetDistanceFromCloud(told.x));
        }

        /// <summary>Its beams are as long as the shot was.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear Shot(Component script)
        {
            var shot = (RailgunShootVfx)script;
            return new Ear(size => shot.SetPoints(Vector3.zero, Vector3.forward * Length(size)), GameAccess.ShotFields.Beams(shot)[0].transform);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear ShieldBreak(Component script)
        {
            var shield = (ElectromagnetShieldBreakVfx)script;
            return new Ear(size => shield.SetRadius(Mathf.Clamp(size.x, 0, Widest)), script.transform);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear GiantStep(Component script)
        {
            var step = (JumboBurgerFootstepVfx)script;
            return new Ear(size => step.UpdateFromScale(Scale(size)), script.transform);
        }

        /// <summary>How many pieces there are depends on how large the hole is (IceBreakableFloorVfx.SetData).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear IceFloor(Component script)
        {
            IceBreakableVfxParticleData[] parts = GameAccess.IceFloorFields.Parts((IceBreakableFloorVfx)script);
            return new Ear(size =>
            {
                float area = Mathf.Clamp(size.x * size.z, 0, Largest);
                foreach (IceBreakableVfxParticleData part in parts)
                    SetBurst(part.particles, area * part.areaEmissionRatio);
            }, parts[0].particles.transform);
        }

        /// <summary>It has a speck for each metre in every second (SwitcherooTetherVfx.AdjustLine).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear Tether(Component script)
        {
            ParticleSystem line = GameAccess.TetherFields.Specks((SwitcherooTetherVfx)script);
            return new Ear(size =>
            {
                ParticleSystem.EmissionModule emission = line.emission;
                emission.rateOverTime = Length(size);
            }, line.transform);
        }

        /// <summary>One for each metre, all at once (SwitcherooTetherBreakVfx.SetData).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear TetherBreak(Component script)
        {
            ParticleSystem line = GameAccess.TetherFields.Broken((SwitcherooTetherBreakVfx)script);
            return new Ear(size => SetBurst(line, Mathf.RoundToInt(Length(size))), line.transform);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear TetherSuccess(Component script)
        {
            ParticleSystem[] lines = GameAccess.TetherFields.Done((SwitcherooTetherSuccessVfx)script);
            return new Ear(size =>
            {
                foreach (ParticleSystem line in lines)
                    SetBurst(line, Mathf.RoundToInt(Length(size)));
            }, lines[0].transform);
        }

        /// <summary>As PlayerStateVfx.InformCharacterScaleChanged does it, which asks for the player.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear GiantExtras(Component script)
        {
            var state = (PlayerStateVfx)script;
            ParticleSystem droplets = GameAccess.GiantFields.Droplets(state);
            Vector2 range = GameAccess.GiantFields.DropletSizes(state);
            ChilledVfxParticleData[] chilled = GameAccess.GiantFields.Chilled(state);
            return new Ear(size =>
            {
                float scale = Scale(size), grown = Mathf.InverseLerp(1, GameManager.ItemSettings.JumboBurgerGiantFormScale, scale);
                ParticleSystem.MainModule main = droplets.main;
                main.startSize = new ParticleSystem.MinMaxCurve(range.x * scale, range.y * scale);
                foreach (ChilledVfxParticleData one in chilled)
                    one.UpdateFromNormalizedScale(grown);
            }, script.transform);
        }

        /// <summary>The size of a player's extras is only saved where the scripts of their state are.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Ear GiantRings(Component script)
        {
            var movement = (PlayerMovementVfx)script;
            return new Ear(size => movement.InformCharacterScaleChanged(Scale(size)), script.transform.parent.GetComponentInChildren<PlayerStateVfx>(true).transform);
        }

        private static float Length(Vector3 size) => Mathf.Clamp(size.z, 0, Longest);

        private static float Scale(Vector3 size) => Mathf.Clamp(size.x, Smallest, Highest);

        private static void SetBurst(ParticleSystem system, float count)
        {
            ParticleSystem.EmissionModule emission = system.emission;
            emission.SetBurst(0, new ParticleSystem.Burst(0, count));
        }
    }
}
