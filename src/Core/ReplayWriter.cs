using System;
using System.IO;
using System.IO.Compression;

namespace ReplayViewer
{
    /// <summary>The kinds of block. A reader skips the kinds it doesn't know.</summary>
    internal enum ChunkType : byte
    {
        HoleStart = 1,
        Segment = 2,
        HoleEnd = 3,
        /// <summary>The bursts of the segment before it. Only there when there were any.</summary>
        Bursts = 4,
        /// <summary>Which picture a player of the hole has, and the picture if it is new.</summary>
        Pictures = 5,
        /// <summary>The sounds of the segment before it. Only there when there were any or some went on.</summary>
        Sounds = 6,
        /// <summary>Kept for a later version.</summary>
        ExactViews = 40,
    }

    /// <summary>
    /// Writes one match's replay: the description at the front, then blocks in the order they arrive. Everything is
    /// flushed as it is written, so a crash loses nothing already appended. I/O errors are the caller's to handle.
    /// </summary>
    internal sealed class ReplayWriter : IDisposable
    {
        private const byte Stored = 0, Deflated = 1;

        private readonly Stream _stream;
        private readonly MemoryStream _packed = new MemoryStream();
        private readonly ByteWriter _fields = new ByteWriter(ReplayLimits.ChunkHeaderSize);
        /// <summary>Where the last whole block ends.</summary>
        private long _end = ReplayLimits.FrontSize;

        /// <summary>Starts a replay on an empty stream that can be read, written and sought, and takes it over.</summary>
        internal ReplayWriter(Stream stream, ReplayInfo info)
        {
            _stream = stream;
            try
            {
                Start(info);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void Start(ReplayInfo info)
        {
            var front = new byte[ReplayLimits.FrontSize];
            var header = new ByteWriter(ReplayLimits.HeaderSize);
            foreach (char c in ReplayLimits.Magic)
                header.U8((byte)c);
            header.U16(ReplayLimits.Version);
            header.U16(0);
            header.I32(ReplayLimits.SlotSize);
            Array.Copy(header.Buffer, front, header.Length);
            _stream.Position = 0;
            _stream.Write(front, 0, front.Length);
            SaveInfo(info);
        }

        /// <summary>Adds a block holding the first <paramref name="length"/> bytes of <paramref name="data"/>.</summary>
        internal void Append(ChunkType type, int hole, byte[] data, int length)
        {
            if (length < 0 || length > ReplayLimits.MaxChunk || length > data.Length)
                throw new ArgumentOutOfRangeException(nameof(length));
            if (hole < 0 || hole > ReplayLimits.MaxHoles)
                throw new ArgumentOutOfRangeException(nameof(hole));

            _packed.SetLength(0);
            // The game's own DeflateStream has no way to pass a level on, so this one only counts outside the game.
            using (var deflate = new DeflateStream(_packed, CompressionLevel.Optimal, true))
                deflate.Write(data, 0, length);
            // What doesn't get smaller is stored as it is, so a block is never stored bigger than it is.
            bool smaller = _packed.Length < length;
            byte[] bytes = smaller ? _packed.GetBuffer() : data;
            int count = smaller ? (int)_packed.Length : length;

            _fields.Clear();
            _fields.U8((byte)type);
            _fields.U8(smaller ? Deflated : Stored);
            _fields.U16((ushort)hole);
            _fields.I32(length);
            _fields.I32(count);
            // The CRC covers the header so far as well as the bytes.
            _fields.U32(Crc32.Of(bytes, 0, count, Crc32.Of(_fields.Buffer, 0, _fields.Length)));

            // A write that failed partway may have left part of a block behind; this one goes over it.
            if (_stream.Length > _end)
                _stream.SetLength(_end);
            _stream.Position = _end;
            _stream.Write(_fields.Buffer, 0, _fields.Length);
            _stream.Write(bytes, 0, count);
            Flush(_stream);
            _end += _fields.Length + count;
        }

        internal void SaveInfo(ReplayInfo info) => WriteInfo(_stream, info);

        /// <summary>
        /// Writes the description into the slot that doesn't hold the newest good one, so there is a good one at every
        /// moment. When the names don't all fit, they are all shortened; if it still doesn't fit, nothing is written
        /// and a <see cref="ReplayFormatException"/> says so.
        /// </summary>
        internal static void WriteInfo(Stream stream, ReplayInfo info)
        {
            ReplayInfo current = ReplayReader.ReadFront(stream, out int newest, out uint sequence, out _);
            int slot = current == null ? 0 : 1 - newest;

            var payload = new ByteWriter(1024);
            int maxName = ReplayLimits.MaxName;
            do
            {
                if (maxName < 0)
                    throw new ReplayFormatException(ReplayFormatException.NoRoom);
                payload.Clear();
                info.Write(payload, maxName--);
            }
            while (payload.Length > ReplayLimits.SlotSize - ReplayLimits.SlotHeaderSize);

            var bytes = new ByteWriter(ReplayLimits.SlotHeaderSize + payload.Length);
            bytes.U32(current == null ? 1 : unchecked(sequence + 1));
            bytes.I32(payload.Length);
            bytes.U32(Crc32.Of(payload.Buffer, 0, payload.Length));
            bytes.Bytes(payload.Buffer, 0, payload.Length);

            stream.Position = ReplayLimits.HeaderSize + slot * ReplayLimits.SlotSize;
            stream.Write(bytes.Buffer, 0, bytes.Length);
            Flush(stream);
        }

        private static void Flush(Stream stream)
        {
            if (stream is FileStream file)
                file.Flush(true);
            else
                stream.Flush();
        }

        public void Dispose()
        {
            _stream.Dispose();
            _packed.Dispose();
        }
    }
}
