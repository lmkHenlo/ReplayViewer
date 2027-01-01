using System;
using CosmeticKey = PlayerCosmeticsSwitcher.CosmeticKey;
using Loadout = PlayerCosmetics.Loadout;
using LoadoutSlot = PlayerCosmetics.LoadoutSlot;

namespace ReplayViewer
{
    /// <summary>
    /// The parts of the game's own loadout by their number in an <see cref="Outfit"/>. Each has methods of its own, as one that
    /// names a part that an update removed can't run: then an outfit is without that part, and not without all of them.
    /// </summary>
    internal static class OutfitParts
    {
        private delegate CosmeticKey Getter(in Loadout from);
        private delegate void Setter(ref Loadout to, CosmeticKey key);

        internal const int Body = 5, Club = 6, GolfBall = 11, Shoes = 12, ScoreEffect = 13;

        /// <summary>For the log.</summary>
        internal static readonly string[] Names =
            { "head", "hair", "hat", "upper face", "lower face", "body", "club", "mouth", "eyes", "cheeks", "brows", "golf ball", "shoes", "score effect" };

        internal static readonly LoadoutSlot[] Slots =
        {
            LoadoutSlot.Head, LoadoutSlot.Hair, LoadoutSlot.Hat, LoadoutSlot.UpperFace, LoadoutSlot.LowerFace, LoadoutSlot.Body, LoadoutSlot.Club,
            LoadoutSlot.Mouth, LoadoutSlot.Eyes, LoadoutSlot.Cheeks, LoadoutSlot.Brows, LoadoutSlot.GolfBall, LoadoutSlot.Shoes, LoadoutSlot.ScoreVfx,
        };

        private static readonly Getter[] _get =
        {
            (in Loadout from) => from.head, (in Loadout from) => from.hair, (in Loadout from) => from.hat, (in Loadout from) => from.upperFace, (in Loadout from) => from.lowerFace,
            (in Loadout from) => from.body, (in Loadout from) => from.club, (in Loadout from) => from.mouth, (in Loadout from) => from.eyes, (in Loadout from) => from.cheeks,
            (in Loadout from) => from.brows, (in Loadout from) => from.golfBall, (in Loadout from) => from.shoes, (in Loadout from) => from.scoreVfx,
        };

        private static readonly Setter[] _set =
        {
            (ref Loadout to, CosmeticKey key) => to.head = key, (ref Loadout to, CosmeticKey key) => to.hair = key, (ref Loadout to, CosmeticKey key) => to.hat = key,
            (ref Loadout to, CosmeticKey key) => to.upperFace = key, (ref Loadout to, CosmeticKey key) => to.lowerFace = key, (ref Loadout to, CosmeticKey key) => to.body = key,
            (ref Loadout to, CosmeticKey key) => to.club = key, (ref Loadout to, CosmeticKey key) => to.mouth = key, (ref Loadout to, CosmeticKey key) => to.eyes = key,
            (ref Loadout to, CosmeticKey key) => to.cheeks = key, (ref Loadout to, CosmeticKey key) => to.brows = key, (ref Loadout to, CosmeticKey key) => to.golfBall = key,
            (ref Loadout to, CosmeticKey key) => to.shoes = key, (ref Loadout to, CosmeticKey key) => to.scoreVfx = key,
        };

        /// <summary>This version of the game doesn't have it.</summary>
        private static readonly bool[] _isGone = new bool[Names.Length];

        /// <summary>Null for one that the game has no more.</summary>
        internal static CosmeticKey Get(in Loadout from, int part)
        {
            if (_isGone[part])
                return null;
            try
            {
                return _get[part](from);
            }
            catch (MissingMemberException e)
            {
                Lose(part, e);
                return null;
            }
        }

        internal static void Set(ref Loadout to, int part, CosmeticKey key)
        {
            if (_isGone[part])
                return;
            try
            {
                _set[part](ref to, key);
            }
            catch (MissingMemberException e)
            {
                Lose(part, e);
            }
        }

        private static void Lose(int part, Exception e)
        {
            _isGone[part] = true;
            Plugin.Log?.LogWarning($"This version of the game has no outfit part \"{Names[part]}\" ({MessageTally.Causes(e)}), so it isn't recorded or shown.");
        }
    }
}
