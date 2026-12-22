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
            // The way back first: without it, tees that are long gone would stay in the list.
            Plugin.Harmony.Patch(AccessTools.Method(typeof(GolfTeeManager), nameof(GolfTeeManager.ReturnHitTee)), prefix: new HarmonyMethod(typeof(HitTees), nameof(BeforeReturning)));
            Plugin.Harmony.Patch(AccessTools.Method(typeof(HitGolfTee), nameof(HitGolfTee.Initialize)), postfix: new HarmonyMethod(typeof(HitTees), nameof(AfterHit)));
        }

        private static void AfterHit(Component __instance) => InUse.Take(__instance);

        /// <param name="__0">The tee, whatever the game calls it. When the pool is full it is destroyed instead.</param>
        private static void BeforeReturning(Component __0) => InUse.Return(__0);
    }
}
