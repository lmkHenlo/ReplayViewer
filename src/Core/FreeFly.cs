using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// A camera that flies anywhere, through walls too. It has a weight, if it is told so: it gathers speed, floats on when the
    /// keys are let go, and comes after the mouse. It is where it would be at every frame rate.
    /// </summary>
    internal sealed class FreeFly
    {
        /// <summary>As far down or up as it looks, in degrees: the same as the game's own camera.</summary>
        internal const float Steepest = 88;
        /// <summary>From the hole, in metres. Much further away, numbers get too coarse for a smooth picture.</summary>
        private const float Furthest = 5000;
        /// <summary>How fast the horizon gets level: so many times the rest of it a second.</summary>
        private const float Levels = 8;
        /// <summary>
        /// Parts of the softness. The speed comes after the keys in two steps, so that it neither begins nor ends with a jerk;
        /// the turn in one, as it is felt at once when that lags.
        /// </summary>
        private const float SpeedStep = .25f, TurnStep = .12f;

        private readonly Vector3 _middle;
        private Vector3 _at;
        private float _yaw, _pitch;
        /// <summary>How far it is still to be turned, in degrees.</summary>
        private float _yawLeft, _pitchLeft;
        /// <summary>In metres a second, in the world: how fast it flies, and what that is coming after.</summary>
        private Vector3 _speed, _wanted;
        /// <summary>What a level camera that looks the same way lacks to be the one it began as.</summary>
        private Quaternion _askew = Quaternion.identity;
        private readonly FaceTurn _face = new FaceTurn();

        /// <param name="middle">Where the hole is.</param>
        internal FreeFly(Vector3 middle) => _at = _middle = middle;

        internal CameraPose Pose(float fov) => new CameraPose { P = _at, R = Rotation.Normalized(Rotation.FromAngles(_yaw, _pitch) * _askew), Fov = fov };

        /// <summary>From exactly where a camera is.</summary>
        internal void Start(in CameraPose from)
        {
            if (!Rotation.IsFinite(from.R) || !IsFinite(from.P))
                return;
            _speed = _wanted = Vector3.zero;
            _yawLeft = _pitchLeft = 0;
            _at = Within(from.P);
            Rotation.Angles(from.R, out _yaw, out _pitch);
            _pitch = Mathf.Clamp(_pitch, -Steepest, Steepest);
            _askew = Rotation.Normalized(Rotation.Conjugate(Rotation.FromAngles(_yaw, _pitch)) * from.R);
        }

        /// <summary>By so many degrees, to the right and down. <see cref="Move"/> does it.</summary>
        internal void Turn(float yaw, float pitch)
        {
            if (!float.IsFinite(yaw) || !float.IsFinite(pitch))
                return;
            _yawLeft += yaw;
            _pitchLeft = Mathf.Clamp(_pitch + _pitchLeft + pitch, -Steepest, Steepest) - _pitch;
        }

        /// <summary>The next <see cref="Face"/> begins to turn from where it looks now.</summary>
        internal void FaceAnew() => _face.Begin();

        /// <summary>Looks at a place, or is on its way there. To be called every frame after <see cref="Move"/>, as that takes it elsewhere.</summary>
        /// <param name="atOnce">Without a way there.</param>
        internal void Face(Vector3 target, float realSeconds, bool atOnce = false)
        {
            _yawLeft = _pitchLeft = 0;
            _face.Turn(target - _at, realSeconds, atOnce, ref _yaw, ref _pitch);
        }

        /// <summary>To be called every frame.</summary>
        /// <param name="speed">In metres a second: to the right and up, both level, and ahead, where it looks.</param>
        /// <param name="softness">In about so many seconds it has the speed that is asked for. 0 for at once.</param>
        internal void Move(Vector3 speed, float realSeconds, float softness = 0)
        {
            float turned = 1 - Left(realSeconds, softness * TurnStep);
            _yaw = Rotation.Between(0, _yaw + _yawLeft * turned);
            _pitch = Mathf.Clamp(_pitch + _pitchLeft * turned, -Steepest, Steepest);
            _yawLeft -= _yawLeft * turned;
            _pitchLeft -= _pitchLeft * turned;
            _askew = Rotation.Slerp(_askew, Quaternion.identity, 1 - Mathf.Exp(-Levels * realSeconds));
            Vector3 asked = Rotation.FromAngles(_yaw, 0) * new Vector3(speed.x, speed.y, 0) + Rotation.FromAngles(_yaw, _pitch) * new Vector3(0, 0, speed.z);
            if (IsFinite(asked))
                Fly(asked, realSeconds, softness * SpeedStep);
        }

        /// <summary>The wanted speed goes toward what is asked for, and the speed toward that, both by the same rule.</summary>
        private void Fly(Vector3 asked, float seconds, float step)
        {
            float left = Left(seconds, step);
            Vector3 wanted = _wanted - asked, speed = _speed - asked;
            Vector3 wantedNow = wanted * left, speedNow = left == 0 ? Vector3.zero : (speed + wanted * (seconds / step)) * left;
            _at = Within(_at + asked * seconds + (left == 0 ? Vector3.zero : (wanted - wantedNow + speed - speedNow) * step));
            _wanted = asked + wantedNow;
            _speed = asked + speedNow;
        }

        /// <summary>What is left after so many seconds of something that fades. A softness that makes no sense is none.</summary>
        private static float Left(float seconds, float step) => step > 0 ? Mathf.Exp(-seconds / step) : 0;

        private Vector3 Within(Vector3 place) => _middle + Vector3.ClampMagnitude(place - _middle, Furthest);

        private static bool IsFinite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
