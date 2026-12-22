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

        private static Object Held(SeenPlayer player, bool right) =>
            (right ? player.Player.RightHandEquipmentSwitcher : player.Player.LeftHandEquipmentSwitcher).CurrentEquipment;

        private void Meet(SeenPlayer player, bool right, ref Object last)
        {
            Object now = Held(player, right);
            if (ReferenceEquals(now, last))
                return;
            last = now;
            if (now != null)
                TryEnter(now, right ? 1u : 0, player);
        }

        /// <param name="number">1 for the right hand.</param>
        protected override void Enter(Object source, uint number, SeenPlayer player)
        {
            var item = (Equipment)source;
            // What a club looks like is the outfit's.
            if (item.HasCosmetics)
                return;
            RigShape shape = RigShape.Of(item.transform);
            if (!shape.IsPlain)
                Add(source, EntityKind.Held, ThingKey.Held(number == 1, item.Type.ToString()), shape, Placed.WithPlayer, player: player);
        }
    }
}
