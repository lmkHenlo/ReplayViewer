using UnityEngine;

namespace ReplayViewer
{
    /// <summary>A camera that follows a player, a cart or a ball, and is turned around it.</summary>
    internal abstract class Orbit
    {
        internal const float UsualPitch = 20;

        /// <summary>How far down the game's camera looks when nobody has turned it, in degrees.</summary>
        internal virtual float RestingPitch => UsualPitch;

        /// <summary>To be called once a frame while it is needed.</summary>
        /// <param name="aims">Whether it goes where the player's own camera goes while they aim.</param>
        /// <param name="cut">It is there at once: it was somewhere else before.</param>
        /// <param name="rounds">How many times it follows in this frame. A replay that plays faster would leave it behind.</param>
        internal abstract CameraPose Move(in Followed followed, float yaw, float pitch, bool aims, bool cut, int rounds, float realSeconds);

        internal virtual void LetGo() { }
    }

    /// <summary>For when the game's own can't be had: always as far away, and nothing keeps it out of walls.</summary>
    internal sealed class PlainOrbit : Orbit
    {
        // About what the game's camera does.
        private const float Away = 6, AwayFromCart = 8, Up = 1.8f, UpFromBall = 1, Fov = 60;

        internal override CameraPose Move(in Followed followed, float yaw, float pitch, bool aims, bool cut, int rounds, float realSeconds)
        {
            Quaternion turn = Rotation.FromAngles(yaw, pitch);
            Vector3 middle = followed.P + Vector3.up * (followed.Kind == FollowedKind.Ball ? UpFromBall : Up * followed.Size);
            float away = followed.Kind == FollowedKind.Cart ? AwayFromCart : Away * Mathf.Sqrt(followed.Size);
            return new CameraPose { P = middle - turn * Vector3.forward * away, R = turn, Fov = Fov };
        }
    }
}
