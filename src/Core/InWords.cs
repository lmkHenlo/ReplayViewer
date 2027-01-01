using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>Puts lists in a sentence.</summary>
    internal static class InWords
    {
        /// <summary>More than this in a line isn't read by anybody.</summary>
        private const int Most = 3;

        /// <summary>"animations", "animations and outfits", "animations, outfits, scores and 4 more".</summary>
        internal static string Some(IReadOnlyList<string> things)
        {
            bool isCut = things.Count > Most + 1;
            int count = isCut ? Most : things.Count;
            string text = "";
            for (int i = 0; i < count; i++)
                text += (i == 0 ? "" : i == count - 1 && !isCut ? " and " : ", ") + things[i];
            return isCut ? $"{text} and {things.Count - count} more" : text;
        }
    }
}
