using System;

namespace ReplayViewer
{
    /// <summary>A replay file, or part of one, can't be used. The message is a sentence fit to show the player.</summary>
    internal sealed class ReplayFormatException : Exception
    {
        internal const string Damaged = "This file is damaged.";
        internal const string NotAReplay = "This isn't a replay file.";
        internal const string Newer = "This replay was made by a newer version of the mod.";
        internal const string InUse = "This file is in use by another program.";
        internal const string CantOpen = "This file can't be opened.";
        internal const string NoRoom = "This note doesn't fit in the file.";
        internal const string HoleDamaged = "This hole is damaged.";
        internal const string HoleTooBig = "This hole is too big to open.";
        internal const string Gone = "This file is no longer there.";

        internal ReplayFormatException(string message = Damaged, Exception inner = null) : base(message, inner) { }
    }
}
