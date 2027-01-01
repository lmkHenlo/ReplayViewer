using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>Gathers what a replay's description says while its match is recorded.</summary>
    internal sealed class MatchDescription
    {
        /// <summary>How the names of the features for recording begin.</summary>
        private const string Recording = "recording ";

        internal string GameVersion = "", ModVersion = "", Course = "", Mode = "", Result = "";
        internal int CourseHoles;
        internal bool WasHost;
        internal DateTime StartedUtc;

        private readonly List<HoleSummary> _holes = new List<HoleSummary>();
        private readonly List<string> _names = new List<string>();
        // By guid. That is an account's, so it stays in here.
        private readonly Dictionary<ulong, int> _people = new Dictionary<ulong, int>();
        private readonly HashSet<ulong> _played = new HashSet<ulong>();

        /// <summary>What wasn't recorded all the time, in the words of the features.</summary>
        private readonly List<string> _missing = new List<string>();

        internal int Holes => _holes.Count;

        /// <summary>Something isn't recorded, from now on or from the start.</summary>
        /// <param name="feature">Like "recording outfits".</param>
        internal void Lacks(string feature)
        {
            string what = What(feature);
            if (what != null && !_missing.Contains(what))
                _missing.Add(what);
        }

        /// <summary>"outfits" for "recording outfits". Null for a feature that records nothing.</summary>
        internal static string What(string feature) => feature.StartsWith(Recording, StringComparison.Ordinal) ? feature.Substring(Recording.Length) : null;

        /// <summary>Why a replay isn't whole, with what is missing in it.</summary>
        /// <param name="stopped">What else makes it partial, or null.</param>
        /// <returns>Null for a whole one.</returns>
        internal string WhyPartial(string stopped)
        {
            if (_missing.Count == 0)
                return stopped;
            string without = "without " + InWords.Some(_missing);
            return stopped == null ? without : stopped + ", " + without;
        }

        /// <summary>Tells of a person, again when their name changes or they start to play. No name leaves the last one.</summary>
        internal void Met(ulong guid, string name, bool played)
        {
            if (!_people.TryGetValue(guid, out int at))
            {
                _people.Add(guid, at = _names.Count);
                _names.Add("");
            }
            if (!string.IsNullOrEmpty(name))
                _names[at] = name;
            if (played)
                _played.Add(guid);
        }

        internal void StartHole(HoleInfo hole) =>
            _holes.Add(new HoleSummary { Guid = hole.Guid, Name = hole.Name, Number = hole.Number, Par = hole.Par });

        /// <param name="length">In ticks.</param>
        internal void EndHole(int length)
        {
            HoleSummary hole = _holes[_holes.Count - 1];
            hole.Seconds = (int)Math.Round(Ticks.ToSeconds(length));
            _holes[_holes.Count - 1] = hole;
        }

        /// <summary>The description as things stand: a new one each time, for the writing thread to keep.</summary>
        /// <param name="partial">Why the replay isn't whole beside what is missing in it, or null.</param>
        internal ReplayInfo Make(string partial = null)
        {
            partial = WhyPartial(partial);
            var info = new ReplayInfo
            {
                GameVersion = GameVersion, ModVersion = ModVersion, Course = Course, Mode = Mode, Result = Result,
                CourseHoles = CourseHoles, WasHost = WasHost, StartedUtc = StartedUtc, PlayerCount = _played.Count,
                Partial = partial != null, PartialReason = partial ?? "",
            };
            foreach (HoleSummary hole in _holes)
            {
                info.Holes.Add(hole);
                info.Seconds += hole.Seconds;
            }
            foreach (string name in _names)
                if (name != "")
                    info.Players.Add(name);
            return info;
        }
    }
}
