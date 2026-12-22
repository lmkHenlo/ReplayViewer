using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace ReplayViewer
{
    /// <summary>Names of replay files, and making a new one.</summary>
    internal static class ReplayNames
    {
        internal const string Extension = ".sbgreplay";
        private const int MaxLength = 80;
        /// <summary>More of one name than anyone has. Then something else is wrong.</summary>
        private const int MostOfOneName = 1000;

        private const string Refused = "<>:\"/\\|?*";
        private static readonly string[] Devices = { "CON", "PRN", "AUX", "NUL" };

        /// <summary>"2026-12-21 18.31 Coast.sbgreplay".</summary>
        internal static string For(DateTime local, string course) =>
            Fit(Clean(local.ToString("yyyy-MM-dd HH.mm", CultureInfo.InvariantCulture) + " " + course), Extension);

        /// <summary>The text without what Windows refuses in a file's name. Empty when nothing is left.</summary>
        internal static string Clean(string text)
        {
            var clean = new StringBuilder();
            for (int i = 0; i < text?.Length; i++)
            {
                char c = text[i];
                if (char.IsSurrogate(c))
                {
                    if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                        clean.Append(c).Append(text[++i]);
                }
                else if (!char.IsWhiteSpace(c) && !char.IsControl(c) && Refused.IndexOf(c) < 0)
                    clean.Append(c);
                else if (clean.Length > 0 && clean[clean.Length - 1] != ' ')
                    clean.Append(' ');
            }
            string name = clean.ToString().TrimEnd(' ', '.');
            return IsDevice(name) ? "_" + name : name;
        }

        /// <summary>
        /// Makes a new, empty file in the folder, which is made too when needed. A name that is taken gets " (2)" and so
        /// on; <paramref name="file"/> is the one it got.
        /// </summary>
        internal static FileStream Create(string folder, string name, out string file)
        {
            Directory.CreateDirectory(folder);
            for (int number = 1; ; number++)
            {
                file = number == 1 ? name : Fit(Path.GetFileNameWithoutExtension(name), " (" + number + ")" + Path.GetExtension(name));
                string path = Path.Combine(folder, file);
                try
                {
                    return new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read);
                }
                catch (IOException) when (number < MostOfOneName && File.Exists(path))
                {
                    // Taken: try the next number.
                }
            }
        }

        private static string Fit(string name, string ending)
        {
            int most = MaxLength - ending.Length;
            if (name.Length > most)
            {
                if (char.IsHighSurrogate(name[most - 1]))
                    most--;
                name = name.Substring(0, most).TrimEnd(' ', '.');
            }
            return name + ending;
        }

        /// <summary>Windows keeps these names for devices, with any extension.</summary>
        private static bool IsDevice(string name)
        {
            int dot = name.IndexOf('.');
            string first = (dot < 0 ? name : name.Substring(0, dot)).TrimEnd().ToUpperInvariant();
            if (Array.IndexOf(Devices, first) >= 0)
                return true;
            return first.Length == 4 && (first.StartsWith("COM", StringComparison.Ordinal) || first.StartsWith("LPT", StringComparison.Ordinal))
                   && "123456789\u00b9\u00b2\u00b3".IndexOf(first[3]) >= 0;
        }
    }
}
