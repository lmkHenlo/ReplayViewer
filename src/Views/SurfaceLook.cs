using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// What everything looks like with the camera under water, lava or fog. In a match CameraModuleController says how deep it
    /// is, which a replay switches off as it moves the camera.
    /// </summary>
    internal sealed class SurfaceLook
    {
        private readonly Camera _lens;
        private readonly Transform _camera;
        /// <summary>On the game's camera, and told by the game how high the surface is there.</summary>
        private readonly LevelBoundsTracker _surface;

        internal SurfaceLook(Camera camera)
        {
            _lens = camera;
            _camera = camera.transform;
            _surface = camera.GetComponent<LevelBoundsTracker>();
        }

        /// <summary>To be called every frame, once the camera is where it belongs.</summary>
        internal void Show()
        {
            // Without these two nobody knows how high the surface is, and it would seem to be at 0.
            if (_surface == null || !SingletonBehaviour<BoundsManager>.HasInstance || !SingletonBehaviour<MainOutOfBoundsHazard>.HasInstance)
                return;
            float height = _surface.CurrentOutOfBoundsHazardWorldHeightLocalOnly - (_camera.position + _camera.forward * _lens.nearClipPlane).y;
            SecondaryOutOfBoundsHazard pond = _surface.CurrentSecondaryHazardLocalOnly;
            PostProcessingManager.SetDistanceBelowOutOfBoundsHazardSurface(height, pond == null ? MainOutOfBoundsHazard.Type : pond.Type);
        }

        /// <summary>The game goes on without it.</summary>
        internal static void End() => PostProcessingManager.SetDistanceBelowOutOfBoundsHazardSurface(float.NegativeInfinity, OutOfBoundsHazard.Water);
    }
}
