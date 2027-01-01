using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>The sizes of the replay file's parts, and the most anything in one may be.</summary>
    internal static class ReplayLimits
    {
        /// <summary>The first bytes of every replay.</summary>
        internal const string Magic = "SBGRPLAY";
        internal const ushort Version = 1;

        /// <summary>Magic, version, flags, slot size.</summary>
        internal const int HeaderSize = 16;
        internal const int SlotSize = 16384;
        /// <summary>Sequence, length, CRC32.</summary>
        internal const int SlotHeaderSize = 12;
        /// <summary>The header and both description slots; blocks follow.</summary>
        internal const int FrontSize = HeaderSize + 2 * SlotSize;
        /// <summary>Type, packed, hole, raw length, stored length, CRC32.</summary>
        internal const int ChunkHeaderSize = 16;
        /// <summary>Where a block header's CRC32 is; it covers the header up to there and the stored bytes.</summary>
        internal const int ChunkCrcAt = 12;

        /// <summary>A block, unpacked or as stored.</summary>
        internal const int MaxChunk = 16 << 20;
        /// <summary>
        /// Blocks in one file. A match never comes near it (it is days of play); it keeps the index of a file of empty
        /// blocks small.
        /// </summary>
        internal const int MaxChunks = 200000;
        internal const int MaxHoles = 255;
        /// <summary>Far more people than a match ever meets.</summary>
        internal const int MaxPlayers = 1000;
        /// <summary>
        /// A day in one hole, in ticks: many times what its memory has room for. No time in a file is later, so that there is room
        /// to count on from any of them.
        /// </summary>
        internal const int MaxTicks = 24 * 60 * 60 * Ticks.PerSecond;
        /// <summary>
        /// Everything that is ever in a hole. A real one of 25 players has up to 1,500 things, and a long one of 64 some ten
        /// thousands.
        /// </summary>
        internal const int MaxThings = 100_000;
        /// <summary>Of those, balls. Everybody has one at a time.</summary>
        internal const int MaxBalls = 4 * MaxPlayers;
        /// <summary>Characters in a note, a result or the reason a replay is partial.</summary>
        internal const int MaxNote = 280;
        /// <summary>Characters in a name and the other short texts.</summary>
        internal const int MaxName = 64;
    }

    /// <summary>One hole, as the list shows it.</summary>
    internal struct HoleSummary
    {
        internal string Guid, Name;
        internal int Number, Par, Seconds;
    }

    /// <summary>The short description at the front of a replay: all the list needs.</summary>
    internal sealed class ReplayInfo
    {
        internal string GameVersion = "", ModVersion = "", Course = "", Mode = "", Result = "", Note = "", PartialReason = "";
        internal DateTime StartedUtc = new DateTime(0, DateTimeKind.Utc);
        internal int Seconds, PlayerCount, CourseHoles;
        internal List<HoleSummary> Holes = new List<HoleSummary>();
        internal List<string> Players = new List<string>();
        internal bool Pinned, Partial, WasHost;

        private const byte PinnedFlag = 1, PartialFlag = 2, HostFlag = 4;
        // How a hole id is stored. Most are 32 hex digits, which fit in 16 bytes.
        private const byte IdAsText = 0, IdLowerHex = 1, IdUpperHex = 2;
        private const string LowerHex = "0123456789abcdef", UpperHex = "0123456789ABCDEF";

        /// <summary>Packs the description, hole and player names cut to <paramref name="maxName"/> characters.</summary>
        internal void Write(ByteWriter w, int maxName)
        {
            w.U8((byte)((Pinned ? PinnedFlag : 0) | (Partial ? PartialFlag : 0) | (WasHost ? HostFlag : 0)));
            w.I64(StartedUtc.Kind == DateTimeKind.Local ? StartedUtc.ToUniversalTime().Ticks : StartedUtc.Ticks);
            Number(w, Seconds);
            Number(w, PlayerCount);
            Number(w, CourseHoles);
            w.Text(GameVersion, ReplayLimits.MaxName);
            w.Text(ModVersion, ReplayLimits.MaxName);
            w.Text(Course, ReplayLimits.MaxName);
            w.Text(Mode, ReplayLimits.MaxName);
            w.Text(Result, ReplayLimits.MaxNote);
            w.Text(PartialReason, ReplayLimits.MaxNote);
            w.Text(Note, ReplayLimits.MaxNote);

            int holes = Math.Min(Holes?.Count ?? 0, ReplayLimits.MaxHoles);
            w.VarU((ulong)holes);
            for (int i = 0; i < holes; i++)
            {
                HoleSummary hole = Holes[i];
                WriteId(w, hole.Guid);
                w.Text(hole.Name, maxName);
                Number(w, hole.Number);
                Number(w, hole.Par);
                Number(w, hole.Seconds);
            }

            int players = Math.Min(Players?.Count ?? 0, ReplayLimits.MaxPlayers);
            w.VarU((ulong)players);
            for (int i = 0; i < players; i++)
                w.Text(Players[i], maxName);
        }

        /// <summary>Unpacks a description; it must use up the reader exactly.</summary>
        internal static ReplayInfo Read(ByteReader r)
        {
            var info = new ReplayInfo();
            byte flags = r.U8();
            info.Pinned = (flags & PinnedFlag) != 0;
            info.Partial = (flags & PartialFlag) != 0;
            info.WasHost = (flags & HostFlag) != 0;
            long ticks = r.I64();
            if (ticks < 0 || ticks > DateTime.MaxValue.Ticks)
                throw new ReplayFormatException();
            info.StartedUtc = new DateTime(ticks, DateTimeKind.Utc);
            info.Seconds = r.Count(int.MaxValue);
            info.PlayerCount = r.Count(int.MaxValue);
            info.CourseHoles = r.Count(int.MaxValue);
            info.GameVersion = r.Text(ReplayLimits.MaxName);
            info.ModVersion = r.Text(ReplayLimits.MaxName);
            info.Course = r.Text(ReplayLimits.MaxName);
            info.Mode = r.Text(ReplayLimits.MaxName);
            info.Result = r.Text(ReplayLimits.MaxNote);
            info.PartialReason = r.Text(ReplayLimits.MaxNote);
            info.Note = r.Text(ReplayLimits.MaxNote);

            for (int i = r.Count(ReplayLimits.MaxHoles); i > 0; i--)
                info.Holes.Add(new HoleSummary
                {
                    Guid = ReadId(r),
                    Name = r.Text(ReplayLimits.MaxName),
                    Number = r.Count(int.MaxValue),
                    Par = r.Count(int.MaxValue),
                    Seconds = r.Count(int.MaxValue),
                });

            for (int i = r.Count(ReplayLimits.MaxPlayers); i > 0; i--)
                info.Players.Add(r.Text(ReplayLimits.MaxName));

            if (r.Left != 0)
                throw new ReplayFormatException();
            return info;
        }

        private static void Number(ByteWriter w, int value) => w.VarU((ulong)Math.Max(value, 0));

        private static void WriteId(ByteWriter w, string id)
        {
            byte form = IsHexId(id, LowerHex) ? IdLowerHex : IsHexId(id, UpperHex) ? IdUpperHex : IdAsText;
            w.U8(form);
            if (form == IdAsText)
            {
                w.Text(id, ReplayLimits.MaxName);
                return;
            }
            string digits = form == IdLowerHex ? LowerHex : UpperHex;
            for (int i = 0; i < 32; i += 2)
                w.U8((byte)(digits.IndexOf(id[i]) << 4 | digits.IndexOf(id[i + 1])));
        }

        private static string ReadId(ByteReader r)
        {
            byte form = r.U8();
            if (form == IdAsText)
                return r.Text(ReplayLimits.MaxName);
            if (form != IdLowerHex && form != IdUpperHex)
                throw new ReplayFormatException();
            string digits = form == IdLowerHex ? LowerHex : UpperHex;
            var id = new char[32];
            for (int i = 0; i < 32; i += 2)
            {
                byte b = r.U8();
                id[i] = digits[b >> 4];
                id[i + 1] = digits[b & 15];
            }
            return new string(id);
        }

        private static bool IsHexId(string id, string digits)
        {
            if (id == null || id.Length != 32)
                return false;
            foreach (char c in id)
                if (digits.IndexOf(c) < 0)
                    return false;
            return true;
        }
    }
}
