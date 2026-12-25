namespace ReplayViewer
{
    /// <summary>
    /// Names a part inside a thing by the names on the way to it, such as "Pivot/Blades", and gives it the number it has in
    /// the files: never change how that is worked out.
    /// </summary>
    internal static class NodePath
    {
        private const string Copy = "(Clone)", Pooled = "(pooled)";
        /// <summary>0 is the whole thing; 1 and 2 are the player's spine and bones.</summary>
        private const uint Reserved = 3;

        /// <summary>The number of a path. 0 for the empty one, which is the whole thing.</summary>
        internal static uint Hash(string path)
        {
            if (string.IsNullOrEmpty(path))
                return 0;
            // FNV-1a over the characters.
            uint hash = 2166136261;
            foreach (char c in path)
                hash = unchecked((hash ^ c) * 16777619);
            return Unreserved(hash);
        }

        /// <summary>Moves the few numbers that mean something else out of the way.</summary>
        internal static uint Unreserved(uint hash) => hash < Reserved ? hash + Reserved : hash;

        /// <summary>
        /// Whether an effect hangs there for a while and goes back to the game's pool. Those that are built into a thing have
        /// plain names. The pool names its own, and what is copied from one of those is called a copy as well.
        /// </summary>
        internal static bool IsPooled(string name) =>
            name != null && (name.EndsWith(Pooled, System.StringComparison.Ordinal) || name.EndsWith(Copy, System.StringComparison.Ordinal));

        /// <summary>
        /// Whether it is what the game draws in place of the part above it, while its player is hidden by smoke or outlined for
        /// their team (PlayerCosmeticsSwitcher). An item taken in hand by then has these, and no model does: a double gets its
        /// own.
        /// </summary>
        internal static bool IsSmokeCopy(string name) => name == "Stealth renderer" || name == "Outline renderer";

        /// <summary>A name without the "(Clone)" that Unity adds to a copy.</summary>
        internal static string Plain(string name)
        {
            name ??= "";
            while (name.EndsWith(Copy, System.StringComparison.Ordinal))
                name = name.Substring(0, name.Length - Copy.Length);
            return name;
        }

        /// <summary>The path of a part one further down.</summary>
        /// <param name="number">How many of the same name come before it there.</param>
        internal static string Below(string path, string name, int number)
        {
            if (number > 0)
                name += "#" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return path == "" ? name : path + "/" + name;
        }
    }
}
