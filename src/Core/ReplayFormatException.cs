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
        internal const string StillSaved = "This replay is still being saved.";
        internal const string Replaced = "Another file has taken the place of this one.";
        internal const string Readable = "This replay can be read now. Open the list again to see it.";
        internal const string Watched = "You are watching this replay.";
        internal const string Protected = "This file is write-protected.";
        internal const string CantChange = "This file can't be changed.";
        internal const string CantDelete = "This file can't be deleted.";
        internal const string NoFolder = "The folder with the replays can't be opened.";

        internal ReplayFormatException(string message = Damaged, Exception inner = null) : base(message, inner) { }
    }
}
