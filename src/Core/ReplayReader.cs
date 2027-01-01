using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace ReplayViewer
{
    /// <summary>Where a block is and what its header says.</summary>
    internal struct ChunkRef
    {
        internal ChunkType Type;
        internal int Hole;
        /// <summary>Where the block's header starts in the file.</summary>
        internal long Offset;
        internal int Stored, Raw;
        internal uint Crc;
    }

    /// <summary>One hole's blocks, in the order they were written.</summary>
    internal sealed class HoleIndex
    {
        internal int Hole;
        internal List<ChunkRef> Chunks = new List<ChunkRef>();
    }

    /// <summary>
    /// Reads a replay, which may be damaged, cut off, still being written or made to cause harm. Every size and value
    /// is checked before use, and whatever is wrong is a <see cref="ReplayFormatException"/>.
    /// </summary>
    internal sealed class ReplayReader : IDisposable
    {
        /// <summary>The largest array any reader has asked for because a file said so. For the tests.</summary>
        internal static int LargestArrayAsked;

        private readonly FileStream _file;

        internal readonly ReplayInfo Info;
        /// <summary>There was a newer description that is damaged: a pin or a note can be missing from this one.</summary>
        internal bool IsDoubtful { get; private set; }

        private ReplayReader(FileStream file, ReplayInfo info)
        {
            _file = file;
            Info = info;
        }

        /// <summary>Opens a replay and reads its description; the blocks are left where they are.</summary>
        internal static ReplayReader Open(string path)
        {
            FileStream file = OpenFile(path, FileAccess.Read);
            try
            {
                return new ReplayReader(file, InfoOf(file, out bool isDoubtful)) { IsDoubtful = isDoubtful };
            }
            catch
            {
                file.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Replaces the description of a replay, leaving its blocks alone. A failure to write is an
        /// <see cref="IOException"/>.
        /// </summary>
        internal static void SaveInfo(string path, ReplayInfo info)
        {
            using FileStream file = OpenFile(path, FileAccess.ReadWrite);
            InfoOf(file, out _);
            ReplayWriter.WriteInfo(file, info);
        }

        /// <summary>Changes the description that the file has now.</summary>
        internal static void ChangeInfo(string path, Action<ReplayInfo> change)
        {
            using FileStream file = OpenFile(path, FileAccess.ReadWrite);
            ReplayInfo info = InfoOf(file, out _);
            change(info);
            ReplayWriter.WriteInfo(file, info);
        }

        /// <summary>
        /// Opens a file so that nobody else can open it until it is closed again. It can still be deleted. Fails when anyone
        /// has it open.
        /// </summary>
        internal static FileStream Hold(string path) => OpenFile(path, FileAccess.Read, FileShare.Delete);

        /// <summary>The description in a file that is open already, and whether it is <see cref="IsDoubtful"/>.</summary>
        internal static ReplayInfo InfoOf(FileStream file, out bool isDoubtful)
        {
            bool doubtful = false;
            ReplayInfo info = Guard(() => ReadFront(file, out _, out _, out doubtful)) ?? throw new ReplayFormatException();
            isDoubtful = doubtful;
            return info;
        }

        /// <summary>A failure in a sentence for the player: its own if it has one, or <paramref name="otherwise"/>.</summary>
        internal static ReplayFormatException InWords(Exception e, string otherwise) =>
            e as ReplayFormatException ?? new ReplayFormatException(e is IOException io && IsBlocked(io) ? ReplayFormatException.InUse : otherwise, e);

        /// <summary>
        /// Lists the blocks by hole, reading their headers only. <paramref name="cutOff"/> means the file ends in a
        /// broken or unfinished block; the blocks before it are listed and good to read.
        /// </summary>
        internal List<HoleIndex> ReadIndex(out bool cutOff)
        {
            bool cut = false;
            List<HoleIndex> holes = Guard(() => Index(out cut));
            cutOff = cut;
            return holes;
        }

        /// <summary>A block's bytes, unpacked.</summary>
        internal byte[] Read(ChunkRef chunk) => Guard(() => Unpack(chunk));

        public void Dispose() => _file.Dispose();

        /// <summary>
        /// Checks the header and gives the newest good description, or null when neither slot holds one.
        /// <paramref name="newest"/> is its slot and <paramref name="sequence"/> its number.
        /// </summary>
        /// <param name="isDoubtful">The other slot was written to and holds nothing good, so there may have been a newer one.</param>
        internal static ReplayInfo ReadFront(Stream stream, out int newest, out uint sequence, out bool isDoubtful)
        {
            var front = new byte[ReplayLimits.FrontSize];
            stream.Position = 0;
            int length = Fill(stream, front, front.Length);

            string magic = ReplayLimits.Magic;
            for (int i = 0; i < magic.Length; i++)
                if (i >= length || front[i] != magic[i])
                    throw new ReplayFormatException(ReplayFormatException.NotAReplay);

            var header = new ByteReader(front, magic.Length, Math.Max(length - magic.Length, 0));
            ushort version = header.U16();
            if (version > ReplayLimits.Version)
                throw new ReplayFormatException(ReplayFormatException.Newer);
            header.U16(); // flags: none yet
            if (version != ReplayLimits.Version || header.I32() != ReplayLimits.SlotSize || length < front.Length)
                throw new ReplayFormatException();

            ReplayInfo best = null;
            newest = 0;
            sequence = 0;
            int good = 0;
            for (int slot = 0; slot < 2; slot++)
            {
                ReplayInfo info = ReadSlot(front, ReplayLimits.HeaderSize + slot * ReplayLimits.SlotSize, out uint number);
                if (info == null)
                    continue;
                good++;
                // Compared by difference, so the count may wrap round.
                if (best != null && unchecked((int)(number - sequence)) <= 0)
                    continue;
                best = info;
                newest = slot;
                sequence = number;
            }
            // Only the first of all descriptions is alone, and then the other slot is as it was made.
            isDoubtful = good == 1 && (sequence != 1 || !IsBlank(front, ReplayLimits.HeaderSize + (1 - newest) * ReplayLimits.SlotSize));
            return best;
        }

        private static bool IsBlank(byte[] front, int at)
        {
            for (int i = at; i < at + ReplayLimits.SlotSize; i++)
                if (front[i] != 0)
                    return false;
            return true;
        }

        private static ReplayInfo ReadSlot(byte[] front, int at, out uint sequence)
        {
            var header = new ByteReader(front, at, ReplayLimits.SlotHeaderSize);
            sequence = header.U32();
            int length = header.I32();
            uint crc = header.U32();
            int start = at + ReplayLimits.SlotHeaderSize;
            if (length < 0 || length > ReplayLimits.SlotSize - ReplayLimits.SlotHeaderSize || Crc32.Of(front, start, length) != crc)
                return null;
            try
            {
                return ReplayInfo.Read(new ByteReader(front, start, length));
            }
            catch (ReplayFormatException)
            {
                return null;
            }
        }

        private List<HoleIndex> Index(out bool cutOff)
        {
            var holes = new List<HoleIndex>();
            var byNumber = new Dictionary<int, HoleIndex>();
            var header = new byte[ReplayLimits.ChunkHeaderSize];
            long end = _file.Length;
            long at = ReplayLimits.FrontSize;
            int count = 0;
            cutOff = false;

            while (at < end)
            {
                if (!ReadHeader(at, end, header, out ChunkRef chunk, out _) || ++count > ReplayLimits.MaxChunks)
                {
                    cutOff = true;
                    break;
                }
                at += ReplayLimits.ChunkHeaderSize + chunk.Stored;
                if (chunk.Type < ChunkType.HoleStart || chunk.Type > ChunkType.Sounds)
                    continue;
                if (!byNumber.TryGetValue(chunk.Hole, out HoleIndex hole))
                {
                    hole = new HoleIndex { Hole = chunk.Hole };
                    byNumber.Add(chunk.Hole, hole);
                    holes.Add(hole);
                }
                hole.Chunks.Add(chunk);
            }
            return holes;
        }

        /// <summary>Reads the block header at <paramref name="at"/>; false when the block can't be whole and sound.</summary>
        private bool ReadHeader(long at, long end, byte[] header, out ChunkRef chunk, out byte packed)
        {
            chunk = default;
            packed = 0;
            if (at < ReplayLimits.FrontSize || at > end - ReplayLimits.ChunkHeaderSize)
                return false;
            _file.Position = at;
            if (Fill(_file, header, header.Length) < header.Length)
                return false;

            var r = new ByteReader(header);
            chunk.Type = (ChunkType)r.U8();
            packed = r.U8();
            chunk.Hole = r.U16();
            chunk.Raw = r.I32();
            chunk.Stored = r.I32();
            chunk.Crc = r.U32();
            chunk.Offset = at;
            return chunk.Hole <= ReplayLimits.MaxHoles
                   && chunk.Raw >= 0 && chunk.Raw <= ReplayLimits.MaxChunk
                   && chunk.Stored >= 0 && chunk.Stored <= ReplayLimits.MaxChunk
                   && chunk.Stored <= end - at - ReplayLimits.ChunkHeaderSize;
        }

        private byte[] Unpack(ChunkRef chunk)
        {
            var header = new byte[ReplayLimits.ChunkHeaderSize];
            if (!ReadHeader(chunk.Offset, _file.Length, header, out ChunkRef found, out byte packed))
                throw new ReplayFormatException();

            byte[] stored = NewArray(found.Stored);
            uint headerCrc = Crc32.Of(header, 0, ReplayLimits.ChunkCrcAt);
            if (Fill(_file, stored, stored.Length) < stored.Length || Crc32.Of(stored, 0, stored.Length, headerCrc) != found.Crc)
                throw new ReplayFormatException();

            if (packed == 0 && found.Raw == found.Stored)
                return stored;
            if (packed != 1)
                throw new ReplayFormatException();

            byte[] raw = NewArray(found.Raw);
            try
            {
                using var deflate = new DeflateStream(new MemoryStream(stored), CompressionMode.Decompress);
                if (Fill(deflate, raw, raw.Length) < raw.Length || deflate.ReadByte() >= 0)
                    throw new ReplayFormatException();
            }
            catch (IOException e)
            {
                // Mono reports bytes that won't unpack this way; the file itself was read above.
                throw new ReplayFormatException(inner: e);
            }
            return raw;
        }

        /// <summary>The one place an array is sized from what a file says.</summary>
        private static byte[] NewArray(int length)
        {
            if (length < 0 || length > ReplayLimits.MaxChunk)
                throw new ReplayFormatException();
            LargestArrayAsked = Math.Max(LargestArrayAsked, length);
            return new byte[length];
        }

        /// <summary>Reads until <paramref name="count"/> bytes are in or the stream ends; says how many.</summary>
        private static int Fill(Stream stream, byte[] into, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(into, total, count - total);
                if (read <= 0)
                    break;
                total += read;
            }
            return total;
        }

        /// <param name="share">Others may be writing the file, or deleting it, while it is open here.</param>
        private static FileStream OpenFile(string path, FileAccess access, FileShare share = FileShare.ReadWrite | FileShare.Delete)
        {
            try
            {
                return new FileStream(path, FileMode.Open, access, share);
            }
            catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException || e is ArgumentException || e is NotSupportedException)
            {
                throw new ReplayFormatException(ReplayFormatException.Gone, e);
            }
            catch (IOException e) when (IsBlocked(e))
            {
                throw new ReplayFormatException(ReplayFormatException.InUse, e);
            }
            catch (Exception e)
            {
                throw new ReplayFormatException(ReplayFormatException.CantOpen, e);
            }
        }

        /// <summary>Whether someone else's hold on the file is why it didn't open.</summary>
        private static bool IsBlocked(IOException e) =>
            // Windows' sharing and lock violations, as the game reports them; 11 is Linux's, where the tests run.
            e.HResult == unchecked((int)0x80070020) || e.HResult == unchecked((int)0x80070021) || e.HResult == 11;

        /// <summary>Runs a read so that nothing but a <see cref="ReplayFormatException"/> comes out of it.</summary>
        private static T Guard<T>(Func<T> read)
        {
            try
            {
                return read();
            }
            catch (ReplayFormatException)
            {
                throw;
            }
            catch (InvalidDataException e)
            {
                throw new ReplayFormatException(inner: e);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new ReplayFormatException(ReplayFormatException.CantOpen, e);
            }
            catch (Exception e)
            {
                throw new ReplayFormatException(inner: e);
            }
        }
    }
}
