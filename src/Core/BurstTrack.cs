using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>One effect that only plays once where it is.</summary>
    internal struct Burst
    {
        internal int Time;
        /// <summary>Which model it has: the place of its key in <see cref="BurstTrack.Keys"/>.</summary>
        internal int Key;
        internal Vector3 P;
        internal Quaternion R;
        internal Vector3 S;
    }

    /// <summary>All the bursts of a hole, in order of time. Only the first <see cref="Count"/> are in use.</summary>
    internal sealed class BurstTrack
    {
        /// <summary>Many times what a real hole has. More of them are left out.</summary>
        internal const int Most = 500_000;
        /// <summary>What one takes in memory, and a key with its name.</summary>
        private const int Bytes = 48, KeyBytes = 300;

        private readonly Dictionary<string, int> _byName = new Dictionary<string, int>(FileText.Keys);

        internal readonly List<string> Keys = new List<string>();
        internal Burst[] All = Array.Empty<Burst>();
        internal int Count;

        internal void Add(List<BurstSample> bursts, MemoryBudget budget)
        {
            foreach (BurstSample burst in bursts)
            {
                if (Count == Most)
                    return;
                if (Count == All.Length)
                {
                    int length = Math.Min(Math.Max(MemoryBudget.Bigger(Count), 16), Most);
                    budget.Take((long)(length - Count) * Bytes);
                    Array.Resize(ref All, length);
                    budget.LetGo((long)Count * Bytes);
                }
                string name = burst.Key ?? "";
                if (!_byName.TryGetValue(name, out int key))
                {
                    budget.Take(KeyBytes);
                    key = Keys.Count;
                    _byName.Add(name, key);
                    Keys.Add(name);
                }
                All[Count++] = new Burst { Time = burst.Time, Key = key, P = burst.P, R = burst.R, S = ModelSizes.Limit(burst.S) };
            }
        }

        /// <summary>Puts them in order of time: one is found a little after it began, so they are saved nearly in order.</summary>
        internal void Sort()
        {
            for (int i = 1; i < Count; i++)
                if (All[i].Time < All[i - 1].Time)
                {
                    Array.Sort(All, 0, Count, Comparer<Burst>.Create((a, b) => a.Time.CompareTo(b.Time)));
                    return;
                }
        }
    }
}
