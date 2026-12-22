using System;
using System.Buffers.Binary;
using System.Text;

namespace ReplayViewer
{
    /// <summary>
    /// Packs values into a growing buffer, little-endian. <see cref="Clear"/> and use it again: once the buffer is big
    /// enough, writing allocates nothing.
    /// </summary>
    internal sealed class ByteWriter
    {
        private byte[] _buffer;
        private int _length;

        internal ByteWriter(int capacity = 256) => _buffer = new byte[Math.Max(capacity, 16)];

        /// <summary>What has been written, in the first <see cref="Length"/> bytes. Replaced when it grows.</summary>
        internal byte[] Buffer => _buffer;

        internal int Length => _length;

        internal void Clear() => _length = 0;

        internal void U8(byte value)
        {
            Reserve(1);
            _buffer[_length++] = value;
        }

        internal void U16(ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(Next(2), value);

        internal void I32(int value) => BinaryPrimitives.WriteInt32LittleEndian(Next(4), value);

        internal void U32(uint value) => BinaryPrimitives.WriteUInt32LittleEndian(Next(4), value);

        internal void I64(long value) => BinaryPrimitives.WriteInt64LittleEndian(Next(8), value);

        internal void F32(float value) => I32(BitConverter.SingleToInt32Bits(value));

        /// <summary>Seven bits a byte, lowest first; small numbers take one byte.</summary>
        internal void VarU(ulong value)
        {
            Reserve(10);
            while (value >= 0x80)
            {
                _buffer[_length++] = (byte)(value | 0x80);
                value >>= 7;
            }
            _buffer[_length++] = (byte)value;
        }

        /// <summary>A signed number, small either side of zero taking one byte.</summary>
        internal void VarS(long value) => VarU((ulong)((value << 1) ^ (value >> 63)));

        /// <summary>At most <paramref name="maxChars"/> characters, as their UTF-8 length and bytes. Null is empty.</summary>
        internal void Text(string value, int maxChars)
        {
            ReadOnlySpan<char> chars = value.AsSpan();
            if (chars.Length > maxChars)
            {
                int keep = Math.Max(maxChars, 0);
                if (keep > 0 && char.IsHighSurrogate(chars[keep - 1]))
                    keep--;
                chars = chars.Slice(0, keep);
            }
            int count = Encoding.UTF8.GetByteCount(chars);
            VarU((ulong)count);
            Encoding.UTF8.GetBytes(chars, Next(count));
        }

        internal void Bytes(byte[] data, int offset, int count) => data.AsSpan(offset, count).CopyTo(Next(count));

        private Span<byte> Next(int count)
        {
            Reserve(count);
            var span = new Span<byte>(_buffer, _length, count);
            _length += count;
            return span;
        }

        private void Reserve(int count)
        {
            int needed = checked(_length + count);
            if (needed > _buffer.Length)
                Array.Resize(ref _buffer, (int)Math.Max(needed, Math.Min(_buffer.Length * 2L, int.MaxValue)));
        }
    }
}
