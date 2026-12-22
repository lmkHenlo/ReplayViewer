using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ReplayViewer
{
    /// <summary>Counts how often each message came, for the first 50 different ones. Account numbers and other ids are taken out.</summary>
    internal sealed class MessageTally
    {
        private const int Most = 50;

        /// <summary>12 or more digits, or of hexadecimal, with at least one that is a digit.</summary>
        private static readonly Regex Id = new Regex(@"(?<![0-9A-Fa-f])(?=[A-Fa-f-]*[0-9])[0-9A-Fa-f][0-9A-Fa-f-]{10,}[0-9A-Fa-f](?![0-9A-Fa-f])", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
        private readonly List<string> _order = new List<string>();
        private int _others;

        internal void Add(string message, string stackTrace)
        {
            string text = message ?? "";
            if (!string.IsNullOrEmpty(stackTrace))
                text += " | " + stackTrace.Split('\n')[0].Trim();
            text = WithoutIds(text);
            if (_counts.TryGetValue(text, out int count))
                _counts[text] = count + 1;
            else if (_order.Count < Most)
            {
                _counts.Add(text, 1);
                _order.Add(text);
            }
            else
                _others++;
        }

        internal IEnumerable<string> Lines()
        {
            foreach (string text in _order)
                yield return _counts[text] + "x " + text;
            if (_others > 0)
                yield return "and " + _others + " more";
        }

        internal static string WithoutIds(string text) => Id.Replace(text, "#");

        /// <summary>
        /// An error and what caused it, which is often all that says what happened. Without ids: a game's error can name a
        /// player's account.
        /// </summary>
        internal static string Causes(Exception e)
        {
            string text = $"{e.GetType().Name}: {e.Message}";
            for (Exception inner = e.InnerException; inner != null; inner = inner.InnerException)
                text += $", caused by {inner.GetType().Name}: {inner.Message}";
            return WithoutIds(text);
        }
    }
}
