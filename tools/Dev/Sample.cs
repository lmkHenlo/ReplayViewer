using System;
using System.IO;

namespace ReplayViewer.Dev
{
    /// <summary>Things the tests make to work on.</summary>
    internal static class Sample
    {
        private static readonly string Folder = Path.Combine(Path.GetTempPath(), "replayviewer-test-" + Guid.NewGuid().ToString("N"));

        /// <summary>A new file name in this run's temp folder.</summary>
        internal static string TempPath(string extension)
        {
            Directory.CreateDirectory(Folder);
            return Path.Combine(Folder, Guid.NewGuid().ToString("N") + "." + extension);
        }

        /// <summary>
        /// A finished replay: for each hole a start block, the segments and an end block, holding
        /// <see cref="Block"/>. Players are numbered, or all carry <paramref name="name"/>.
        /// </summary>
        internal static string File(string note = "", int holes = 1, int segments = 2, int players = 2, string name = null)
        {
            ReplayInfo info = Info(note, holes, players, name);
            string path = TempPath("sbgreplay");
            using var writer = new ReplayWriter(new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read), info);
            for (int hole = 0; hole < holes; hole++)
            {
                Append(writer, ChunkType.HoleStart, hole, 0);
                for (int i = 1; i <= segments; i++)
                    Append(writer, ChunkType.Segment, hole, i);
                Append(writer, ChunkType.HoleEnd, hole, segments + 1);
            }
            return path;
        }

        /// <summary>What block <paramref name="index"/> of a hole holds: repetitive enough to pack.</summary>
        internal static byte[] Block(int hole, int index)
        {
            var data = new byte[200 + index * 10];
            for (int i = 0; i < data.Length; i++)
                data[i] = (byte)(hole * 31 + index * 7 + i % 16);
            return data;
        }

        internal static ReplayInfo Info(string note = "", int holes = 1, int players = 2, string name = null)
        {
            var info = new ReplayInfo
            {
                GameVersion = "1.5.1-868", ModVersion = "0.1.0", Course = "Forest", Mode = "Stroke play", Result = "2nd of 2",
                Note = note, StartedUtc = new DateTime(2026, 12, 21, 19, 39, 5, DateTimeKind.Utc),
                Seconds = 754, PlayerCount = players, CourseHoles = 9, Pinned = true, Partial = true, WasHost = true,
                PartialReason = "Joined during hole 1",
            };
            for (int i = 0; i < holes; i++)
                info.Holes.Add(new HoleSummary { Guid = "0123456789abcdef0123456789abcde" + i % 10, Name = name ?? "Hole " + (i + 1), Number = i + 1, Par = 3 + i % 3, Seconds = 60 + i });
            for (int i = 0; i < players; i++)
                info.Players.Add(name ?? "Player " + (i + 1));
            return info;
        }

        private static void Append(ReplayWriter writer, ChunkType type, int hole, int index)
        {
            byte[] data = Block(hole, index);
            writer.Append(type, hole, data, data.Length);
        }

        internal static void DeleteTemp()
        {
            if (Directory.Exists(Folder))
                Directory.Delete(Folder, true);
        }
    }
}
