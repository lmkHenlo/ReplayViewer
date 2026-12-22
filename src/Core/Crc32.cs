namespace ReplayViewer
{
    /// <summary>The usual CRC32 (as in zip and PNG), to tell damaged bytes from good ones.</summary>
    internal static class Crc32
    {
        private static readonly uint[] Table = MakeTable();

        /// <summary>To run over pieces one after another, pass the CRC so far as <paramref name="previous"/>.</summary>
        internal static uint Of(byte[] data, int offset, int count, uint previous = 0)
        {
            uint crc = ~previous;
            for (int i = offset, end = offset + count; i < end; i++)
                crc = Table[(byte)(crc ^ data[i])] ^ (crc >> 8);
            return ~crc;
        }

        private static uint[] MakeTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++)
            {
                uint c = i;
                for (int bit = 0; bit < 8; bit++)
                    c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                table[i] = c;
            }
            return table;
        }
    }
}
