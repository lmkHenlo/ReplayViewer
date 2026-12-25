namespace ReplayViewer
{
    /// <summary>
    /// A player's picture as it is saved: as big as the one on the game's bar and in as many colours, 5 or 6 bits for each of
    /// red, green and blue. Row by row from the bottom, like all of Unity's.
    /// </summary>
    internal static class SmallPicture
    {
        internal const int Side = 64;
        /// <summary>What one is in a file.</summary>
        internal const int Bytes = Side * Side * 2;
        /// <summary>What one is with a byte for red, green, blue and alpha.</summary>
        internal const int FullBytes = Side * Side * 4;

        internal static byte[] Pack(byte[] full)
        {
            var packed = new byte[Bytes];
            for (int from = 0, to = 0; to < Bytes; from += 4, to += 2)
            {
                int colour = Nearest(full[from], 31) << 11 | Nearest(full[from + 1], 63) << 5 | Nearest(full[from + 2], 31);
                packed[to] = (byte)colour;
                packed[to + 1] = (byte)(colour >> 8);
            }
            return packed;
        }

        /// <summary>Gives it back without any transparency.</summary>
        internal static byte[] Unpack(byte[] packed)
        {
            var full = new byte[FullBytes];
            for (int from = 0, to = 0; from < Bytes; from += 2, to += 4)
            {
                int colour = packed[from] | packed[from + 1] << 8;
                full[to] = Full(colour >> 11, 31);
                full[to + 1] = Full(colour >> 5 & 63, 63);
                full[to + 2] = Full(colour & 31, 31);
                full[to + 3] = 255;
            }
            return full;
        }

        internal static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }

        private static int Nearest(byte value, int most) => (value * most + 127) / 255;

        private static byte Full(int value, int most) => (byte)((value * 255 + most / 2) / most);
    }
}
