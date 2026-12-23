using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Records the effects that the game takes from its pool. Most only play once where they are, and of those one
    /// <see cref="BurstSample"/> is all that is saved. The others are followed like any thing: those that hang on something,
    /// go on until they are stopped or are more than particles.
    /// </summary>
    internal sealed class EffectCapture : ThingGroup
    {
        /// <summary>How long after its end one that plays once is still followed: it is seen a little late, and so are its parts.</summary>
        private const int Rest = Ticks.PerSecond / 2;

        /// <summary>One of the game's kinds of effect.</summary>
        private sealed class Kind
        {
            /// <summary>The game's name for it.</summary>
            internal string Key;
            internal EffectTraits Traits;
            internal int Bursts, Others;
        }

        /// <summary>By the game's number. Kept from hole to hole.</summary>
        private readonly Dictionary<int, Kind> _kinds = new Dictionary<int, Kind>();
        /// <summary>Those that were taken but not dealt with yet: a burst can be told to wait before it plays.</summary>
        private readonly List<TakenThings.Taken> _waiting = new List<TakenThings.Taken>();
        /// <summary>The last one taken that isn't new any more.</summary>
        private uint _last;
        /// <summary>When it was last looked who is new.</summary>
        private int _before;
        /// <summary>The game's number for the kind of the one that is dealt with, and whether it goes on waiting.</summary>
        private int _kind;
        private bool _waits;
        /// <summary>How many seconds before the hole began it was taken, or 0 for one that was taken in it.</summary>
        private double _age;

        internal EffectCapture(Recorder to, RigShare share) : base(to, share, GameAccess.Effects) { }

        internal override void NewHole()
        {
            base.NewHole();
            _waiting.Clear();
            _last = 0;
            _before = 0;
            foreach (Kind kind in _kinds.Values)
                kind.Bursts = kind.Others = 0;
        }

        /// <summary>Adds how many there were of each kind to the hole's numbers.</summary>
        internal void Count(HoleStats stats)
        {
            foreach (Kind kind in _kinds.Values)
                stats.CountEffects(kind.Key, kind.Bursts, kind.Others);
        }

        protected override void Meet()
        {
            TakenThings taken = EffectLog.Pooled;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                SeenThing thing = All[i];
                bool isOver = thing.Length > 0 && thing.Rig.StartedAt >= 0 && To.Now > thing.Rig.StartedAt + thing.Length;
                if (isOver || thing.Source == null || !taken.Has((Component)thing.Source, thing.Number))
                    Leave(i);
            }
            bool isFirst = _last == 0;
            if (taken.Last != _last)
            {
                foreach (TakenThings.Taken one in taken.All)
                    if (one.Number > _last)
                        _waiting.Add(one);
                _last = taken.Last;
            }
            int kept = 0;
            for (int i = 0; i < _waiting.Count; i++)
            {
                TakenThings.Taken one = _waiting[i];
                // It was given back, or went with what it was on, before it began.
                if (one.Thing == null || !taken.Has(one.Thing, one.Number))
                    continue;
                _kind = one.Kind;
                _waits = false;
                _age = isFirst ? taken.Now - one.At : 0;
                TryEnter(one.Thing, one.Number);
                if (_waits)
                    _waiting[kept++] = one;
            }
            _waiting.RemoveRange(kept, _waiting.Count - kept);
            _before = To.Now;
        }

        protected override void Enter(Object source, uint number, SeenPlayer player)
        {
            if (!_kinds.TryGetValue(_kind, out Kind kind))
                _kinds.Add(_kind, kind = new Kind { Key = NameOf(_kind), Traits = ParticleReader.TraitsOf(((Component)source).transform) });
            // Many have a root that nobody sees and that loops, so the game never takes them back. They outlive every hole and
            // every match, and would all play again when the next one begins.
            if (kind.Traits.IsOnce && _age > kind.Traits.Length)
                return;
            Transform effect = ((Component)source).transform;
            if (kind.Traits.IsBurst && TryBurst(effect, kind))
                return;
            SeenThing thing = Add(source, EntityKind.Effect, kind.Key, RigShape.Of(effect), Placed.AtItsTurn, number);
            if (kind.Traits.IsOnce)
                thing.Length = Ticks.From(kind.Traits.Length) + Rest;
            kind.Others++;
        }

        /// <summary>False for one that has to be followed after all: it moves along with something, or it is huge.</summary>
        private bool TryBurst(Transform effect, Kind kind)
        {
            effect.TryGetComponent(out ParticleSystem system);
            if (!system.isPlaying)
                return _waits = true;
            Transform up = effect.parent;
            Vector3 size = effect.lossyScale;
            if (CarrierOf(ref up) != 0 || !SegmentCodec.IsSize(size))
                return false;
            effect.GetPositionAndRotation(out Vector3 p, out Quaternion r);
            int began = Math.Max(To.Now - Ticks.From(system.time), _before);
            To.Out.Bursts.Add(new BurstSample { Time = began, Key = kind.Key, P = p, R = r, S = size });
            kind.Bursts++;
            return true;
        }

        internal override bool AreEffects => true;

        protected override void SavePlace(SeenThing thing, bool turn) => SaveCarriedPlace(thing, ((Component)thing.Source).transform.parent, turn);

        /// <summary>One that this version of the game has no name for goes by its number.</summary>
        private static string NameOf(int kind)
        {
            Type types = GameAccess.TypeOf("VfxType");
            return types == null ? kind.ToString() : Enum.GetName(types, kind) ?? kind.ToString();
        }
    }
}
