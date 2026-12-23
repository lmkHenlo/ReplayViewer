using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ReplayViewer
{
    /// <summary>
    /// What was taken from somewhere and not put back yet. Everything asked or told here takes the same time however many
    /// there are.
    /// </summary>
    internal abstract class TakenList<T> where T : class
    {
        internal readonly struct Taken
        {
            internal readonly T Thing;
            /// <summary>Another one each time, counting up: a pool gives out the same thing again and again.</summary>
            internal readonly uint Number;
            /// <summary>Which of its kinds it is, when a pool has several.</summary>
            internal readonly int Kind;
            /// <summary>When it was taken, see <see cref="TakenList{T}.Now"/>.</summary>
            internal readonly double At;

            internal Taken(T thing, uint number, int kind, double at)
            {
                Thing = thing;
                Number = number;
                Kind = kind;
                At = at;
            }
        }

        /// <summary>For Unity's things their own way to compare asks the engine, and takes all that are destroyed for the same.</summary>
        private sealed class ByReference : IEqualityComparer<T>
        {
            public bool Equals(T a, T b) => ReferenceEquals(a, b);
            public int GetHashCode(T thing) => RuntimeHelpers.GetHashCode(thing);
        }

        /// <summary>How many are looked at for each one that is taken.</summary>
        private const int Looks = 2;

        private readonly List<Taken> _all = new List<Taken>();
        private readonly Dictionary<T, int> _places = new Dictionary<T, int>(new ByReference());
        private int _look;

        /// <summary>In no order. One can have been destroyed with what it was on.</summary>
        internal List<Taken> All => _all;

        /// <summary>The number of the one that was taken last.</summary>
        internal uint Last { get; private set; }

        /// <summary>Whether it hasn't been put back since it got that number.</summary>
        internal bool Has(T thing, uint number) => _places.TryGetValue(thing, out int at) && _all[at].Number == number;

        /// <summary>What time it is, in seconds. It goes on from hole to hole and from match to match.</summary>
        internal abstract double Now { get; }

        /// <summary>Whether it was destroyed.</summary>
        protected abstract bool IsGone(T thing);

        internal void Take(T thing, int kind = 0)
        {
            if (thing is null)
                return;
            Return(thing);
            _places.Add(thing, _all.Count);
            _all.Add(new Taken(thing, ++Last, kind, Now));
            // One that was destroyed is never put back. Like this they can't pile up.
            for (int i = 0; i < Looks; i++)
            {
                if (_look >= _all.Count)
                    _look = 0;
                if (IsGone(_all[_look].Thing))
                    RemoveAt(_look);
                else
                    _look++;
            }
        }

        internal void Return(T thing)
        {
            if (!(thing is null) && _places.TryGetValue(thing, out int at))
                RemoveAt(at);
        }

        private void RemoveAt(int at)
        {
            int last = _all.Count - 1;
            _places.Remove(_all[at].Thing);
            if (at != last)
            {
                _all[at] = _all[last];
                _places[_all[at].Thing] = at;
            }
            _all.RemoveAt(last);
        }
    }
}
