using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Listens for what the game tells the scripts on its effects (<see cref="RigTables.Calls"/>), from the start of the game
    /// on: mostly that is just before an effect plays, so before it is recorded. Some are told something in every frame, so
    /// each has a patch that takes its numbers as they are. They only write those down.
    /// </summary>
    internal static class CallLog
    {
        private sealed class Scripts : LastValues<Component>
        {
            protected override bool IsGone(Component script) => script == null;
        }

        private static readonly Scripts _told = new Scripts();

        internal static void Listen(in RigTables.Call call)
        {
            string patch = call.Number == RigTables.Slash ? nameof(AfterSwing) : call.IsChoice ? nameof(AfterChoice) : nameof(AfterMeasure);
            MethodInfo method = GameAccess.Method(call.Script, call.Method) ?? throw new MissingMethodException(call.Script, call.Method);
            Plugin.Harmony.Patch(method, postfix: new HarmonyMethod(typeof(CallLog), patch));
        }

        /// <summary>What a script was told last. False when it never was.</summary>
        internal static bool TryGet(Component script, out Vector3 told) => _told.TryGet(script, out told);

        /// <summary>What others derive from it calls this one too, so it is heard for all of them.</summary>
        private static void AfterChoice(Component __instance, int __0) => _told.Tell(__instance, new Vector3(__0, 0, 0));

        private static void AfterMeasure(Component __instance, float __0) => _told.Tell(__instance, new Vector3(__0, 0, 0));

        /// <param name="__0">How strong it was.</param>
        /// <param name="__1">Whether it was a good shot.</param>
        /// <param name="__2">Whether it was overcharged.</param>
        private static void AfterSwing(Component __instance, float __0, bool __1, bool __2) => _told.Tell(__instance, new Vector3(__0, __1 ? 1 : 0, __2 ? 1 : 0));
    }
}
