using CosmeticKey = PlayerCosmeticsSwitcher.CosmeticKey;
using Loadout = PlayerCosmetics.Loadout;
using LoadoutSlot = PlayerCosmetics.LoadoutSlot;

namespace ReplayViewer
{
    /// <summary>The parts of the game's own loadout by their number in an <see cref="Outfit"/>.</summary>
    internal static class OutfitParts
    {
        internal const int Body = 5, Club = 6, GolfBall = 11, Shoes = 12, ScoreEffect = 13;

        /// <summary>For the log.</summary>
        internal static readonly string[] Names =
            { "head", "hair", "hat", "upper face", "lower face", "body", "club", "mouth", "eyes", "cheeks", "brows", "golf ball", "shoes", "score effect" };

        internal static readonly LoadoutSlot[] Slots =
        {
            LoadoutSlot.Head, LoadoutSlot.Hair, LoadoutSlot.Hat, LoadoutSlot.UpperFace, LoadoutSlot.LowerFace, LoadoutSlot.Body, LoadoutSlot.Club,
            LoadoutSlot.Mouth, LoadoutSlot.Eyes, LoadoutSlot.Cheeks, LoadoutSlot.Brows, LoadoutSlot.GolfBall, LoadoutSlot.Shoes, LoadoutSlot.ScoreVfx,
        };

        internal static CosmeticKey Get(in Loadout from, int part)
        {
            switch (part)
            {
                case 0: return from.head;
                case 1: return from.hair;
                case 2: return from.hat;
                case 3: return from.upperFace;
                case 4: return from.lowerFace;
                case Body: return from.body;
                case Club: return from.club;
                case 7: return from.mouth;
                case 8: return from.eyes;
                case 9: return from.cheeks;
                case 10: return from.brows;
                case GolfBall: return from.golfBall;
                case Shoes: return from.shoes;
                default: return from.scoreVfx;
            }
        }

        internal static void Set(ref Loadout to, int part, CosmeticKey key)
        {
            switch (part)
            {
                case 0: to.head = key; break;
                case 1: to.hair = key; break;
                case 2: to.hat = key; break;
                case 3: to.upperFace = key; break;
                case 4: to.lowerFace = key; break;
                case Body: to.body = key; break;
                case Club: to.club = key; break;
                case 7: to.mouth = key; break;
                case 8: to.eyes = key; break;
                case 9: to.cheeks = key; break;
                case 10: to.brows = key; break;
                case GolfBall: to.golfBall = key; break;
                case Shoes: to.shoes = key; break;
                default: to.scoreVfx = key; break;
            }
        }
    }
}
