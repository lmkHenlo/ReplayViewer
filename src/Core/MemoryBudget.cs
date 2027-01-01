using System;

namespace ReplayViewer
{
    /// <summary>
    /// What the tracks of one hole may take in memory, so that a small file made to unpack to a huge hole is refused, and
    /// what loading it may leave lying around.
    /// </summary>
    internal sealed class MemoryBudget
    {
        internal const long Bytes = 400_000_000;

        /// <summary>Pieces smaller than this are left to the runtime. A real hole has few bigger ones, and only when it is long.</summary>
        private const long BigPiece = 1_000_000;
        private const long MaxGarbage = 100_000_000;

        private long _left = Bytes;
        private long _garbage;

        /// <summary>What was counted so far.</summary>
        internal long Used => Bytes - _left;

        /// <summary>Counts memory that is about to be used, and refuses the hole when it is too much.</summary>
        internal void Take(long bytes)
        {
            _left -= bytes;
            if (_left < 0)
                throw new ReplayFormatException(ReplayFormatException.HoleTooBig);
        }

        /// <summary>
        /// Counts memory that is no longer used. Pieces this big pile up faster than the runtime collects them by itself,
        /// so when there is too much it is told to.
        /// </summary>
        internal void LetGo(long bytes)
        {
            if (bytes < BigPiece || (_garbage += bytes) < MaxGarbage)
                return;
            _garbage = 0;
            GC.Collect();
        }

        /// <summary>How long to make an array that is full: big ones grow by a quarter, so little is left unused.</summary>
        internal static int Bigger(int length) => length < 1024 ? length * 2 : length + length / 4;
    }
}
