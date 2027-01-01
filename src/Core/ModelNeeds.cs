using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// How many models a hole needs. Most things come and go: a rocket lives for a second, and a city has hundreds of cars
    /// one after another. So a model is used again, and there need to be only as many as are ever there at once.
    /// </summary>
    internal static class ModelNeeds
    {
        internal static Dictionary<(EntityKind Kind, string Key), int> Of(IEnumerable<EntityTrack> things)
        {
            var changes = new Dictionary<(EntityKind, string), List<(int Time, int Change)>>(FileText.Keys);
            foreach (EntityTrack thing in things)
            {
                if (!changes.TryGetValue((thing.Kind, thing.Key), out List<(int, int)> list))
                    changes.Add((thing.Kind, thing.Key), list = new List<(int, int)>());
                bool here = false;
                for (int i = 0; i < thing.Presence.Count; i++)
                {
                    if (thing.Presence.Values[i] == here)
                        continue;
                    here = !here;
                    list.Add((thing.Presence.Times[i], here ? 1 : -1));
                }
            }

            var most = new Dictionary<(EntityKind, string), int>(FileText.Keys);
            foreach (KeyValuePair<(EntityKind, string), List<(int, int)>> one in changes)
            {
                // At the same moment those that leave go first, and theirs can be used again.
                one.Value.Sort();
                int now = 0, highest = 0;
                foreach ((int _, int change) in one.Value)
                {
                    now += change;
                    if (now > highest)
                        highest = now;
                }
                most.Add(one.Key, highest);
            }
            return most;
        }
    }
}
