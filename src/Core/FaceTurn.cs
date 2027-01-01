using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Turns a camera to somebody and keeps it on them. What it lacks at first fades away in a set time, and nothing is added to
    /// that, so from then on it is exactly on them however they move, at every frame rate.
    /// </summary>
    internal sealed class FaceTurn
    {
        /// <summary>How long it takes to get there, in seconds.</summary>
        private const float Length = .4f;
        /// <summary>Nearer than this, in metres, the way to them says nothing.</summary>
        private const float Nearest = .5f;
        /// <summary>Right above or below them, neither does it: how much of the way is level where the camera can't look any steeper.</summary>
        private static readonly float LeastLevel = Mathf.Cos(FreeFly.Steepest * Mathf.Deg2Rad);

        /// <summary>What was still missing when it began, in degrees.</summary>
        private float _yawLeft, _pitchLeft;
        private float _passed;
        /// <summary>Which way they were.</summary>
        private float _yawTo;
        private bool _isOn;

        /// <summary>It begins anew from where the camera looks: for somebody else, or when they are somewhere else all of a sudden.</summary>
        internal void Begin() => _isOn = false;

        /// <param name="way">From the camera to them.</param>
        /// <param name="atOnce">It is there already.</param>
        internal void Turn(Vector3 way, float seconds, bool atOnce, ref float yaw, ref float pitch)
        {
            float far = way.magnitude, level = Mathf.Sqrt(way.x * way.x + way.z * way.z);
            // Written so that a number that is none ends here, too.
            if (!(far >= Nearest && far < float.PositiveInfinity && level > far * LeastLevel))
            {
                _isOn = false;
                return;
            }
            float yawTo = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, pitchTo = -Mathf.Atan2(way.y, level) * Mathf.Rad2Deg;
            // From before it to behind it in one frame, right above or below them: it swings round.
            if (!_isOn || Mathf.Abs(Rotation.Between(_yawTo, yawTo)) > 90)
            {
                _isOn = true;
                _passed = 0;
                _yawLeft = Rotation.Between(yawTo, yaw);
                _pitchLeft = pitch - pitchTo;
            }
            _yawTo = yawTo;
            _passed = atOnce ? Length : _passed + seconds;
            float done = Mathf.Clamp01(_passed / Length), left = 1 - done * done * (3 - 2 * done);
            yaw = Rotation.Between(0, yawTo + _yawLeft * left);
            pitch = Mathf.Clamp(pitchTo + _pitchLeft * left, -FreeFly.Steepest, FreeFly.Steepest);
        }
    }
}
