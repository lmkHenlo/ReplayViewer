using System;
using UnityEngine;
using static System.FormattableString;

namespace ReplayViewer
{
    /// <summary>
    /// A golfer's head and shoulders on nothing, cut out of two shots by the same camera, one on black and one on white. What
    /// is the same in both is solid, and what is as different as the two grounds isn't there. So it doesn't matter what the
    /// game's shaders leave as alpha. The one on white can be worked out, too (<see cref="PortraitMask"/>). It says itself
    /// whether it is good enough to be shown.
    /// </summary>
    internal sealed class PortraitPicture
    {
        /// <summary>As big as on a card on a screen of 2560 x 1440.</summary>
        internal const int Width = 176, Height = 123;
        /// <summary>How wide and high a shot is, and what one takes, with a byte for red, green, blue and alpha.</summary>
        internal const int Shot = 512, ShotBytes = Shot * Shot * 4;

        /// <summary>Free over the head, as a part of the picture's height.</summary>
        private const float Margin = .04f;
        // As parts of how high the head is over the ground: what is seen below the shoulders, how much is seen in all, and
        // how far the middle may be from the head.
        private const float Chest = .18f, Least = .6f, Most = 1.2f, Aside = .15f;

        /// <summary>From here on a picture is one, as parts of it and of full light.</summary>
        private const float LeastFilled = .1f, MostFilled = .97f, LeastLight = .1f, MostOdd = .2f, MostSeeThrough = 1 / 3f;
        /// <summary>
        /// How much of the shots' edge can be something and it is still a hat that reaches it. One that never ends takes .17 of
        /// it, and a ground that is dark all along one side .3.
        /// </summary>
        private const float MostEdge = .2f;
        /// <summary>By how much alpha can differ between the colours and it is still the same.</summary>
        private const float SameAlpha = .1f;
        /// <summary>Less than this isn't seen.</summary>
        private const float Trace = .02f;
        /// <summary>
        /// From here on a part is solid. The game's shade in creases has noise in it, which differs between the two shots, and the
        /// card would shine through there.
        /// </summary>
        private const float Solid = .9f;
        /// <summary>The brightest hundredth is raised to this when it is darker, as it is shown, and by how much light at most.</summary>
        private const float BrightEnough = .75f, MostRaised = 3;
        /// <summary>Between the two shots, as they are saved: from here on more is ground than golfer.</summary>
        private const int HalfClear = 128;

        private static readonly float[] Light = MakeLight();
        /// <summary>What light is as a byte, in small steps.</summary>
        private static readonly byte[] Bytes = MakeBytes();

        /// <summary>With a byte for red, green, blue and alpha, row by row from the bottom, like all of Unity's.</summary>
        internal readonly byte[] Pixels = new byte[Width * Height * 4];
        /// <summary>Why it can't be shown, or null when it can.</summary>
        internal string Problem { get; private set; }
        /// <summary>How much of it isn't clear, how bright that is on average, how bright the brightest hundredth, and how much of it differs in more than the ground.</summary>
        internal float Filled { get; private set; }
        internal float Brightness { get; private set; }
        internal float Brightest { get; private set; }
        internal float Odd { get; private set; }
        /// <summary>How much is neither solid nor clear, as a part of what is filled. A rim is always there.</summary>
        internal float SeeThrough { get; private set; }
        /// <summary>By how much more light it is shown than it was taken with. The brightness is how it was taken.</summary>
        internal float Raised { get; private set; } = 1;
        /// <summary>How much of a shot it is, in its pixels.</summary>
        internal float High { get; private set; }
        /// <summary>How much of the shots' edge isn't clear, around the head, where only a hat can reach.</summary>
        internal float Edge { get; private set; }

        private readonly byte[] _black, _white;
        private readonly bool _linear;

        private PortraitPicture(byte[] black, byte[] white, bool linear)
        {
            _black = black;
            _white = white;
            _linear = linear;
        }

        /// <param name="linear">The screen mixes light, and not the numbers that are saved.</param>
        /// <param name="wrong">What is known to be wrong with the shots, or null.</param>
        internal static PortraitPicture Make(byte[] onBlack, byte[] onWhite, in PortraitView view, bool linear, string wrong = null)
        {
            var picture = new PortraitPicture(onBlack, onWhite, linear);
            Rect frame = picture.Find(view, out string problem);
            picture.High = frame.height;
            picture.Cut(frame);
            picture.Problem = problem ?? wrong ?? picture.Judge();
            if (picture.Problem == null)
                picture.Raise();
            picture.Spread();
            return picture;
        }

