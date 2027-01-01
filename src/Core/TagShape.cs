using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// How a tag in the replay list shows all that it says: on one line if it has room there, or else on several of about the same
    /// length, in smaller letters if it is very long. Only a text that the mod itself never writes is cut.
    /// </summary>
    internal readonly struct TagShape
    {
        private static readonly float[] Sizes = { ListLook.TagText.Size, 15, 12 };

        /// <summary>What it says, with its lines broken.</summary>
        internal readonly string Text;
        internal readonly float Size;
        internal readonly int Lines;
        /// <summary>In the row.</summary>
        internal readonly Place Box;

        private TagShape(List<string> lines, float size, Place box)
        {
            Text = string.Join("\n", lines);
            Size = size;
            Lines = lines.Count;
            Box = box;
        }

        /// <param name="width">How wide the row is.</param>
        /// <param name="widthOf">How wide a text is in letters of the usual size.</param>
        internal static TagShape Of(string text, float width, bool underNote, Func<string, float> widthOf)
        {
            // Nothing that the mod writes has line breaks, but a file can have any.
            string[] words = text.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            text = string.Join(" ", words);
            float whole = widthOf(text), room = ListLook.MostTag(width) - 2 * ListLook.TagPadding;
            if (whole <= room)
                return new TagShape(new List<string> { text }, Sizes[0], ListLook.Tag(width, whole, underNote));
            Func<string, float> wholeOf = widthOf;
            widthOf = ByWords(words, wholeOf);
            List<string> lines = null;
            float size = 0;
            foreach (float one in Sizes)
            {
                size = one;
                int most = ListLook.MostTagLines(one, underNote);
                float wide = room * Sizes[0] / one;
                lines = Broken(words, wide, widthOf);
                if (lines.Count <= most && LongestOf(lines, widthOf) <= wide)
                {
                    lines = Evened(words, lines, widthOf);
                    break;
                }
                if (one != Sizes[Sizes.Length - 1])
                    continue;
                if (lines.Count > most)
                {
                    lines[most - 1] = string.Join(" ", lines.GetRange(most - 1, lines.Count - most + 1));
                    lines.RemoveRange(most, lines.Count - most);
                }
                for (int i = 0; i < lines.Count; i++)
                    lines[i] = widthOf(lines[i]) <= wide ? lines[i] : Shortened.To(lines[i], wide, wholeOf);
            }
            return new TagShape(lines, size, ListLook.Tag(width, LongestOf(lines, wholeOf) * size / Sizes[0], size, lines.Count, underNote));
        }

        /// <summary>How wide a line of these words is. Each is measured once, as the letters do that slowly.</summary>
        private static Func<string, float> ByWords(string[] words, Func<string, float> widthOf)
        {
            var known = new Dictionary<string, float>();
            foreach (string word in words)
                if (!known.ContainsKey(word))
                    known.Add(word, widthOf(word));
            float space = widthOf("o o") - widthOf("oo");
            return line =>
            {
                string[] parts = line.Split(' ');
                float all = (parts.Length - 1) * space;
                foreach (string part in parts)
                    all += known[part];
                return all;
            };
        }

        /// <summary>As many words on each line as have room.</summary>
        private static List<string> Broken(string[] words, float room, Func<string, float> widthOf)
        {
            var lines = new List<string>();
            foreach (string word in words)
            {
                string longer = lines.Count == 0 ? null : lines[lines.Count - 1] + " " + word;
                if (longer != null && widthOf(longer) <= room)
                    lines[lines.Count - 1] = longer;
                else
                    lines.Add(word);
            }
            return lines;
        }

        /// <summary>The same words on as many lines, with the longest as short as it can be.</summary>
        private static List<string> Evened(string[] words, List<string> lines, Func<string, float> widthOf)
        {
            while (true)
            {
                float longest = LongestOf(lines, widthOf);
                List<string> shorter = Broken(words, longest - .5f, widthOf);
                if (shorter.Count > lines.Count || LongestOf(shorter, widthOf) >= longest)
                    return lines;
                lines = shorter;
            }
        }

        private static float LongestOf(List<string> lines, Func<string, float> widthOf)
        {
            float longest = 0;
            foreach (string line in lines)
                longest = Mathf.Max(longest, widthOf(line));
            return longest;
        }
    }
}
