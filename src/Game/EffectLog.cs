using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Listens for the effects that the game takes from its pools and puts back: footsteps, hits and explosions, and the
    /// clouds and spirits of a storm. From the start of the game on, as balls and players have theirs before a hole begins.
    /// The game's types are only named in texts here, as recording needs this class even when one of them is gone.
    /// </summary>
    internal static class EffectLog
    {
        /// <summary>Their kinds are the game's numbers for its effects.</summary>
        internal static readonly TakenThings Pooled = new TakenThings();
        /// <summary>Their kinds are the two below.</summary>
        internal static readonly TakenThings Storm = new TakenThings();
        internal const int Cloud = 0, Spirit = 1;

        /// <summary>The one over someone who talks. Talking isn't recorded, and that isn't either.</summary>
        private const string Voice = "VoiceChat";
        private static int _voice = int.MinValue;

        internal static void Listen()
        {
            Type types = GameAccess.TypeOf("VfxType");
            if (Enum.IsDefined(types, Voice))
                _voice = Convert.ToInt32(Enum.Parse(types, Voice));
            // The way back first: without it, all that was ever taken would stay in the list.
            Before("PoolableParticleSystem", "ReturnToPool", nameof(BeforeReturning));
            After("VfxPersistentData", "TryGetPooledVfxInternal", nameof(AfterTaking));
        }

        internal static void ListenToStorms()
        {
            Before("VfxPersistentData", "ReturnThunderstormCloudInternal", nameof(BeforeReturningStorm));
            Before("VfxPersistentData", "ReturnThunderstormSpiritInternal", nameof(BeforeReturningStorm));
            After("VfxPersistentData", "GetUnusedThunderstormCloudInternal", nameof(AfterCloud));
            After("VfxPersistentData", "GetUnusedThunderstormSpiritInternal", nameof(AfterSpirit));
        }

        private static void Before(string type, string method, string patch) => Plugin.Harmony.Patch(Find(type, method), prefix: new HarmonyMethod(typeof(EffectLog), patch));

        private static void After(string type, string method, string patch) => Plugin.Harmony.Patch(Find(type, method), postfix: new HarmonyMethod(typeof(EffectLog), patch));

        private static MethodInfo Find(string type, string method) => GameAccess.Method(type, method) ?? throw new MissingMethodException(type, method);

        /// <param name="__0">Which effect was asked for.</param>
        /// <param name="__1">What was given.</param>
        private static void AfterTaking(int __0, Component __1, bool __result)
        {
            if (__result && __0 != _voice)
                Pooled.Take(__1, __0);
        }

        private static void BeforeReturning(Component __instance) => Pooled.Return(__instance);

        private static void AfterCloud(Component __result) => Storm.Take(__result, Cloud);

        private static void AfterSpirit(Component __result) => Storm.Take(__result, Spirit);

        private static void BeforeReturningStorm(Component __0) => Storm.Return(__0);
    }
}
