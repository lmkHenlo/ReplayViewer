using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ReplayViewer.Dev
{
    /// <summary>The version stands in four files, and every setting has to be in the README.</summary>
    internal static class ReleaseCheck
    {
        /// <param name="root">The folder of the mod's source.</param>
        internal static bool Run(string root, TextWriter output)
        {
            string Text(string file) => File.ReadAllText(Path.Combine(root, file));
            string readme = Text("README.md"), forPlayers = Text("thunderstore/README.md"), changelog = Text("CHANGELOG.md"), newest = changelog.Split('\n').First(line => line.StartsWith("## ", StringComparison.Ordinal)), settings = Text("src/Integration/Settings.cs");
            bool isGood = true;
            void Needs(bool holds, string problem)
            {
                if (holds)
                    return;
                isGood = false;
                output.WriteLine(problem);
            }
            Needs(Text("thunderstore/manifest.json").Contains($"\"version_number\": \"{Plugin.Version}\""), $"thunderstore/manifest.json isn't about version {Plugin.Version}.");
            Needs(newest.StartsWith($"## [{Plugin.Release}] - ", StringComparison.Ordinal), $"CHANGELOG.md begins with \"{newest.Trim()}\" and not with {Plugin.Release}.");
            Needs(readme.Contains($"ReplayViewer-{Plugin.Release}.zip") && readme.Contains(Plugin.Release + ", made for"), $"README.md isn't about {Plugin.Release}.");
            Needs(readme.Contains($"/blob/v{Plugin.Release}/LICENSE)"), $"The license that README.md links isn't that of {Plugin.Release}.");
            Match game = Regex.Match(readme, Regex.Escape(Plugin.Release) + @", made for game version [\w.\-]*\w");
            Needs(game.Success && forPlayers.Contains($"Version {game.Value}.") && forPlayers.Contains($"/blob/v{Plugin.Release}/README.md)"), $"thunderstore/README.md isn't about {Plugin.Release}, or about another version of the game than README.md.");
            Needs(!forPlayers.Contains("](#"), "thunderstore/README.md has a link to a part of itself, which does nothing on Thunderstore.");
            foreach (Match version in Regex.Matches(changelog, @"(?m)^## \[([^\]]+)\]"))
                Needs(changelog.Contains($"\n[{version.Groups[1]}]: https://github.com/lmkHenlo/ReplayViewer/releases/tag/v{version.Groups[1]}\n"), $"CHANGELOG.md has no link for {version.Groups[1]}.");
            // Those of the keys are in the options, each with what it does.
            MatchCollection names = Regex.Matches(settings, "cfg\\.Bind\\(\"\\w+\", \"(\\w+)\"");
            Needs(names.Count > 30, "No settings were found in Settings.cs.");
            foreach (Match name in names)
                Needs(readme.Contains($"`{name.Groups[1]}`"), $"README.md says nothing about the setting {name.Groups[1]}.");
            if (isGood)
                output.WriteLine($"Version {Plugin.Release} in all files, and {names.Count} settings in the README");
            return isGood;
        }
    }
}
