using System;
using System.Globalization;

namespace ReplayViewer
{
    /// <summary>
    /// The keys that say in a file what a thing is. A spawned thing's is its prefab's name and number, as some names exist
    /// twice: "Golf Cart#f7fa6e50". A level object's is "n:", its number in the level and its name. One that a spawner of
    /// the level made without a network number is "s:", how many were made before it and its name. A held item's is "R:" or
    /// "L:" and its type. A thrown item's is its type alone, and the tee that flies off is one of them. An effect's is the
    /// game's name for it, and one that a player wears for holing out is "celebration:" and the key of the cosmetic.
    /// </summary>
    internal static class ThingKey
    {
        internal const string Ice = "ice", Extras = "extras", HitTee = "HitTee", Cloud = "Cloud", Spirit = "Spirit";
        private const string LevelMark = "n:", MadeMark = "s:", Right = "R:", Left = "L:", CelebrationMark = "celebration:";
        private const int AssetDigits = 8;

        internal static string Spawned(string name, uint asset) => NodePath.Plain(name) + "#" + asset.ToString("x8", CultureInfo.InvariantCulture);

        /// <summary>
        /// Only the lower half of the scene id is used: the game draws it in the same order each time a hole loads. The
        /// upper half depends on where the game's manager is, which can differ offline.
        /// </summary>
        internal static string Level(string name, ulong sceneId) => Numbered(LevelMark, unchecked((uint)sceneId), name);

        internal static string Made(string name, int number) => Numbered(MadeMark, (uint)number, name);

        internal static string Held(bool right, string type) => (right ? Right : Left) + type;

        internal static string Celebration(string cosmetic) => CelebrationMark + cosmetic;

        internal static bool ReadCelebration(string key, out string cosmetic)
        {
            cosmetic = Starts(key, CelebrationMark) ? key.Substring(CelebrationMark.Length) : "";
            return cosmetic != "";
        }

        internal static bool ReadSpawned(string key, out string name, out uint asset)
        {
            name = "";
            asset = 0;
            int at = (key ?? "").Length - AssetDigits - 1;
            if (at < 1 || key[at] != '#' || !uint.TryParse(key.Substring(at + 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out asset))
                return false;
            name = key.Substring(0, at);
            return true;
        }

        internal static bool ReadLevel(string key, out uint number, out string name) => ReadNumbered(LevelMark, key, out number, out name);

        internal static bool ReadMade(string key, out uint number, out string name) => ReadNumbered(MadeMark, key, out number, out name);

        internal static bool ReadHeld(string key, out bool right, out string type)
        {
            right = Starts(key, Right);
            type = right || Starts(key, Left) ? key.Substring(Right.Length) : "";
            return type != "";
        }

        /// <summary>What to call the thing, for whichever kind of key.</summary>
        internal static string NameOf(string key)
        {
            if (ReadLevel(key, out _, out string name) || ReadMade(key, out _, out name) || ReadHeld(key, out _, out name) || ReadSpawned(key, out name, out _))
                return name;
            return Starts(key, CelebrationMark) ? CelebrationMark.TrimEnd(':') : key ?? "";
        }

        private static string Numbered(string mark, uint number, string name) =>
            mark + number.ToString(CultureInfo.InvariantCulture) + " " + NodePath.Plain(name);

        private static bool ReadNumbered(string mark, string key, out uint number, out string name)
        {
            number = 0;
            name = "";
            int space = Starts(key, mark) ? key.IndexOf(' ') : -1;
            if (space < 0 || !uint.TryParse(key.Substring(mark.Length, space - mark.Length), NumberStyles.None, CultureInfo.InvariantCulture, out number))
                return false;
            name = key.Substring(space + 1);
            return true;
        }

        private static bool Starts(string key, string mark) => key != null && key.StartsWith(mark, StringComparison.Ordinal);
    }
}
