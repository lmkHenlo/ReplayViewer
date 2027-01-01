using System;
using HarmonyLib;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Where the mod is told what the main menu does: when it wakes up, before anything in it is changed, and each time that it
    /// decides whether its buttons show. It hides them behind its own screens, and so behind the replay list.
    /// </summary>
    internal static class MenuPatches
    {
        private static readonly int IsVisible = Animator.StringToHash("Is Visible");
        private static readonly GuardedStep _waking = new GuardedStep("reading the main menu as it wakes up", PatchWaking);
        private static readonly GuardedStep _hiding = new GuardedStep(GameAccess.MenuHiding, PatchHiding);
        /// <summary>This runs in the game's own method, every frame that the list is open, so nothing may get out.</summary>
        private static readonly GuardedStep _hidden = new GuardedStep(GameAccess.MenuHiding, Hide);
        private static Component _menu;
        private static bool _isPatched;

        internal static void Watch()
        {
            if (_isPatched)
                return;
            _isPatched = true;
            _waking.Run();
            if (GameAccess.Works(GameAccess.MenuHiding))
                _hiding.Run();
        }

        private static void PatchWaking() =>
            Plugin.Harmony.Patch(AccessTools.Method(typeof(MainMenu), "Awake"), prefix: new HarmonyMethod(typeof(MenuPatches), nameof(BeforeAwake)));

        private static void PatchHiding() =>
            Plugin.Harmony.Patch(AccessTools.Method(typeof(MainMenu), "Update"), postfix: new HarmonyMethod(typeof(MenuPatches), nameof(AfterUpdate)));

        private static void BeforeAwake(MainMenu __instance)
        {
            try
            {
                MenuButton.Read(__instance);
            }
            catch (Exception)
            {
                // It is read again when the button is added, and that says what is wrong.
            }
        }

        private static void AfterUpdate(MainMenu __instance)
        {
            if (!ReplayListScreen.IsOpen || _hidden.Off)
                return;
            _menu = __instance;
            _hidden.Run();
        }

        private static void Hide() => GameAccess.MenuHidingFields.Animator((MainMenu)_menu).SetBool(IsVisible, false);
    }
}
