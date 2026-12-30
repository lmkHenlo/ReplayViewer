using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Somebody to whose eyes the camera is near.</summary>
    internal struct CloseTo
    {
        /// <summary>0 for nobody.</summary>
        internal int Player;
        /// <summary>From 0, too far away for it to matter, to 1, as good as at them.</summary>
        internal float Closeness;
    }

    /// <summary>
    /// Whose eyes the camera is at, or comes near to while it glides there or away: two players at most. What of them would be in
    /// front of it is hidden by how near it is, and not by whether it is on its way, so that nothing is seen from inside and
    /// nothing comes or goes at once.
    /// </summary>
    internal sealed class NearEyes
    {
        /// <summary>So far away is as good as at the eyes, and so far is away from them, for somebody of the usual size, in metres.</summary>
        private const float There = .4f, Away = .8f;

        /// <summary>From where the eyes would usually be to where they really were when the camera was last there.</summary>
        private Vector3 _toOff, _leftOff;

        /// <summary>Whose eyes it goes to, or is at.</summary>
        internal CloseTo To { get; private set; }
        /// <summary>Whose it goes away from.</summary>
        internal CloseTo Left { get; private set; }

        /// <summary>How near that is.</summary>
        /// <param name="distance">In metres, as if the player were of the usual size.</param>
        internal static float At(float distance) =>
            // Written so that a number that is none is far away.
            distance < Away ? EyeLook.Smooth(Mathf.Clamp01((Away - distance) / (Away - There))) : 0;

        internal float ClosenessOf(int player) => player == 0 ? 0 : Mathf.Max(player == To.Player ? To.Closeness : 0, player == Left.Player ? Left.Closeness : 0);

        /// <summary>The camera sets out for something else. Whoever it was nearest to until now is the one whom it leaves.</summary>
        internal void Leave()
        {
            if (To.Closeness >= Left.Closeness)
            {
                Left = To;
                _leftOff = _toOff;
            }
            To = default;
        }

        /// <summary>It isn't on its way between any eyes.</summary>
        internal void Forget() => To = Left = default;

        /// <summary>It is at somebody's eyes.</summary>
        /// <param name="off">From where they would usually be, see <see cref="EyeLook.Usually"/>.</param>
        internal void Arrive(int player, Vector3 off)
        {
            To = new CloseTo { Player = player, Closeness = 1 };
            _toOff = off;
            Left = default;
        }

        /// <summary>To be called in every frame on the way, once the camera is there.</summary>
        /// <param name="to">Whose eyes it goes to, or 0.</param>
        /// <param name="eyes">Where those are now.</param>
        /// <param name="size">How many times as big as others that player is.</param>
        /// <param name="left">Where the eyes would usually be of the one whom it leaves. Null when that can't be told, or there is nobody.</param>
        internal void Pass(Vector3 camera, int to, Vector3 eyes, float size, Vector3 off, Vector3? left, float leftSize)
        {
            To = to == 0 ? default : new CloseTo { Player = to, Closeness = At((camera - eyes).magnitude / size) };
            _toOff = off;
            Left = left is Vector3 usual ? new CloseTo { Player = Left.Player, Closeness = At((camera - usual - _leftOff).magnitude / leftSize) } : default;
        }
    }
}
