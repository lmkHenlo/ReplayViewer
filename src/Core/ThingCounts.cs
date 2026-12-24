using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer
{
    /// <summary>
    /// For the check report: which carts, items and hazards of a hole there were, and which of them this version of the game
    /// has.
    /// </summary>
    internal sealed class ThingCounts
    {
        private const int MostNames = 20;

        private readonly SortedDictionary<EntityKind, int> _things = new SortedDictionary<EntityKind, int>();
        private readonly SortedDictionary<string, (int All, int WithParticles)> _lostParts = new SortedDictionary<string, (int, int)>(StringComparer.Ordinal);

        /// <summary>The level's things that were found by their key, or by where they are.</summary>
        internal int Matched, MatchedNear;
        /// <summary>Names of the level's things that weren't found, and keys of others that there is no model for.</summary>
        internal readonly List<string> NotMatched = new List<string>(), Unknown = new List<string>();
        /// <summary>The level's things that the recording doesn't have.</summary>
        internal int Unmentioned;
        internal int Models, MaterialsNotFound;
        /// <summary>In milliseconds.</summary>
        internal double Building;

        internal void Count(EntityKind kind) => _things[kind] = (_things.TryGetValue(kind, out int count) ? count : 0) + 1;

        /// <summary>Notes how many recorded parts of a thing its model doesn't have, and how many of those had particles.</summary>
        internal void LostParts(string key, int count, int withParticles)
        {
            if (count > 0 && (!_lostParts.TryGetValue(key, out (int All, int) before) || before.All < count))
                _lostParts[key] = (count, withParticles);
        }

        internal IEnumerable<string> Lines()
        {
            string things = string.Join(", ", _things.Select(one => Text($"{one.Key} {one.Value:N0}")));
            yield return things == "" ? "Things: none." : Text($"Things: {things}. {HoleStats.Many(Models, "model")}, {Building:F0} ms.");
            if (Matched + MatchedNear + NotMatched.Count + Unmentioned > 0)
                yield return Text($"Level objects: {Matched:N0} matched, {MatchedNear:N0} by where they are, {NotMatched.Count:N0} not matched{Names(NotMatched)}; {Unmentioned:N0} of this version aren't in the recording.");
            if (things != "" || _lostParts.Count > 0)
                yield return Text($"{Unknown.Count:N0} unknown{Names(Unknown)}. Parts not found: {(_lostParts.Count == 0 ? "none" : Listed(_lostParts.Select(Lost).ToList()))}. ")
                             + Text($"Materials not found: {MaterialsNotFound:N0}.");
        }

        private static string Lost(KeyValuePair<string, (int All, int WithParticles)> one) =>
            Text($"{one.Key} {one.Value.All:N0}") + (one.Value.WithParticles == 0 ? "" : Text($" ({one.Value.WithParticles:N0} with particles)"));

        private static string Names(List<string> names) => names.Count == 0 ? "" : " (" + Listed(names) + ")";

        /// <summary>The names in one line, but not without end: a file can claim any number.</summary>
        internal static string Listed(List<string> names) =>
            string.Join(", ", names.Take(MostNames)) + (names.Count > MostNames ? Text($" and {names.Count - MostNames:N0} more") : "");

        private static string Text(FormattableString text) => FormattableString.Invariant(text);
    }
}
