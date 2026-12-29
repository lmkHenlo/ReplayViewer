using System;

namespace ReplayViewer
{
    /// <summary>A text that is too long for its place, with "..." for what is left out.</summary>
    internal static class Shortened
    {
        private const string Dots = "...";

        /// <param name="widthOf">How wide a text is.</param>
        internal static string To(string text, float room, Func<string, float> widthOf)
        {
            if (widthOf(text) <= room)
                return text;
            // The most letters that fit with the dots.
            int from = 0, to = text.Length - 1;
            while (from < to)
            {
                int middle = (from + to + 1) / 2;
                if (widthOf(Cut(text, middle)) <= room)
                    from = middle;
                else
                    to = middle - 1;
            }
            return Cut(text, from);
        }

        private static string Cut(string text, int letters)
        {
            // Some letters are two characters, and half of one is none.
            if (letters > 0 && char.IsHighSurrogate(text[letters - 1]))
                letters--;
            return text.Substring(0, letters).TrimEnd() + Dots;
        }
    }
}
