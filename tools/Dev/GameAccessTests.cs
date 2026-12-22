using System;
using System.Collections.Generic;
using BepInEx.Logging;

namespace ReplayViewer.Dev
{
    /// <summary>Lookups by name: found through base types and overloads, null when missing.</summary>
    internal static partial class Tests
    {
        private class Base
        {
#pragma warning disable CS0169
            private int _hidden;
#pragma warning restore CS0169
        }

        private sealed class Target : Base
        {
            private void Twice() { }
            private void Twice(int n) { }
#pragma warning disable CS0649
            private static int _shared;
            private int _own;
#pragma warning restore CS0649
            private int Size => _own + _shared;
        }

        private static void GameAccessTests()
        {
            NeedsAreChecked();

            string name = typeof(Target).FullName;
            Check(GameAccess.Field(name, "_hidden")?.Name == "_hidden", "a private field of a base type is found");
            Check(GameAccess.Method(name, "Twice")?.Name == "Twice", "an overloaded method is found, not thrown over");
            Check(ReferenceEquals(GameAccess.Method(name, "Twice"), GameAccess.Method(name, "Twice")), "lookups are kept");
            Check(GameAccess.Field(name, "gone") == null && GameAccess.Method(name, "Gone") == null, "a missing member gives null");
            Check(GameAccess.Field("NoSuchType", "x") == null && GameAccess.Method("NoSuchType", "X") == null, "a missing type gives null");
        }

        /// <summary>Each missing member turns off its own feature only, and the log names both.</summary>
        private static void NeedsAreChecked()
        {
            string name = typeof(Target).FullName;
            var lines = new List<string>();
            Plugin.Log = new ManualLogSource("test");
            Plugin.Log.LogEvent += (_, e) => lines.Add(e.Data.ToString());
            try
            {
                GameAccess.Init(new[]
                {
                    new GameAccess.Need(name, "Size", GameAccess.Kind.Property, "sizes"),
                    new GameAccess.Need(name, "_shared", GameAccess.Kind.StaticField, "sharing"),
                    new GameAccess.Need(name, "_own", GameAccess.Kind.Field, "owning"),
                    new GameAccess.Need(name, null, GameAccess.Kind.Type, "types"),
                });
                Check(GameAccess.Works("sizes") && GameAccess.Works("sharing") && GameAccess.Works("owning") && GameAccess.Works("types"), "present members of each kind are found");
                Check(lines.Count == 0, "and nothing is logged");

                GameAccess.Init(new[]
                {
                    new GameAccess.Need(name, "Gone", GameAccess.Kind.Property, "the gone thing"),
                    new GameAccess.Need(name, "_own", GameAccess.Kind.StaticField, "static only"),
                    new GameAccess.Need(name, "Size", GameAccess.Kind.Property, "sizes"),
                });
                Check(!GameAccess.Works("the gone thing"), "a missing member turns off its feature");
                Check(!GameAccess.Works("static only"), "an instance field is not a static one");
                Check(GameAccess.Works("sizes"), "other features stay on");
                Check(lines.Count == 2 && lines[0].Contains(name + ".Gone") && lines[0].Contains("the gone thing"), "the log names the member and the feature");
            }
            finally
            {
                GameAccess.Init(Array.Empty<GameAccess.Need>());
                Plugin.Log = null;
            }
        }
    }
}
