using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Gives copies of the game's models without what makes them part of a match. Each model is copied and stripped once,
    /// under an object that is switched off, and handed out from there: so none of the game's scripts ever wakes up that
    /// shouldn't. All of it is in the hole's scene.
    /// </summary>
    internal sealed class ModelShop
    {
        /// <summary>The keys that the recorder gives players and balls.</summary>
        internal const string Player = "Player", Ball = "Ball";

        /// <summary>Null for one there is no model for.</summary>
        private readonly Dictionary<(EntityKind Kind, string Key), GameObject> _templates = new Dictionary<(EntityKind, string), GameObject>();
        private GameObject _holder;

        /// <summary>A copy that is switched off, or null for something this version of the game has no model for.</summary>
        internal GameObject Take(EntityKind kind, string key)
        {
            GameObject template = Template(kind, key);
            return template == null ? null : Object.Instantiate(template);
        }

        internal bool Has(EntityKind kind, string key) => Template(kind, key) != null;

        internal void Clear()
        {
            _templates.Clear();
            if (_holder != null)
                Object.Destroy(_holder);
        }

        private GameObject Template(EntityKind kind, string key)
        {
            if (!_templates.TryGetValue((kind, key), out GameObject template))
                _templates.Add((kind, key), template = Make(kind, key));
            return template;
        }

        private GameObject Make(EntityKind kind, string key)
        {
            switch (kind)
            {
                case EntityKind.Player when key == Player:
                    return MakePlayer();
                case EntityKind.Ball when key == Ball:
                    return MakeBall();
                default:
                    return null;
            }
        }

        /// <summary>The character that the game's wardrobe shows: a player's body with none of what a player does.</summary>
        private GameObject MakePlayer()
        {
            GameObject body = Copy(FindCharacter());
            if (body == null)
                return null;
            // The wardrobe shows your ball beside you.
            Transform ball = body.transform.Find("Ball");
            if (ball != null)
                Object.DestroyImmediate(ball.gameObject);
            Strip.Scripts(body, type => type.Name == nameof(PlayerCosmeticsSwitcher) || type.Name == nameof(EquipmentSwitcher));
            return body;
        }

        private GameObject MakeBall()
        {
            GameObject ball = Copy(NetworkManager.singleton.spawnPrefabs.Find(prefab => prefab != null && prefab.name == Ball));
            if (ball != null)
                Strip.Scripts(ball, type => type.Name == nameof(PlayerCosmeticsObjectSwitcher));
            return ball;
        }

        private static GameObject FindCharacter()
        {
            foreach (GameObject prefab in GameManager.SharedPrefabs.drivingRangeStaticScenePrefabs)
            {
                CustomizationMenuPreview wardrobe = prefab == null ? null : prefab.GetComponentInChildren<CustomizationMenuPreview>(true);
                if (wardrobe != null)
                    return GameAccess.ModelFields.Character(wardrobe);
            }
            return null;
        }

        private GameObject Copy(GameObject prefab)
        {
            if (prefab == null)
                return null;
            if (_holder == null)
            {
                _holder = new GameObject("Replay models");
                _holder.SetActive(false);
            }
            GameObject copy = Object.Instantiate(prefab, _holder.transform);
            // What is copied from it is off as well then, and can be got ready before it wakes up.
            copy.SetActive(false);
            return copy;
        }
    }
}
