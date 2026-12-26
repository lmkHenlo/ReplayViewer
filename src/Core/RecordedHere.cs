using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ReplayViewer
{
    /// <summary>
    /// Which replays were recorded on this computer, from the list the recorder adds to. Only those are ever deleted to make
    /// room, so whatever isn't clear counts as somebody else's.
    /// </summary>
    internal sealed class RecordedHere
    {
        internal const string FileName = "recorded-here.txt";
        /// <summary>No file's name can have it.</summary>
        private const char Between = '|';
        /// <summary>Over 100,000 matches.</summary>
        private const long LargestFile = 16_000_000;

        /// <summary>The lines that make sense: a name, or a name and a start. Windows' names have no case.</summary>
        private readonly HashSet<string> _lines = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private RecordedHere() { }

        /// <summary>Why there is a list that can't be read. Null when it could be, or when there is none.</summary>
        internal Exception Problem { get; private set; }

        /// <summary>The line for a new replay. The start tells it from a file of somebody else's that gets its name later.</summary>
        internal static string Line(string name, DateTime startedUtc) => name + Between + startedUtc.Ticks.ToString(CultureInfo.InvariantCulture);

        internal static RecordedHere Read(string folder)
        {
            var list = new RecordedHere();
            try
            {
                // The recorder may want to add to it meanwhile.
                using var file = new FileStream(Path.Combine(folder, FileName), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (file.Length > LargestFile)
                    throw new IOException("the file is too big");
                using var reader = new StreamReader(file);
                string text = reader.ReadToEnd();
                // A last line without its end was cut off, and what is missing could be the start.
                foreach (string line in text.Substring(0, text.LastIndexOf('\n') + 1).Split('\n'))
                    list.Add(line.TrimEnd('\r'));
            }
            catch (Exception e)
            {
                // Half a list is no list.
                list._lines.Clear();
                if (!(e is FileNotFoundException || e is DirectoryNotFoundException))
                    list.Problem = e;
            }
            return list;
        }

        private void Add(string line)
        {
            string[] parts = line.Split(Between);
            // Those from before the starts were in it have only a name.
            if (parts.Length == 1)
                _lines.Add(line);
            else if (parts.Length == 2 && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long start))
                _lines.Add(parts[0] + Between + start.ToString(CultureInfo.InvariantCulture));
        }

        internal bool Has(string name, DateTime startedUtc) =>
            !string.IsNullOrWhiteSpace(name) && name.IndexOf(Between) < 0 && (_lines.Contains(name) || _lines.Contains(Line(name, startedUtc)));
    }
}
