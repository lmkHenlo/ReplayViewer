using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>When a thing's place is looked at. One that is held or worn is where its player is.</summary>
    internal enum Placed : byte { WithPlayer, AtItsTurn, EveryFrame }

    /// <summary>One recorded thing that isn't a player or a ball.</summary>
    internal sealed class SeenThing
    {
        internal readonly ThingGroup Group;
        internal readonly int Id;
        internal readonly Placed Placed;
        internal readonly RigCapture Rig;
        /// <summary>What the group knows it by.</summary>
        internal readonly Object Source;
        /// <summary>The engine's number for that. Kept, as one that is destroyed has none.</summary>
        internal readonly int Instance;
        /// <summary>Its network number, or which of the things taken from a pool it is. 0 for others.</summary>
        internal readonly uint Number;
        internal readonly SeenPlayer Player;

        internal DrawnPlace Place;
        /// <summary>The place of what it hangs on.</summary>
        internal DrawnPlace On;
        internal SampleGate Gate;
        internal int Carrier;
        /// <summary>When its parts were looked at last.</summary>
        internal int SampledAt = -1;
        /// <summary>For one that plays once: how long after it started last it is over, in ticks. 0 for others.</summary>
        internal int Length;

        internal SeenThing(ThingGroup group, Object source, uint number, SeenPlayer player, int id, Placed placed, DrawnPlace place, RigCapture rig)
        {
            Group = group;
            Source = source;
            Instance = source.GetInstanceID();
            Number = number;
            Player = player;
            Id = id;
            Placed = placed;
            Place = place;
            Rig = rig;
        }
    }

    /// <summary>
    /// Things that are found in the same way: who comes and goes, and where they are. One that fails is left out for the
    /// rest of the hole and costs nothing else. When it can't be told who is there, or too many fail, all of the group ends;
    /// what was there of it leaves the replay instead of standing still in it.
    /// </summary>
    internal abstract class ThingGroup
    {
        /// <summary>When so many different things fail in one hole, it isn't the things.</summary>
        private const int TooMany = 10;

        protected readonly Recorder To;
        protected readonly List<SeenThing> All = new List<SeenThing>();
        /// <summary>The engine's numbers of those that failed in this hole.</summary>
        private readonly HashSet<int> _leftOut = new HashSet<int>();
        private readonly RigShare _share;
        private readonly GuardedStep _step;
        /// <summary>The thing whose turn it is, or null when the group is followed.</summary>
        private SeenThing _turn;

        /// <param name="feature">What it is called when it is turned off.</param>
        protected ThingGroup(Recorder to, RigShare share, string feature)
        {
            To = to;
            _share = share;
            _step = to.Part(feature, Work, LetGo);
        }

        /// <summary>Its things are effects: they are saved as such, and what they cost is counted apart.</summary>
        internal virtual bool AreEffects => false;

        internal virtual void NewHole()
        {
            All.Clear();
            _leftOut.Clear();
        }

        /// <summary>Sees who came and left, and where those are whose place is looked at in every frame.</summary>
        internal void Follow() => _step?.Run();

        /// <summary>Looks at one of its things, whose turn it is.</summary>
        internal void TakeTurn(SeenThing thing, bool practising)
        {
            _turn = thing;
            if (practising)
                _step.Try();
            else
                _step.Run();
            _turn = null;
        }

        /// <summary>One step for both, so that a failure in either ends both.</summary>
        private void Work()
        {
            if (_turn != null)
            {
                LookAt(_turn);
                return;
            }
            // When the end was announced the game may have hidden or cleared things already.
            if (To.PlayerTick && !To.Ending)
                Meet();
            for (int i = 0; i < All.Count;)
            {
                SeenThing thing = All[i];
                try
                {
                    if (thing.Placed == Placed.EveryFrame && thing.Place.Root != null)
                        SavePlace(thing, false);
                    i++;
                }
                catch (Exception e)
                {
                    LeaveOut(thing, e);
                }
            }
        }

        private void LookAt(SeenThing thing)
        {
            // Destroyed since the last tick; the next one says that it left.
            if (thing.Source == null)
                return;
            try
            {
                if (thing.Placed == Placed.AtItsTurn)
                    SavePlace(thing, true);
                if (!To.Ending)
                    thing.Rig.Sample(To.Now, To.Out);
            }
            catch (Exception e)
            {
                LeaveOut(thing, e);
            }
        }

        /// <summary>Lets go of who is gone and enters who is new, by <see cref="TryEnter"/>.</summary>
        protected abstract void Meet();

        /// <summary>Works out what one new thing is and adds it, unless there is nothing about it to record.</summary>
        /// <param name="number">What was given to <see cref="TryEnter"/>, as is the player.</param>
        protected abstract void Enter(Object source, uint number, SeenPlayer player);

        /// <summary>Enters one that is new, unless it failed before in this hole.</summary>
        protected void TryEnter(Object source, uint number = 0, SeenPlayer player = null)
        {
            int instance = source.GetInstanceID();
            if (_leftOut.Contains(instance))
                return;
            try
            {
                Enter(source, number, player);
            }
            catch (Exception e)
            {
                LeaveOut(source, instance, e);
            }
        }

        private void LeaveOut(SeenThing thing, Exception e)
        {
            Leave(All.IndexOf(thing));
            LeaveOut(thing.Source, thing.Instance, e);
        }

        private void LeaveOut(Object source, int instance, Exception e)
        {
            _leftOut.Add(instance);
            To.SayLeftOut(source, e);
            if (_leftOut.Count >= TooMany)
                throw new InvalidOperationException($"{TooMany} different ones couldn't be recorded", e);
        }

        protected virtual void SavePlace(SeenThing thing, bool turn)
        {
            thing.Place.Get(out Vector3 p, out Quaternion r);
            To.SavePlace(ref thing.Gate, thing.Id, p, r, tick: turn);
        }

        /// <summary>
        /// The same for something that can hang on any thing: its place is saved from the first recorded one that it is on or
        /// in, as it stays the same there.
        /// </summary>
        /// <param name="up">What it hangs on, or null.</param>
        protected void SaveCarriedPlace(SeenThing thing, Transform up, bool turn)
        {
            thing.Place.Get(out Vector3 p, out Quaternion r);
            int carrier = CarrierOf(ref up);
            if (carrier != 0)
            {
                if (!ReferenceEquals(up, thing.On.Root))
                    thing.On = new DrawnPlace(up);
                thing.On.Get(out Vector3 from, out Quaternion turned);
                Quaternion back = Rotation.Conjugate(turned);
                p = back * (p - from);
                r = back * r;
            }
            Mark mark = Mark.None;
            if (carrier != thing.Carrier)
            {
                // Places before and after can't be compared.
                thing.Carrier = carrier;
                thing.Gate = default;
                mark = Mark.Jump;
            }
            To.SavePlace(ref thing.Gate, thing.Id, p, r, carrier, mark, turn);
        }

        /// <summary>The first recorded thing from a transform upward, or 0. Leaves that thing's in <paramref name="up"/>.</summary>
        protected int CarrierOf(ref Transform up)
        {
            for (; up != null; up = up.parent)
            {
                int carrier = To.EntityOf(up);
                if (carrier != 0)
                    return carrier;
            }
            return 0;
        }

        /// <summary>Its parts are looked at later in the same frame.</summary>
        protected SeenThing Add(Object source, EntityKind kind, string key, RigShape shape, Placed placed, uint number = 0, SeenPlayer player = null)
        {
            bool isPlayers = placed == Placed.WithPlayer;
            var place = isPlayers ? default : new DrawnPlace(shape.Root);
            bool isAlone = !isPlayers && !AreEffects && kind != EntityKind.Ice && shape.Root.parent == null;
            // From here on nothing can fail: one that does isn't in the replay at all.
            int id = To.IdOf(shape.Root, kind, key, player?.Id ?? 0, place.Container);
            // Materials only where they are the game's own choice: outfit and team say what a player wears and holds.
            var thing = new SeenThing(this, source, number, player, id, placed, place, new RigCapture(id, shape, !isPlayers, isAlone, AreEffects));
            All.Add(thing);
            _share.Add(thing);
            return thing;
        }

        protected void Leave(int at)
        {
            SeenThing thing = All[at];
            All.RemoveAt(at);
            _share.Remove(thing);
            try
            {
                thing.Rig.Finish(To.Out);
            }
            catch (Exception)
            {
                // It leaves either way, and maybe because of this.
            }
            To.Left(thing.Id);
        }

        private void LetGo()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                Leave(i);
        }
    }
}
