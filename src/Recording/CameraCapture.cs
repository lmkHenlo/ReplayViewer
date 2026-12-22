using System;
using Game.Rendering.CRT;
using Game.Rendering.FlashFrame;
using Game.Rendering.ImpactFrame;
using Game.Rendering.StealthFrame;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Records what you see: your camera, or the one you watch through, and the effects over your screen.</summary>
    internal sealed class CameraCapture
    {
        private readonly Recorder _to;
        private readonly int[] _slots = new int[ScreenSlots.Count];
        private SampleGate _gate;
        private CameraSample _last;
        private int _fov;
        private bool _firstPerson;

        internal CameraCapture(Recorder to) => _to = to;

        internal void NewHole()
        {
            _gate = default;
            _fov = SeenPlayer.Nothing;
            Array.Fill(_slots, SeenPlayer.Nothing);
        }

        internal void SaveView()
        {
            Camera camera = GameManager.Camera;
            if (camera == null)
                return;
            camera.transform.GetPositionAndRotation(out Vector3 p, out Quaternion r);
            float zoom = camera.fieldOfView;
            var now = new CameraSample
            {
                Time = _to.Now, P = p, R = r, Fov = zoom,
                FirstPerson = CameraModuleController.CurrentModuleType == CameraModuleType.FirstPerson,
            };
            int fov = SegmentCodec.InSteps(zoom, SegmentCodec.FovSteps, SegmentCodec.MaxNumber);
            bool moved = _gate.Step(now.Time, p, r, true, out bool alsoPrevious, out _, out Mark mark);
            // The tick before a move or a cut: how things stood until then.
            // One from before this segment went with the last one, and would be moved to this one's start.
            if (moved && alsoPrevious && _last.Time >= _to.Out.Start)
                _to.Out.Camera.Add(_last);
            // Only a cut matters here. A sharp turn of the camera is no bounce.
            now.Mark = mark & Mark.Jump;
            _last = now;
            _last.Mark = Mark.None;
            if (!moved && fov == _fov && now.FirstPerson == _firstPerson)
                return;
            _fov = fov;
            _firstPerson = now.FirstPerson;
            _to.Out.Camera.Add(now);
        }

        internal void SaveScreen()
        {
            Set(ScreenSlots.FlashOn, FlashFrameFeature.Enabled ? 1 : 0);
            FlashFrameFeature flash = SingletonBehaviour<FlashFrameController>.HasInstance
                ? GameAccess.ScreenFields.Flash(SingletonBehaviour<FlashFrameController>.Instance)
                : null;
            if (flash != null)
            {
                Set(ScreenSlots.FlashBright, flash.passSettings.brightOverlayBlend);
                Set(ScreenSlots.FlashDuplicate, flash.passSettings.duplicateFrameBlend);
                Set(ScreenSlots.FlashOffset, flash.passSettings.duplicateFrameOffsetMultiplier);
            }
            Set(ScreenSlots.StealthOn, StealthFrameFeature.Enabled ? 1 : 0);
            StealthFrameFeature stealth = SingletonBehaviour<StealthOverlayController>.HasInstance
                ? GameAccess.ScreenFields.Stealth(SingletonBehaviour<StealthOverlayController>.Instance)
                : null;
            if (stealth != null)
                Set(ScreenSlots.StealthBlend, stealth.passSettings.blend);
            Set(ScreenSlots.ImpactOn, ImpactFrameFeature.Enabled ? 1 : 0);
            Vector2 center = ImpactFrameFeature.DistortionCenter;
            Set(ScreenSlots.ImpactX, center.x);
            Set(ScreenSlots.ImpactY, center.y);
            Set(ScreenSlots.CrtOn, CRTFeature.Enabled ? 1 : 0);
        }

        private void Set(byte slot, float value)
        {
            int steps = SegmentCodec.InSteps(value, SegmentCodec.NumberSteps, SegmentCodec.MaxNumber);
            if (steps == _slots[slot])
                return;
            _slots[slot] = steps;
            _to.Out.Screen.Add(new ScreenSample { Time = _to.Now, Slot = slot, Value = value });
        }
    }
}
