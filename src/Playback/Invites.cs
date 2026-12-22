using System;
using HarmonyLib;

namespace ReplayViewer
{
    /// <summary>
    /// An invite that is accepted while a replay is open. The game could only fail to join from a hole with no match, so
    /// the replay closes first, and the address waits where the game itself keeps one for its main menu to join.
    /// </summary>
    internal static class Invites
    {
        private static readonly GuardedStep _patch = new GuardedStep(GameAccess.Invites, Patch);
        private static bool _patched;

        /// <summary>From the first replay on. Without it replays still play, and an invite does what the game makes of it.</summary>
        internal static void Watch()
        {
            if (!_patched && GameAccess.Works(GameAccess.Invites))
                _patched = _patch.Run();
        }

        /// <summary>For when the menu was there all along: it only looks for an address when it starts.</summary>
        internal static void Join()
        {
            string address = BNetworkManager.EosLobbyToConnectToFromMainMenu;
            if (!string.IsNullOrEmpty(address))
                BNetworkManager.ConnectToEosLobby(address, false);
        }

        private static void Patch()
        {
            // Used in the middle of the game's code, where it mustn't be found missing.
            if (GameAccess.InviteFields.KeepAddress == null)
                throw new MissingMethodException("The address can't be kept.");
            Plugin.Harmony.Patch(
                AccessTools.Method(typeof(BNetworkManager), nameof(BNetworkManager.ConnectToEosLobby), new[] { typeof(string), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(Invites), nameof(BeforeJoining)));
        }

        private static bool BeforeJoining(string address)
        {
            ViewerSession session = ViewerSession.Current;
            if (session is null || session.IsBackInMenu)
                return true;
            GameAccess.InviteFields.KeepAddress(address);
            session.CloseForInvite();
            return false;
        }
    }
}
