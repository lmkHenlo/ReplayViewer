using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records the effects that are part of every player: rings where they wade, a trail after coffee, the chill after being
    /// a giant.
    /// </summary>
    internal sealed class ExtrasCapture : ThingGroup
    {
        /// <summary>What the game calls the part of a player that they are in.</summary>
        internal const string Part = "VFX";

        private readonly PlayerCapture _players;
        private bool _told;

        internal ExtrasCapture(Recorder to, RigShare share, PlayerCapture players) : base(to, share, GameAccess.Extras) => _players = players;

        protected override void Meet()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].Source == null || !_players.IsHere(All[i].Player))
                    Leave(i);
            foreach (SeenPlayer player in _players.All)
            {
                if (player.HasExtras)
                    continue;
                player.HasExtras = true;
                Transform extras = player.Place.Find(Part);
                if (extras != null)
                    TryEnter(extras, player: player);
                else if (!_told)
                {
                    _told = true;
                    To.Note($"Players have no part \"{Part}\" in this version of the game, so some effects on them aren't recorded.");
                }
            }
        }

        protected override void Enter(Object source, uint number, SeenPlayer player) =>
            Add(source, EntityKind.PlayerExtras, ThingKey.Extras, RigShape.Of((Transform)source), Placed.WithPlayer, player: player);
    }
}
