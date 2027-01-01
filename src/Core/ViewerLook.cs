using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The buttons of the bar at the bottom, in the order that they have there. The last five are at its right.</summary>
    internal enum BarButton { BackFar, Back5, Reverse, Play, On5, OnFar, Speed, PreviousEvent, NextEvent, Options, Mute, Record, Hide, Back }

    /// <summary>
    /// Every place and size of the viewer's panels. The numbers are for a screen of 1920 x 1080. Another shape is wider or
    /// higher, never less: what is at the left stays there, what is at the right goes by the width, and the bar by the height.
    /// The colours are in <see cref="ViewerPalette"/>.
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

        /// <summary>How round the corners of a panel are, and those of what is in one.</summary>
        internal const float Radius = 3, SmallRadius = 2;

        /// <summary>What is free at the left and the right of the screen, and above the panels.</summary>
        private const float Margin = 24, Top = 16;

        // The players, along the top. The row has the whole width.
        internal const float RowLeft = Margin, RowTop = Top, CardWidth = 100, CardHeight = 66, CardGap = 6, ArrowWidth = 20;
        private const float PictureHeight = 46, StripHeight = CardHeight - PictureHeight, WidePicture = 66;

        /// <summary>Where the row has to end.</summary>
        internal static float RowRight(float width) => width - Margin;

        // In a card, from its top left: at the left the strokes, at the right a picture, and the name under both.
        internal static readonly Place CardCell = new Place(0, 0, CardWidth, PictureHeight), CardTile = new Place(CardWidth - WidePicture, 0, WidePicture, PictureHeight), CardSquare = new Place(CardWidth - PictureHeight, 0, PictureHeight, PictureHeight);
        internal static readonly Place CardStrip = new Place(0, PictureHeight, CardWidth, StripHeight), CardName = new Place(5, PictureHeight, CardWidth - 10, StripHeight), CardTeam = new Place(0, PictureHeight, CardWidth, 2);
        /// <summary>In place of the strokes.</summary>
        internal static readonly Place CardWord = new Place(3.5f, 14, 50, StripHeight);
        internal static readonly Place YouBox = new Place(5, 33.5f, 25, 11);
        internal static readonly Place RowArrowAt = Arrow(new Vector2(ArrowWidth / 2, CardHeight / 2), 5, Symbol.Left), RowArrowOnAt = Arrow(new Vector2(ArrowWidth / 2, CardHeight / 2), 5, Symbol.Right);
        internal static readonly TextLook StrokesText = new TextLook(Lettering.Heading, 25);
        /// <summary>One size for all words, the largest at which "Watching" has room.</summary>
        internal static readonly TextLook WordText = new TextLook(Lettering.Medium, 11.5f);
        internal static readonly TextLook NameText = new TextLook(Lettering.Medium, 14, Side.Center), LetterText = new TextLook(Lettering.Heavy, 27, Side.Center), YouText = new TextLook(Lettering.Heavy, 9, Side.Center);

        /// <summary>In place of the strokes when they are done.</summary>
        /// <param name="isMe">The small sign that says so is under it.</param>
        internal static Place CardFlag(bool isMe) => Flag(new Vector2(13, isMe ? 30.5f : 34), SymbolPixels.FlagHeight);

        /// <param name="isMe">The small sign that says so is under them.</param>
        internal static Place Strokes(bool isMe) => isMe ? new Place(8, 1, 48, 34) : new Place(8, 4, 48, 38);

        /// <summary>
        /// Where one of these is by what stands beside it. A golfer has more room than a square picture, so beside that they are in
        /// the middle of what is left.
        /// </summary>
        /// <param name="isWide">There is a golfer.</param>
        internal static Place InCell(Place beside, bool isWide) => isWide ? beside : new Place((CardSquare.X - beside.Width) / 2, beside.Y, beside.Width, beside.Height);

        /// <summary>The four sides of the line around the card that is watched.</summary>
        internal static Place Frame(Place card, int side)
        {
            const float line = 2;
            Place around = card.Inside(-line);
            switch (side)
            {
                case 0:
                    return new Place(around.X, around.Y, around.Width, line);
                case 1:
                    return new Place(around.X, around.Bottom - line, around.Width, line);
                case 2:
                    return new Place(around.X, card.Y, line, card.Height);
                default:
                    return new Place(card.Right, card.Y, line, card.Height);
            }
        }

        // The hole, its name and its par, in one line.
        internal const float MostHoleName = 420;
        /// <summary>What is free between the players and what is beside or under them.</summary>
        private const float Apart = 16;
        private const float HoleHeight = 34, HolePadding = 12, Divider = 1;
        internal static readonly TextLook HoleText = new TextLook(Lettering.Heading, 20);

        /// <summary>
        /// Where the line of the hole is: at the top right if there is room beside the players, or else right under them. What
        /// isn't known has no part in it.
        /// </summary>
        /// <param name="texts">How wide each of its texts is, from the left. 0 for one that isn't there.</param>
        /// <param name="rowEnd">Where the players end.</param>
        /// <param name="at">Gets the place of each text.</param>
        /// <param name="dividers">Gets the line before each text. The first has none, nor has one that isn't there.</param>
        internal static Place Hole(float[] texts, float rowEnd, float width, Place[] at, Place[] dividers)
        {
            float all = 0;
            foreach (float text in texts)
                all += text > 0 ? text + 2 * HolePadding + (all > 0 ? Divider : 0) : 0;
            float x = width - Margin - all;
            var box = new Place(x, x >= rowEnd + Apart ? Top : ListTop, all, HoleHeight);
            for (int i = 0; i < texts.Length; i++)
            {
                bool isThere = texts[i] > 0;
                dividers[i] = isThere && x > box.X ? new Place(x, box.Y + 9, Divider, 16) : default;
                x += dividers[i].Width;
                at[i] = isThere ? new Place(x + HolePadding, box.Y, texts[i], HoleHeight) : default;
                x += isThere ? texts[i] + 2 * HolePadding : 0;
            }
            return box;
        }

        // The time by itself, while the panels are hidden: a box like that of the hole, in the same place.
        private const float BesideTime = 7;
        internal static readonly TextLook NowAloneText = new TextLook(Lettering.Heading, 20), LengthAloneText = new TextLook(Lettering.Heading, 15);

        /// <param name="now">How wide the time gets at most.</param>
        /// <param name="length">How wide the text for the length of the hole is.</param>
        internal static Place TimeAlone(float now, float length, float width)
        {
            float all = LengthAlone(now, length).Right + HolePadding;
            return new Place(width - Margin - all, Top, all, HoleHeight);
        }

        // In it, from its top left.
        internal static Place NowAlone(float now) => new Place(HolePadding, 0, now, HoleHeight);

        internal static Place LengthAlone(float now, float length) => new Place(NowAlone(now).Right + BesideTime, 1, length, HoleHeight);

        // The countdown to the end of the hole, in the middle under the players.
        private const float CountdownWidth = 96, CountdownHeight = 54, CountdownPadding = 16, OvertimeTop = 7, OvertimeHeight = 18;
        internal static readonly TextLook CountdownText = new TextLook(Lettering.Heading, 38, Side.Center), OvertimeText = new TextLook(Lettering.Medium, 15, Side.Center);

        /// <param name="number">How wide the number is.</param>
        /// <param name="word">How wide the word above it is, or 0 when there is none.</param>
        internal static Place Countdown(float number, float word, float width)
        {
            float all = Mathf.Max(CountdownWidth, Mathf.Max(number, word) + 2 * CountdownPadding);
            return new Place((width - all) / 2, ListTop, all, CountdownHeight + (word > 0 ? OvertimeHeight : 0));
        }

        // In it, from its top left.
        internal static Place CountdownNumber(Place box) => new Place(0, box.Height - CountdownHeight, box.Width, CountdownHeight);

        internal static Place CountdownWord(Place box) => new Place(0, OvertimeTop, box.Width, OvertimeHeight);

        /// <summary>As wide as the wind gets at most, about. The game makes it, and its text can be in any language.</summary>
        private const float WidestWind = 260;

        /// <summary>
        /// Where the wind begins: under that line, or at the top without it. Where the players could be in its way it is under
        /// them, too.
        /// </summary>
        /// <param name="hole">Without any width when it isn't there.</param>
        /// <param name="rowEnd">Where the players end.</param>
        internal static float WindTop(Place hole, float rowEnd, float width)
        {
            float under = hole.Width > 0 ? hole.Bottom + 6 : Top;
            return rowEnd + Apart > width - Margin - WidestWind ? Mathf.Max(under, RowTop + CardHeight + Apart) : under;
        }

        // The list of events, at the left.
        private const float ListTop = 98, ListWidth = 380, InList = 8, UnderLines = 10, AboveBar = 16;
        /// <summary>Where the first of its lines begins.</summary>
        internal const float LinesTop = ListTop + 80;

        /// <param name="lines">How high all of its lines are together.</param>
        internal static Place Events(float lines, float height) =>
            new Place(Margin, ListTop, ListWidth, Mathf.Min(LinesTop + lines + UnderLines, height - BarHeight - AboveBar) - ListTop);

        /// <summary>How much of the lines is seen, at most.</summary>
        internal static float LinesRoom(float height) => height - BarHeight - AboveBar - InList - LinesTop;

        /// <summary>What is seen of the lines.</summary>
        internal static Place LinesView(Place list) => new Place(list.X, LinesTop, list.Width, list.Bottom - InList - LinesTop);

        internal static Place Filter(int number) => new Place(Margin + InList + 184 * number, ListTop + 8, 180, 30);

        // In a filter, from its top left.
        internal static readonly Place FilterWords = new Place(10, 0, 145, 30), FilterArrow = Arrow(new Vector2(166, 15), 4.5f, Symbol.Down);
        internal static readonly TextLook FilterText = new TextLook(Lettering.Medium, 16);

        /// <summary>The two buttons for all holes at once, each under a filter and as wide.</summary>
        internal static Place AllButton(int which) => new Place(Filter(which).X, Filter(which).Bottom + 6, Filter(which).Width, 26);

        internal static readonly TextLook AllText = new TextLook(Lettering.Medium, 15, Side.Center);

        internal const int HeadingStep = 36, EventStep = 28;
        /// <summary>What is free below the last line of a hole that is open.</summary>
        internal const int AfterLines = 4;
        private const float HeadingHeight = 32, LineWidth = ListWidth - 2 * InList;

        internal static Place Heading(float y) => new Place(Margin + InList, y, LineWidth, HeadingHeight);

        internal static Place Event(float y, float height = EventStep) => new Place(Margin + InList, y, LineWidth, height);

        // In a heading or an event, from its top left.
        internal static readonly Place HeadingWords = new Place(12, 0, 120, HeadingHeight), Refusal = new Place(100, 0, 254, HeadingHeight);
        internal static readonly Place Minus = new Place(342, 15, 11, 2), Plus = new Place(346.5f, 10.5f, 2, 11);
        internal static readonly TextLook HeadingText = new TextLook(Lettering.Heading, 19), RefusalText = new TextLook(Lettering.Medium, 14, Side.Right);

        /// <summary>The line at the left of a hole that is open, and of the event that is chosen.</summary>
        internal static Place Stripe(float height) => new Place(0, 0, 3, height);

        private const float WordsX = 68, WordsWidth = 286;
        internal static readonly Place EventTime = new Place(-7, 0, 53, EventStep), EventMark = new Place(55, 7, 3, 14), EventWordsAt = new Place(WordsX, 0, WordsWidth, EventStep);
        /// <summary>A line that says something of the hole.</summary>
        internal static readonly Place NoteWords = new Place(12, 0, 342, EventStep);
        internal static readonly TextLook TimeText = new TextLook(Lettering.Medium, 15, Side.Right), EventText = new TextLook(Lettering.Medium, 16), ItemText = new TextLook(Lettering.Medium, 15, Side.Right), NoteText = new TextLook(Lettering.Medium, 15);

        /// <summary>
        /// Who did something and to whom, with an arrow between them, and at the right end what with. That is always there as a
        /// whole; long names get less.
        /// </summary>
        /// <param name="actor">How wide each of the texts is.</param>
        internal static void EventNames(float actor, float target, float item, out float actorRoom, out float targetRoom)
        {
            float room = Mathf.Max(WordsWidth - item - BeforeItem - NamesArrow, 0), half = room / 2;
            actorRoom = Mathf.Min(actor, Mathf.Max(half, room - target));
            targetRoom = Mathf.Min(target, room - actorRoom);
        }

        private const float NamesArrow = 22, BeforeItem = 11;

        /// <param name="actor">How wide the first name is by now.</param>
        internal static void EventNamesAt(float actor, float target, float item, out Place first, out Place arrow, out Place second, out Place what)
        {
            first = new Place(WordsX, 0, actor, EventStep);
            arrow = Arrow(new Vector2(first.Right + NamesArrow / 2, EventStep / 2), 4, Symbol.Right);
            second = new Place(first.Right + NamesArrow, 0, target, EventStep);
            what = new Place(WordsX + WordsWidth - item, 0, item, EventStep);
        }

        // Below the event that is chosen: how it happened, in one line or two, and whose view it can be watched from.
        internal const float BelowWords = WordsWidth;
        /// <summary>What is free at each side of a button's text.</summary>
        internal const float ChoicePadding = 9;
        private const float WayLine = 17, ChoiceHeight = 25, UnderBelow = 10;
        internal static readonly TextLook WayText = new TextLook(Lettering.Medium, 14, lines: 2), ChoiceText = new TextLook(Lettering.Heavy, 14, Side.Center);

        /// <summary>How high it is.</summary>
        /// <param name="lines">Of words, up to 2.</param>
        internal static int BelowStep(int lines, bool hasChoices) => lines == 0 && !hasChoices ? 0 : (int)((hasChoices ? ChoicesTop(lines) + ChoiceHeight : WayLine * lines) + (hasChoices ? UnderBelow : 6));

        private static float ChoicesTop(int lines) => lines == 0 ? 2 : 6 + WayLine * lines;

        // From the top left of what is below.
        internal static Place Way(int lines) => new Place(WordsX, 0, WordsWidth, WayLine * lines);

        /// <summary>Its buttons, by the widths of their texts. When they don't fit, a long one gets less.</summary>
        /// <param name="second">0 when there is only one.</param>
        internal static Place[] EventButtons(float first, float second, int lines)
        {
            const float gap = 6;
            float a = first + 2 * ChoicePadding, b = second > 0 ? second + 2 * ChoicePadding : 0, both = WordsWidth - (b > 0 ? gap : 0);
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
            return new[] { new Place(WordsX, ChoicesTop(lines), a, ChoiceHeight), new Place(WordsX + a + gap, ChoicesTop(lines), b, ChoiceHeight) };
        }

        // What hides the list, at its edge, and what is left of it then, at the edge of the screen.
        internal static Place HideTab(Place list) => new Place(list.Right, list.Y + list.Height / 2 - 24, 16, 48);

        internal static readonly Place HideArrow = Arrow(new Vector2(7.5f, 24), 5, Symbol.Left);
        private const float TabCapHeight = 16;

        /// <param name="key">How wide the name of its key is. 0 without one.</param>
        internal static Place ShowTab(float key, float height)
        {
            float high = key > 0 ? 68 : 48;
            return new Place(0, (height - BarHeight) / 2 + 20 - high / 2, key > 0 ? KeyWidth(key, TabCapHeight) + 8 : 24, high);
        }

        internal static Place ShowArrow(Place tab, bool hasKey) => Arrow(new Vector2(tab.Width / 2, hasKey ? 25 : tab.Height / 2), 5.5f, Symbol.Right);

        internal static Place ShowKey(float key) => new Place(4, 42, KeyWidth(key, TabCapHeight), TabCapHeight);

        internal static readonly TextLook TabKeyText = new TextLook(Lettering.Heavy, TabCapHeight * .68f, Side.Center);

        // The bar at the bottom: the time line with its marks, and under it all buttons in one row.
        private const float BarHeight = 88, RailTop = 27, ButtonTop = 43, ButtonHeight = 36;

        internal static Place Bar(float width, float height) => new Place(0, height - BarHeight, width, BarHeight);

        internal static Place BarEdge(float width, float height) => new Place(0, height - BarHeight, width, 1);

        internal static Place Rail(float width, float height) => new Place(Margin, height - BarHeight + RailTop, width - 2 * Margin, 4);

        /// <summary>Where the mouse picks a time: as high as the marks and the knob.</summary>
        internal static Place Scrub(float width, float height) => new Place(0, height - BarHeight, width, ButtonTop - 3);

        /// <summary>How high the marks are: those of the events that the list has, and those of all others. Lines, and flags for finishes.</summary>
        internal const float TallMark = 15, ShortMark = 7, TallFlag = 17, ShortFlag = 13;
        /// <summary>How wide the lines are.</summary>
        internal const float WideMark = 2.5f, ThinMark = 1.5f;

        /// <summary>
        /// What the marks are drawn on, in whole pixels, so that a thin line stays one: from the top left of the screen. A flag at
        /// the end goes on beyond the rail.
        /// </summary>
        /// <param name="scale">The pixels to a unit.</param>
        internal static RectInt Marks(Place rail, float scale)
        {
            int left = Mathf.FloorToInt((rail.X - 2) * scale), right = Mathf.CeilToInt((rail.Right + TallFlag) * scale), bottom = Mathf.RoundToInt((rail.Y - 1) * scale);
            int high = Mathf.CeilToInt((TallFlag + 1.5f) * scale);
            return new RectInt(left, bottom - high, right - left, high);
        }

        /// <summary>The two discs of the knob, the bigger first.</summary>
        internal static readonly float[] Knob = { 16, 8 };

        /// <param name="size">How big one of its discs is.</param>
        internal static Place KnobAt(float x, float size, Place rail) => new Place(rail.X + x - size / 2, rail.Y + (rail.Height - size) / 2, size, size);

        /// <summary>How wide the buttons at the left are, and what is free before each. A line is in the middle of that.</summary>
        private static readonly float[] ButtonWidths = { 50, 40, 40, 48, 40, 50, 68, 38, 38 }, ButtonGaps = { 0, 0, 0, 0, 0, 0, 10, 10, 0 };
        private const float ButtonsLeft = 18, TimeGap = 22;
        /// <summary>How many there are at the left.</summary>
        internal static int LeftButtons => ButtonWidths.Length;

        private static float RowTopOf(float height) => height - BarHeight + ButtonTop;

        internal static Place LeftButton(BarButton one, float height)
        {
            float x = ButtonsLeft;
            for (int i = 0; i < (int)one; i++)
                x += ButtonGaps[i] + ButtonWidths[i];
            return new Place(x + ButtonGaps[(int)one], RowTopOf(height), ButtonWidths[(int)one], ButtonHeight);
        }

        /// <summary>A line between two groups of what is in the row.</summary>
        private static Place DividerAt(float x, float height) => new Place(x, RowTopOf(height) + 8, 1, 20);

        /// <summary>Those between the buttons at the left, and the one before the time.</summary>
        internal static Place[] LeftDividers(float height) => new[]
        {
            DividerAt(LeftButton(BarButton.Speed, height).X - 5, height), DividerAt(LeftButton(BarButton.PreviousEvent, height).X - 5, height), DividerAt(LeftButton(BarButton.NextEvent, height).Right + 5, height),
        };

        // In a button at the left, from its top left. All of them are drawn around their middle.
        private const float ButtonMiddle = ButtonHeight / 2;
        internal static readonly TextLook SkipBackText = new TextLook(Lettering.Medium, 16, Side.Right), SkipOnText = new TextLook(Lettering.Medium, 16), SpeedText = new TextLook(Lettering.Heavy, 17);

        /// <summary>How many seconds a button skips. The arrows are at the side that it goes to.</summary>
        internal static Place SkipWords(BarButton one)
        {
            float middle = ButtonWidths[(int)one] / 2;
            switch (one)
            {
                case BarButton.BackFar:
                    return new Place(middle - 10, 0, 30, ButtonHeight);
                case BarButton.Back5:
                    return new Place(middle - 7, 0, 20, ButtonHeight);
                case BarButton.On5:
                    return new Place(middle - 13, 0, 20, ButtonHeight);
                default:
                    return new Place(middle - 20, 0, 30, ButtonHeight);
            }
        }

        /// <param name="number">0, and 1 for the second one of a button that skips far.</param>
        internal static Place SkipArrow(BarButton one, int number)
        {
            float middle = ButtonWidths[(int)one] / 2;
            float x = one == BarButton.BackFar ? middle - 9 - 7 * number : one == BarButton.Back5 ? middle - 8 : one == BarButton.On5 ? middle + 8 : middle + 9 + 7 * number;
            return new Place(x - SymbolPixels.ChevronWidth / 2, ButtonMiddle - SymbolPixels.ChevronHeight / 2, SymbolPixels.ChevronWidth, SymbolPixels.ChevronHeight);
        }

        internal static readonly Place ReverseBox = new Place(3, 2, 34, 32), ReverseOff = new Place(13, ButtonMiddle - 8, 14, 16), ReverseOn = Arrow(new Vector2(20, ButtonMiddle), 8, Symbol.Left);
        internal static readonly Place PlayBox = new Place(4, 0, 40, ButtonHeight), PlayArrow = new Place(18, ButtonMiddle - 9, 15, 18), PauseLeft = new Place(17, ButtonMiddle - 8, 5, 16), PauseRight = new Place(26, ButtonMiddle - 8, 5, 16);
        internal static readonly Place SpeedWords = new Place(7, 0, 44, ButtonHeight), SpeedArrow = Arrow(new Vector2(57, ButtonMiddle), 4, Symbol.Up);
        internal static readonly Place PreviousArrow = new Place(14, ButtonMiddle - 7, 11, 14), PreviousLine = new Place(10, ButtonMiddle - 8, 2.5f, 16), NextArrow = new Place(13, ButtonMiddle - 7, 11, 14), NextLine = new Place(25.5f, ButtonMiddle - 8, 2.5f, 16);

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

        /// <summary>A flag whose pole stands on a point.</summary>
        private static Place Flag(Vector2 foot, float high)
        {
            float size = high / SymbolPixels.FlagHeight;
            Rect all = SymbolPixels.FlagBounds;
            return new Place(foot.x + all.xMin * size, foot.y - all.yMax * size, all.width * size, all.height * size);
        }

        // The time, right of the buttons, and how long the hole is.
        internal static readonly TextLook NowText = new TextLook(Lettering.Heading, 25), LengthText = new TextLook(Lettering.Heading, 18);

        /// <param name="now">How wide the time gets at most.</param>
        internal static Place Now(float now, float height) => new Place(LeftButton(BarButton.NextEvent, height).Right + TimeGap, RowTopOf(height), now, ButtonHeight);

        internal static Place Length(float now, float length, float height) => new Place(Now(now, height).Right + BesideTime, RowTopOf(height) + 2, length, ButtonHeight);

        // The views, as tabs in the middle of the row.
        private const float ViewPadding = 30, ViewHeight = 32;
        /// <summary>How wide the text of one may be.</summary>
        internal const float MostView = 200;
        internal static readonly TextLook ViewText = new TextLook(Lettering.Medium, 17, Side.Center);

        /// <param name="texts">How wide each text is. The first is a name, which gets less when there is no room for all of it.</param>
        /// <param name="left">Where the time ends that is before them. Only one of many hours is ever in the way.</param>
        internal static Place[] Views(IReadOnlyList<float> texts, float width, float height, float left)
        {
            float all = 0;
            for (int i = 0; i < texts.Count; i++)
                all += texts[i] + ViewPadding;
            float less = Mathf.Clamp(all - 2 * (width / 2 - left - BesideViews), 0, texts[0]);
            all -= less;
            var places = new Place[texts.Count];
            float x = (width - all) / 2;
            for (int i = 0; i < places.Length; i++)
            {
                places[i] = new Place(x, RowTopOf(height) + 2, texts[i] - (i == 0 ? less : 0) + ViewPadding, ViewHeight);
                x += places[i].Width;
            }
            return places;
        }

        /// <summary>The line under the one in use, and the text, in a tab.</summary>
        internal static Place ViewLine(float width) => new Place(0, ViewHeight - 2, width, 2);

        internal static Place ViewWords(float width) => new Place(ViewPadding / 2, 0, width - ViewPadding, ViewHeight);

        // The buttons at the right of the row: a word or a symbol, and the key that does the same at its left.
        internal const float KeyHeight = 18;
        /// <summary>How wide the name of a key may be. In the bar long ones get less when there is no room for all.</summary>
        internal const float MostKey = 110;
        /// <summary>How wide the views get, about, with <see cref="MostView"/>, and how far away the buttons stay from them.</summary>
        private const float WidestViews = 670, BesideViews = 8;
        private const float RecordSize = 18, SpeakerSize = 20, BesideKey = 7, BesideDivider = 12;
        internal static readonly TextLook KeyText = new TextLook(Lettering.Heavy, KeyHeight * .68f, Side.Center), RightText = new TextLook(Lettering.Medium, 16);

        /// <summary>Where one of them is, and what is in it from its top left.</summary>
        internal struct RightButton
        {
            internal Place All, Key, Words;
            /// <summary>The line at its left. The first has none.</summary>
            internal Place Divider;
        }

        /// <summary>How wide the longest names of keys may be so that all the buttons fit beside the views. Shorter ones stay as they are.</summary>
        private static float MostKeyBeside(IReadOnlyList<float> words, IReadOnlyList<float> keys, float width)
        {
            float room = width / 2 - Margin + BesideDivider - WidestViews / 2 - BesideViews, most = MostKey;
            float All()
            {
                float all = 0;
                for (int i = 0; i < words.Count; i++)
                    all += RightWidth(words[i], Mathf.Min(keys[i], most));
                return all;
            }
            while (most > KeyHeight && All() > room)
                most--;
            return most;
        }

        private static float RightWidth(float word, float key) => (key > 0 ? KeyWidth(key, KeyHeight) + BesideKey : 0) + (word > 0 ? word : RecordSize) + 2 * BesideDivider;

        /// <param name="words">How wide the word of each is, from the left, or 0 for a symbol.</param>
        /// <param name="keys">How wide the name of its key is, or 0 without one.</param>
        internal static RightButton[] RightButtons(IReadOnlyList<float> words, IReadOnlyList<float> keys, float width, float height)
        {
            var made = new RightButton[words.Count];
            float right = width - Margin + BesideDivider, most = MostKeyBeside(words, keys, width);
            for (int i = made.Length - 1; i >= 0; i--)
            {
                float key = keys[i] > 0 ? KeyWidth(Mathf.Min(keys[i], most), KeyHeight) : 0, before = key > 0 ? key + BesideKey : 0, word = words[i] > 0 ? words[i] : RecordSize, all = RightWidth(words[i], Mathf.Min(keys[i], most));
                made[i] = new RightButton
                {
                    All = new Place(right - all, RowTopOf(height), all, ButtonHeight),
                    Key = new Place(BesideDivider, ButtonMiddle - KeyHeight / 2, key, KeyHeight),
                    Words = new Place(BesideDivider + before, 0, word, ButtonHeight),
                    Divider = i == 0 ? default : DividerAt(right - all, height),
                };
                right -= all;
            }
            return made;
        }

        /// <summary>Behind the button of something that is open, and the line under it, in the button. As a view in use has them.</summary>
        internal static Place OpenBox(float width) => new Place(2, 2, width - 4, ViewHeight);

        internal static Place OpenLine(float width) => new Place(2, ViewHeight, width - 4, 2);

        /// <summary>The three discs of the recording button's symbol, in the place for its word.</summary>
        internal static Place RecordDisc(Place words, int disc)
        {
            float size = disc == 0 ? RecordSize : disc == 1 ? 14 : 9;
            return new Place(words.X + (words.Width - size) / 2, words.Y + (words.Height - size) / 2, size, size);
        }

        /// <summary>The speaker with its waves, in the place for its word.</summary>
        internal static Place Speaker(Place words) => new Place(words.X + (words.Width - SpeakerSize) / 2, words.Y + (words.Height - SpeakerSize) / 2, SpeakerSize, SpeakerSize);

        /// <summary>The cross that is there in place of its waves while it's muted.</summary>
        internal static Place SpeakerCross(Place words)
        {
            Place all = Speaker(words);
            return new Place(all.X + all.Width * .57f, all.Y + (all.Height - all.Width * .5f) / 2, all.Width * .5f, all.Width * .5f);
        }

        /// <param name="text">How wide its name is.</param>
        internal static float KeyWidth(float text, float height) => Mathf.Max(text + 8, height);

        // What the mouse is on, in words.
        internal const float TipHeight = 28;
        private const float TipPadding = 9, TipGap = 11, AboveBarTip = 8;
        internal static readonly TextLook TipText = new TextLook(Lettering.Medium, 15);

        /// <param name="words">How wide the text is.</param>
        /// <param name="key">0 without one.</param>
        /// <param name="x">Where its middle is, or its left end when it stands beside something.</param>
        /// <param name="y">Its top.</param>
        internal static Place Tip(float words, float key, float x, bool isBeside, float y, float width)
        {
            float all = 2 * TipPadding + words + (key > 0 ? TipGap + KeyWidth(key, KeyHeight) : 0);
            return new Place(Mathf.Max(Mathf.Min(isBeside ? x : x - all / 2, width - Margin - all), Margin), y, all, TipHeight);
        }

        internal static float TipOverBar(float height) => height - BarHeight - AboveBarTip - TipHeight;

        internal const float TipUnderCard = RowTop + CardHeight + CardGap;

        // In it, from its top left.
        internal static Place TipWords(float words) => new Place(TipPadding, 0, words, TipHeight);

        internal static Place TipKey(float key, Place tip) => new Place(tip.Width - TipPadding - KeyWidth(key, KeyHeight), (TipHeight - KeyHeight) / 2, KeyWidth(key, KeyHeight), KeyHeight);

        // The mod's own lines, above the middle of the bar. What the mouse is on has its words between.
        internal const float SaidGap = 6, SaidPadding = 28;
        /// <summary>How high a line is, and how much higher one that takes two.</summary>
        private const float SaidHeight = 32, SecondLine = 22;
        internal static readonly TextLook SaidText = new TextLook(Lettering.Medium, 17, Side.Center, 2);

        /// <summary>How wide one may be: it stays beside the swing meter.</summary>
        internal static float MostSaid(float width) => width - 2 * 570;

        /// <param name="text">How wide its text would be in one line.</param>
        internal static float SaidHeightOf(float text, float width) => text + SaidPadding > MostSaid(width) ? SaidHeight + SecondLine : SaidHeight;

        /// <param name="below">How much room the newer ones take, which are below it.</param>
        internal static Place Said(float text, float high, float below, float width, float height)
        {
            float wide = Mathf.Min(text, MostSaid(width));
            return new Place((width - wide) / 2, TipOverBar(height) - SaidGap - below - high, wide, high);
        }

        // Menus.
        internal const float MenuEdge = 4, MenuRow = 28, MenuGap = 4;
        private const float SpeedsWidth = 76;
        internal static readonly TextLook MenuText = new TextLook(Lettering.Medium, 16);

        /// <summary>The text of a row. In the middle of it, or in line with that of the filter which the menu belongs to.</summary>
        internal static Place MenuWords(float width, bool isCentred) => isCentred ? new Place(0, 0, width, MenuRow) : new Place(FilterWords.X - MenuEdge, 0, width - FilterWords.X, MenuRow);

        /// <summary>Where a menu of a filter has to end at the latest.</summary>
        internal static float MenuLimit(float height) => height - BarHeight - AboveBar;

        /// <summary>The menu of the speeds, over its button.</summary>
        internal static MenuRows Speeds(int count, int chosen, float height)
        {
            Place button = LeftButton(BarButton.Speed, height);
            return MenuRows.Above(count, chosen, button.X + (button.Width - SpeedsWidth) / 2, height - BarHeight - 6, SpeedsWidth);
        }

        // The parts of the copied display that would be under the panels.

        /// <summary>Beside the list, whether that shows or not.</summary>
        internal static Vector2 MeterMiddle(Vector2 screen) => new Vector2(478, screen.y - BarHeight - 300);

        /// <summary>The top right of the wind sign.</summary>
        /// <param name="top">What <see cref="WindTop"/> says.</param>
        internal static Vector2 Wind(Vector2 screen, float top) => new Vector2(screen.x - Margin, top);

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
