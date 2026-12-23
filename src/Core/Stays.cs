using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Which of many things are there at a moment. Going from one moment to the next costs only as much as comes and goes in
    /// between, however many there are in the whole hole.
    /// </summary>
    internal sealed class Stays
    {
        private readonly int[] _from, _to, _byEnd;
        /// <summary>How many have come by the last moment, and how many have gone.</summary>
        private int _come, _gone;
        private int _time = int.MinValue;

        /// <summary>Those that are there, by their place in the list, so in the order they came.</summary>
        internal readonly List<int> Now = new List<int>();
        /// <summary>Those that were there the moment before and aren't any more.</summary>
        internal readonly List<int> Left = new List<int>();

        /// <param name="from">When each comes, in order.</param>
        /// <param name="to">From when on each is gone.</param>
        internal Stays(int[] from, int[] to)
        {
            _from = from;
            _to = to;
            _byEnd = new int[to.Length];
            for (int i = 0; i < _byEnd.Length; i++)
                _byEnd[i] = i;
            Array.Sort((int[])to.Clone(), _byEnd);
        }

        internal void Move(int time)
        {
            Left.Clear();
            int before = _time;
            _time = time;
            if (time > before)
            {
                for (; _gone < _byEnd.Length && _to[_byEnd[_gone]] <= time; _gone++)
                    if (_from[_byEnd[_gone]] <= before)
                        Leave(_byEnd[_gone]);
                // They come after all that are there.
                for (; _come < _from.Length && _from[_come] <= time; _come++)
                    if (_to[_come] > time)
                        Now.Add(_come);
                return;
            }
            for (; _come > 0 && _from[_come - 1] > time; _come--)
                if (_to[_come - 1] > before)
                    Leave(_come - 1);
            for (; _gone > 0 && _to[_byEnd[_gone - 1]] > time; _gone--)
            {
                int back = _byEnd[_gone - 1];
                if (_from[back] <= time)
                    Now.Insert(~Now.BinarySearch(back), back);
            }
        }

        private void Leave(int one)
        {
            int at = Now.BinarySearch(one);
            // One that lasts no time never came.
            if (at < 0)
                return;
            Now.RemoveAt(at);
            Left.Add(one);
        }
    }
}
