using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>One event on the time line.</summary>
    internal readonly struct EventMark
    {
        internal readonly int Time;
        internal readonly EventColour Colour;
        /// <summary>The list has it. The rest of the hole is only hinted at.</summary>
        internal readonly bool IsListed;

        internal EventMark(int time, EventColour colour, bool isListed)
        {
            Time = time;
            Colour = colour;
            IsListed = isListed;
        }
    }

    /// <summary>
    /// Draws the marks of a hole's events as one picture, each at its own time: a thin line, or a small flag for a finish. There
    /// can be thousands of them, and showing the picture costs the same.
    /// </summary>
    internal static class MarkPixels
    {
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        /// <param name="marks">Those that the list has are drawn over all others.</param>
        /// <param name="length">The hole's, in ticks.</param>
        /// <param name="rail">In the panels' units, like all of <see cref="ViewerLook"/>.</param>
        /// <param name="scale">The pixels to a unit.</param>
        /// <param name="at">Where the picture is on the screen, as <see cref="ViewerLook.Marks"/> says.</param>
        /// <returns>The rows go up, as the engine has them.</returns>
        internal static Color32[] Draw(IReadOnlyList<EventMark> marks, int length, Place rail, float scale, RectInt at, ViewerPalette palette)
        {
            var pixels = new Color32[at.width * at.height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Clear;
            foreach (bool isListed in new[] { false, true })
            {
                int wide = Mathf.Max(1, Mathf.FloorToInt((isListed ? ViewerLook.WideMark : ViewerLook.ThinMark) * scale + .5f)), high = Mathf.RoundToInt((isListed ? ViewerLook.TallMark : ViewerLook.ShortMark) * scale);
                foreach (EventMark mark in marks)
                    if (mark.IsListed == isListed && mark.Colour != EventColour.Finish)
                        Line(pixels, at, Mathf.RoundToInt(X(mark) - wide / 2f), wide, high, isListed ? palette.Of(mark.Colour) : palette.RestMark);
                Flags(isListed);
            }
            return pixels;

            float X(EventMark mark) => (rail.X + TimelineLayout.XOf(mark.Time, rail.Width, length)) * scale - at.x;

            void Flags(bool isListed)
            {
                byte[] flag = null;
                int side = 0, left = 0, last = int.MinValue;
                foreach (EventMark mark in marks)
                {
                    if (mark.IsListed != isListed || mark.Colour != EventColour.Finish)
                        continue;
                    flag ??= Flag((isListed ? ViewerLook.TallFlag : ViewerLook.ShortFlag) * scale, out side, out left);
                    int x = Mathf.FloorToInt(X(mark)) - left;
                    // Another one at the same place would only make its edges harder.
                    if (x != last)
                        Put(pixels, at, x, flag, side, palette.Finish);
                    last = x;
                }
            }
        }

        private static void Line(Color32[] pixels, RectInt at, int left, int wide, int high, Color32 colour)
        {
            for (int y = 0; y < Mathf.Min(high, at.height); y++)
                for (int x = Mathf.Max(left, 0); x < Mathf.Min(left + wide, at.width); x++)
                    pixels[y * at.width + x] = colour;
        }

        /// <param name="side">How wide the picture is.</param>
        /// <param name="left">How far the pole is from its left.</param>
        private static byte[] Flag(float high, out int side, out int left)
        {
            float unit = SymbolPixels.FlagHeight / high;
            // The pole is in the middle of a pixel, so that it is as sharp as it can be.
            int pole = Mathf.CeilToInt(-SymbolPixels.FlagBounds.xMin / unit), all = pole + 1 + Mathf.CeilToInt(SymbolPixels.FlagBounds.xMax / unit);
            side = all;
            left = pole;
            return SymbolPixels.Covered(all, Mathf.CeilToInt(SymbolPixels.FlagBounds.yMax / unit), (x, y) => SymbolPixels.IsInFlag((x - pole - .5f) * unit, y * unit));
        }

        private static void Put(Color32[] pixels, RectInt at, int left, byte[] shape, int side, Color colour)
        {
            for (int i = 0; i < shape.Length; i++)
            {
                int x = left + i % side, y = i / side;
                if (shape[i] == 0 || x < 0 || x >= at.width || y >= at.height)
                    continue;
                Color under = pixels[y * at.width + x];
                float over = shape[i] / 255f, rest = under.a * (1 - over), alpha = over + rest;
                pixels[y * at.width + x] = new Color((colour.r * over + under.r * rest) / alpha, (colour.g * over + under.g * rest) / alpha, (colour.b * over + under.b * rest) / alpha, alpha);
            }
        }
    }
}
