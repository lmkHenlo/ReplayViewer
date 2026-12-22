using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// The materials of one part as a text: their names in order, with a bar between them. The game often gives a thing its
    /// own copy of a material, which says so at the end of its name; the copy looks like the original.
    /// </summary>
    internal static class MaterialNames
    {
        internal const char Between = '|';
        private const string Copy = " (Instance)";

        internal static string Plain(string name)
        {
            name ??= "";
            while (name.EndsWith(Copy, StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - Copy.Length);
            return name;
        }

        internal static string Join(List<string> names)
        {
            string all = names.Count == 0 ? "" : Plain(names[0]);
            for (int i = 1; i < names.Count; i++)
                all += Between + Plain(names[i]);
            return all;
        }
    }
}
