using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// What to tell a player at the main menu when a version of the game lacks something that the mod needs. Otherwise they could
    /// play for days and believe that their matches are saved.
    /// </summary>
    internal static class StartWords
    {
        private const string Update = " Look for an update of Replay Viewer.";

        /// <summary>Null when everything that matters before a replay is opened works. What can't be shown in a replay is said there.</summary>
        /// <param name="broken">The features that don't work.</param>
        internal static string Of(IEnumerable<string> broken)
        {
            var parts = new List<string>();
            bool noMatches = false, noList = false;
            foreach (string feature in broken)
            {
                noMatches |= feature == GameAccess.Matches;
                noList |= feature == GameAccess.Playback || feature == GameAccess.ReplaysButton || feature == GameAccess.ReplayList;
                if (MatchDescription.What(feature) is string what)
                    parts.Add(what);
            }
            if (noMatches && noList)
                return "Replay Viewer doesn't work with this version of the game: nothing is recorded." + Update;
            if (noMatches)
                return "Your matches can't be recorded in this version of the game." + Update;
            if (noList)
                return "Replays can't be opened in this version of the game." + (parts.Count == 0 ? " Matches are still recorded." : "") + Update;
            parts.Sort(StringComparer.Ordinal);
            return parts.Count == 0 ? null : $"Not recorded in this version of the game: {InWords.Some(parts)}.{Update}";
        }
    }
}
