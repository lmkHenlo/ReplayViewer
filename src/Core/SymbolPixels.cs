using System;

namespace ReplayViewer
{
    /// <summary>The shapes that the panels need and the game has no picture of.</summary>
    internal enum Symbol { Dot, Left, Right, Up, Down }

    /// <summary>
    /// Draws them: how much of each pixel they cover, from 0 to 255. The rows go up, as the engine has them. A shape ends a
    /// little before the edge of its picture, so that the edge stays soft.
    /// </summary>
    internal static class SymbolPixels
    {
        /// <summary>How much of a picture's side is free at each end.</summary>
        private const float Free = 1 / 16f;
        /// <summary>Points looked at in a pixel, along each side.</summary>
        private const int Points = 4;

        /// <summary>How big the picture has to be drawn for its shape to be as big as a place.</summary>
        internal static Place Around(Place shape)
        {
            float x = shape.Width * Free / (1 - 2 * Free), y = shape.Height * Free / (1 - 2 * Free);
            return new Place(shape.X - x, shape.Y - y, shape.Width + 2 * x, shape.Height + 2 * y);
        }

        /// <param name="side">How many pixels a side has.</param>
        internal static byte[] Of(Symbol symbol, int side)
        {
            var all = new byte[side * side];
            for (int i = 0; i < all.Length; i++)
            {
                int inside = 0;
                for (int k = 0; k < Points * Points; k++)
                    if (IsIn(symbol, Along(i % side + (k % Points + .5f) / Points, side), Along(i / side + (k / Points + .5f) / Points, side)))
                        inside++;
                all[i] = (byte)(inside * 255 / (Points * Points));
            }
            return all;
        }

        /// <summary>From 0 to 1 within the shape.</summary>
        private static float Along(float pixel, int side) => (pixel / side - Free) / (1 - 2 * Free);

        private static bool IsIn(Symbol symbol, float x, float y)
        {
            switch (symbol)
            {
                case Symbol.Dot:
                    return (x - .5f) * (x - .5f) + (y - .5f) * (y - .5f) <= .25f;
                case Symbol.Left:
                    return x <= 1 && Math.Abs(y - .5f) <= x / 2;
                case Symbol.Right:
                    return x >= 0 && Math.Abs(y - .5f) <= (1 - x) / 2;
                case Symbol.Up:
                    return y >= 0 && Math.Abs(x - .5f) <= (1 - y) / 2;
                default:
                    return y <= 1 && Math.Abs(x - .5f) <= y / 2;
            }
        }

        /// <summary>How far a shadow blurs, in units of the panels, how round what it belongs to is, about, and how high at least.</summary>
        private const float Blur = ViewerLook.ShadowBeyond / 3, Round = 18, LowestBox = 46;

        /// <summary>A soft shadow for a box of any size: its middle can be stretched. One pixel is one unit of the panels.</summary>
        /// <param name="border">How much at each side isn't stretched.</param>
        internal static byte[] Shadow(out int side, out int border)
        {
            const float reach = ViewerLook.ShadowBeyond;
            // As far in as the lowest box with a shadow goes. The middle isn't all dark then, but nobody sees that under the box.
            border = (int)(reach + LowestBox / 2);
            side = 2 * border + 2;
            float half = side / 2f, inner = half - reach - Round;
            var all = new byte[side * side];
            for (int i = 0; i < all.Length; i++)
            {
                float x = Math.Abs(i % side + .5f - half) - inner, y = Math.Abs(i / side + .5f - half) - inner, outX = Math.Max(x, 0), outY = Math.Max(y, 0);
                // How far outside of the box's edge it is, and how dark a blurred edge is there.
                double away = Math.Sqrt(outX * outX + outY * outY) + Math.Min(Math.Max(x, y), 0) - Round, dark = 1 / (1 + Math.Exp(1.7 * away / Blur));
                all[i] = (byte)(255 * Math.Min(dark * 1.02, 1));
            }
            return all;
        }
    }
}
