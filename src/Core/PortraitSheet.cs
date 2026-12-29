using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// All portraits of a replay in one picture beside the check report, also those that couldn't be shown: each as it is on a
    /// card, and beside it the whole shots on black and on white that it was made of.
    /// </summary>
    internal sealed class PortraitSheet
    {
        internal const int Across = 3, Gap = 6;
        internal const int TileWidth = PortraitPicture.Width + 2 * PortraitPicture.Height + 3 * Gap, TileHeight = PortraitPicture.Height + Gap;
        /// <summary>It takes memory until the replay closes.</summary>
        internal const int Most = 66;
        private const byte Ground = 96, Between = 40;

        /// <summary>Each with a byte for red, green and blue, row by row from the top.</summary>
        private readonly List<byte[]> _tiles = new List<byte[]>();

        internal int Count => _tiles.Count;

        /// <summary>Whether there was room for it.</summary>
        internal bool Add(PortraitPicture portrait, byte[] onBlack, byte[] onWhite)
        {
            if (_tiles.Count == Most)
                return false;
            var tile = new byte[TileWidth * TileHeight * 3];
            Array.Fill(tile, Between);
            for (int y = 0; y < PortraitPicture.Height; y++)
            {
                int to = y * TileWidth * 3;
                for (int x = 0; x < PortraitPicture.Width; x++)
                {
                    int from = ((PortraitPicture.Height - 1 - y) * PortraitPicture.Width + x) * 4, alpha = portrait.Pixels[from + 3];
                    for (int c = 0; c < 3; c++)
                        tile[to++] = (byte)((portrait.Pixels[from + c] * alpha + Ground * (255 - alpha)) / 255);
                }
                Shrink(onBlack, y, tile, to += Gap * 3);
                Shrink(onWhite, y, tile, to + (PortraitPicture.Height + Gap) * 3);
            }
            _tiles.Add(tile);
            return true;
        }

        /// <summary>One row of a shot, as high as a portrait.</summary>
        private static void Shrink(byte[] shot, int y, byte[] tile, int to)
        {
            int row = PortraitPicture.Shot - 1 - Place(y);
            for (int x = 0; x < PortraitPicture.Height; x++, to += 3)
                Array.Copy(shot, (row * PortraitPicture.Shot + Place(x)) * 4, tile, to, 3);
        }

        private static int Place(int at) => (2 * at + 1) * PortraitPicture.Shot / (2 * PortraitPicture.Height);

        /// <summary>The whole sheet as a file, or null when there is nothing on it. It takes a while.</summary>
        internal byte[] Png()
        {
            if (_tiles.Count == 0)
                return null;
            int wide = Across * TileWidth, rows = (_tiles.Count + Across - 1) / Across;
            var sheet = new byte[wide * rows * TileHeight * 3];
            Array.Fill(sheet, Between);
            for (int i = 0; i < _tiles.Count; i++)
                for (int y = 0; y < TileHeight; y++)
                    Array.Copy(_tiles[i], y * TileWidth * 3, sheet, ((i / Across * TileHeight + y) * wide + i % Across * TileWidth) * 3, TileWidth * 3);
            return PngFile.Of(sheet, wide, rows * TileHeight);
        }
    }
}
