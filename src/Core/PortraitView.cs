using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Where a camera stands to picture a golfer, and where in its picture their head and shoulders are. Places are in metres
    /// from their own feet, turned as they are. All goes by how high the head is over the ground, so that it doesn't matter
    /// how big the game makes its golfers.
    /// </summary>
    internal readonly struct PortraitView
    {
        /// <summary>
        /// How far away the camera is. The shaders fade a player whom the camera comes closer to than 2.5 m, and from further
        /// away a face looks less like through a door viewer.
        /// </summary>
        private const float Distance = 5;
        /// <summary>How far to the side of their nose it stands, in degrees, so that they look to the left in the picture.</summary>
        private const float Side = -25;
        /// <summary>What there is to see over the head's joint and under the shoulders. Of that the best part is cut out.</summary>
        private const float Above = 1, Below = .25f;
        private const float LowestHead = .2f, HighestHead = 10;

        internal readonly Vector3 At;
        internal readonly Quaternion Facing;
        /// <summary>From the top to the bottom, in degrees. The picture is a square.</summary>
        internal readonly float FieldOfView;
        /// <summary>In pixels of the picture, from its bottom left.</summary>
        internal readonly Vector2 Head, Shoulders;
        /// <summary>How many of its pixels are as much as the head is over the ground.</summary>
        internal readonly float Unit;

        private PortraitView(Vector3 head, Vector3 shoulders)
        {
            float top = head.y * (1 + Above), bottom = shoulders.y - head.y * Below, half = (top - bottom) / 2;
            double turn = Side * (Math.PI / 180);
            var away = new Vector3((float)Math.Sin(turn), 0, (float)Math.Cos(turn));
            At = new Vector3(head.x, (top + bottom) / 2, head.z) + away * Distance;
            Facing = Rotation.FromAngles(180 + Side, 0);
            FieldOfView = (float)(2 * Math.Atan(half / Distance) * (180 / Math.PI));
            float pixels = PortraitPicture.Shot / 2f / half;
            Unit = pixels * head.y;
            Head = Seen(head, At, away, pixels);
            Shoulders = Seen(shoulders, At, away, pixels);
        }

        internal static PortraitView Of(Vector3 head, Vector3 leftShoulder, Vector3 rightShoulder)
        {
            Vector3 shoulders = (leftShoulder + rightShoulder) / 2;
            float off = Math.Max(Math.Abs(head.x), Math.Abs(head.z));
            // Said so that what isn't a number is wrong, too.
            if (!(head.y > LowestHead && head.y < HighestHead && shoulders.y > 0 && shoulders.y < head.y && off < head.y))
                throw new InvalidOperationException(FormattableString.Invariant($"The head is at {head.x:F2}, {head.y:F2}, {head.z:F2} and the shoulders are {shoulders.y:F2} high."));
            return new PortraitView(head, shoulders);
        }

        /// <param name="away">From what is pictured to the camera.</param>
        /// <param name="pixels">For each metre at the distance of the head.</param>
        private static Vector2 Seen(Vector3 place, Vector3 camera, Vector3 away, float pixels)
        {
            Vector3 from = place - camera;
            float scale = pixels * Distance / -Vector3.Dot(from, away);
            return new Vector2(PortraitPicture.Shot / 2f + scale * (from.z * away.x - from.x * away.z), PortraitPicture.Shot / 2f + scale * from.y);
        }
    }
}
