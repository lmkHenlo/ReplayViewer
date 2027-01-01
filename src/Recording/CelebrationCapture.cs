using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records what a player's own effect for holing out does. It isn't from the game's pool: each player has one, off, that
    /// the game puts at the hole, plays and switches off again. Nothing tells of that, and there are few, so they are looked
    /// at. Who has none sets off one from the pool, which is recorded as such.
    /// </summary>
    internal sealed class CelebrationCapture : ThingGroup
    {
        private readonly PlayerCapture _players;
        private int _count;

        internal CelebrationCapture(Recorder to, RigShare share, PlayerCapture players) : base(to, share, GameAccess.Celebrations) => _players = players;

        internal override bool AreEffects => true;

        internal override void NewHole()
        {
            base.NewHole();
            _count = 0;
        }

        /// <summary>Adds how many there were to the hole's numbers.</summary>
        internal void Count(HoleStats stats) => stats.CountEffects("celebration", 0, _count);

        protected override void Meet()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i].Source == null || !((ParticleSystem)All[i].Source).gameObject.activeInHierarchy)
                    Leave(i);
            foreach (SeenPlayer player in _players.All)
            {
                ParticleSystem effect = EffectOf(player.Player);
                if (effect != null && effect.gameObject.activeInHierarchy && !IsKnown(effect))
                    TryEnter(effect, player: player);
            }
        }

        private static ParticleSystem EffectOf(PlayerInfo player)
        {
            var switcher = (PlayerCosmeticsSwitcher)SwitcherOf(player);
            return switcher == null || switcher.scoreVfx == null ? null : switcher.scoreVfx.ParticleSystem;
        }

        /// <summary>As a component only: these methods are looked at when the game starts, which ends it if one names a type that is gone.</summary>
        private static Component SwitcherOf(PlayerInfo player) => player.Cosmetics == null ? null : player.Cosmetics.Switcher;

        private bool IsKnown(ParticleSystem effect)
        {
            foreach (SeenThing thing in All)
                if (ReferenceEquals(thing.Source, effect))
                    return true;
            return false;
        }

        protected override void Enter(Object source, uint number, SeenPlayer player)
        {
            string cosmetic = ((PlayerCosmeticsSwitcher)SwitcherOf(player.Player)).CurrentScoreVfxRuntimeKey?.metadataKey;
            Add(source, EntityKind.Effect, ThingKey.Celebration(cosmetic), RigShape.Of(((ParticleSystem)source).transform), Placed.AtItsTurn, player: player);
            _count++;
        }
    }
}
