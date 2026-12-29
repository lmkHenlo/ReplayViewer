using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The buttons of the bar at the bottom, in the order that they have there.</summary>
    internal enum BarButton { Back20, Back5, Reverse, Play, On5, On20, Speed, PreviousEvent, NextEvent, Record }

    /// <summary>
    /// Every place and size of the viewer's panels. The numbers are for a screen of 1920 x 1080. Another shape is wider or
    /// higher, never less: what is at the left stays there, what is at the right goes by the width, and the bar by the height.
    /// The colours are in <see cref="ListPalette"/>.
    /// </summary>
    internal static class ViewerLook
    {
        internal const float Width = 1920, Height = 1080;

        /// <summary>How big a screen is in the panels' units, by its pixels.</summary>
        internal static Vector2 Size(float width, float height)
        {
            float pixels = Mathf.Min(width / Width, height / Height);
            return pixels > 0 ? new Vector2(width / pixels, height / pixels) : new Vector2(Width, Height);
        }

        /// <summary>
        /// Which of the screen's layers the panels are: over the display that they stand beside, and always under the loading
        /// screen. Neither number is in the game's code, so they are read while it runs.
        /// </summary>
        /// <param name="loading">Null when it can't be told.</param>
        internal static int Order(int display, int? loading) => (int)Math.Min(Math.Min(display + 1L, (loading ?? int.MaxValue) - 1L), short.MaxValue);

        /// <summary>How wide the line around a box is, and around one that is in use.</summary>
        internal const float Line = 2, Thick = 3;

        /// <summary>How far a shadow goes on around a box, and how much lower it is.</summary>
        internal const float ShadowBeyond = 42, ShadowBelow = 4;

        // The players, along the top.
        internal const float RowLeft = 24, RowTop = 21, CardHeight = 82, CardGap = 12, ArrowWidth = 38;
        internal const float CardRadius = 15, ArrowRadius = 12, ArrowSize = 8;
        /// <summary>What a card has beside its text, where that begins, and how wide a name may be.</summary>
        internal const float CardPadding = 38, CardTextX = 19, MostName = 330;
        private const float YouGap = 5, Underline = 6;
        /// <summary>How far one who isn't on the hole is faded: the line around their card, and the card.</summary>
        internal const float OffLine = .55f, OffBox = .8f;
        internal static readonly TextLook NameText = new TextLook(Lettering.Heading, 31), YouText = new TextLook(Lettering.Medium, 19), DoingText = new TextLook(Lettering.Medium, 22);

        /// <summary>How wide what is in a card is.</summary>
        /// <param name="you">The width of "(you)", or 0 without it.</param>
        internal static float CardText(float name, float you, float doing) => Mathf.Max(name + (you > 0 ? you + YouGap : 0), doing);

        // In a card, from its top left.
        internal static Place CardInside(float width, bool isWatched) => isWatched ? new Place(0, 0, width, CardHeight - Underline) : new Place(Line, Line, width - 2 * Line, CardHeight - 2 * Line);

        internal static Place Name(float width) => new Place(CardTextX, 3, width, 42);

        internal static Place You(float name, float width) => new Place(CardTextX + name + YouGap, 6, width, 40);

        internal static Place Doing(float width) => new Place(CardTextX, 41, width, 32);

        /// <summary>Where the row of players has to end.</summary>
        internal static float RowEnd(Place hole) => hole.X - 24;

        // Hole and par, at the top right.
        private const float Right = 24, HolePadding = 50;
        internal const float HoleRadius = 16;
        internal static readonly TextLook HoleText = new TextLook(Lettering.Heading, 31, Side.Center);

        /// <param name="holeText">How wide its text is.</param>
        /// <param name="parText">0 when it isn't known. Then it has no box.</param>
        internal static void HoleBoxes(float holeText, float parText, float width, out Place hole, out Place par)
        {
            float parWidth = parText > 0 ? parText + HolePadding : 0;
            par = new Place(width - Right - parWidth, RowTop, parWidth, 74);
            hole = new Place(par.X - (parWidth > 0 ? CardGap : 0) - holeText - HolePadding, RowTop, holeText + HolePadding, 74);
        }

        // The list of events, at the left. It goes on beyond the edge of the screen, where its round corners aren't seen.
        private const float ListTop = 144, ListRight = 477, Beyond = 30, AboveBar = 16, UnderList = 16;
        internal const float ListRadius = 28;
        /// <summary>Where the first of its lines begins.</summary>
        internal const float LinesTop = 220;
        /// <summary>The box around a line is so much higher up than the line.</summary>
        internal const float LineRise = 3;

        /// <param name="lines">How high all of its lines are together.</param>
        internal static Place Events(float lines, float height) =>
            new Place(-Beyond, ListTop, ListRight + Beyond, Mathf.Min(LinesTop + lines + UnderList, height - BarHeight - AboveBar) - ListTop);

        /// <summary>How much of the lines is seen, at most.</summary>
        internal static float LinesRoom(float height) => height - BarHeight - AboveBar - UnderList - LinesTop;

        /// <summary>What is seen of the lines. It is a little higher than them, for the boxes around them.</summary>
        internal static Place LinesView(Place list) => new Place(0, LinesTop - 6, ListRight, list.Bottom - 8 - (LinesTop - 6));

        internal static Place Filter(int number) => new Place(24 + 222 * number, 162, 210, 44);

        internal const float FilterRadius = 11, FilterArrow = 6.5f;
        // In a filter, from its top left.
        internal static readonly Place FilterWords = new Place(15, 0, 160, 44);
        internal static readonly Vector2 FilterArrowAt = new Vector2(189, 22);
        internal static readonly TextLook FilterText = new TextLook(Lettering.Medium, 22);

        internal const int HeadingStep = 57, EventStep = 40, ButtonsStep = 50;
        internal const float HeadingRadius = 12, EventRadius = 11, DotSize = 17, ChoiceRadius = 12;

        internal static Place Heading(float y) => new Place(24, y, 432, 49);

        // In the box of a heading or an event, from its top left.
        internal static readonly Place HeadingWords = new Place(18, 0, 180, 49), Refusal = new Place(166, 0, 250, 49);
        internal static readonly Place Minus = new Place(400, 22.75f, 14, 3.5f), Plus = new Place(405.25f, 17.5f, 3.5f, 14);
        internal static readonly TextLook HeadingText = new TextLook(Lettering.Heading, 28), RefusalText = new TextLook(Lettering.Medium, 19, Side.Right);

        internal static Place Event(float y) => new Place(24, y - LineRise, 432, EventStep);

        internal static readonly Place EventTime = new Place(-22, 0, 78, EventStep), EventDot = new Place(86 - DotSize / 2, 20 - DotSize / 2, DotSize, DotSize), EventWordsAt = new Place(108, 0, 318, EventStep);
        /// <summary>A line that says something of the hole.</summary>
        internal static readonly Place NoteWords = new Place(18, 0, 408, EventStep);
        internal static readonly TextLook TimeText = new TextLook(Lettering.Medium, 21, Side.Right), EventText = new TextLook(Lettering.Medium, 22), ChoiceText = new TextLook(Lettering.Heavy, 20, Side.Center);

        /// <summary>The two buttons of the event that is chosen, by the widths of their texts. When they don't fit, a long one gets less.</summary>
        /// <param name="second">0 when there is only one.</param>
        internal static Place[] EventButtons(float first, float second, float y)
        {
            const float left = 36, padding = 34, gap = 10, room = 456 - left;
            float a = first + padding, b = second > 0 ? second + padding : 0, both = room - (b > 0 ? gap : 0);
            if (a + b > both)
            {
                // A short one keeps its width.
                float half = both / 2;
                if (a > half && b > half)
                    a = b = half;
                else if (a > half)
                    a = both - b;
                else
                    b = both - a;
            }
            return new[] { new Place(left, y + 1, a, 42), new Place(left + a + gap, y + 1, b, 42) };
        }

        // The view buttons, in the middle above the bar. A long name moves them to the right.
        private const float ViewsHeight = 63, ViewsAboveBar = 21, ViewPadding = 48, ViewsEdge = 6;
        internal const float ViewsRadius = 18, ViewRadius = 13;
        /// <summary>How wide the text of one may be. With a longer one the row would get to the item slots.</summary>
        internal const float MostView = 280;
        /// <summary>Where they begin at the earliest: right of the swing meter and the wind under it, whether those show or not, so that nothing moves with them.</summary>
        private const float ViewsLeft = 630;
        internal static readonly TextLook ViewText = new TextLook(Lettering.Medium, 23, Side.Center), ViewOnText = new TextLook(Lettering.Heavy, 23, Side.Center);

        /// <param name="texts">How wide each text is.</param>
        /// <param name="around">The box that they are in.</param>
        internal static Place[] Views(IReadOnlyList<float> texts, float width, float height, out Place around)
        {
            float all = 2 * ViewsEdge;
            for (int i = 0; i < texts.Count; i++)
                all += texts[i] + ViewPadding;
            around = new Place(Mathf.Max((width - all) / 2, ViewsLeft), ViewsTop(height), all, ViewsHeight);
            var places = new Place[texts.Count];
            float x = around.X + ViewsEdge;
            for (int i = 0; i < places.Length; i++)
            {
                places[i] = new Place(x, around.Y + ViewsEdge, texts[i] + ViewPadding, ViewsHeight - 2 * ViewsEdge);
                x += places[i].Width;
            }
            return places;
        }

        private static float ViewsTop(float height) => height - BarHeight - ViewsAboveBar - ViewsHeight;

        // The mod's own lines, above those.
        internal const float SaidRadius = 12, SaidGap = 8, SaidPadding = 44;
        /// <summary>How high a line is, and how much higher one that takes two.</summary>
        private const float SaidHeight = 46, SecondLine = 28;
        internal static readonly TextLook SaidText = new TextLook(Lettering.Medium, 23, Side.Center, 2);

        /// <summary>How wide one may be: it stays beside the list of events.</summary>
        internal static float MostSaid(float width) => width - 2 * ListRight - 2 * 24;

        /// <param name="text">How wide its text would be in one line.</param>
        internal static float SaidHeightOf(float text, float width) => text + SaidPadding > MostSaid(width) ? SaidHeight + SecondLine : SaidHeight;

        /// <param name="below">How much room the newer ones take, which are below it.</param>
        internal static Place Said(float text, float high, float below, float width, float height)
        {
            float wide = Mathf.Min(text, MostSaid(width));
            return new Place((width - wide) / 2, ViewsTop(height) - 16 - below - high, wide, high);
        }

        // The bar at the bottom, with a line of colour on top of it.
        private const float BarHeight = 201, BarEdge = 10, RailMargin = 48;
        internal const float RailRadius = 7.5f, MarkerWidth = 14, MarkerRadius = 7;
        /// <summary>So far apart, two markers don't touch.</summary>
        internal const float MarkerGap = MarkerWidth + 2;

        internal static Place BarLine(float width, float height) => new Place(0, height - BarHeight, width, BarEdge);

        internal static Place Bar(float width, float height) => new Place(0, height - BarHeight + BarEdge, width, BarHeight - BarEdge);

        internal static Place Rail(float width, float height) => new Place(RailMargin, height - 146, width - 2 * RailMargin, 15);

        /// <summary>Where the mouse picks a time: as high as the markers and the knob.</summary>
        internal static Place Scrub(float width, float height) => new Place(0, height - 172, width, 60);

        /// <summary>The round lower end is behind the rail.</summary>
        internal static Place Marker(float x, Place rail) => new Place(rail.X + x - MarkerWidth / 2, rail.Y - 23, MarkerWidth, 30);

        /// <summary>The three discs of the knob, the biggest first.</summary>
        internal static readonly float[] Knob = { 42, 36, 25 };

        /// <param name="size">How big one of its discs is.</param>
        internal static Place KnobAt(float x, float size, Place rail) => new Place(rail.X + x - size / 2, rail.Y + (rail.Height - size) / 2, size, size);

        private const float ButtonsLeft = 46, ButtonGap = 13, ButtonHeight = 66;
        internal const float ButtonRadius = 16;
        private static readonly float[] Widths = { 96, 82, 164, 90, 82, 96, 122, 200, 156, 118 };
        internal static readonly TextLook ButtonText = new TextLook(Lettering.Heavy, 25, Side.Center), LeftButtonText = new TextLook(Lettering.Heavy, 25);

        /// <summary>One of the buttons in a row, next to the one before.</summary>
        internal static Place BarButtonAt(IReadOnlyList<BarButton> row, int number, float height)
        {
            float x = ButtonsLeft;
            for (int i = 0; i < number; i++)
                x += Widths[(int)row[i]] + ButtonGap;
            return new Place(x, height - 107, Widths[(int)row[number]], ButtonHeight);
        }

        // In a button, from its top left.
        internal static readonly Place ReverseArrow = Arrow(new Vector2(31, 33), 12, Symbol.Left), ReverseWords = new Place(53, 0, 105, ButtonHeight);
        internal static readonly Place PlayArrow = new Place(34, 18, 27, 30), PauseLeft = new Place(32, 20, 9, 26), PauseRight = new Place(49, 20, 9, 26);
        internal const float PauseRadius = 2.5f;
        internal static readonly Place SpeedWords = new Place(20, 0, 76, ButtonHeight), SpeedArrow = Arrow(new Vector2(101, 33), 7, Symbol.Up);
        internal static readonly Place RecordRing = Around(38, 36), RecordInside = Around(38, 30), RecordDot = Around(38, 19);

        /// <summary>The key beside that symbol.</summary>
        /// <param name="keyText">How wide its name is.</param>
        internal static Place RecordKey(float keyText) => new Place(66, 17, KeyWidth(keyText, 32), 32);

        /// <summary>How wide the recording button is. It is the last one, so no other goes by that.</summary>
        /// <param name="keyText">0 without a key. Then the symbol is in the middle.</param>
        internal static float RecordWidth(float keyText) => keyText > 0 ? RecordKey(keyText).Right + 15 : 2 * 38;

        private static Place Around(float x, float size) => new Place(x - size / 2, (ButtonHeight - size) / 2, size, size);

        /// <summary>An arrow around a point, as wide as twice its size across the way it points.</summary>
        internal static Place Arrow(Vector2 at, float size, Symbol way)
        {
            const float back = .6f, tip = .75f, all = back + tip;
            switch (way)
            {
                case Symbol.Up:
                    return new Place(at.x - size, at.y - tip * size, 2 * size, all * size);
                case Symbol.Down:
                    return new Place(at.x - size, at.y - back * size, 2 * size, all * size);
                case Symbol.Left:
                    return new Place(at.x - tip * size, at.y - size, all * size, 2 * size);
                default:
                    return new Place(at.x - back * size, at.y - size, all * size, 2 * size);
            }
        }

        // The time, and which keys do what, at the bar's right.
        internal static readonly TextLook NowText = new TextLook(Lettering.Heading, 36, Side.Right), LengthText = new TextLook(Lettering.Heading, 26, Side.Right);

        internal static Place Length(float width, float height) => new Place(width - RailMargin - 200, height - 108, 200, 42);

        /// <param name="length">How wide the text of the length is.</param>
        internal static Place Now(float length, float width, float height) => new Place(width - RailMargin - length - 9 - 220, height - 112, 220, 42);

        internal const float KeyRadius = 8;
        private const float KeyHeight = 31;
        internal static readonly TextLook KeyText = new TextLook(Lettering.Heavy, 19, Side.Center), RecordKeyText = new TextLook(Lettering.Heavy, 20, Side.Center), HintText = new TextLook(Lettering.Medium, 21, Side.Right);

        /// <summary>What a key does, and the key at its left. Returns where the next one ends.</summary>
        /// <param name="right">Where it ends.</param>
        internal static float Hint(float words, float keyText, float right, float height, out Place text, out Place key)
        {
            float y = height - 59, wide = KeyWidth(keyText, KeyHeight);
            text = new Place(right - words, y, words, KeyHeight);
            key = new Place(text.X - 8 - wide, y, wide, KeyHeight);
            return key.X - 20;
        }

        internal static float HintsRight(float width) => width - RailMargin;

        internal static float KeyWidth(float text, float height) => Mathf.Max(text + 20, height + 5);

        // Menus.
        internal const float MenuRadius = 14, MenuEdge = 7, MenuRow = 42, MenuRowRadius = 9, MenuTextX = 20, MenuGap = 5;
        internal static readonly TextLook MenuText = new TextLook(Lettering.Medium, 22), MenuOnText = new TextLook(Lettering.Heavy, 22);

        /// <summary>Where a menu of a filter has to end at the latest.</summary>
        internal static float MenuLimit(float height) => height - BarHeight - AboveBar;

        // The parts of the copied display that would be under the panels. A place that isn't a number leaves a part where it is.

        internal static Vector2 MeterMiddle(float height) => new Vector2(585, height - 495);

        internal static Vector2 SlotsBottom(float height) => new Vector2(float.NaN, height - 234);

        /// <summary>The top left of the bar toward the hole.</summary>
        internal static Vector2 ProgressBar(float height) => new Vector2(500, 124);

        /// <summary>The top left of the wind sign, with the strokes beside it.</summary>
        internal static Vector2 WindRow(float height) => new Vector2(500, 172);

        /// <summary>How far a part of the display goes to get to a place among the panels. The display has units of its own.</summary>
        /// <param name="own">Where it is by itself, from the display's top left.</param>
        /// <param name="wanted">In the panels' units.</param>
        /// <param name="display">How big the display is.</param>
        /// <returns>To the right and down, in the display's units.</returns>
        internal static Vector2 Shift(Vector2 own, Vector2 wanted, Vector2 display)
        {
            float units = display.y / Size(display.x, display.y).y;
            Vector2 by = wanted * units - own;
            return new Vector2(units > 0 && float.IsFinite(by.x) ? by.x : 0, units > 0 && float.IsFinite(by.y) ? by.y : 0);
        }
    }
}
