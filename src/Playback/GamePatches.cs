using System;
using HarmonyLib;
using Mirror;

namespace ReplayViewer
{
    /// <summary>
    /// What the game would do on its own that an open replay can't have, changed in the game's own code from the first
    /// replay on. Without a change replays still play, with the game's behaviour there.
    /// <para>An invite that is accepted: the game could only fail to join from a hole with no match, so the replay closes
    /// first, and the address waits where the game itself keeps one for its main menu to join.</para>
    /// <para>A lost online login: the game goes to the menu unless it is playing offline, which is what watching a
    /// replay is.</para>
    /// </summary>
    internal static class GamePatches
    {
        private static readonly GuardedStep _invites = new GuardedStep(GameAccess.Invites, PatchJoining);
        private static readonly GuardedStep _connection = new GuardedStep(GameAccess.Connection, PatchPlayingOffline);
        private static bool _invitesPatched, _connectionPatched;

        internal static void Watch()
        {
            if (!_invitesPatched && GameAccess.Works(GameAccess.Invites))
                _invitesPatched = _invites.Run();
            if (!_connectionPatched && GameAccess.Works(GameAccess.Connection))
                _connectionPatched = _connection.Run();
        }

        /// <summary>For when the menu was there all along: it only looks for an address when it starts.</summary>
        internal static void Join()
        {
            string address = BNetworkManager.EosLobbyToConnectToFromMainMenu;
            if (!string.IsNullOrEmpty(address))
                BNetworkManager.ConnectToEosLobby(address, false);
        }

        private static void PatchJoining()
        {
            // Used in the middle of the game's code, where it mustn't be found missing.
            if (GameAccess.InviteFields.KeepAddress == null)
                throw new MissingMethodException("The address can't be kept.");
            Plugin.Harmony.Patch(
                AccessTools.Method(typeof(BNetworkManager), nameof(BNetworkManager.ConnectToEosLobby), new[] { typeof(string), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(GamePatches), nameof(BeforeJoining)));
        }

        private static void PatchPlayingOffline() =>
            Plugin.Harmony.Patch(
                AccessTools.PropertyGetter(typeof(BNetworkManager), nameof(BNetworkManager.CurrentlyPlayingOffline)),
                postfix: new HarmonyMethod(typeof(GamePatches), nameof(AfterPlayingOffline)));

        private static bool BeforeJoining(string address)
        {
            ViewerSession session = ViewerSession.Current;
            if (session is null || session.IsBackInMenu)
                return true;
            GameAccess.InviteFields.KeepAddress(address);
            session.CloseForInvite();
            return false;
        }

        private static void AfterPlayingOffline(ref bool __result)
        {
            ViewerSession session = ViewerSession.Current;
            // A match that begins has its own answer.
            if (!(session is null) && !session.IsBackInMenu && !NetworkClient.active && !NetworkServer.active)
                __result = true;
        }
    }
}
