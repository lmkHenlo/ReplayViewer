using System.IO;
using System.IO.Compression;

namespace ReplayViewer
{
    /// <summary>Makes a PNG of a picture without transparency, for the check reports.</summary>
    internal static class PngFile
    {
        private static readonly byte[] Begin = { 137, 80, 78, 71, 13, 10, 26, 10 };

        /// <param name="pixels">A byte each for red, green and blue, row by row from the top.</param>
        internal static byte[] Of(byte[] pixels, int width, int height)
        {
            var file = new MemoryStream();
            file.Write(Begin, 0, Begin.Length);
            var header = new byte[13];
            Number(header, 0, (uint)width);
            Number(header, 4, (uint)height);
            // 8 bits for each of the three colours.
            header[8] = 8;
            header[9] = 2;
            Chunk(file, "IHDR", header);
            Chunk(file, "IDAT", Packed(pixels, width * 3, height));
            Chunk(file, "IEND", new byte[0]);
            return file.ToArray();
        }

        private static byte[] Packed(byte[] pixels, int rowBytes, int height)
        {
            // In front of each row is how it was filtered: not at all.
            var rows = new byte[height * (rowBytes + 1)];
            for (int y = 0; y < height; y++)
                System.Array.Copy(pixels, y * rowBytes, rows, y * (rowBytes + 1) + 1, rowBytes);
            var packed = new MemoryStream();
            // Around what the class library packs is what zlib puts there.
            packed.WriteByte(0x78);
            packed.WriteByte(0x01);
            using (var packing = new DeflateStream(packed, CompressionMode.Compress, true))
                packing.Write(rows, 0, rows.Length);
            uint a = 1, b = 0;
            foreach (byte one in rows)
            {
                a = (a + one) % 65521;
                b = (b + a) % 65521;
            }
            var sum = new byte[4];
            Number(sum, 0, b << 16 | a);
            packed.Write(sum, 0, sum.Length);
            return packed.ToArray();
        }

        private static void Chunk(Stream to, string kind, byte[] data)
        {
            var number = new byte[4];
            Number(number, 0, (uint)data.Length);
            to.Write(number, 0, 4);
            var all = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++)
                all[i] = (byte)kind[i];
            data.CopyTo(all, 4);
            to.Write(all, 0, all.Length);
            Number(number, 0, Crc32.Of(all, 0, all.Length));
            to.Write(number, 0, 4);
        }

        private static void Number(byte[] to, int at, uint number)
        {
            to[at] = (byte)(number >> 24);
            to[at + 1] = (byte)(number >> 16);
            to[at + 2] = (byte)(number >> 8);
            to[at + 3] = (byte)number;
        }
    }
}
