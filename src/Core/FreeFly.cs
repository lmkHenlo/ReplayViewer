using UnityEngine;

namespace ReplayViewer
{
    /// <summary>A camera that flies anywhere, through walls too.</summary>
    internal sealed class FreeFly
    {
        /// <summary>As far down or up as it looks, in degrees: the same as the game's own camera.</summary>
        internal const float Steepest = 88;
        /// <summary>From the hole, in metres. Much further away, numbers get too coarse for a smooth picture.</summary>
        private const float Furthest = 5000;
        /// <summary>How fast the horizon gets level: so many times the rest of it a second.</summary>
        private const float Levels = 8;

        private readonly Vector3 _middle;
        private Vector3 _at;
        private float _yaw, _pitch;
        /// <summary>What a level camera that looks the same way lacks to be the one it began as.</summary>
        private Quaternion _askew = Quaternion.identity;

        /// <param name="middle">Where the hole is.</param>
        internal FreeFly(Vector3 middle) => _at = _middle = middle;

        internal CameraPose Pose(float fov) => new CameraPose { P = _at, R = Rotation.Normalized(Rotation.FromAngles(_yaw, _pitch) * _askew), Fov = fov };

        /// <summary>From exactly where a camera is.</summary>
        internal void Start(in CameraPose from)
        {
            if (!Rotation.IsFinite(from.R) || !IsFinite(from.P))
                return;
            _at = Within(from.P);
            Rotation.Angles(from.R, out _yaw, out _pitch);
            _pitch = Mathf.Clamp(_pitch, -Steepest, Steepest);
            _askew = Rotation.Normalized(Rotation.Conjugate(Rotation.FromAngles(_yaw, _pitch)) * from.R);
        }

        /// <summary>By so many degrees, to the right and down.</summary>
        internal void Turn(float yaw, float pitch)
        {
            if (!float.IsFinite(yaw) || !float.IsFinite(pitch))
                return;
            _yaw = Rotation.Between(0, _yaw + yaw);
            _pitch = Mathf.Clamp(_pitch + pitch, -Steepest, Steepest);
        }

        /// <summary>To be called every frame.</summary>
        /// <param name="speed">In metres a second: to the right and up, both level, and ahead, where it looks.</param>
        internal void Move(Vector3 speed, float realSeconds)
        {
            _askew = Rotation.Slerp(_askew, Quaternion.identity, 1 - Mathf.Exp(-Levels * realSeconds));
            Vector3 to = _at + (Rotation.FromAngles(_yaw, 0) * new Vector3(speed.x, speed.y, 0) + Rotation.FromAngles(_yaw, _pitch) * new Vector3(0, 0, speed.z)) * realSeconds;
            if (IsFinite(to))
                _at = Within(to);
        }

        private Vector3 Within(Vector3 place) => _middle + Vector3.ClampMagnitude(place - _middle, Furthest);

        private static bool IsFinite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
