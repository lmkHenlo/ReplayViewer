using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Players near the camera fade, and grass bends around them. The game's shaders do both from a list of the players'
    /// places, which the game sends them every frame; with no match running nobody else writes in it. A material says
    /// which place is its player's.
    /// </summary>
    internal sealed class NearFade
    {
        private static readonly int PlacesId = Shader.PropertyToID("_PlayerPositions");
        private static readonly int IndexId = Shader.PropertyToID("_CameraFadePlayerIndex"), NearId = Shader.PropertyToID("_CameraFadeNearDistance"),
            FarId = Shader.PropertyToID("_CameraFadeFarDistance");
        // As in the game's PlayerShaderDataHelper and PlayerShaderDataManager. The body that the camera is with fades from further away.
        private const float Near = 1.5f, Far = 2.5f, Followed = 1.5f, Others = 1;
        /// <summary>
        /// For somebody who isn't to fade. What the shader does with these isn't known, so both ways are taken: the index is the
        /// game's own for nobody, and nothing is ever as near as the distances.
        /// </summary>
        private const float Nobody = -1, NeverNear = -20, NeverFar = -10;
        private static readonly Vector3 Middle = new Vector3(0, .5f, 0);

        /// <summary>The game's own list.</summary>
        private readonly Vector4[] _places;
        private int _used;

        private NearFade(Vector4[] places) => _places = places;

        /// <summary>Null when this version of the game has nothing to write in.</summary>
        internal static NearFade Find(Gaps gaps)
        {
            NearFade found = null;
            if (GameAccess.Works(GameAccess.NearFade))
                gaps.Try(GameAccess.NearFade, () => found = new NearFade(ReadPlaces()));
            return found;
        }

        /// <summary>A new player's place in the list, or -1 when it is full.</summary>
        internal int Add() => _used < _places.Length ? _used++ : -1;

        internal void Put(int index, Vector3 place, bool followed)
        {
            if (index < 0)
                return;
            Vector4 at = place + Middle;
            at.w = followed ? Followed : Others;
            _places[index] = at;
        }

        /// <summary>A player who isn't shown bends no grass.</summary>
        internal void Clear(int index)
        {
            if (index >= 0)
                _places[index] = Vector4.zero;
        }

        /// <summary>
        /// Gives the shaders the list as it is now. The game does so too, but maybe before the places were written, and a
        /// player who has just appeared would be solid for a frame.
        /// </summary>
        internal void Send() => Shader.SetGlobalVectorArray(PlacesId, _places);

        /// <summary>Tells all materials of a body, and of what hangs on it, whose they are.</summary>
        /// <param name="fades">Not for the one through whose eyes the view is, who is always near.</param>
        internal void Mark(int index, GameObject body, bool fades = true)
        {
            if (index < 0)
                return;
            foreach (Renderer part in body.GetComponentsInChildren<Renderer>(true))
                foreach (Material material in part.materials)
                {
                    material.SetFloat(IndexId, fades ? index : Nobody);
                    material.SetFloat(NearId, fades ? Near : NeverNear);
                    material.SetFloat(FarId, fades ? Far : NeverFar);
                }
        }

        /// <summary>The game may not send its list again before the hole is gone, and the shaders would keep the last one.</summary>
        internal void LetGo()
        {
            Array.Clear(_places, 0, _used);
            _used = 0;
            Send();
        }

        private static Vector4[] ReadPlaces() =>
            GameAccess.ShaderFields.Places(SingletonBehaviour<PlayerShaderDataManager>.Instance) ?? throw new InvalidOperationException("There is no list of places.");
    }
}