        /// <summary>For the check report.</summary>
        internal string Words() => Invariant($"{Filled * 100:F0}% filled, brightness {Brightness * 100:F0}% (at most {Brightest * 100:F0}%){(Raised > 1 ? Invariant($", raised by {Raised:F1}") : "")}, {High:F0} of {Shot} high, {Odd * 100:F0}% odd, {SeeThrough * 100:F0}% see-through, {Edge * 100:F0}% of its edge isn't clear");

        // ---- which part of the shots ----

        private bool IsSolid(int x, int y)
        {
            int green = (y * Shot + x) * 4 + 1;
            return _white[green] - _black[green] < HalfClear;
        }

        /// <summary>The part with the head, all that is on it and the shoulders. With a problem, it is where they should be.</summary>
        private Rect Find(in PortraitView view, out string problem)
        {
            problem = null;
            int head = Mathf.Clamp((int)view.Head.y, 0, Shot - 1), top = -1, left = Shot, right = -1;
            for (int y = Shot - 1; y >= 0 && top < 0; y--)
            {
                int solid = 0;
                for (int x = 0; x < Shot; x += 2)
                    if (IsSolid(x, y))
                        solid++;
                // One alone may be a mistake.
                if (solid > 1)
                    top = y;
            }
            for (int y = top; y >= head; y -= 2)
                for (int x = 0; x < Shot; x += 2)
                    if (IsSolid(x, y))
                    {
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                    }
            Edge = EdgeFrom(head);
            if (top < 0)
                problem = "it is empty";
            else if (Edge > MostEdge)
                problem = "its background isn't clear";
            if (problem != null || right < 0)
            {
                top = (int)(view.Head.y + view.Unit / 2);
                left = right = (int)view.Head.x;
            }

            float bottom = view.Shoulders.y - Chest * view.Unit;
            float high = (top + 1 - bottom) / (1 - Margin), wide = (right + 1 - left) / (1 - 2 * Margin);
            high = Mathf.Clamp(Math.Max(high, wide * Height / Width), Least * view.Unit, Most * view.Unit);
            wide = high * Width / Height;
            float middle = Mathf.Clamp((left + right + 1) / 2f, view.Head.x - Aside * view.Unit, view.Head.x + Aside * view.Unit);
            return new Rect(middle - wide / 2, bottom, wide, high);
        }

        private float EdgeFrom(int head)
        {
            int solid = 0, all = 0;
            for (int x = 0; x < Shot; x += 4, all++)
                solid += IsSolid(x, Shot - 1) ? 1 : 0;
            for (int y = head; y < Shot; y += 4, all += 2)
                solid += (IsSolid(0, y) ? 1 : 0) + (IsSolid(Shot - 1, y) ? 1 : 0);
            return (float)solid / all;
        }

        // ---- the picture ----

        /// <summary>Every pixel of the picture is the light of all that it covers of the shots. Outside of them nothing is.</summary>
        private void Cut(Rect frame)
        {
            float step = frame.width / Width;
            var light = new float[6];
            var brightness = new int[256];
            int filled = 0, odd = 0, seeThrough = 0;
            double sum = 0;
            for (int row = 0, to = 0; row < Height; row++)
                for (int column = 0; column < Width; column++, to += 4)
                {
                    Gather(frame.x + column * step, frame.y + row * step, step, light);
                    float red = 1 - light[3] + light[0], green = 1 - light[4] + light[1], blue = 1 - light[5] + light[2];
                    float alpha = Mathf.Clamp01((red + green + blue) / 3);
                    if (Math.Max(red, Math.Max(green, blue)) - Math.Min(red, Math.Min(green, blue)) > SameAlpha || red > 1 + SameAlpha)
                        odd++;
                    if (alpha < Trace)
                        continue;
                    if (alpha >= Solid)
                        alpha = 1;
                    else if (alpha > 1 - Solid)
                        seeThrough++;
                    byte r = Pixels[to] = Encoded(light[0] / alpha), g = Pixels[to + 1] = Encoded(light[1] / alpha), b = Pixels[to + 2] = Encoded(light[2] / alpha);
                    Pixels[to + 3] = (byte)(alpha * 255 + .5f);
                    if (alpha < .5f)
                        continue;
                    filled++;
                    int bright = (r * 54 + g * 183 + b * 19) >> 8;
                    brightness[bright]++;
                    sum += bright;
                }
            Filled = (float)filled / (Width * Height);
            Odd = (float)odd / (Width * Height);
            if (filled == 0)
                return;
            SeeThrough = (float)seeThrough / filled;
            Brightness = (float)(sum / filled / 255);
            int most = 255;
            for (int above = brightness[255]; above < Math.Max(1, filled / 100); above += brightness[most])
                most--;
            Brightest = most / 255f;
        }

