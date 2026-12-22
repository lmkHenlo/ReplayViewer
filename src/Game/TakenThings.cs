using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// What the game has taken from one of its pools and not put back yet. It keeps no list of that itself, so whoever
    /// listens to its methods tells this.
    /// </summary>
    internal sealed class TakenThings
    {
        internal readonly struct Taken
        {
            internal readonly Component Thing;
            /// <summary>Another one each time: a pool gives out the same thing again and again.</summary>
            internal readonly uint Number;

            internal Taken(Component thing, uint number)
            {
                Thing = thing;
                Number = number;
            }
        }

        private readonly List<Taken> _all = new List<Taken>();
        private uint _last;

        /// <summary>One can have been destroyed with what it was on.</summary>
        internal List<Taken> All => _all;

        internal bool Has(uint number)
        {
            foreach (Taken one in _all)
                if (one.Number == number)
                    return true;
            return false;
        }

        // These are called in the middle of the game's code: they only touch the list.

        internal void Take(Component thing)
        {
            // Those that were destroyed go too.
            for (int i = _all.Count - 1; i >= 0; i--)
                if (_all[i].Thing == null || ReferenceEquals(_all[i].Thing, thing))
                    _all.RemoveAt(i);
            _all.Add(new Taken(thing, ++_last));
        }

        internal void Return(Component thing)
        {
            for (int i = _all.Count - 1; i >= 0; i--)
                if (ReferenceEquals(_all[i].Thing, thing))
                    _all.RemoveAt(i);
        }
    }
}
