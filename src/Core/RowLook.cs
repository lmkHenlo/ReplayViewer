using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What one row of the replay list says. What it has nothing for is empty.</summary>
    internal sealed class RowLook
    {
        internal const string NotPlayable = "None of its holes are in this version of the game.";
        internal const string NoHoles = "No hole was saved.";
        private const string NoName = "Unknown course";

        /// <summary>The course, or the file's name when it can't be read.</summary>
        internal string Name;
        internal string Under = "", Note = "", Tag = "", Length = "", Result = "";
        internal string Date;
        /// <summary>Why the file can't be read. Null when it can.</summary>
        internal string Problem;
        internal bool CanWatch;
        internal Color ResultColour;
        /// <summary>The first hole that this version of the game has: the picture is of that one. Null when there is none.</summary>
        internal string Hole;

        /// <param name="isInGame">Whether this version of the game has the hole with an id.</param>
        internal static RowLook Of(ReplayEntry entry, DateTime now, string gameVersion, Predicate<string> isInGame)
        {
            ReplayInfo info = entry.Info;
            if (info == null)
                return new RowLook { Name = entry.Name, Problem = entry.Problem ?? ReplayFormatException.CantOpen, Date = RowText.Date(entry.WrittenUtc, now) };
            string hole = FirstOf(info.Holes, isInGame);
            return new RowLook
            {
                Name = string.IsNullOrWhiteSpace(info.Course) ? NoName : info.Course,
                Under = RowText.Holes(info),
                Note = info.Note ?? "",
                Tag = hole != null ? RowText.Tag(info, gameVersion) : info.Holes.Count > 0 ? NotPlayable : NoHoles,
                Date = RowText.Date(info.StartedUtc, now),
                Length = RowText.Length(info.Seconds),
                Result = info.Result ?? "",
                ResultColour = info.Partial || hole == null ? ListLook.Grey : ListLook.Green,
                CanWatch = hole != null,
                Hole = hole,
            };
        }

        private static string FirstOf(List<HoleSummary> holes, Predicate<string> isInGame)
        {
            foreach (HoleSummary hole in holes)
                if (!string.IsNullOrEmpty(hole.Guid) && isInGame(hole.Guid))
                    return hole.Guid;
            return null;
        }

        /// <summary>What the mod asks before it deletes a replay: what it is, on a line of its own.</summary>
        internal string Deleting => Problem != null ? Name : Name + ", " + Date;

        /// <summary>What it says under the list's title.</summary>
        /// <param name="keep">How many replays are kept; 0 keeps all.</param>
        internal static string Kept(int keep) =>
            keep <= 0 ? "All replays are kept." : (keep == 1 ? "Only the newest is kept." : $"Newest {keep} are kept.") + " Pinned replays stay until you delete them.";
    }
}
