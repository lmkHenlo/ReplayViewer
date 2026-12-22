using System.Collections.Generic;
using Mirror;

namespace ReplayViewer
{
    /// <summary>
    /// Which networked objects are new since the last tick, for all who look for theirs among them: there can be hundreds,
    /// so they are gone through once.
    /// </summary>
    internal sealed class Newcomers
    {
        private readonly Recorder _to;
        /// <summary>Those that have been handed out. Mirror never gives a number twice in one session.</summary>
        private readonly HashSet<uint> _known = new HashSet<uint>();
        private readonly List<KeyValuePair<uint, NetworkIdentity>> _new = new List<KeyValuePair<uint, NetworkIdentity>>();
        private int _tick = -1;

        internal Newcomers(Recorder to) => _to = to;

        internal void NewHole()
        {
            _known.Clear();
            _new.Clear();
            _tick = -1;
        }

        /// <summary>The same for everyone who asks at one tick.</summary>
        internal List<KeyValuePair<uint, NetworkIdentity>> AtThisTick()
        {
            if (_tick == _to.Now)
                return _new;
            _tick = _to.Now;
            _new.Clear();
            foreach (KeyValuePair<uint, NetworkIdentity> one in NetworkClient.spawned)
                if (one.Value != null && _known.Add(one.Key))
                    _new.Add(one);
            return _new;
        }
    }
}
