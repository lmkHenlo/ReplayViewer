using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// For everything that is looked up by a text from a replay. The runtime's own way puts the same texts in the same place
    /// every time, so a file could hold thousands that are all in one, and each would be compared with all the others. This one
    /// begins somewhere else every time the game starts.
    /// </summary>
    internal sealed class FileText : IEqualityComparer<string>, IEqualityComparer<(EntityKind, string)>, IEqualityComparer<(int, string)>
    {
        internal static readonly FileText Keys = new FileText();

        public bool Equals(string a, string b) => string.Equals(a, b);

        public int GetHashCode(string text) => Of(0, text);

        public bool Equals((EntityKind, string) a, (EntityKind, string) b) => a.Item1 == b.Item1 && string.Equals(a.Item2, b.Item2);

        public int GetHashCode((EntityKind, string) key) => Of((int)key.Item1, key.Item2);

        public bool Equals((int, string) a, (int, string) b) => a.Item1 == b.Item1 && string.Equals(a.Item2, b.Item2);

        public int GetHashCode((int, string) key) => Of(key.Item1, key.Item2);

        /// <summary>HashCode mixes in a number that differs every run, as for a <see cref="TrackKey"/>.</summary>
        private static int Of(int number, string text)
        {
            var mixed = new HashCode();
            mixed.Add(number);
            int length = text?.Length ?? 0;
            for (int i = 0; i < length; i += 2)
                mixed.Add(text[i] | (i + 1 < length ? text[i + 1] : 0) << 16);
            mixed.Add(length);
            return mixed.ToHashCode();
        }

        /// <summary>
        /// Reads one of the game's own names as it is recorded. Enum.TryParse also takes numbers, spaces and lists, so one value
        /// would have thousands of names, and each would get a model of its own.
        /// </summary>
        internal static bool TryName<T>(string name, out T value) where T : struct, Enum =>
            Enum.TryParse(name, out value) && (Enum.IsDefined(typeof(T), name) || value.ToString() == name);
    }
}
