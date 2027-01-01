using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The shapes that the panels need and the game has no picture of.</summary>
    internal enum Symbol { Dot, Left, Right, Up, Down, ChevronLeft, ChevronRight, HollowLeft, Flag, Cross, Plus, Speaker, SpeakerWaves }

    /// <summary>Which corners of a box are round.</summary>
    internal enum Corners { All, Top, TopRight, Right, Bottom }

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

        /// <summary>How big a flag and a chevron are, in units of the panels. The chevron's lines are as thick as that.</summary>
        internal const float FlagHeight = 19, ChevronWidth = 6 + Thick, ChevronHeight = 12 + Thick;
        private const float Thick = 2.2f, Pole = .9f;
        /// <summary>How thick the lines of a cross are, whose ends are that much apart in all.</summary>
        internal const float CrossLine = 2.4f;
        private const float CrossSize = 12 + CrossLine;
        /// <summary>The same for a plus, as a part of its size.</summary>
        private const float PlusLine = 1.5f / 8;

        /// <summary>All of a flag, from the foot of its pole and up.</summary>
        internal static readonly Rect FlagBounds = Rect.MinMaxRect(-Pole, -Pole, .72f * FlagHeight, FlagHeight + 1);

        /// <summary>How big the picture has to be drawn for its shape to be as big as a place.</summary>
        internal static Place Around(Place shape)
        {
            float x = shape.Width * Free / (1 - 2 * Free), y = shape.Height * Free / (1 - 2 * Free);
            return new Place(shape.X - x, shape.Y - y, shape.Width + 2 * x, shape.Height + 2 * y);
        }

        /// <param name="side">How many pixels a side has.</param>
        internal static byte[] Of(Symbol symbol, int side) => Covered(side, side, (x, y) => IsIn(symbol, (x / side - Free) / (1 - 2 * Free), (y / side - Free) / (1 - 2 * Free)));

        /// <param name="isIn">Whether a point is in the shape. Pixels are counted from the bottom left.</param>
        internal static byte[] Covered(int width, int height, Func<float, float, bool> isIn)
        {
            var all = new byte[width * height];
            for (int i = 0; i < all.Length; i++)
            {
                int inside = 0;
                for (int k = 0; k < Points * Points; k++)
                    if (isIn(i % width + (k % Points + .5f) / Points, i / width + (k / Points + .5f) / Points))
                        inside++;
                all[i] = (byte)(inside * 255 / (Points * Points));
            }
            return all;
        }

        /// <summary>From 0 to 1 within the shape.</summary>
        private static bool IsIn(Symbol symbol, float x, float y)
        {
            switch (symbol)
            {
                case Symbol.Dot:
                    return (x - .5f) * (x - .5f) + (y - .5f) * (y - .5f) <= .25f;
                case Symbol.Left:
                    return x <= 1 && Math.Abs(y - .5f) <= x / 2;
                case Symbol.Right:
                    return IsIn(Symbol.Left, 1 - x, y);
                case Symbol.Up:
                    return IsIn(Symbol.Left, 1 - y, x);
                case Symbol.Down:
                    return IsIn(Symbol.Left, y, x);
                case Symbol.ChevronRight:
                    // Two lines with round ends, of which one is the other seen in a mirror.
                    return IsNearLine(x * ChevronWidth, (.5f - Math.Abs(y - .5f)) * ChevronHeight);
                case Symbol.ChevronLeft:
                    return IsIn(Symbol.ChevronRight, 1 - x, y);
                case Symbol.HollowLeft:
                    return IsIn(Symbol.Left, x, y) && !IsIn(Symbol.Left, (x - .314f) / .514f, (y - .25f) / .5f);
                case Symbol.Cross:
                    // All four arms are alike.
                    return IsOnArm(Math.Abs(x - .5f) * CrossSize, Math.Abs(y - .5f) * CrossSize);
                case Symbol.Plus:
                    return Math.Min(Math.Abs(x - .5f), Math.Abs(y - .5f)) <= PlusLine / 2 && Math.Max(Math.Abs(x - .5f), Math.Abs(y - .5f)) <= .5f;
                case Symbol.Speaker:
                    // A box with a horn that opens to the right.
                    return x >= 0 && x <= .5f && Math.Abs(y - .5f) <= Math.Max(.16f, .16f + (x - .2f) * .87f);
                case Symbol.SpeakerWaves:
                    return IsOnWave(x, y, .27f) || IsOnWave(x, y, .5f);
                default:
                    return IsInFlag(Mathf.LerpUnclamped(FlagBounds.xMin, FlagBounds.xMax, x), Mathf.LerpUnclamped(FlagBounds.yMin, FlagBounds.yMax, y));
            }
        }

        /// <summary>Whether a point is on a wave that comes out of the speaker: a part of a circle with round ends.</summary>
        private static bool IsOnWave(float x, float y, float radius)
        {
            const float thick = .1f, from = .45f, turn = .85f;
            x -= from;
            y = Math.Abs(y - .5f);
            float angle = Math.Min((float)Math.Atan2(y, x), turn), offX = x - radius * (float)Math.Cos(angle), offY = y - radius * (float)Math.Sin(angle);
            return offX * offX + offY * offY <= thick * thick / 4;
        }

        /// <summary>Whether a point is on the arm of a cross that goes up to the right, from its middle.</summary>
        private static bool IsOnArm(float x, float y)
        {
            float along = Math.Min((x + y) / 2, (CrossSize - CrossLine) / 2), offX = x - along, offY = y - along;
            return offX * offX + offY * offY <= CrossLine * CrossLine / 4;
        }

        /// <summary>Whether a point is on the lower line of a chevron to the right, from its bottom left.</summary>
        private static bool IsNearLine(float x, float y)
        {
            const float wide = ChevronWidth - Thick, high = ChevronHeight / 2 - Thick / 2;
            x -= Thick / 2;
            y -= Thick / 2;
            float along = Mathf.Clamp01((x * wide + y * high) / (wide * wide + high * high)), offX = x - along * wide, offY = y - along * high;
            return offX * offX + offY * offY <= Thick * Thick / 4;
        }

        /// <summary>Whether a point is in a flag, in units of the panels from the foot of its pole and up.</summary>
        internal static bool IsInFlag(float x, float y)
        {
            float pole = y - Mathf.Clamp(y, 0, FlagHeight);
            if (x * x + pole * pole <= Pole * Pole)
                return true;
            // The cloth, which hangs from a little over the top of the pole and gets narrower toward its tip.
            const float from = .6f, tip = .72f * FlagHeight, top = FlagHeight + 1, middle = .68f * FlagHeight, bottom = .34f * FlagHeight;
            float along = (x - from) / (tip - from);
            return along >= 0 && along <= 1 && y <= Mathf.Lerp(top, middle, along) && y >= Mathf.Lerp(bottom, middle, along);
        }

        /// <summary>How round the corners of the picture of a box are, in its pixels, which is also how much at each side isn't stretched.</summary>
        internal const int Round = 6;
        internal const int BoxSide = 2 * Round + 2;

        /// <summary>A box of any size with round corners: its middle can be stretched.</summary>
        internal static byte[] Box(Corners corners) => Covered(BoxSide, BoxSide, (x, y) =>
        {
            bool isTop = y > BoxSide / 2f, isRight = x > BoxSide / 2f;
            if (corners == Corners.Top && !isTop || corners == Corners.Bottom && isTop || corners == Corners.Right && !isRight || corners == Corners.TopRight && !(isTop && isRight))
                return true;
            return IsInRound(x, y, Round);
        });

        /// <summary>
        /// Only the line around such a box. Its corners are round by two of the panels' units, and then it is one of them thick:
        /// both are made bigger and smaller together.
        /// </summary>
        internal static byte[] Frame() => Covered(BoxSide, BoxSide, (x, y) => IsInRound(x, y, Round) && !(IsInRound(x, y, Round / 2f) && Math.Min(Math.Min(x, BoxSide - x), Math.Min(y, BoxSide - y)) >= Round / 2f));

        /// <summary>Whether a point is so near to the middles of the corners, or between them.</summary>
        private static bool IsInRound(float x, float y, float radius)
        {
            float fromX = Math.Max(Round - Math.Min(x, BoxSide - x), 0), fromY = Math.Max(Round - Math.Min(y, BoxSide - y), 0);
            return fromX * fromX + fromY * fromY <= radius * radius;
        }
    }
}
