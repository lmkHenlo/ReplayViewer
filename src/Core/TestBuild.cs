using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ReplayViewer
{
    /// <summary>A build made to try something out has a label, so that its log and its reports tell which one it was.</summary>
    internal static class TestBuild
    {
        /// <summary>What build.sh writes the label under.</summary>
        internal const string Key = "TestBuild";

        /// <summary>Null for any other build.</summary>
        internal static string Label(IEnumerable<AssemblyMetadataAttribute> notes) => notes.FirstOrDefault(note => note.Key == Key)?.Value;

        /// <summary>The version, with the label if there is one.</summary>
        internal static string Name(string version, string label) => string.IsNullOrEmpty(label) ? version : $"{version}, test build {label}";
    }
}
