using HarmonyLib;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Listens for the tees that fly off when a ball is hit from them. Every machine makes them for itself, so they have no
    /// network number.
    /// </summary>
    internal static class HitTees
    {
        internal static readonly TakenThings InUse = new TakenThings();

        internal static void Listen()
        {
            Plugin.Harmony.Patch(AccessTools.Method(typeof(HitGolfTee), nameof(HitGolfTee.Initialize)), postfix: new HarmonyMethod(typeof(HitTees), nameof(AfterHit)));
            Plugin.Harmony.Patch(AccessTools.Method(typeof(GolfTeeManager), nameof(GolfTeeManager.ReturnHitTee)), prefix: new HarmonyMethod(typeof(HitTees), nameof(BeforeReturning)));
        }

        private static void AfterHit(Component __instance) => InUse.Take(__instance);

        /// <param name="hitTee">The game's own name for it. When the pool is full it is destroyed instead.</param>
        private static void BeforeReturning(Component hitTee) => InUse.Return(hitTee);
    }
}
