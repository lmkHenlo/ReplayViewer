using System;

namespace ReplayViewer
{
    /// <summary>
    /// Goes through a hole's blocks in a file, one at a time. Damaged segments are left out and counted; a hole that can't be
    /// shown at all is a <see cref="ReplayFormatException"/>.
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
        private int? _length;

        /// <param name="budget">Is told of what isn't used any more.</param>
        internal HoleParts(ReplayReader reader, HoleIndex index, MemoryBudget budget)
        {
            long raw = 0;
            foreach (ChunkRef chunk in index.Chunks)
                raw += chunk.Raw;
            if (raw > MaxRaw)
                throw new ReplayFormatException(ReplayFormatException.HoleTooBig);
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

        /// <summary>The hole's, in ticks.</summary>
        internal int Length => _length ?? _end;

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
            if (_next == _index.Chunks.Count)
            {
                LostBlocks += Math.Max(_failed, _length > _end ? 1 : 0);
                _failed = 0;
                return false;
            }
            Chunk = _index.Chunks[_next++];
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
                return true;
            }
            // A block that failed leaves a gap, and so does one that isn't in the index at all.
            LostBlocks += Math.Max(_failed, _data.Start > _end ? 1 : 0);
            _failed = 0;
            _end = _data.End;
            Part = _data;
            return true;
        }

        private static int ReadEnd(ByteReader bytes)
        {
            int length = bytes.I32();
            if (length < 0 || bytes.Left != 0)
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
