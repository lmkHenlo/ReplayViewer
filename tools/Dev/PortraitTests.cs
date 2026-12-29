using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>The golfers' portraits, from two pictures of the engine to what is on a card.</summary>
    internal static partial class Tests
    {
        private static void PortraitTests()
        {
            PortraitsAreAimed();
            PortraitsAreCutOut();
            PortraitsShowTheHat();
            PortraitsAreChecked();
            PortraitsTellTheirEdge();
            PortraitsByMask();
            MasksAreChecked();
            PortraitsAreSolid();
            DarkPortraitsAreRaised();
            PortraitsAreKept();
            PortraitsOnASheet();
            PortraitsInTheReport();
            ChangesAreTakenBack();
        }

        /// <summary>A golfer made of simple shapes, 1.7 m tall, as a camera sees it: colours and how solid each is, as light.</summary>
        private sealed class MadeUpGolfer
        {
            internal static readonly Vector3 Head = new Vector3(0, 1.05f, 0), Left = new Vector3(-.2f, .95f, 0), Right = new Vector3(.2f, .95f, 0);
            internal static readonly PortraitView View = PortraitView.Of(Head, Left, Right);

            /// <summary>In metres over the ground, how far up the hat goes, and how far to each side.</summary>
            internal float HatTop, HatSide = .3f;
            internal Vector3 Skin = new Vector3(.9f, .55f, .35f), Shirt = new Vector3(.02f, .1f, .8f), Hat = new Vector3(.6f, .02f, .02f);
            /// <summary>What is behind, where 1 is nothing.</summary>
            internal float Clear = 1;
            /// <summary>How much of the ground is seen through the skin, the shirt and the hat, or how much brighter they are in the second shot.</summary>
            internal Vector3 Through;
            internal bool IsThere = true;

            /// <summary>The colour at a place across and up, in metres, or null for nothing.</summary>
            private (Vector3 Colour, float Through)? At(float x, float y)
            {
                if (!IsThere)
                    return null;
                if (HatTop > 0 && y > 1.6f && y < HatTop && Math.Abs(x) < HatSide)
                    return (Hat, Through.z);
                if (x * x + (y - 1.35f) * (y - 1.35f) < .35f * .35f)
                    return (Skin, Through.x);
                return y < 1 && Math.Abs(x) < .3f ? (Shirt, Through.y) : ((Vector3, float)?)null;
            }

            /// <param name="ground">0 for black and 1 for white.</param>
            internal byte[] On(float ground)
            {
                var shot = new byte[PortraitPicture.ShotBytes];
                float perMetre = View.Unit / Head.y;
                for (int row = 0, i = 0; row < PortraitPicture.Shot; row++)
                    for (int column = 0; column < PortraitPicture.Shot; column++, i += 4)
                    {
                        var (colour, through) = At((column + .5f - View.Head.x) / perMetre, Head.y + (row + .5f - View.Head.y) / perMetre) ?? (Vector3.zero, Clear);
                        Vector3 light = colour + Vector3.one * (ground * through);
                        for (int c = 0; c < 3; c++)
                            shot[i + c] = Encoded(light[c]);
                        // What the engine leaves there is nobody's business.
                        shot[i + 3] = (byte)(i * 7);
                    }
                return shot;
            }

            internal PortraitPicture Picture(bool linear = true) => PortraitPicture.Make(On(0), On(1), View, linear);

            /// <summary>White where nothing is and black where they are, as the engine draws it.</summary>
            /// <param name="rim">What it is in the outermost pixels of what isn't clear.</param>
            /// <param name="hasHat">A hat of glass isn't in it.</param>
            internal byte[] Mask(byte rim = 0, bool hasHat = true)
            {
                var there = new bool[PortraitPicture.Shot * PortraitPicture.Shot];
                float perMetre = View.Unit / Head.y;
                for (int i = 0; i < there.Length; i++)
                {
                    float x = (i % PortraitPicture.Shot + .5f - View.Head.x) / perMetre, y = Head.y + (i / PortraitPicture.Shot + .5f - View.Head.y) / perMetre;
                    there[i] = At(x, y) is (Vector3, float) part && (hasHat || part.Colour != Hat);
                }
                var mask = new byte[PortraitPicture.ShotBytes];
                for (int i = 0; i < there.Length; i++)
                {
                    bool isRim = there[i] && (!there[i - 1] || !there[i + 1]);
                    for (int c = 0; c < 4; c++)
                        mask[i * 4 + c] = there[i] ? isRim ? rim : (byte)0 : (byte)255;
                }
                return mask;
            }
        }

        private static byte[] UpsideDown(byte[] shot)
        {
            const int row = PortraitPicture.Shot * 4;
            return Enumerable.Range(0, PortraitPicture.Shot).SelectMany(y => shot.Skip((PortraitPicture.Shot - 1 - y) * row).Take(row)).ToArray();
        }

        private static PortraitPicture ByMask(byte[] onBlack, byte[] mask, out PortraitMask by, bool linear = true)
        {
            by = PortraitMask.Fill(onBlack, mask, linear);
            return PortraitPicture.Make(onBlack, mask, MadeUpGolfer.View, linear, by.Problem);
        }

        private static byte Encoded(float light) => (byte)Math.Round(255 * (light <= .0031308f ? light * 12.92 : 1.055 * Math.Pow(light, 1 / 2.4) - .055));

        private static bool IsNear(float a, float b, float off) => Math.Abs(a - b) <= off;

        private static void PortraitsAreAimed()
        {
            PortraitView view = MadeUpGolfer.View;
            Rotation.Angles(view.Facing, out float yaw, out float pitch);
            Check(IsNear(Math.Abs(yaw), 155, .01f) && IsNear(pitch, 0, .01f), $"the camera stands before them, a little to the side, and looks straight: {yaw}, {pitch}");
            Vector3 way = view.Facing * Vector3.forward;
            Vector3 across = Vector3.Cross(Vector3.up, way);
            Check(Vector3.Dot(across, Vector3.forward) < -.3f, "they look to the left in the picture, where their strokes are");
            Check(view.At.z > 4 && IsNear(new Vector2(view.At.x, view.At.z).magnitude, 5, .01f), "it is too far away for the shaders to fade them, which begins at 2.5 m: " + view.At);
            Check(IsNear(view.Head.x, PortraitPicture.Shot / 2f, .01f) && view.Head.y > view.Shoulders.y && view.Shoulders.y > .1f * PortraitPicture.Shot, $"the head is in the middle, and there is room below the shoulders: {view.Head}, {view.Shoulders}");
            float top = view.Head.y + view.Unit;
            Check(IsNear(top, PortraitPicture.Shot, 1), "there is room for a hat as high again as the head is over the ground: " + top);

            // As the engine would see the two places.
            float zoom = PortraitPicture.Shot / 2f / Mathf.Tan(view.FieldOfView / 2 * Mathf.Deg2Rad);
            Vector3 to = MadeUpGolfer.Head - view.At;
            float up = PortraitPicture.Shot / 2f + zoom * to.y / Vector3.Dot(to, way);
            Check(IsNear(up, view.Head.y, .5f), $"the head is where the lens puts it: {up}, {view.Head.y}");

            PortraitView small = PortraitView.Of(MadeUpGolfer.Head / 2, MadeUpGolfer.Left / 2, MadeUpGolfer.Right / 2);
            Check(IsNear(small.Head.y, view.Head.y, 1) && IsNear(small.Unit, view.Unit, 1), "one half as tall looks the same");
            foreach ((Vector3 head, Vector3 left, Vector3 right, string what) in new[]
                     {
                         (Vector3.zero, Vector3.zero, Vector3.zero, "at their feet"), (new Vector3(0, float.NaN, 0), Vector3.zero, Vector3.zero, "nowhere"),
                         (new Vector3(0, 1, 0), new Vector3(0, 1.5f, 0), new Vector3(0, 1.5f, 0), "below the shoulders"), (new Vector3(0, 90, 0), Vector3.zero, Vector3.zero, "90 m up")
                     })
                Check(Throws(() => PortraitView.Of(head, left, right)), "no picture is taken of a head " + what);
        }

        private static bool Throws(Action what)
        {
            try
            {
                what();
                return false;
            }
            catch (InvalidOperationException)
            {
                return true;
            }
        }

        private static (byte R, byte G, byte B, byte A) PixelAt(PortraitPicture picture, int x, int fromTop)
        {
            int i = ((PortraitPicture.Height - 1 - fromTop) * PortraitPicture.Width + x) * 4;
            return (picture.Pixels[i], picture.Pixels[i + 1], picture.Pixels[i + 2], picture.Pixels[i + 3]);
        }

        private static void PortraitsAreCutOut()
        {
            var golfer = new MadeUpGolfer();
            PortraitPicture picture = golfer.Picture();
            Check(picture.Problem == null && picture.Pixels.Length == 176 * 123 * 4, "a golfer can be shown: " + picture.Problem);
            int middle = PortraitPicture.Width / 2;
            var face = PixelAt(picture, middle, 50);
            Check(face.A == 255 && Math.Abs(face.R - Encoded(golfer.Skin.x)) <= 1 && Math.Abs(face.G - Encoded(golfer.Skin.y)) <= 1 && Math.Abs(face.B - Encoded(golfer.Skin.z)) <= 1, "the face is solid and has its own colour: " + face);
            Check(PixelAt(picture, 2, 2).A == 0 && PixelAt(picture, 173, 2).A == 0 && PixelAt(picture, 2, 60).A == 0, "around it is nothing");
            Check(PixelAt(picture, middle, PortraitPicture.Height - 1).A == 255 && PixelAt(picture, middle, PortraitPicture.Height - 1).B > 200, "the shirt goes down to the edge");
            int first = Enumerable.Range(0, PortraitPicture.Height).First(row => PixelAt(picture, middle, row).A > 128);
            Check(first >= 2 && first <= 9, "a little is free over the head: " + first);
            int across = Enumerable.Range(0, PortraitPicture.Width).Count(x => PixelAt(picture, x, 50).A > 128);
            Check(across > 60 && across < 130, "the head has most of the height: " + across);
            // At the rim, the colour stays that of the head, whatever it was mixed with.
            var rim = Enumerable.Range(0, PortraitPicture.Width).Select(x => PixelAt(picture, x, 40)).Where(p => p.A > 40 && p.A < 215).ToList();
            Check(rim.Count > 0 && rim.All(p => Math.Abs(p.R - Encoded(golfer.Skin.x)) < 12 && Math.Abs(p.B - Encoded(golfer.Skin.z)) < 12), "its rim is see-through and has the same colour: " + string.Join(" ", rim));
            var beside = Enumerable.Range(1, PortraitPicture.Width - 2).Where(x => PixelAt(picture, x, 40).A == 0 && (PixelAt(picture, x - 1, 40).A > 0 || PixelAt(picture, x + 1, 40).A > 0)).Select(x => PixelAt(picture, x, 40)).ToList();
            Check(beside.Count == 2 && beside.All(p => p.R > 180), "so has what is right beside it, or a dark line would show when the picture is made smaller: " + string.Join(" ", beside));
            Check(picture.Filled > .3f && picture.Filled < .8f && picture.Brightest > .75f && picture.Brightest < .85f && picture.Odd == 0 && picture.SeeThrough > 0 && picture.SeeThrough < .1f && picture.Raised == 1 && !picture.Words().Contains("raised"), $"what the report says: {picture.Words()}");

            // The engine's own alpha is never looked at.
            byte[] black = golfer.On(0), white = golfer.On(1);
            for (int i = 3; i < black.Length; i += 4)
                black[i] = white[i] = 0;
            Check(PortraitPicture.Make(black, white, MadeUpGolfer.View, true).Pixels.SequenceEqual(picture.Pixels), "what the engine leaves as alpha changes nothing");
            byte[] half = golfer.On(1);
            for (int i = 0; i < half.Length; i++)
                half[i] = (byte)((black[i] + half[i]) / 2);
            PortraitPicture plain = PortraitPicture.Make(golfer.On(0), half, MadeUpGolfer.View, false);
            Check(PixelAt(plain, 2, 2).A > 100, "without linear light the numbers are taken as they are");
        }

        private static void PortraitsShowTheHat()
        {
            PortraitPicture none = new MadeUpGolfer().Picture(), high = new MadeUpGolfer { HatTop = 1.95f }.Picture(), tower = new MadeUpGolfer { HatTop = 2.6f }.Picture(), wide = new MadeUpGolfer { HatTop = 1.8f, HatSide = .62f }.Picture();
            int middle = PortraitPicture.Width / 2;
            Check(high.Problem == null && PixelAt(high, middle, 0).A == 0 && PixelAt(high, middle, 12).R > 180 && high.High > none.High, $"a high hat is all in the picture, which is taken from further away: {none.High}, {high.High}");
            Check(tower.Problem == null && PixelAt(tower, middle, 0).A == 255 && PixelAt(tower, middle, 85).G > 150 && tower.High < 1.6f * none.High, $"one that never ends is cut, so that there is a face: {tower.High}, {PixelAt(tower, middle, 85)}");
            int row = Enumerable.Range(0, PortraitPicture.Height).First(y => PixelAt(wide, middle, y).A > 128) + 3;
            Check(wide.Problem == null && PixelAt(wide, 2, row).A == 0 && PixelAt(wide, 173, row).A == 0, "a wide brim has room, too");
        }

        private static void PortraitsAreChecked()
        {
            string Why(MadeUpGolfer golfer) => golfer.Picture().Problem;
            Check(Why(new MadeUpGolfer { IsThere = false }) == "it is empty", "one with nobody in it: " + Why(new MadeUpGolfer { IsThere = false }));
            Check(Why(new MadeUpGolfer { Clear = 0 }) == "its background isn't clear", "one whose background is the same both times: " + Why(new MadeUpGolfer { Clear = 0 }));
            var dark = new MadeUpGolfer { Skin = Vector3.zero, Shirt = Vector3.zero };
            Check(Why(dark) == "it is black", "one without light: " + Why(dark));
            var night = new MadeUpGolfer { Skin = Vector3.one * .02f, Shirt = Vector3.one * .004f };
            Check(Why(night) == null, "someone all in dark clothes is no mistake: " + Why(night));
            byte[] gone = new byte[PortraitPicture.ShotBytes];
            Check(PortraitPicture.Make(gone, gone, MadeUpGolfer.View, true).Problem == "its background isn't clear", "a camera that did nothing");
            var random = new System.Random(4);
            byte[] noise = new byte[PortraitPicture.ShotBytes], more = new byte[PortraitPicture.ShotBytes];
            random.NextBytes(noise);
            random.NextBytes(more);
            Check(PortraitPicture.Make(noise, more, MadeUpGolfer.View, true).Problem != null, "noise");
            // A speck where the head would be.
            byte[] black = new MadeUpGolfer { IsThere = false }.On(0), white = new MadeUpGolfer { IsThere = false }.On(1);
            for (int y = 300; y < 306; y++)
                for (int x = 250; x < 262; x++)
                    white[(y * PortraitPicture.Shot + x) * 4] = white[(y * PortraitPicture.Shot + x) * 4 + 1] = white[(y * PortraitPicture.Shot + x) * 4 + 2] = 0;
            Check(PortraitPicture.Make(black, white, MadeUpGolfer.View, true).Problem == "it is nearly empty", "a speck");
            // The second one was taken of something else.
            byte[] other = new MadeUpGolfer { Skin = new Vector3(.1f, .9f, .1f), Shirt = new Vector3(.9f, .1f, .1f) }.On(1);
            Check(PortraitPicture.Make(new MadeUpGolfer().On(0), other, MadeUpGolfer.View, true).Problem == "the two shots don't match", "two that don't belong together");
        }

        /// <summary>A ground that is dirty along a part of it can't be cut away, and a hat may reach it.</summary>
        private static void PortraitsTellTheirEdge()
        {
            PortraitPicture clean = new MadeUpGolfer().Picture(), closed = new MadeUpGolfer { Clear = 0 }.Picture();
            Check(clean.Edge == 0 && closed.Edge == 1 && clean.Words().EndsWith("0% of its edge isn't clear") && closed.Words().EndsWith("100% of its edge isn't clear"), $"how much of the edge is something: {clean.Words()} / {closed.Words()}");
            // As the game's ambient occlusion could leave it: black all along one side, however narrow.
            foreach (int wide in new[] { 100, 4 })
            {
                byte[] white = new MadeUpGolfer().On(1);
                for (int i = 0; i < white.Length; i += 4)
                    if (i / 4 % PortraitPicture.Shot < wide)
                        white[i] = white[i + 1] = white[i + 2] = 0;
                PortraitPicture dirty = PortraitPicture.Make(new MadeUpGolfer().On(0), white, MadeUpGolfer.View, true);
                Check(dirty.Edge > .25f && dirty.Edge < .5f && dirty.Problem == "its background isn't clear", $"a part of it, {wide} wide: {dirty.Problem}, {dirty.Words()}");
            }
            PortraitPicture brim = new MadeUpGolfer { HatTop = 1.8f, HatSide = .75f }.Picture();
            Check(brim.Edge > .1f && brim.Problem == null, $"a thick brim that reaches both sides is no mistake: {brim.Problem}, {brim.Words()}");
        }

        /// <summary>Without a shot on white: a mask says where they are, and the one on black what they look like.</summary>
        private static void PortraitsByMask()
        {
            var golfer = new MadeUpGolfer { HatTop = 1.9f };
            PortraitPicture shots = golfer.Picture(), picture = ByMask(golfer.On(0), golfer.Mask(), out PortraitMask by);
            Check(picture.Problem == null && !by.IsUpsideDown && by.Fit == 1, $"a golfer by a mask can be shown: {picture.Problem}, {by.Fit}");
            Check(Enumerable.Range(0, shots.Pixels.Length).All(i => Math.Abs(shots.Pixels[i] - picture.Pixels[i]) <= 1) && picture.High == shots.High, "and is the same as by two shots");
            PortraitPicture numbers = ByMask(golfer.On(0), golfer.Mask(), out _, false);
            Check(numbers.Problem == null && PixelAt(numbers, 88, 60).A == 255 && PixelAt(numbers, 2, 2).A == 0, "also where the screen mixes numbers");

            // The rim of a mask can be in between, and stands for light.
            byte[] soft = golfer.Mask(Encoded(.5f)), black = golfer.On(0);
            PortraitMask.Fill(black, soft, true);
            int rim = Enumerable.Range(0, PortraitPicture.Shot).Select(x => (330 * PortraitPicture.Shot + x) * 4).First(i => black[i] > 0);
            Check(Math.Abs(soft[rim + 2] - Encoded(golfer.Skin.z + .5f)) <= 2 && soft[rim - 4] == 255 && soft[rim + 8] == black[rim + 8], $"half of it is half of the white, as light: {soft[rim + 2]}");

            // Glass isn't in the mask. What light it has is seen.
            var glass = new MadeUpGolfer { HatTop = 1.9f, Hat = new Vector3(.5f, .5f, .5f) };
            PortraitPicture halo = ByMask(glass.On(0), glass.Mask(hasHat: false), out by);
            var seen = PixelAt(halo, 88, 12);
            Check(halo.Problem == null && Math.Abs(seen.A - 128) <= 3 && seen.R > 250 && PixelAt(halo, 88, 70).A == 255 && by.Fit < 1 && !by.IsUpsideDown, $"what isn't in the mask is as solid as it is bright: {seen}, {halo.Problem}");
        }

        /// <summary>Nobody can say before the game runs it which way up a mask comes out, or whether it does at all.</summary>
        private static void MasksAreChecked()
        {
            var golfer = new MadeUpGolfer();
            PortraitPicture right = ByMask(golfer.On(0), golfer.Mask(), out _), turned = ByMask(golfer.On(0), UpsideDown(golfer.Mask()), out PortraitMask by);
            Check(by.IsUpsideDown && by.Fit == 1 && turned.Problem == null && turned.Pixels.SequenceEqual(right.Pixels), $"one that is upside down is turned: {by.IsUpsideDown}, {turned.Problem}");
            string Why(byte[] black, byte[] mask) => ByMask(black, mask, out _).Problem;
            byte[] nothing = Enumerable.Repeat((byte)255, PortraitPicture.ShotBytes).ToArray(), all = new byte[PortraitPicture.ShotBytes];
            Check(Why(golfer.On(0), (byte[])nothing.Clone()) == "the mask doesn't fit", "one with nobody in it");
            Check(Why(golfer.On(0), all) == "its background isn't clear", "one that is all somebody");
            Check(Why(new MadeUpGolfer { IsThere = false }.On(0), (byte[])nothing.Clone()) == "it is empty", "nobody in either");
            Check(Why(new MadeUpGolfer { IsThere = false }.On(0), golfer.Mask()) == "the mask doesn't fit", "somebody without any light");
            // As wide as a golfer, and beside them.
            var beside = new byte[PortraitPicture.ShotBytes];
            byte[] mask = golfer.Mask();
            for (int i = 0; i < beside.Length; i++)
                beside[i] = mask[i / (PortraitPicture.Shot * 4) * (PortraitPicture.Shot * 4) + (i + 90 * 4) % (PortraitPicture.Shot * 4)];
            PortraitPicture off = ByMask(golfer.On(0), beside, out by);
            Check(off.Problem == "the mask doesn't fit" && by.Fit < .5f && !by.IsUpsideDown, $"one that is somewhere else: {off.Problem}, {by.Fit}");
            PortraitPicture dark = ByMask(new MadeUpGolfer { Shirt = Vector3.one * .02f }.On(0), golfer.Mask(), out by);
            Check(dark.Problem == null && by.Fit == 1, $"dark clothes have light enough to tell: {by.Fit}, {dark.Problem}");
        }

        /// <summary>The two shots differ a little everywhere, as the game's shade in the creases has noise in it, and nobody can be seen through for that.</summary>
        private static void PortraitsAreSolid()
        {
            int Solid(PortraitPicture picture) => Enumerable.Range(0, PortraitPicture.Width * PortraitPicture.Height).Count(i => picture.Pixels[i * 4 + 3] == 255);
            PortraitPicture clean = new MadeUpGolfer().Picture(), noisy = new MadeUpGolfer { Through = Vector3.one * .08f }.Picture();
            Check(noisy.Problem == null && Solid(noisy) > .97f * Solid(clean) && noisy.SeeThrough < .1f, $"a little brighter in the second shot is as solid as ever: {Solid(noisy)} and {Solid(clean)}, {noisy.Words()}");
            PortraitPicture ghost = new MadeUpGolfer { Skin = new Vector3(.6f, .4f, .3f), Shirt = new Vector3(.02f, .1f, .6f), Through = Vector3.one * .3f }.Picture();
            Check(ghost.Problem == "it can be seen through" && ghost.Odd == 0 && ghost.SeeThrough > .9f && ghost.Words().Contains($"{ghost.SeeThrough * 100:F0}% see-through"), $"one who can be seen through isn't shown: {ghost.Problem}, {ghost.Words()}");
            PortraitPicture veil = new MadeUpGolfer { HatTop = 1.8f, Through = new Vector3(0, 0, .5f) }.Picture();
            Check(veil.Problem == null && veil.SeeThrough > clean.SeeThrough + .02f && veil.SeeThrough < 1 / 3f && Solid(veil) > 0, $"a veil is no mistake, and is told: {veil.Problem}, {veil.Words()}");
            PortraitPicture head = new MadeUpGolfer { Skin = new Vector3(.6f, .4f, .3f), Through = new Vector3(.4f, 0, 0) }.Picture();
            Check(head.Problem == "it can be seen through", $"with a head like that it is one: {head.Words()}");
        }

        /// <summary>Whether the golfer's own light works can only be seen in the game. If it doesn't, the picture is dark.</summary>
        private static void DarkPortraitsAreRaised()
        {
            var golfer = new MadeUpGolfer();
            PortraitPicture bright = golfer.Picture(), dim = new MadeUpGolfer { Skin = golfer.Skin * .5f, Shirt = golfer.Shirt * .5f }.Picture();
            int middle = PortraitPicture.Width / 2;
            var face = PixelAt(dim, middle, 50);
            float shown = (face.R * 54 + face.G * 183 + face.B * 19) / 256f / 255;
            Check(dim.Problem == null && dim.Raised > 1.5f && dim.Raised < 2 && IsNear(shown, .75f, .01f), $"a dark one is raised until its brightest is as bright as it has to be: {shown}, {dim.Words()}");
            float by = dim.Raised * .5f;
            Check(Math.Abs(face.R - Encoded(golfer.Skin.x * by)) <= 2 && Math.Abs(face.B - Encoded(golfer.Skin.z * by)) <= 2 && Math.Abs(PixelAt(dim, middle, PortraitPicture.Height - 1).B - Encoded(golfer.Shirt.z * by)) <= 2, "all of it by as much light, so that the colours stay: " + face);
            Check(dim.Brightest < .65f && dim.Words().Contains(FormattableString.Invariant($"{dim.Brightest * 100:F0}%), raised by {dim.Raised:F1}")), "the report says how dark it was and by how much: " + dim.Words());
            Check(Enumerable.Range(0, PortraitPicture.Width * PortraitPicture.Height).All(i => dim.Pixels[i * 4 + 3] == bright.Pixels[i * 4 + 3]), "what is clear stays so");
            var beside = Enumerable.Range(1, PortraitPicture.Width - 2).Where(x => PixelAt(dim, x, 40).A == 0 && PixelAt(dim, x + 1, 40).A > 0).Select(x => PixelAt(dim, x, 40)).ToList();
            Check(beside.Count == 1 && Math.Abs(beside[0].R - face.R) < 12, "and what is right beside it has the raised colour, too: " + string.Join(" ", beside));

            var night = new MadeUpGolfer { Skin = Vector3.one * .02f, Shirt = Vector3.one * .004f };
            PortraitPicture most = night.Picture();
            Check(most.Problem == null && most.Raised == 3 && Math.Abs(PixelAt(most, middle, 50).G - Encoded(.06f)) <= 2, "by 3 at most, so that somebody in the dark stays dark: " + most.Words());
            PortraitPicture black = new MadeUpGolfer { Skin = Vector3.one * .005f, Shirt = Vector3.zero }.Picture();
            Check(black.Problem == "it is black" && black.Raised == 1 && PixelAt(black, middle, 50).G <= Encoded(.005f) + 1, "black is black before that: " + black.Words());
            var white = new MadeUpGolfer { Skin = Vector3.one };
            Check(white.Picture().Raised == 1 && PixelAt(white.Picture(), middle, 50).G == 255, "and a bright one is left alone");
            PortraitPicture numbers = new MadeUpGolfer { Skin = golfer.Skin * .5f, Shirt = golfer.Shirt * .5f }.Picture(false);
            Check(IsNear(numbers.Raised, dim.Raised, .1f), $"however the screen mixes, what is saved is raised as light: {numbers.Raised}, {dim.Raised}");
        }

        private static void PortraitsAreKept()
        {
            const int Hair = 1, Hat = 2;
            var one = new Outfit { Skin = 3 };
            one.Keys[Hat] = new string('a', 32);
            var same = new Outfit { Skin = 3 };
            same.Keys[Hat] = new string('a', 32);
            Check(PortraitBook<string>.KeyOf(one, 1) == PortraitBook<string>.KeyOf(same, 1), "the same outfit has the same portrait");
            same.Keys[OutfitParts.GolfBall] = new string('b', 32);
            same.Keys[OutfitParts.ScoreEffect] = same.Keys[OutfitParts.Club] = new string('c', 32);
            same.VictoryDance = 7;
            Check(PortraitBook<string>.KeyOf(one, 1) == PortraitBook<string>.KeyOf(same, 1), "whatever ball, club, dance and effect belong to it, which aren't in the picture");
            var others = new List<string> { PortraitBook<string>.KeyOf(one, 1), PortraitBook<string>.KeyOf(one, 2) };
            same = new Outfit { Skin = 4 };
            same.Keys[Hat] = new string('a', 32);
            others.Add(PortraitBook<string>.KeyOf(same, 1));
            same.Skin = 3;
            same.Variations[Hat] = -1;
            others.Add(PortraitBook<string>.KeyOf(same, 1));
            same.Variations[Hat] = 0;
            (same.Keys[Hat], same.Keys[Hair]) = ("", same.Keys[Hat]);
            others.Add(PortraitBook<string>.KeyOf(same, 1));
            Check(others.Distinct().Count() == others.Count, "team, skin, variation and place make another");

            var gone = new List<string>();
            var book = new PortraitBook<string>(3, gone.Add);
            book.NewHole();
            foreach (string key in new[] { "a", "b", "c" })
                Check(!book.Find(key, out _) && book.Keep(key, "of " + key), key + " is kept");
            Check(!book.Keep("d", "of d") && gone.SequenceEqual(new[] { "of d" }), "one that has no place is let go of at once, and those of this hole stay");
            book.NewHole();
            Check(book.Find("b", out string found) && found == "of b" && book.Keep("d", "of d") && gone.Last() == "of a", "in the next hole one that isn't there any more makes room");
            Check(book.Keep("e", "of e") && gone.Last() == "of c" && !book.Keep("f", "of f") && book.Find("b", out _), "and never one that is");
            Check(book.Keep("d", null) && book.Find("d", out found) && found == null && gone.Last() == "of d", "that one can't be made is kept, too");
            gone.Clear();
            book.Clear();
            Check(gone.OrderBy(x => x).SequenceEqual(new[] { "of b", "of e" }) && !book.Find("b", out _), "at the end all are let go of: " + string.Join(", ", gone));
        }

        private static void PortraitsOnASheet()
        {
            var sheet = new PortraitSheet();
            Check(sheet.Count == 0 && sheet.Png() == null, "no sheet without a portrait");
            var golfer = new MadeUpGolfer { HatTop = 1.9f };
            PortraitPicture picture = golfer.Picture();
            byte[] black = golfer.On(0), white = golfer.On(1);
            for (int i = 0; i < 4; i++)
                sheet.Add(picture, black, white);
            byte[] png = sheet.Png();
            (int wide, int high, byte[] pixels) = ReadPng(png);
            Check(wide == PortraitSheet.Across * PortraitSheet.TileWidth && high == 2 * PortraitSheet.TileHeight, $"three in a row: {wide} x {high}");
            (byte, byte, byte) At(int x, int y) => (pixels[(y * wide + x) * 3], pixels[(y * wide + x) * 3 + 1], pixels[(y * wide + x) * 3 + 2]);
            var hat = At(88, 20);
            Check(hat.Item1 > 180 && hat.Item2 < 60, "the right way up, with the hat on top: " + hat);
            Check(At(3, 3) == At(170, 3) && At(3, 3) != ((byte)0, (byte)0, (byte)0), "on a ground of its own");
            Check(At(PortraitPicture.Width + PortraitSheet.Gap + 3, 3) == (0, 0, 0) && At(PortraitPicture.Width + PortraitPicture.Height + 2 * PortraitSheet.Gap + 3, 3) == (255, 255, 255), "beside it both shots, whole, as they were taken");
            Check(At(PortraitSheet.TileWidth + 88, PortraitSheet.TileHeight + 20) == At(wide - 1, high - 1), "nothing where there is none");
            for (int i = 0; i < 300; i++)
                sheet.Add(picture, black, white);
            Check(sheet.Count == PortraitSheet.Most, "a sheet has an end: " + sheet.Count);
        }

        /// <summary>Reads a PNG of three bytes a pixel without filters, and checks its sums.</summary>
        private static (int Wide, int High, byte[] Pixels) ReadPng(byte[] png)
        {
            int Number(int at) => png[at] << 24 | png[at + 1] << 16 | png[at + 2] << 8 | png[at + 3];
            Check(png.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }), "it begins like a PNG");
            int wide = 0, high = 0, last = 0;
            var packed = new MemoryStream();
            for (int at = 8; at < png.Length;)
            {
                int length = Number(at);
                string kind = System.Text.Encoding.ASCII.GetString(png, at + 4, 4);
                Check((uint)Number(at + 8 + length) == Crc32.Of(png, at + 4, length + 4), kind + " has its sum");
                if (kind == "IHDR")
                    (wide, high) = (Number(at + 8), Number(at + 12));
                else if (kind == "IDAT")
                    packed.Write(png, at + 8, length);
                else if (kind == "IEND")
                    last = at + 12;
                at += 12 + length;
            }
            Check(last == png.Length, "it ends where it says");
            // Around what is packed, zlib has two bytes in front and a sum behind.
            byte[] zlib = packed.ToArray();
            var rows = new MemoryStream();
            using (var unpacking = new DeflateStream(new MemoryStream(zlib, 2, zlib.Length - 6), CompressionMode.Decompress))
                unpacking.CopyTo(rows);
            byte[] all = rows.ToArray();
            long a = 1, b = 0;
            foreach (byte one in all)
                b = (b + (a = (a + one) % 65521)) % 65521;
            Check((zlib[0] * 256 + zlib[1]) % 31 == 0 && (zlib[0] & 15) == 8 && zlib.Skip(zlib.Length - 4).Aggregate(0L, (sum, one) => sum << 8 | one) == (b << 16 | a), "it is packed as zlib does it");
            Check(all.Length == high * (wide * 3 + 1), "every row is there");
            return (wide, high, Enumerable.Range(0, high).SelectMany(y => all.Skip(y * (wide * 3 + 1) + 1).Take(wide * 3)).ToArray());
        }

        private static void PortraitsInTheReport()
        {
            var report = new WatchReport("a", "0.1.0", "1.5.1-868");
            Check(!report.Text().Contains("ortrait"), "nothing is said of portraits when none were wanted");
            WatchedHole hole = report.Begin(new HoleInfo { Number = 3, Name = "Twin Beach" });
            hole.Portraits.Add("1. player 5: made");
            hole.Portraits.Add("player 6: as in an earlier hole");
            hole.PortraitTime = 81.6;
            Check(report.Text().Contains("\n  Portraits, 82 ms:\n    1. player 5: made\n    player 6: as in an earlier hole\n"), report.Text());
        }

        private static void ChangesAreTakenBack()
        {
            var done = new List<string>();
            var changes = new PutBack();
            changes.Add(() => done.Add("first"));
            changes.Add(() => throw new InvalidOperationException("made-up"));
            changes.Add(() => done.Add("last"));
            Exception problem = changes.All();
            Check(done.SequenceEqual(new[] { "last", "first" }) && problem?.Message == "made-up", "all is put back, the last change first, whatever goes wrong with one: " + string.Join(", ", done));
            Check(changes.All() == null && done.Count == 2, "and only once");
        }
    }
}
