using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ReplayViewer
{
    /// <summary>
    /// The pictures of players' golf clubs, which go with their outfits. The game loads one when its slot is shown, so here
    /// each is loaded when it is first needed and let go of with the hole. Until then, and without one, it is the usual club.
    /// </summary>
    internal sealed class ClubIcons
    {
        private readonly HoleTimeline _hole;
        private readonly Sprite _usual;
        /// <summary>By player.</summary>
        private readonly Dictionary<int, AsyncOperationHandle<PlayerCosmeticsMetadata>> _all = new Dictionary<int, AsyncOperationHandle<PlayerCosmeticsMetadata>>();

        internal ClubIcons(HoleTimeline hole, Sprite usual)
        {
            _hole = hole;
            _usual = usual;
        }

        internal Sprite Of(int player)
        {
            if (!_all.TryGetValue(player, out AsyncOperationHandle<PlayerCosmeticsMetadata> club))
            {
                PlayerRecord record = _hole.Info.Players.Find(one => one.Id == player);
                string key = record?.Outfit?.Keys[OutfitParts.Club];
                // Kept as well when there is none, so that it is asked for once.
                club = string.IsNullOrEmpty(key) ? default : Addressables.LoadAssetAsync<PlayerCosmeticsMetadata>(key);
                _all.Add(player, club);
            }
            return club.IsValid() && club.IsDone && club.Status == AsyncOperationStatus.Succeeded && club.Result != null && club.Result.icon != null ? club.Result.icon : _usual;
        }

        internal void LetGo()
        {
            foreach (AsyncOperationHandle<PlayerCosmeticsMetadata> club in _all.Values)
                if (club.IsValid())
                    club.Release();
            _all.Clear();
        }
    }
}
