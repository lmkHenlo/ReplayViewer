using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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

        /// <summary>In every made-up match: who joins at 10 seconds, and who leaves at 14.</summary>
        internal const int LateJoiner = 2, Leaver = 3;
        internal const int SegmentTicks = 2 * Ticks.PerSecond;

        private static readonly Dictionary<(int, int), string> Matches = new Dictionary<(int, int), string>();

        /// <summary>Two seconds of a made-up match, from 8 to 10 seconds in, with its opening.</summary>
        internal static SegmentData Segment(int seed, int players) => new SampleMatch(seed, players, 10).Parts().ElementAt(5);

        /// <summary>
        /// The file of a made-up match of one hole, saved the way the recorder does it. The same numbers give the same
        /// file again, so tests change a copy.
        /// </summary>
        internal static string Match(int players, int seconds)
        {
            if (!Matches.TryGetValue((players, seconds), out string path))
            {
                path = TempPath("sbgreplay");
                WriteMatch(path, players, seconds);
                Matches.Add((players, seconds), path);
            }
            return path;
        }

        internal static void WriteMatch(string path, int players, int seconds)
        {
            var match = new SampleMatch(4, players, seconds);
            Write(path, match.Hole, match.Parts(), players, seconds);
        }

        /// <summary>
        /// The file of a hole where a lot goes on: a made-up match with <see cref="SampleThings"/> in it, or without players
        /// only those.
        /// </summary>
        internal static void WriteBusyMatch(string path, int players, int seconds)
        {
            var match = new SampleMatch(4, Math.Max(players, 1), seconds);
            if (players == 0)
                match.Hole.Players.Clear();
            Write(path, match.Hole, WithThings(players == 0 ? Nobody(seconds) : match.Parts()), players, seconds);
        }

        private static IEnumerable<SegmentData> WithThings(IEnumerable<SegmentData> parts)
        {
            var things = new SampleThings(6);
            var sounds = new SampleSounds(7);
            foreach (SegmentData part in parts)
            {
                if (part.End == 0)
                    things.Begin(part);
                else
                    things.Continue(part);
                sounds.Add(part);
                yield return part;
            }
        }

        /// <summary>A hole with nothing in it, in one reused object like <see cref="SampleMatch.Parts"/>.</summary>
        private static IEnumerable<SegmentData> Nobody(int seconds)
        {
            var to = new SegmentData();
            yield return to;
            var state = new HoleState();
            state.Begin(to);
            for (int start = 0; start < Ticks.From(seconds); start += SegmentTicks)
            {
                to.Clear();
                to.Start = start;
                to.End = start + SegmentTicks;
                to.Opening = new SegmentData();
                state.WriteOpening(to.Opening);
                yield return to;
                state.Fold(to);
            }
        }

        private static void Write(string path, HoleInfo hole, IEnumerable<SegmentData> parts, int players, int seconds)
        {
            ReplayInfo info = Info("A made-up match", 1, players);
            info.Seconds = seconds;
            using var writer = new ReplayWriter(new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read), info);
            var bytes = new ByteWriter();
            foreach (SegmentData part in parts)
            {
                bool first = part.End == 0;
                bytes.Clear();
                if (first)
                    hole.Write(bytes);
                SegmentCodec.Pack(part, bytes);
                writer.Append(first ? ChunkType.HoleStart : ChunkType.Segment, 0, bytes.Buffer, bytes.Length);
                if (part.Bursts.Count > 0)
                {
                    bytes.Clear();
                    SegmentCodec.PackBursts(part, bytes);
                    writer.Append(ChunkType.Bursts, 0, bytes.Buffer, bytes.Length);
                }
                if (!part.HasSounds)
                    continue;
                bytes.Clear();
                SegmentCodec.PackSounds(part, bytes);
                writer.Append(ChunkType.Sounds, 0, bytes.Buffer, bytes.Length);
            }
            bytes.Clear();
            bytes.I32(Ticks.From(seconds));
            writer.Append(ChunkType.HoleEnd, 0, bytes.Buffer, bytes.Length);
        }

        internal static void DeleteTemp()
        {
            Matches.Clear();
            if (Directory.Exists(Folder))
                Directory.Delete(Folder, true);
        }
    }
}
