using System;
using System.IO;

namespace ReplayViewer.Dev
{
    /// <summary>Things the tests make to work on.</summary>
    internal static class Sample
    {
        private static readonly string Folder = Path.Combine(Path.GetTempPath(), "replayviewer-test-" + Guid.NewGuid().ToString("N"));

        /// <summary>A new file name in this run's temp folder.</summary>
        internal static string TempPath(string extension)
        {
            Directory.CreateDirectory(Folder);
            return Path.Combine(Folder, Guid.NewGuid().ToString("N") + "." + extension);
        }

        internal static void DeleteTemp()
        {
            if (Directory.Exists(Folder))
                Directory.Delete(Folder, true);
        }
    }
}
