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
        private const string WaterCamera = "event:/Ambience/Water Camera", Items = "event:/SFX/Item/", Charging = "event:/SFX/Player/Swing Charge Loop";
        internal const string UnderWater = "event:/Ambience/Underwater";
        private const string Announcer = "event:/SFX/Announcer/", Music = "event:/Music/";
        private const string Homing = "event:/SFX/Projectile/Homing Incoming";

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

        /// <summary>
        /// Whether only the player who recorded it heard a sound because of where they were or what they held: a bullet close to
        /// the ear, their camera going under water, aiming, charging a swing. In a replay it belongs to their own view.
        /// </summary>
        internal static bool IsOnlyOwn(string name, bool hasPlace) =>
            name.IndexOf("whizz", StringComparison.OrdinalIgnoreCase) >= 0 || Begins(name, WaterCamera) || name == UnderWater || name == Homing || !hasPlace && (Begins(name, Items) || name == Charging);

        /// <summary>
        /// Whose volume a sound has. It is as in the game, but for the second voice that counts down, which has the volume of the
        /// effects there.
        /// </summary>
        internal static SoundGroup GroupOf(string name) =>
            Begins(name, Announcer) ? SoundGroup.Announcer : Begins(name, Music) ? SoundGroup.Music : Begins(name, Ambience) && !Begins(name, WaterCamera) && name != UnderWater ? SoundGroup.Ambience : SoundGroup.Effects;

        /// <summary>Whether the game works out by itself how a sound reaches the camera, and tells it with settings. Its place means nothing then.</summary>
        internal static bool IsPlacedByGame(string name) => name == Homing;

        private static bool Begins(string name, string with) => name.StartsWith(with, StringComparison.Ordinal);
    }
}
