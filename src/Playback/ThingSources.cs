using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Where the game has the models of carts, items and hazards. They are only looked at here. Each kind has a method of its
    /// own, as one that names a type that an update removed can't run at all. Null for what this version doesn't have.
    /// </summary>
    internal static class ThingSources
    {
        /// <summary>The prefab with the key's number, or the only one with its name: an update can give it another number.</summary>
        internal static GameObject Spawned(string key)
        {
            if (!ThingKey.ReadSpawned(key, out string name, out uint asset))
                return null;
            GameObject named = null;
            bool several = false;
            foreach (GameObject prefab in NetworkManager.singleton.spawnPrefabs)
            {
                if (prefab == null || !prefab.TryGetComponent(out NetworkIdentity identity))
                    continue;
                if (asset != 0 && identity.assetId == asset)
                    return prefab;
                if (NodePath.Plain(prefab.name) != name || ReferenceEquals(prefab, named))
                    continue;
                several = named != null;
                named = prefab;
            }
            return several ? null : named;
        }

        internal static GameObject Thrown(string key)
        {
            Dictionary<ThrownUsedItemType, ThrownUsedItem> prefabs = GameAccess.ThrownFields.Prefabs();
            return FileText.TryName(key, out ThrownUsedItemType type) && prefabs.TryGetValue(type, out ThrownUsedItem item) && item != null ? item.gameObject : null;
        }

        internal static GameObject HitTee()
        {
            HitGolfTee tee = SingletonBehaviour<GolfTeeManager>.HasInstance ? GameAccess.TeeFields.Prefab(SingletonBehaviour<GolfTeeManager>.Instance) : null;
            return tee == null ? null : tee.gameObject;
        }

        /// <summary>Only the part of the block that is drawn, as that is what is recorded.</summary>
        internal static GameObject Ice()
        {
            FreezeBombIceBlock block = SingletonBehaviour<FreezeBombManager>.HasInstance ? GameAccess.IceModelFields.Prefab(SingletonBehaviour<FreezeBombManager>.Instance) : null;
            FrozenEntityVfx drawn = block == null ? null : GameAccess.IceFields.Drawn(block);
            return drawn == null ? null : drawn.gameObject;
        }

        /// <summary>The effects that are part of every player. The character that replays show in their place has none.</summary>
        internal static GameObject Extras()
        {
            GameObject player = NetworkManager.singleton.playerPrefab;
            Transform extras = player == null ? null : player.transform.Find(ExtrasCapture.Part);
            return extras == null ? null : extras.gameObject;
        }

        internal static GameObject Effect(string key)
        {
            PoolableParticleSystem prefab = PoolOf(key)?.Prefab;
            return prefab == null ? null : prefab.gameObject;
        }

        /// <summary>
        /// Whether an effect is there to be copied, or never will be. The game loads all of them when it starts, which takes a
        /// moment.
        /// </summary>
        internal static bool IsEffectReady(string key) => PoolOf(key)?.PrefabLoaded != false;

        private static ObjectPool<PoolableParticleSystem> PoolOf(string key) =>
            SingletonBehaviour<VfxPersistentData>.HasInstance && FileText.TryName(key, out VfxType type)
            && GameAccess.EffectFields.Pools(SingletonBehaviour<VfxPersistentData>.Instance).TryGetValue(type, out ObjectPool<PoolableParticleSystem> pool)
                ? pool
                : null;

        /// <summary>As the game does with each effect that it takes from its pool.</summary>
        internal static void PutInLayer(GameObject effect) => effect.SetLayerRecursively(GameManager.LayerSettings.VfxLayer);

        internal static GameObject Storm(string key)
        {
            if (!SingletonBehaviour<VfxPersistentData>.HasInstance)
                return null;
            VfxPersistentData data = SingletonBehaviour<VfxPersistentData>.Instance;
            Component prefab = key == ThingKey.Cloud ? GameAccess.StormFields.Cloud(data) : key == ThingKey.Spirit ? (Component)GameAccess.StormFields.Spirit(data) : null;
            return prefab == null ? null : prefab.gameObject;
        }

        /// <summary>
        /// Whether it is a wall that stands. The item that makes one has the same name, so that only counts when the script
        /// can't be asked for any more.
        /// </summary>
        internal static bool IsWall(GameObject prefab)
        {
            Type wall = GameAccess.TypeOf("Wall");
            return wall == null ? prefab.name == "Wall" : prefab.TryGetComponent(wall, out _);
        }

        /// <summary>
        /// A wall puts on the look of its course when it wakes up, which a copy never does: this does it instead
        /// (Wall.Awake, WallManager.TryGetCurrentWallTypeVariant).
        /// </summary>
        internal static void DressWall(GameObject wall, HoleInfo hole)
        {
            HoleData data = GameHoles.Find(hole.Guid);
            CourseData course = data == null ? null : data.ParentCourse;
            WallType type = course == null ? WallType.Forest : course.WallPrefabVariantType;
            Object.Instantiate(GameAccess.WallFields.Looks(SingletonBehaviour<WallManager>.Instance)[type].gameObject, wall.transform);
        }
    }
}
