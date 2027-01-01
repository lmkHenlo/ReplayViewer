using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Finds out which object of the hole that is loaded each recorded one is.</summary>
    internal static class LevelMatch
    {
        /// <summary>
        /// The hole's own objects by the keys of the recording: those with the same key, and for the rest the nearest with
        /// the same name.
        /// </summary>
        /// <param name="things">The recorded things of the level. Each has a place.</param>
        internal static Dictionary<string, GameObject> Find(List<EntityTrack> things, ThingCounts counts)
        {
            List<(string Key, GameObject Thing)> objects = GameAccess.Works(GameAccess.ShowObjects) ? Networked() : new List<(string, GameObject)>();
            if (GameAccess.Works(GameAccess.ShowHazards))
                objects.AddRange(LevelObjects.Made());

            var byKey = new Dictionary<string, GameObject>(FileText.Keys);
            foreach ((string key, GameObject thing) in objects)
                byKey.TryAdd(key, thing);
            var found = new Dictionary<string, GameObject>(FileText.Keys);
            var lost = new Dictionary<string, EntityTrack>(FileText.Keys);
            foreach (EntityTrack thing in things)
                if (byKey.TryGetValue(thing.Key, out GameObject own))
                    found.TryAdd(thing.Key, own);
                else
                    lost.TryAdd(thing.Key, thing);
            counts.Matched = found.Count;

            objects.RemoveAll(one => found.ContainsKey(one.Key));
            var lostThings = new List<EntityTrack>(lost.Values);
            int[] near = NearObject.Find(
                lostThings.ConvertAll(thing => (ThingKey.NameOf(thing.Key), thing.Pose.Values[0].P)),
                objects.ConvertAll(one => (ThingKey.NameOf(one.Key), one.Thing.transform.position)));
            for (int i = 0; i < near.Length; i++)
                if (near[i] < 0)
                    counts.NotMatched.Add(lostThings[i].Key);
                else
                {
                    found.Add(lostThings[i].Key, objects[near[i]].Thing);
                    counts.MatchedNear++;
                }
            counts.Unmentioned = objects.Count - counts.MatchedNear;
            return found;
        }

        private static List<(string Key, GameObject Thing)> Networked() => LevelObjects.Networked(IngameSceneBootstrap.Instance.gameObject.scene);
    }
}
