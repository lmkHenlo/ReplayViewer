using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>How the game shows one kind of marker over things in the world (WorldspaceIconUiSettings).</summary>
    internal struct MarkerStyle
    {
        internal bool IsHiddenOnscreen;
        /// <summary>Nearer to the camera than the first it is gone, and further than the second all there. In metres.</summary>
        internal float FadeStart, FadeEnd;
        internal float MinSize, MaxSize, MinSizeDistance, MaxSizeDistance;
        /// <summary>How high the icon is over its place, at the smallest and at the largest.</summary>
        internal float MinIconY, MaxIconY;
        internal float OffscreenSize, EdgeDistance;
    }

    /// <summary>Where a marker is on the screen, as the game works it out (WorldspaceIconUi).</summary>
    internal struct MarkerState
    {
        internal bool IsOffscreen;
        /// <summary>In pixels from the bottom left.</summary>
        internal Vector2 Place;
        /// <summary>Which way the arrow points at the edge, in degrees from the right, counterclockwise.</summary>
        internal float Angle;
        internal float Alpha, Size, IconY;

        /// <param name="screen">Where the thing is on the screen, and its distance ahead of the camera.</param>
        /// <param name="seen">Where it is as the camera sees it: right, up and ahead, in metres.</param>
        /// <param name="scale">The pixels to one unit of the display.</param>
        internal static MarkerState At(in MarkerStyle style, Vector3 screen, Vector3 seen, float distance, float width, float height, float scale)
        {
            var now = new MarkerState { IsOffscreen = IsOff(screen, style.MaxSize / 2, width, height) };
            if (now.IsOffscreen)
            {
                now.Alpha = 1;
                now.Size = style.OffscreenSize;
                now.Angle = Mathf.Atan2(seen.y, seen.x) * Mathf.Rad2Deg;
                now.Place = AtEdge(seen, style.EdgeDistance * scale, width, height);
                // The icon stands on its place, and its middle is what goes to the edge.
                now.Place.y -= now.Size / 2 * scale;
                return now;
            }
            now.Place = new Vector2(screen.x, screen.y);
            now.Alpha = style.IsHiddenOnscreen || distance < style.FadeStart ? 0 : Part(style.FadeStart, style.FadeEnd, distance);
            float small = Part(style.MaxSizeDistance, style.MinSizeDistance, distance);
            now.Size = Mathf.Lerp(style.MaxSize, style.MinSize, small);
            now.IconY = Mathf.Lerp(style.MaxIconY, style.MinIconY, small);
            return now;
        }

        /// <summary>Not a bit of the icon can be seen. Like the game, this takes its size as if it were in pixels.</summary>
        private static bool IsOff(Vector3 screen, float half, float width, float height) =>
            screen.z < 0 || !(screen.x + half >= 0 && screen.x - half <= width && screen.y + half >= 0 && screen.y - half <= height);

        /// <summary>From the middle of the screen that way, to where its edge is.</summary>
        private static Vector2 AtEdge(Vector3 way, float edge, float width, float height)
        {
            float x = Math.Max(width / 2 - edge, 0), y = Math.Max(height / 2 - edge, 0);
            float across = Math.Abs(way.x) > 1e-6f ? x / Math.Abs(way.x) : float.PositiveInfinity, up = Math.Abs(way.y) > 1e-6f ? y / Math.Abs(way.y) : float.PositiveInfinity;
            float far = Math.Min(across, up);
            // Straight ahead or behind: any place on the edge is as good.
            return float.IsInfinity(far) ? new Vector2(width / 2, height / 2 - y) : new Vector2(width / 2 + way.x * far, height / 2 + way.y * far);
        }

        /// <summary>How far a value is from one to another, from 0 to 1.</summary>
        internal static float Part(float from, float to, float value) => from == to ? (value < from ? 0 : 1) : Mathf.Clamp01((value - from) / (to - from));
    }
}
