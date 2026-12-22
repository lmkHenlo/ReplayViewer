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
        internal Object Source;
        /// <summary>Its network number, or 0.</summary>
        internal uint NetId;
        internal SeenPlayer Player;

        internal DrawnPlace Place;
        /// <summary>The place of what it hangs on.</summary>
        internal DrawnPlace On;
        internal SampleGate Gate;
        internal int Carrier;
        /// <summary>When its parts were looked at last.</summary>
        internal int SampledAt = -1;

        internal SeenThing(ThingGroup group, int id, Placed placed, RigCapture rig)
        {
            Group = group;
            Id = id;
            Placed = placed;
            Rig = rig;
        }
    }

    /// <summary>
    /// Things that are found in the same way: who comes and goes, and where they are. A failure ends all of the group and
    /// nothing else; what was there of it leaves the replay instead of standing still in it.
    /// </summary>
    internal abstract class ThingGroup
    {
        protected readonly Recorder To;
        protected readonly List<SeenThing> All = new List<SeenThing>();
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

        internal virtual void NewHole() => All.Clear();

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
            if (_turn == null)
            {
                // When the end was announced the game may have hidden or cleared things already.
                if (To.PlayerTick && !To.Ending)
                    Meet();
                foreach (SeenThing thing in All)
                    if (thing.Placed == Placed.EveryFrame && thing.Place.Root != null)
                        SavePlace(thing, false);
                return;
            }
            // Destroyed since the last tick; the next one says that it left.
            if (_turn.Source == null)
                return;
            if (_turn.Placed == Placed.AtItsTurn)
                SavePlace(_turn, true);
            if (!To.Ending)
                _turn.Rig.Sample(To.Now, To.Out);
        }

        /// <summary>Lets go of who is gone and enters who is new.</summary>
        protected abstract void Meet();

        protected virtual void SavePlace(SeenThing thing, bool turn)
        {
            thing.Place.Get(out Vector3 p, out Quaternion r);
            To.SavePlace(ref thing.Gate, thing.Id, p, r, tick: turn);
        }

        /// <summary>Its parts are looked at later in the same frame.</summary>
        protected SeenThing Enter(Object source, EntityKind kind, string key, RigShape shape, Placed placed, SeenPlayer player = null)
        {
            var place = placed == Placed.WithPlayer ? default : new DrawnPlace(shape.Root);
            int id = To.IdOf(shape.Root, kind, key, player?.Id ?? 0, place.Container);
            // Only what is the game's own choice: outfit and team say what a player wears and holds.
            bool isPlayers = placed == Placed.WithPlayer;
            bool isInOthers = isPlayers || kind == EntityKind.Ice;
            var thing = new SeenThing(this, id, placed, new RigCapture(id, shape, !isPlayers, !isInOthers)) { Source = source, Place = place, Player = player };
            All.Add(thing);
            _share.Add(thing);
            return thing;
        }

        protected void Leave(int at)
        {
            SeenThing thing = All[at];
            All.RemoveAt(at);
            _share.Remove(thing);
            thing.Rig.Finish(To.Out);
            To.Left(thing.Id);
        }

        private void LetGo()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                Leave(i);
        }
    }
}
