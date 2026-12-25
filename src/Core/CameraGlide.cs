namespace ReplayViewer
{
    /// <summary>
    /// Takes the camera from where it was to another view, softly. The new view goes on moving meanwhile, so the camera goes
    /// to where that is by now. It takes real time, however the replay plays.
    /// </summary>
    internal sealed class CameraGlide
    {
        private CameraPose _from;
        private float _length, _passed;

        internal bool IsOn { get; private set; }

        /// <param name="seconds">0 is a cut.</param>
        internal void Begin(in CameraPose from, float seconds)
        {
            _from = from;
            _length = seconds;
            _passed = 0;
            IsOn = seconds > 0;
        }

        /// <summary>It is there at once.</summary>
        internal void Stop() => IsOn = false;

        /// <summary>To be called once a frame.</summary>
        internal void Pass(float realSeconds)
        {
            _passed += realSeconds;
            // Written so that a number that is none ends it.
            if (!(_passed < _length))
                IsOn = false;
        }

        /// <param name="to">Where the new view is now.</param>
        internal CameraPose Toward(in CameraPose to)
        {
            if (!IsOn)
                return to;
            float way = _passed / _length;
            way = way * way * (3 - 2 * way);
            return new CameraPose { P = Stretch.Blend(_from.P, to.P, way), R = Rotation.Slerp(_from.R, to.R, way), Fov = Stretch.Blend(_from.Fov, to.Fov, way) };
        }
    }
}
