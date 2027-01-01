using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ReplayViewer
{
    /// <summary>
    /// The effects that players had for holing out. Like the rest of an outfit the game loads each when somebody wears it, so
    /// they are loaded while a hole is built, and let go of with it.
    /// </summary>
    internal sealed class CelebrationModels
    {
        /// <summary>First what the game knows of the cosmetic, then its model.</summary>
        private sealed class Loading
        {
            internal AsyncOperationHandle<PlayerCosmeticsMetadata> About;
            internal AsyncOperationHandle<GameObject> Model;
            internal bool IsDone;
        }

        /// <summary>More than anybody sees in one hole. A file can name anything, and the engine logs an error for each that it doesn't find.</summary>
        private const int Most = 64;

        private readonly Dictionary<string, Loading> _all = new Dictionary<string, Loading>(FileText.Keys);
        private readonly Gaps _gaps;

        internal CelebrationModels(Gaps gaps) => _gaps = gaps;

        /// <summary>Starts loading one, by the key of the cosmetic.</summary>
        internal void Begin(string cosmetic)
        {
            if (_all.Count < Most && !_all.ContainsKey(cosmetic) && Outfit.IsKey(cosmetic))
                _all.Add(cosmetic, new Loading { About = Addressables.LoadAssetAsync<PlayerCosmeticsMetadata>(cosmetic) });
        }

        /// <summary>Goes on with what has arrived. Whether all is there, or will never be.</summary>
        internal bool Step()
        {
            bool done = true;
            foreach (Loading one in _all.Values)
            {
                if (!one.IsDone)
                    GoOn(one);
                done &= one.IsDone;
            }
            return done;
        }

        private static void GoOn(Loading one)
        {
            if (one.Model.IsValid())
            {
                one.IsDone = one.Model.IsDone;
                return;
            }
            if (!one.About.IsDone)
                return;
            AssetReference model = one.About.Status == AsyncOperationStatus.Succeeded && one.About.Result != null ? one.About.Result.model : null;
            if (model != null && model.RuntimeKeyIsValid())
                one.Model = Addressables.LoadAssetAsync<GameObject>(model.RuntimeKey);
            else
                one.IsDone = true;
        }

        /// <summary>Null for one that couldn't be loaded, or not in time.</summary>
        internal GameObject Find(string cosmetic)
        {
            if (_all.TryGetValue(cosmetic, out Loading one) && one.Model.IsValid() && one.Model.IsDone && one.Model.Status == AsyncOperationStatus.Succeeded)
                return one.Model.Result;
            _gaps.Add($"An effect of scoring couldn't be loaded: {cosmetic}.");
            return null;
        }

        /// <summary>To be called once no model needs them any more.</summary>
        internal void LetGo()
        {
            foreach (Loading one in _all.Values)
            {
                if (one.Model.IsValid())
                    one.Model.Release();
                if (one.About.IsValid())
                    one.About.Release();
            }
            _all.Clear();
        }
    }
}
