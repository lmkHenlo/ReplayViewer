using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer
{
    /// <summary>
    /// For the check report: which effects of a hole there were, what playing them took, and whether one that is built anew
    /// looks as it does when it is played. In the game nobody can tell that by looking.
    /// </summary>
    internal sealed class EffectReport
    {
        private const int MostNotes = 2000, MostNames = 20, MostDear = 5;

        private sealed class Cost
        {
            internal int Count;
            internal double Total, Worst;

            internal double Average => Total / Math.Max(Count, 1);

            internal void Add(double cost)
            {
                Count++;
                Total += cost;
                Worst = Math.Max(Worst, cost);
            }
        }

        private sealed class Difference
        {
            internal int Count, Worst;
            internal long Apart, Played;
        }

        /// <summary>How many kinds there were, how many that only played once where they were, and how many others.</summary>
        internal int Kinds, Bursts, Others;
        /// <summary>How often a script was told something, by the number of the call. 0 is for what the size of a part says.</summary>
        private readonly int[] _told = new int[byte.MaxValue + 1];
        private readonly SortedDictionary<string, string> _notShown = new SortedDictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, Cost> _costs = new Dictionary<string, Cost>(FileText.Keys);
        private readonly Cost _all = new Cost();
        private int _turns, _hiding, _mostHidden;
        /// <summary>How many particles an effect had at an age, by who it is, when it started and which quarter of a second it was.</summary>
        private readonly Dictionary<(long Who, int Start, int Quarter), int> _played = new Dictionary<(long, int, int), int>();
        private readonly SortedDictionary<string, Difference> _differences = new SortedDictionary<string, Difference>(StringComparer.Ordinal);

        /// <summary>One kind can't be shown. The first reason counts.</summary>
        internal void NotShown(string key, string why) => _notShown.TryAdd(key, why);

        internal void Told(byte call) => _told[call]++;

        /// <summary>One was built anew, in milliseconds.</summary>
        internal void Built(string key, double cost)
        {
            if (!_costs.TryGetValue(key, out Cost of))
                _costs.Add(key, of = new Cost());
            of.Add(cost);
            _all.Add(cost);
        }

        /// <summary>A frame of going back, and for how many effects it had no time.</summary>
        internal void Turned(int hidden)
        {
            _turns++;
            if (hidden > 0)
                _hiding++;
            _mostHidden = Math.Max(_mostHidden, hidden);
        }

        /// <summary>An effect that is played had so many particles after so many quarters of a second.</summary>
        internal void Played(long who, int start, int quarter, int particles)
        {
            if (_played.Count < MostNotes)
                _played.TryAdd((who, start, quarter), particles);
        }

        /// <summary>The same for one that was built anew. Counts only if it was seen playing at that age.</summary>
        internal void BuiltAt(string key, long who, int start, int quarter, int particles)
        {
            if (!_played.TryGetValue((who, start, quarter), out int played))
                return;
            if (!_differences.TryGetValue(key, out Difference of))
                _differences.Add(key, of = new Difference());
            int apart = Math.Abs(played - particles);
            of.Count++;
            of.Apart += apart;
            of.Played += played;
            of.Worst = Math.Max(of.Worst, apart);
        }

        internal IEnumerable<string> Lines()
        {
            if (Kinds == 0)
                yield break;
            yield return Text($"Effects: {HoleStats.Many(Kinds, "kind")}, {Bursts:N0} bursts, {Others:N0} others. Recorded but not shown: ")
                         + (_notShown.Count == 0 ? "none." : ThingCounts.Listed(_notShown.Select(one => $"{one.Key} ({one.Value})").ToList()) + ".");
            string told = HoleStats.NumberedCounts(_told);
            if (told != "")
                yield return $"Told to models, by number: {told}.";
            if (_all.Count > 0)
                yield return Text($"Built anew {_all.Count:N0} times, {_all.Average:F3} ms on average, {_all.Worst:F2} ms at worst. The dearest: ")
                             + string.Join(", ", _costs.OrderByDescending(one => one.Value.Average).ThenBy(one => one.Key, StringComparer.Ordinal).Take(MostDear).Select(one => Text($"{one.Key} {one.Value.Average:F3}")))
                             + Text($". Some were hidden in {_hiding:N0} of {_turns:N0} frames of going back, at most {_mostHidden:N0}.");
            if (_differences.Count == 0)
                yield break;
            // Those that are furthest apart for how many particles they have come first.
            IEnumerable<string> names = _differences.OrderByDescending(one => one.Value.Apart / (double)Math.Max(one.Value.Played, 1)).Take(MostNames).Select(one =>
                Text($"{one.Key} {one.Value.Count:N0} times, {one.Value.Apart / (double)one.Value.Count:F1} of {one.Value.Played / (double)one.Value.Count:F1}, {one.Value.Worst:N0} at worst"));
            yield return Text($"Particles built anew against played, {_differences.Values.Sum(one => one.Count):N0} compared, {_differences.Values.Sum(one => one.Apart) / (double)Math.Max(_differences.Values.Sum(one => one.Played), 1):P1} apart: ")
                         + string.Join("; ", names) + ".";
        }

        private static string Text(FormattableString text) => FormattableString.Invariant(text);
    }
}
