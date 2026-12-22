using System.Collections.Generic;
using HarmonyLib;

namespace ReplayViewer
{
    /// <summary>The blocks of ice that are around something now. The game keeps no list of them, so this listens.</summary>
    internal static class IceBlocks
    {
        private static readonly List<FreezeBombIceBlock> _inUse = new List<FreezeBombIceBlock>();

        /// <summary>One can have been destroyed with what it was around.</summary>
        internal static List<FreezeBombIceBlock> InUse => _inUse;

        internal static void Listen()
        {
            Plugin.Harmony.Patch(AccessTools.Method(typeof(FreezeBombIceBlock), nameof(FreezeBombIceBlock.Initialize)), postfix: new HarmonyMethod(typeof(IceBlocks), nameof(AfterFreezing)));
            Plugin.Harmony.Patch(AccessTools.Method(typeof(FreezeBombIceBlock), nameof(FreezeBombIceBlock.InformReturnedToPool)), prefix: new HarmonyMethod(typeof(IceBlocks), nameof(BeforeReturning)));
        }

        // These run in the middle of the game's code: they only touch the list.

        private static void AfterFreezing(FreezeBombIceBlock __instance)
        {
            _inUse.RemoveAll(block => block == null || ReferenceEquals(block, __instance));
            _inUse.Add(__instance);
        }

        private static void BeforeReturning(FreezeBombIceBlock __instance) => _inUse.Remove(__instance);
    }
}
