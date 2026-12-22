using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// The scene of a recorded hole with no match running: loads it, makes it look as it did and takes over its camera.
    /// All it changes is in that scene and goes with it.
    /// </summary>
    internal sealed class HoleStage
    {
        private const float LongestLoad = 90;

        // Not the wind's own type: a type named by a field is loaded with this one, and without it no hole could be.
        private readonly List<Transform> _wind = new List<Transform>();

        internal Camera Camera { get; private set; }

        /// <summary>Where the hole itself is.</summary>
        internal Vector3 Cup { get; private set; }

        /// <summary>For the session's stepped work. Takes down the scene that is loaded now.</summary>
        internal IEnumerator Load(HoleInfo hole)
        {
            HoleData data = GameHoles.Find(hole.Guid);
            if (data == null)
                throw new InvalidOperationException("The game has no such hole.");

            // Not to be released here: Addressables does it when the next scene takes this one's place.
            AsyncOperationHandle<SceneInstance> loading = Addressables.LoadSceneAsync(hole.Guid, LoadSceneMode.Single);
            yield return ViewerSession.Until(() => loading.IsDone, LongestLoad);
            if (!loading.IsDone)
                throw new TimeoutException($"The hole wasn't loaded after {LongestLoad} seconds.");
            if (loading.Status != AsyncOperationStatus.Succeeded)
                throw new InvalidOperationException("The hole didn't load.", loading.OperationException);
            // What is in the scene sets itself up in its first frames.
            yield return null;
            yield return null;

            Camera = GameManager.Camera;
            if (!IngameSceneBootstrap.HasInstance || Camera == null)
                throw new InvalidOperationException("The hole didn't load properly.");

            Extra(GameAccess.Colours, () => ShowColours(data));
            TakeOver();
            Extra(GameAccess.Scenery, () => StartScenery(hole.AmbientSeed));
            if (hole.ShuffleSeed != 0)
                Extra(GameAccess.Shuffled, () => Shuffle(unchecked((uint)hole.ShuffleSeed)));
            if (hole.WindSpeed > 0)
                Extra(GameAccess.Wind, () => StartWind(hole, data.ParentCourse));
            Cup = FindCup();
        }

        /// <summary>Lets go of what is in the scene, which the next one takes the place of.</summary>
        internal void Unload()
        {
            Camera = null;
            Cup = Vector3.zero;
            _wind.Clear();
        }

        /// <summary>The wind is only drawn around the camera, so it goes where that goes.</summary>
        internal void MoveWind()
        {
            foreach (Transform wind in _wind)
                wind.position = Camera.transform.position;
        }

        /// <summary>Something a hole can be shown without. When it fails, the player is told and the rest goes on.</summary>
        private static void Extra(string feature, Action show)
        {
            // When the game lacks something for it, the log has said so at the start.
            string problem = "not in this version of the game";
            if (GameAccess.Works(feature))
                try
                {
                    show();
                    return;
                }
                catch (Exception e)
                {
                    problem = MessageTally.Causes(e);
                    Plugin.Log.LogWarning($"Something went wrong with {feature} ({problem}).\n{e.StackTrace}");
                }
            Notices.Show($"Not working in this hole: {feature}.");
            ViewerSession.Current?.Reporter?.Report.Off($"{feature} ({problem})");
        }

        /// <summary>The game does this for the hole of a running match (PostProcessingManager.UpdateCoursePostProcessing).</summary>
        private static void ShowColours(HoleData hole)
        {
            VolumeProfile own = hole.PostProcessingVolumeProfileOverride;
            VolumeProfile profile = own != null ? own : hole.ParentCourse.VolumeProfile;
            UnityEngine.Rendering.Volume volume = GameAccess.ColourFields.CourseVolume(SingletonBehaviour<PostProcessingManager>.Instance);
            volume.enabled = profile != null;
            if (profile == null)
                return;
            volume.isGlobal = true;
            volume.priority = 1000;
            volume.weight = 1;
            volume.profile = profile;
        }

        /// <summary>Switches the match's display off, and has the game leave the camera alone.</summary>
        private static void TakeOver()
        {
            foreach (GameplayScreenspaceUiCanvas display in Object.FindObjectsByType<GameplayScreenspaceUiCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                display.gameObject.SetActive(false);
            if (SingletonBehaviour<CameraModuleController>.HasInstance)
                BUpdate.DeregisterCallback(SingletonBehaviour<CameraModuleController>.Instance);
        }

        /// <summary>
        /// The manager of the mist and the like is off, as a networked object is until a match switches it on, and its
        /// Awake makes the lists the effects are entered in. They wait there for the random number.
        /// </summary>
        private static void StartScenery(int seed)
        {
            if (!SingletonNetworkBehaviour<AmbientVfxManager>.HasInstance)
                return;
            AmbientVfxManager manager = SingletonNetworkBehaviour<AmbientVfxManager>.Instance;
            // What it is part of can be off too.
            if (manager.transform.parent != null)
                manager.transform.SetParent(null);
            manager.gameObject.SetActive(true);
            GameAccess.SceneryFields.Seed(manager) = seed;
            GameAccess.SceneryFields.OnSeedChanged(manager, 0, seed);
        }

        /// <summary>Puts the item boxes and ponds that change places where they were. The manager can stay off for it.</summary>
        private static void Shuffle(uint seed)
        {
            if (!SingletonNetworkBehaviour<ObjectRandomizationManager>.HasInstance)
                return;
            ObjectRandomizationManager manager = SingletonNetworkBehaviour<ObjectRandomizationManager>.Instance;
            GameAccess.ShuffleFields.Seed(manager) = seed;
            GameAccess.ShuffleFields.OnSeedChanged(manager, 0, seed);
        }

        /// <summary>As WindManager.UpdateWindVFX does it in a match.</summary>
        private void StartWind(HoleInfo hole, CourseData course)
        {
            float strength = hole.MaxWindSpeed == 0 ? 0 : Mathf.Clamp01((float)hole.WindSpeed / hole.MaxWindSpeed);
            Vector3 direction = Quaternion.Euler(0, hole.WindAngle, 0) * Vector3.forward;
            foreach (CourseWindVfx prefab in GameManager.SharedPrefabs.GetCourseWindPrefabs(course))
            {
                CourseWindVfx wind = Object.Instantiate(prefab);
                _wind.Add(wind.transform);
                wind.SetInterpolation(strength);
                wind.transform.forward = direction;
            }
        }

        /// <summary>The middle of the terrain when the scene has no main hole.</summary>
        private static Vector3 FindCup()
        {
            foreach (GolfHole hole in Object.FindObjectsByType<GolfHole>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (hole.IsMainHole)
                    return hole.transform.position;
            Terrain terrain = Terrain.activeTerrain;
            return terrain != null ? terrain.transform.position + terrain.terrainData.size / 2 : Vector3.zero;
        }
    }
}
