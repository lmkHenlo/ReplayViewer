using System;

namespace ReplayViewer
{
    /// <summary>
    /// Goes through a hole's blocks in a file, one at a time. Damaged segments are left out and counted, and one that is too big
    /// ends early; a hole that can't be shown at all is a <see cref="ReplayFormatException"/>.
    /// </summary>
    internal sealed class HoleParts
    {
        /// <summary>What a hole's blocks may unpack to, in bytes.</summary>
        private const long MaxRaw = 256L << 20;
        /// <summary>A segment with more samples than this is unpacked in memory of its own, not kept for the next one.</summary>
        private const int BigSegment = 100_000;

        private readonly ReplayReader _reader;
        private readonly HoleIndex _index;
        private readonly MemoryBudget _budget;
        private SegmentData _data = new SegmentData();
        private int _next, _end, _failed;
        /// <summary>What the blocks up to now unpacked to.</summary>
        private long _raw;
        private int? _length;

        /// <param name="budget">Is told of what isn't used any more.</param>
        internal HoleParts(ReplayReader reader, HoleIndex index, MemoryBudget budget)
        {
            _reader = reader;
            _index = index;
            _budget = budget;
        }

        /// <summary>The block that <see cref="Next"/> has come to.</summary>
        internal ChunkRef Chunk { get; private set; }

        /// <summary>What is in it, until the next call. Null when it is no segment, or a damaged one.</summary>
        internal SegmentData Part { get; private set; }

        /// <summary>Blocks that were damaged or missing. Known at the end, like <see cref="Length"/>.</summary>
        internal int LostBlocks { get; private set; }

        /// <summary>It is too big to go through all of it. What came up to now is the whole of it, as far as anybody is shown.</summary>
        internal bool IsCut { get; private set; }

        /// <summary>The hole's, in ticks.</summary>
        internal int Length => IsCut ? _end : _length ?? _end;

        /// <summary>The hole's description and its first state. To be called once, before all else.</summary>
        internal HoleInfo Start(out SegmentData first)
        {
            try
            {
                foreach (ChunkRef chunk in _index.Chunks)
                {
                    if (chunk.Type != ChunkType.HoleStart)
                        continue;
                    var bytes = new ByteReader(_reader.Read(chunk));
                    HoleInfo info = HoleInfo.Read(bytes);
                    first = new SegmentData();
                    SegmentCodec.Unpack(bytes, first);
                    if (first.End != 0)
                        break;
                    return info;
                }
            }
            catch (ReplayFormatException e) when (e.Message == ReplayFormatException.Damaged)
            {
                throw new ReplayFormatException(ReplayFormatException.HoleDamaged, e);
            }
            throw new ReplayFormatException(ReplayFormatException.HoleDamaged);
        }

        /// <summary>False at the end.</summary>
        internal bool Next()
        {
            if (Part != null && Part.Count > BigSegment)
                LetGo();
            Part = null;
            if (IsCut)
                return false;
            if (_next == _index.Chunks.Count)
            {
                LostBlocks += Math.Max(_failed, _length > _end ? 1 : 0);
                _failed = 0;
                return false;
            }
            ChunkRef chunk = _index.Chunks[_next++];
            _raw += chunk.Raw;
            if (_raw > MaxRaw)
            {
                if (_end == 0)
                    throw new ReplayFormatException(ReplayFormatException.HoleTooBig);
                Cut();
                return false;
            }
            Chunk = chunk;
            if (Chunk.Type != ChunkType.Segment && Chunk.Type != ChunkType.HoleEnd)
                return true;
            try
            {
                var bytes = new ByteReader(_reader.Read(Chunk));
                if (Chunk.Type == ChunkType.HoleEnd)
                {
                    _length = ReadEnd(bytes);
                    return true;
                }
                SegmentCodec.Unpack(bytes, _data);
            }
            catch (ReplayFormatException)
            {
                if (Chunk.Type == ChunkType.Segment)
                    _failed++;
                // It may have made room for far more than there was.
                LetGo();
                return true;
            }
            if (_data.Start < _end)
            {
                _failed++;
                if (_data.Count > BigSegment)
                    LetGo();
                return true;
            }
            // A block that failed leaves a gap, and so does one that isn't in the index at all.
            LostBlocks += Math.Max(_failed, _data.Start > _end ? 1 : 0);
            _failed = 0;
            _end = _data.End;
            Part = _data;
            return true;
        }

        /// <summary>There is no room for more.</summary>
        internal void Cut()
        {
            IsCut = true;
            LostBlocks += _failed;
            _failed = 0;
        }

        private static int ReadEnd(ByteReader bytes)
        {
            int length = bytes.I32();
            if (length < 0 || length > ReplayLimits.MaxTicks || bytes.Left != 0)
                throw new ReplayFormatException();
            return length;
        }

        /// <summary>A block has been dealt with. Its samples took up to about ten times its bytes.</summary>
        private void LetGo()
        {
            _data = new SegmentData();
            _budget.LetGo(Chunk.Raw * 10L);
        }
    }
}