        /// <summary>
        /// A golfer in too little light is shown in more. The bytes are the same for every screen, so it goes by the light that
        /// they stand for, however this one mixes.
        /// </summary>
        private void Raise()
        {
            Raised = Mathf.Clamp(Light[(int)(BrightEnough * 255 + .5f)] / Light[(int)(Brightest * 255 + .5f)], 1, MostRaised);
            if (Raised == 1)
                return;
            for (int i = 0; i < Pixels.Length; i++)
                if (i % 4 != 3)
                    Pixels[i] = Bytes[(int)(Math.Min(1, Light[Pixels[i]] * Raised) * (Bytes.Length - 1) + .5f)];
        }

        /// <summary>The average light of a square of both shots: of the three colours on black, then on white.</summary>
        private void Gather(float left, float bottom, float side, float[] light)
        {
            Array.Clear(light, 0, light.Length);
            float covered = 0;
            for (int y = Math.Max(0, (int)Math.Floor(bottom)); y < Shot && y < bottom + side; y++)
            {
                float high = Math.Min(y + 1, bottom + side) - Math.Max(y, bottom);
                for (int x = Math.Max(0, (int)Math.Floor(left)); x < Shot && x < left + side; x++)
                {
                    int at = (y * Shot + x) * 4;
                    // Where nothing is, it is as outside. That is most of a shot.
                    if ((_black[at] | _black[at + 1] | _black[at + 2]) == 0 && (_white[at] & _white[at + 1] & _white[at + 2]) == 255)
                        continue;
                    float part = high * (Math.Min(x + 1, left + side) - Math.Max(x, left));
                    covered += part;
                    light[0] += part * Decoded(_black[at]);
                    light[1] += part * Decoded(_black[at + 1]);
                    light[2] += part * Decoded(_black[at + 2]);
                    light[3] += part * Decoded(_white[at]);
                    light[4] += part * Decoded(_white[at + 1]);
                    light[5] += part * Decoded(_white[at + 2]);
                }
            }
            float all = side * side;
            for (int i = 0; i < 6; i++)
                light[i] = (light[i] + (i < 3 ? 0 : Math.Max(0, all - covered))) / all;
        }

        /// <summary>
        /// What is clear right beside the golfer gets their colour. When the picture is drawn smaller or larger the colours of
        /// neighbours are mixed, and black ones would be seen as a dark line.
        /// </summary>
        private void Spread()
        {
            for (int row = 0, at = 0; row < Height; row++)
                for (int column = 0; column < Width; column++, at += 4)
                {
                    if (Pixels[at + 3] != 0)
                        continue;
                    int red = 0, green = 0, blue = 0, count = 0;
                    for (int y = Math.Max(0, row - 1); y <= Math.Min(Height - 1, row + 1); y++)
                        for (int x = Math.Max(0, column - 1); x <= Math.Min(Width - 1, column + 1); x++)
                        {
                            int from = (y * Width + x) * 4;
                            if (Pixels[from + 3] == 0)
                                continue;
                            red += Pixels[from];
                            green += Pixels[from + 1];
                            blue += Pixels[from + 2];
                            count++;
                        }
                    if (count == 0)
                        continue;
                    Pixels[at] = (byte)(red / count);
                    Pixels[at + 1] = (byte)(green / count);
                    Pixels[at + 2] = (byte)(blue / count);
                }
        }

        private string Judge()
        {
            if (Filled < LeastFilled)
                return "it is nearly empty";
            if (Filled > MostFilled)
                return "it is full to its edges";
            if (Brightest < LeastLight)
                return "it is black";
            if (Odd > MostOdd)
                return "the two shots don't match";
            return SeeThrough > MostSeeThrough ? "it can be seen through" : null;
        }

        // ---- light ----

        /// <summary>As much as it counts for when things are mixed.</summary>
        internal static float Decoded(byte value, bool linear) => linear ? Light[value] : value / 255f;

        internal static byte Encoded(float light, bool linear)
        {
            light = Mathf.Clamp01(light);
            return linear ? Bytes[(int)(light * (Bytes.Length - 1) + .5f)] : (byte)(light * 255 + .5f);
        }

        private float Decoded(byte value) => Decoded(value, _linear);

        private byte Encoded(float light) => Encoded(light, _linear);

        private static float[] MakeLight()
        {
            var light = new float[256];
            for (int i = 0; i < light.Length; i++)
            {
                double value = i / 255.0;
                light[i] = (float)(value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4));
            }
            return light;
        }

        private static byte[] MakeBytes()
        {
            var bytes = new byte[1 << 14];
            for (int i = 0; i < bytes.Length; i++)
            {
                double light = i / (bytes.Length - 1.0);
                bytes[i] = (byte)(255 * (light <= .0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1 / 2.4) - .055) + .5);
            }
            return bytes;
        }
    }
}
