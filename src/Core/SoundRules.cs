using System;

namespace ReplayViewer
{
    /// <summary>Which of the game's sounds are recorded, by the names that the sound engine has for them.</summary>
    internal static class SoundRules
    {
        /// <summary>Everything for talking to each other. It is never recorded, not even that somebody talked.</summary>
        private const string Voice = "event:/Voice Chat";
        private const string Menus = "event:/SFX/UI/", Whistle = "event:/SFX/UI/Game Match UI/Start Whistle";
        private const string MenuAnnouncer = "event:/SFX/Announcer/Main Menu/", MenuMusic = "event:/Music/Main Menu Music", MenuMuffling = "snapshot:/menu", Water = "snapshot:/underwater";
        private const string Ambience = "event:/Ambience/", Panning = "Panning";

        /// <summary>Whether a sound belongs to a menu or to talking, and not to the match.</summary>
        internal static bool IsLeftOut(string name) =>
            Begins(name, Voice) || name == MenuMusic || name == MenuMuffling || Begins(name, MenuAnnouncer) || Begins(name, Menus) && name != Whistle;

        /// <summary>The muffling under water. The pause menu uses the same one.</summary>
        internal static bool IsWater(string name) => name == Water;

        /// <summary>
        /// Whether a setting only says which way the camera is turned. The game sets it anew every frame, and a replay works
        /// it out for its own camera.
        /// </summary>
        internal static bool IsOfCamera(string name, string setting) => setting == Panning && Begins(name, Ambience);

        private static bool Begins(string name, string with) => name.StartsWith(with, StringComparison.Ordinal);
    }
}
