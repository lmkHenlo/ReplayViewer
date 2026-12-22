using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Gives the things of a hole their ids, from 1, never one twice. A thing is told apart by its kind and a key, such
    /// as a player's guid or an object's network number.
    /// </summary>
    internal sealed class EntityIds
    {
        // One table for each kind: a key of both would box the kind on the game's Mono.
        private readonly Dictionary<ulong, int>[] _ids = new Dictionary<ulong, int>[256];
        private readonly HashSet<int> _away = new HashSet<int>();
        private int _next = 1;

        /// <param name="isNew">It has just appeared, or come back, so all about it has to be saved.</param>
        internal int Of(EntityKind kind, ulong key, out bool isNew)
        {
            Dictionary<ulong, int> ids = _ids[(int)kind] ??= new Dictionary<ulong, int>();
            if (ids.TryGetValue(key, out int id))
            {
                isNew = _away.Remove(id);
                return id;
            }
            isNew = true;
            ids.Add(key, _next);
            return _next++;
        }

        /// <summary>It left. A player keeps their id; anything else with the same key later is something new.</summary>
        internal void Gone(EntityKind kind, ulong key)
        {
            Dictionary<ulong, int> ids = _ids[(int)kind];
            if (ids == null || !ids.TryGetValue(key, out int id))
                return;
            if (kind == EntityKind.Player)
                _away.Add(id);
            else
                ids.Remove(key);
        }

        internal void NewHole()
        {
            foreach (Dictionary<ulong, int> ids in _ids)
                ids?.Clear();
            _away.Clear();
            _next = 1;
        }
    }
}
