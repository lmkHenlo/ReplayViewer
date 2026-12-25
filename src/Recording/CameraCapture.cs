using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Records what you see: your camera, or the one you watch through.</summary>
    internal sealed class CameraCapture
    {
        private readonly Recorder _to;
        private SampleGate _gate;
        private CameraSample _last;
        private int _fov;
        private bool _firstPerson;

        internal CameraCapture(Recorder to) => _to = to;

        internal void NewHole()
        {
            _gate = default;
            _fov = SeenPlayer.Nothing;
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
    }
}
