using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// What each of many things was told last, for as long as it is there. Telling one again costs a lookup and leaves no
    /// garbage.
    /// </summary>
    internal abstract class LastValues<T> where T : class
    {
        private sealed class Told
        {
            internal T Thing;
            internal Vector3 Value;
        }

        /// <summary>With fewer nobody looks for those that were destroyed.</summary>
        private const int Few = 256;

        private readonly Dictionary<T, Told> _all = new Dictionary<T, Told>(new ByReference<T>());
        private readonly List<T> _gone = new List<T>();
        private int _limit = Few;

        internal int Count => _all.Count;

        /// <summary>Whether it was destroyed.</summary>
        protected abstract bool IsGone(T thing);

        internal void Tell(T thing, Vector3 value)
        {
            if (thing is null)
                return;
            if (!_all.TryGetValue(thing, out Told told))
            {
                if (_all.Count >= _limit)
                    LetGo();
                _all.Add(thing, told = new Told { Thing = thing });
            }
            told.Value = value;
        }

        internal bool TryGet(T thing, out Vector3 value)
        {
            bool found = _all.TryGetValue(thing, out Told told);
            value = found ? told.Value : Vector3.zero;
            return found;
        }

        /// <summary>Forgets what was destroyed, and waits until there are twice as many as were left before it looks again.</summary>
        private void LetGo()
        {
            foreach (Told told in _all.Values)
                if (IsGone(told.Thing))
                    _gone.Add(told.Thing);
            foreach (T thing in _gone)
                _all.Remove(thing);
            _gone.Clear();
            _limit = Math.Max(Few, _all.Count * 2);
        }
    }
}
