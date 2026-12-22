using System.Collections.Generic;
using Brimstone.Level;
using HarmonyLib;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Keeps what the level's spawners have made in the scene that loaded last, in order. A hole always makes the same
    /// things in the same order, so the place in the list tells one from another when it has no network number. It listens
    /// from the start of the game, as recording and playback both need it and a scene can be there before either.
    /// </summary>
    internal static class SpawnerLog
    {
        private static readonly List<GameObject> _made = new List<GameObject>();

        /// <summary>Also things that are destroyed by now, so that the others keep their number.</summary>
        internal static IReadOnlyList<GameObject> Made => _made;

        internal static void Listen()
        {
            Plugin.Harmony.Patch(AccessTools.Method(typeof(IngameSceneBootstrap), "Awake"), prefix: new HarmonyMethod(typeof(SpawnerLog), nameof(BeforeScene)));
            Plugin.Harmony.Patch(AccessTools.Method(typeof(EntitySpawnerBase), nameof(EntitySpawnerBase.SpawnInstance)), postfix: new HarmonyMethod(typeof(SpawnerLog), nameof(AfterSpawn)));
        }

        // These run in the middle of the game's code: they only touch the list.

        private static void BeforeScene() => _made.Clear();

        private static void AfterSpawn(GameObject __result) => _made.Add(__result);
    }
}
