namespace ReplayViewer
{
    /// <summary>
    /// What a <see cref="ScreenSample"/>'s slot means: what covered or showed on the recording player's screen. The numbers
    /// are in the files: never change or reuse one. A switch is 0 or 1, and what belongs together has the same time.
    /// </summary>
    internal static class ScreenSlots
    {
        /// <summary>The camera flash: on, its brightness, and the shaken copy of the picture with how far it is off.</summary>
        internal const byte FlashOn = 0, FlashBright = 1, FlashDuplicate = 2, FlashOffset = 3;
        /// <summary>The tint while a smoke bomb hides you.</summary>
        internal const byte StealthOn = 4, StealthBlend = 5;
        /// <summary>The flash of an explosion, and where on the screen it is.</summary>
        internal const byte ImpactOn = 6, ImpactX = 7, ImpactY = 8;
        /// <summary>The look of an old television, while you watch someone else.</summary>
        internal const byte CrtOn = 9;
        /// <summary>The team whose colours the flash of an explosion has, by the game's number.</summary>
        internal const byte ImpactTeam = 10;

        /// <summary>The crosshair, by the game's number; the railgun's charge from 0 to 1, in steps of 1/256; whether a fireball charges.</summary>
        internal const byte Crosshair = 11, RailgunCharge = 12, FireballCharging = 13;

        /// <summary>
        /// The swing meter: whether it is there, what the swing does (see <see cref="ReplayViewer.MeterState"/>), how far it is
        /// filled, from 0 to over 1 in steps of 1/1024, and the percentage it says.
        /// </summary>
        internal const byte MeterOpen = 14, MeterPhase = 15, MeterPower = 16, MeterPercent = 17;
        /// <summary>
        /// The flag beside the meter: whether it is there, how far the hole is to the side, in degrees to a quarter, and the
        /// power that reaches it, in steps of 1/512.
        /// </summary>
        internal const byte FlagShown = 18, FlagYaw = 19, FlagPower = 20;
        /// <summary>How many marks of the ground the meter has. They are in the slots from <see cref="Marks"/> on.</summary>
        internal const byte MarkCount = 21;

        /// <summary>
        /// The item slots: their mode by the game's number, which one is selected or -1, the swing's angle in whole degrees, and
        /// whether that shows beside the slots.
        /// </summary>
        internal const byte HotbarMode = 22, Selected = 23, Angle = 24, AngleShown = 25;
        /// <summary>The entity of the player you watched, or 0 for yourself.</summary>
        internal const byte Watched = 26;

        /// <summary>
        /// The line of the shot being aimed: whether it is there, where it starts, in metres to 1/128, and its way, in degrees to
        /// a quarter: around, from north clockwise, and up.
        /// </summary>
        internal const byte PreviewShown = 27, PreviewX = 28, PreviewY = 29, PreviewZ = 30, PreviewYaw = 31, PreviewPitch = 32;

        /// <summary>The countdown to the end of the hole: see <see cref="EndCountdown"/>, and the seconds it says.</summary>
        internal const byte Countdown = 33, CountdownTime = 34;

        /// <summary>
        /// Whether the meter's marks of the ground are saved whenever they change. Replays from before this have no such slot: in
        /// a fast game most of their marks are missing, and others stay for too long.
        /// </summary>
        internal const byte MarksAreSaved = 35;

        /// <summary>The first of the slots at the bottom of the screen, and of the small ones above them in a cart: see <see cref="ItemSlot"/>.</summary>
        internal const byte Hotkeys = 40, SmallHotkeys = 48;
        internal const int MostHotkeys = 8, MostSmallHotkeys = 4;

        /// <summary>
        /// The meter's marks of the ground, three slots for each: its kind (see <see cref="GroundMark"/>), and where it starts
        /// and ends, in steps of 1/512 of the meter.
        /// </summary>
        internal const byte Marks = 64;
        /// <summary>The game could have 300, one for each step it tries. A hole has a handful in one direction.</summary>
        internal const int MostMarks = 24;

        internal const int Count = Marks + 3 * MostMarks;

        /// <summary>Whether a slot's value goes smoothly from one sample to the next. All others change at once.</summary>
        internal static bool IsSmooth(byte slot)
        {
            switch (slot)
            {
                case FlashBright:
                case FlashDuplicate:
                case FlashOffset:
                case StealthBlend:
                case RailgunCharge:
                case MeterPower:
                case FlagYaw:
                case FlagPower:
                case PreviewX:
                case PreviewY:
                case PreviewZ:
                case PreviewYaw:
                case PreviewPitch:
                    return true;
                default:
                    // An explosion is where it is: a new one is somewhere else at once.
                    return false;
            }
        }
    }
}
