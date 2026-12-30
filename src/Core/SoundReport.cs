using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer
{
    /// <summary>For the check report: what became of the sounds of one hole.</summary>
    internal sealed class HoleSounds
    {
        private const int MostNames = 40;

        /// <summary>How many the hole has, and how many of them can be played.</summary>
        internal int All, Playable, Copies;
        internal Dictionary<string, int> Kept, Unknown;
        internal readonly SoundCounts Counts = new SoundCounts();
        /// <summary>In milliseconds from when the hole was wanted: when the copies for its first seconds were there, and all of them. Below 0 when they never were.</summary>
        internal double FirstReady = -1, AllReady = -1;
        internal bool WasFull;

        /// <summary>None for a hole without sounds.</summary>
        internal IEnumerable<string> Lines()
        {
            if (All == 0)
                yield break;
            yield return Text($"Sounds: {All:N0}, of which {Playable:N0} can be played yet, with {Copies:N0} copies. Ready for its first seconds {After(FirstReady)}, all of them {After(AllReady)}{(WasFull ? ", but there was no room for some" : "")}.");
            yield return Text($"  Played {Counts.Played:N0}. No copy was there for {Counts.Late:N0} when they began, {Counts.Crowded:N0} had to give way to louder ones, {Counts.Faint:N0} were out of hearing. At most {Counts.MostGoing} could be heard at once, and {Counts.MostVoices} were.");
            if (Kept?.Count > 0)
                yield return "  For a later version: " + Names(Kept);
            if (Unknown?.Count > 0)
                yield return "  Not in this version of the game: " + Names(Unknown);
        }

        private static string After(double time) => time < 0 ? "never" : Text($"after {time:N0} ms");

        private static string Names(Dictionary<string, int> of) =>
            string.Join(", ", of.OrderByDescending(one => one.Value).ThenBy(one => one.Key, StringComparer.Ordinal).Take(MostNames).Select(one => $"{HoleStats.Short(one.Key)} {one.Value}")) + (of.Count > MostNames ? ", ..." : "") + ".";

        private static string Text(FormattableString text) => FormattableString.Invariant(text);
    }

    /// <summary>For the check report: how a replay's sound was made. Several threads write to it.</summary>
    internal sealed class SoundReport
    {
        private const int MostNotes = 40;

        private readonly object _lock = new object();
        private readonly List<string> _notes = new List<string>();
        private int _copies, _failed;
        private double _seconds, _took, _longest;

        /// <summary>One copy was made: how long it is, and how long that took, both in seconds.</summary>
        internal void Copied(double seconds, double took)
        {
            lock (_lock)
            {
                _copies++;
                _seconds += seconds;
                _took += took;
                _longest = Math.Max(_longest, took);
            }
        }

        internal void Failed(string name, string why)
        {
            lock (_lock)
                _failed++;
            Note($"{HoleStats.Short(name)} can't be copied: {why}");
        }

        internal void Note(string line)
        {
            lock (_lock)
                if (_notes.Count < MostNotes && !_notes.Contains(line))
                    _notes.Add(line);
        }

        /// <summary>Empty when nothing was done.</summary>
        internal string[] Lines()
        {
            lock (_lock)
            {
                var lines = new List<string>();
                if (_copies + _failed > 0)
                    lines.Add(FormattableString.Invariant($"{_copies} copies with {_seconds:N0} s of sound made in {_took:N1} s ({(_took > 0 ? _seconds / _took : 0):N0} times faster than they play, {_longest * 1000:N0} ms at most), {_failed} failed."));
                lines.AddRange(_notes);
                return lines.ToArray();
            }
        }
    }
}
