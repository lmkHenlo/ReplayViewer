using System;
using System.Buffers.Binary;
using System.Text;

namespace ReplayViewer
{
    /// <summary>
    /// Reads what <see cref="ByteWriter"/> wrote, from bytes that may be damaged or made to cause harm: every read is
    /// checked against the end, and anything wrong is a <see cref="ReplayFormatException"/>.
    /// </summary>
    internal sealed class ByteReader
    {
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private readonly byte[] _data;
        private readonly int _end;
        private int _position;

        internal ByteReader(byte[] data) : this(data, 0, data.Length) { }

        internal ByteReader(byte[] data, int offset, int count)
        {
            if (offset < 0 || count < 0 || count > data.Length - offset)
                throw new ReplayFormatException();
            _data = data;
            _position = offset;
            _end = offset + count;
        }

        /// <summary>Bytes not yet read.</summary>
        internal int Left => _end - _position;

        internal byte U8() => _data[Take(1)];

        internal ushort U16() => BinaryPrimitives.ReadUInt16LittleEndian(Next(2));

        internal int I32() => BinaryPrimitives.ReadInt32LittleEndian(Next(4));

        internal uint U32() => BinaryPrimitives.ReadUInt32LittleEndian(Next(4));

        internal long I64() => BinaryPrimitives.ReadInt64LittleEndian(Next(8));

        internal float F32() => BitConverter.Int32BitsToSingle(I32());

        internal ulong VarU()
        {
            ulong value = 0;
            for (int shift = 0; shift < 64; shift += 7)
            {
                byte b = U8();
                // The tenth byte has room for one bit only.
                if (shift == 63 && b > 1)
                    break;
                value |= (ulong)(b & 0x7F) << shift;
                if (b < 0x80)
                    return value;
            }
            throw new ReplayFormatException();
        }

        internal long VarS()
        {
            ulong value = VarU();
            return (long)(value >> 1) ^ -(long)(value & 1);
        }

        /// <summary>A signed variable number that fits in 32 bits.</summary>
        internal int Int()
        {
            long value = VarS();
            if (value < int.MinValue || value > int.MaxValue)
                throw new ReplayFormatException();
            return (int)value;
        }

        /// <summary>A float that is a number.</summary>
        internal float Finite()
        {
            float value = F32();
            if (!float.IsFinite(value))
                throw new ReplayFormatException();
            return value;
        }

        /// <summary>A number of things, refused when over <paramref name="limit"/>.</summary>
        internal int Count(int limit)
        {
            ulong value = VarU();
            if (limit < 0 || value > (ulong)limit)
                throw new ReplayFormatException();
            return (int)value;
        }

        /// <summary>A text of at most <paramref name="maxChars"/> characters.</summary>
        internal string Text(int maxChars)
        {
            // No character takes more than three bytes of UTF-8.
            int count = Count((int)Math.Min(maxChars * 3L, int.MaxValue));
            int start = Take(count);
            string text;
            try
            {
                text = StrictUtf8.GetString(_data, start, count);
            }
            catch (ArgumentException e)
            {
                throw new ReplayFormatException(inner: e);
            }
            if (text.Length > maxChars)
                throw new ReplayFormatException();
            return text;
        }

        internal void Bytes(byte[] into, int offset, int count)
        {
            if (offset < 0 || count < 0 || count > into.Length - offset)
                throw new ReplayFormatException();
            System.Buffer.BlockCopy(_data, Take(count), into, offset, count);
        }

        /// <summary>The next <paramref name="count"/> bytes as a reader of their own.</summary>
        internal ByteReader Slice(int count) => new ByteReader(_data, Take(count), count);

        private ReadOnlySpan<byte> Next(int count) => new ReadOnlySpan<byte>(_data, Take(count), count);

        /// <summary>Moves past <paramref name="count"/> bytes and says where they start.</summary>
        private int Take(int count)
        {
            if (count < 0 || count > _end - _position)
                throw new ReplayFormatException();
            int start = _position;
            _position += count;
            return start;
        }
    }
}
