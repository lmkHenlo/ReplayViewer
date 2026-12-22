using HarmonyLib;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Listens for the blocks of ice that are around something now.</summary>
    internal static class IceBlocks
    {
        internal static readonly TakenThings InUse = new TakenThings();

        internal static void Listen()
        {
            Plugin.Harmony.Patch(AccessTools.Method(typeof(FreezeBombIceBlock), nameof(FreezeBombIceBlock.Initialize)), postfix: new HarmonyMethod(typeof(IceBlocks), nameof(AfterFreezing)));
            Plugin.Harmony.Patch(AccessTools.Method(typeof(FreezeBombIceBlock), nameof(FreezeBombIceBlock.InformReturnedToPool)), prefix: new HarmonyMethod(typeof(IceBlocks), nameof(BeforeReturning)));
        }

        private static void AfterFreezing(Component __instance) => InUse.Take(__instance);

        private static void BeforeReturning(Component __instance) => InUse.Return(__instance);
    }
}
