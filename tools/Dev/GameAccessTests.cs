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
        }

        private static void GameAccessTests()
        {
            string name = typeof(Target).FullName;
            Check(GameAccess.Field(name, "_hidden")?.Name == "_hidden", "a private field of a base type is found");
            Check(GameAccess.Method(name, "Twice")?.Name == "Twice", "an overloaded method is found, not thrown over");
            Check(ReferenceEquals(GameAccess.Method(name, "Twice"), GameAccess.Method(name, "Twice")), "lookups are kept");
            Check(GameAccess.Field(name, "gone") == null && GameAccess.Method(name, "Gone") == null, "a missing member gives null");
            Check(GameAccess.Field("NoSuchType", "x") == null && GameAccess.Method("NoSuchType", "X") == null, "a missing type gives null");
        }
    }
}
