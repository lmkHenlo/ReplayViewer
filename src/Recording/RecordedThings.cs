using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>The hole's recorded things: the id of each, and which transform is whose.</summary>
    internal sealed class RecordedThings
    {
        private struct Thing
        {
            internal bool Entered;
            internal EntityKind Kind;
            internal ulong Key;
            /// <summary>The instance ids of the transforms that are it. 0 when there is none.</summary>
            internal int Place, Also;
        }

        private readonly Recorder _to;
        private readonly EntityIds _ids = new EntityIds();
        /// <summary>The one with id 1 is the first.</summary>
        private readonly List<Thing> _things = new List<Thing>();
        private readonly Dictionary<int, int> _byPlace = new Dictionary<int, int>();

        internal RecordedThings(Recorder to) => _to = to;

        internal void NewHole()
        {
            _ids.NewHole();
            _things.Clear();
            _byPlace.Clear();
        }

        /// <summary>See <see cref="Recorder.IdOf"/>.</summary>
        internal int IdOf(Object thing, EntityKind kind, string key, int owner, Transform also)
        {
            ulong number = kind == EntityKind.Player ? ((PlayerInfo)thing).PlayerId.Guid : unchecked((uint)thing.GetInstanceID());
            int id = _ids.Of(kind, number, out bool isNew);
            if (!isNew)
                return id;
            int place = thing is Component part ? part.transform.GetInstanceID() : 0, second = also == null ? 0 : also.GetInstanceID();
            // Ids count up from 1: someone who comes back is in the list already, and one that failed to be entered left a gap.
            while (id > _things.Count)
                _things.Add(default);
            _things[id - 1] = new Thing { Entered = true, Kind = kind, Key = number, Place = place, Also = second };
            if (place != 0)
                _byPlace[place] = id;
            if (second != 0)
                _byPlace[second] = id;
            _to.Out.Entities.Add(new EntitySample { Id = id, Time = _to.Now, Kind = kind, Here = true, Key = key, Owner = owner });
            return id;
        }

        internal void Left(int id)
        {
            Thing thing = _things[id - 1];
            _ids.Gone(thing.Kind, thing.Key);
            Forget(thing.Place, id);
            Forget(thing.Also, id);
            _to.Out.Entities.Add(new EntitySample { Id = id, Time = _to.Now, Kind = thing.Kind, Key = "" });
        }

        private void Forget(int place, int id)
        {
            if (_byPlace.TryGetValue(place, out int there) && there == id)
                _byPlace.Remove(place);
        }

        internal int EntityOf(Transform place) =>
            place != null && _byPlace.TryGetValue(place.GetInstanceID(), out int id) ? id : 0;

        /// <summary>Adds the players and the other things to the hole's numbers.</summary>
        internal void Count(HoleStats stats)
        {
            foreach (Thing thing in _things)
            {
                if (!thing.Entered)
                    continue;
                if (thing.Kind == EntityKind.Player)
                    stats.Players++;
                else
                    stats.CountThing(thing.Kind);
            }
        }
    }
}
