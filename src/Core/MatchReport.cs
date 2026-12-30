using System;
using System.Collections.Generic;
using System.Text;

namespace ReplayViewer
{
    /// <summary>What is worth knowing about how a match was recorded, for finding out what went wrong on another computer.</summary>
    internal sealed class MatchReport
    {
        /// <summary>Unity's errors while the match was recorded.</summary>
        internal readonly MessageTally Errors = new MessageTally();
        /// <summary>Names the parts of recording that are turned off.</summary>
        internal Func<IEnumerable<string>> TurnedOff = Array.Empty<string>;
        /// <summary>Names the settings that somebody has changed.</summary>
        internal Func<IEnumerable<string>> ChangedSettings = Array.Empty<string>;

        internal const string SettingsTitle = "Settings that were changed";

        private readonly StringBuilder _holes = new StringBuilder();
        private readonly List<string> _notes = new List<string>();
        private string _end = "Still being recorded.";

        /// <summary>Something odd that harmed nothing, or not much. Said once, however often it happens.</summary>
        internal void Note(string text)
        {
            text = MessageTally.WithoutIds(text);
            if (!_notes.Contains(text))
                _notes.Add(text);
        }

        internal void Hole(string line, HoleStats stats) =>
            _holes.Append(line).Append("\n  ").Append(stats.Details()).Append("\n  ").Append(stats.First()).Append("\n  ").Append(stats.Things()).Append("\n  ").Append(stats.Effects()).Append("\n  ").Append(stats.Sounds()).Append("\n  ").Append(stats.Samples()).Append('\n');

        /// <summary>A line for between the holes, in the order things happened.</summary>
        internal void Say(string line) => _holes.Append(line).Append('\n');

        internal void End(string line) => _end = line;

        internal string Text(MatchDescription match)
        {
            var text = new StringBuilder();
            text.Append("Replay Viewer ").Append(match.ModVersion).Append(", game ").Append(match.GameVersion).Append('\n');
            text.Append(match.Course).Append(", ").Append(match.Mode).Append(match.WasHost ? ", hosted" : ", joined").Append("\n\n");
            text.Append(_holes).Append('\n').Append(_end).Append("\n\n");
            string off = string.Join(", ", TurnedOff());
            text.Append("Turned off: ").Append(off == "" ? "nothing" : off).Append('\n');
            List(text, SettingsTitle, ChangedSettings());
            List(text, "Notes", _notes);
            List(text, "Unity errors", Errors.Lines());
            return text.ToString();
        }

        internal static void List(StringBuilder text, string title, IEnumerable<string> lines)
        {
            text.Append(title).Append(':');
            int start = text.Length;
            foreach (string line in lines)
                text.Append("\n  ").Append(line.Replace("\n", "\n    "));
            text.Append(text.Length == start ? " none\n" : "\n");
        }
    }
}
