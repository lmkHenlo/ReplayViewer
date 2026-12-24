using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Decides when a shader's value, or what a script is told, is worth saving: the first time, when it changed enough to be
    /// seen, and when it came to rest at another value than the one saved, however near.
    /// </summary>
    internal struct ValueGate
    {
        private const float Enough = .001f;

        private Vector4 _saved, _last;
        private bool _started;

        /// <param name="enough">How much one of its numbers has to change to be seen.</param>
        internal bool Visit(Vector4 now, float enough = Enough)
        {
            bool rests = now.Equals(_last);
            _last = now;
            if (_started && !IsFar(now, enough) && !(rests && !now.Equals(_saved)))
                return false;
            _started = true;
            _saved = now;
            return true;
        }

        private bool IsFar(Vector4 now, float enough) =>
            Math.Abs(now.x - _saved.x) > enough || Math.Abs(now.y - _saved.y) > enough || Math.Abs(now.z - _saved.z) > enough || Math.Abs(now.w - _saved.w) > enough;
    }
}
