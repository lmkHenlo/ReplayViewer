namespace ReplayViewer
{
    /// <summary>
    /// What a <see cref="ScreenSample"/>'s slot means: the effects over the recording player's screen. The numbers are in
    /// the files: never change or reuse one.
    /// </summary>
    internal static class ScreenSlots
    {
        /// <summary>The camera flash: on, its brightness, and the shaken copy of the picture with how far it is off.</summary>
        internal const byte FlashOn = 0, FlashBright = 1, FlashDuplicate = 2, FlashOffset = 3;
        /// <summary>The tint while a smoke bomb hides you.</summary>
        internal const byte StealthOn = 4, StealthBlend = 5;
        /// <summary>The flash of an explosion, and where on the screen it is.</summary>
        internal const byte ImpactOn = 6, ImpactX = 7, ImpactY = 8;
        /// <summary>The look of an old television.</summary>
        internal const byte CrtOn = 9;

        internal const int Count = 10;
    }
}
