using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ReplayViewer
{
    /// <summary>
    /// The things that a hole's scene brings with it, with the keys they have in a file. The same hole gives the same keys
    /// when it is recorded and when it is loaded offline.
    /// </summary>
    internal static class LevelObjects
    {
        internal static List<(string Key, GameObject Thing)> Collect(Scene hole)
        {
            List<(string, GameObject)> all = Networked(hole);
            all.AddRange(Made());
            return all;
        }

        /// <summary>
        /// The ones with a network number, those that are off included: on a client they are until the host brings them in.
        /// </summary>
        internal static List<(string Key, GameObject Thing)> Networked(Scene hole)
        {
            var all = new List<(string, GameObject)>();
            foreach (NetworkIdentity identity in Object.FindObjectsByType<NetworkIdentity>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (identity.sceneId == 0 || identity.gameObject.scene != hole)
                    continue;
                // The game's managers and what is on screen aren't things of the hole.
                if (identity.GetComponentInParent<SingletonInitializer>(true) != null || identity.GetComponentInParent<Canvas>(true) != null)
                    continue;
                all.Add((ThingKey.Level(identity.name, identity.sceneId), identity.gameObject));
            }
            return all;
        }

        /// <summary>What the level's spawners made without a network number: pendulums and lava spitters.</summary>
        internal static List<(string Key, GameObject Thing)> Made()
        {
            var all = new List<(string, GameObject)>();
            IReadOnlyList<GameObject> made = SpawnerLog.Made;
            for (int i = 0; i < made.Count; i++)
                if (made[i] != null && made[i].GetComponentInChildren<NetworkIdentity>(true) == null)
                    all.Add((ThingKey.Made(made[i].name, i), made[i]));
            return all;
        }
    }
}
