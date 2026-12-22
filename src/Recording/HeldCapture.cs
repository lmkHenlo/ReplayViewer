using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records what players hold, when it is more than a mesh that never changes: a replay shows those by what is in each
    /// hand alone.
    /// </summary>
    internal sealed class HeldCapture : ThingGroup
    {
        private readonly PlayerCapture _players;

        internal HeldCapture(Recorder to, RigShare share, PlayerCapture players) : base(to, share, GameAccess.HeldItems) => _players = players;

        protected override void Meet()
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                SeenThing thing = All[i];
                SeenPlayer player = thing.Player;
                if (thing.Source != null && _players.IsHere(player) && (ReferenceEquals(thing.Source, Held(player, true)) || ReferenceEquals(thing.Source, Held(player, false))))
                    continue;
                Leave(i);
            }
            foreach (SeenPlayer player in _players.All)
            {
                Meet(player, true, ref player.InRightHand);
                Meet(player, false, ref player.InLeftHand);
            }
        }

        private static Equipment Held(SeenPlayer player, bool right) =>
            (right ? player.Player.RightHandEquipmentSwitcher : player.Player.LeftHandEquipmentSwitcher).CurrentEquipment;

        private void Meet(SeenPlayer player, bool right, ref Equipment last)
        {
            Equipment now = Held(player, right);
            if (ReferenceEquals(now, last))
                return;
            last = now;
            // What a club looks like is the outfit's.
            if (now == null || now.HasCosmetics)
                return;
            RigShape shape = RigShape.Of(now.transform);
            if (!shape.IsPlain)
                Enter(now, EntityKind.Held, ThingKey.Held(right, now.Type.ToString()), shape, Placed.WithPlayer, player);
        }
    }
}
