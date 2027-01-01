using UnityEngine;

namespace ReplayViewer
{
    /// <summary>A place on the screen, from the top left of what it is in.</summary>
    internal readonly struct Place
    {
        internal readonly float X, Y, Width, Height;

        internal Place(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        internal float Right => X + Width;
        internal float Bottom => Y + Height;

        internal bool Contains(Vector2 at) => at.x >= X && at.x < Right && at.y >= Y && at.y < Bottom;

        /// <summary>The same, smaller by so much on every side.</summary>
        internal Place Inside(float by) => new Place(X + by, Y + by, Width - 2 * by, Height - 2 * by);
    }

    internal enum Lettering { Heading, Heavy, Medium }

    internal static class LineHeights
    {
        /// <summary>
        /// How high a line of these letters is, next to their size: from the top to the bottom that the game's fonts have. A text
        /// whose place is lower isn't drawn at all, not even cut off.
        /// </summary>
        internal static float Of(Lettering letters) => letters == Lettering.Heading ? 1.26f : 1.2f;

        /// <summary>
        /// How high the place of a text has to be, next to its size, whatever script it is in: letters that the game's fonts don't
        /// have come from others, whose lines are higher. There is never room for a line more, which would be over what is below.
        /// </summary>
        internal static float Room(int lines) => lines == 1 ? 2 : 1.5f * lines;
    }

    internal enum Side { Left, Center, Right }

    /// <summary>What a text looks like. Where there is no room for all of it, it ends in "...".</summary>
    internal readonly struct TextLook
    {
        internal readonly Lettering Font;
        internal readonly float Size;
        internal readonly Side Side;
        /// <summary>The most lines it may take.</summary>
        internal readonly int Lines;

        internal TextLook(Lettering font, float size, Side side = Side.Left, int lines = 1)
        {
            Font = font;
            Size = size;
            Side = side;
            Lines = lines;
        }

        /// <summary>How high one of its lines is. No place may be lower.</summary>
        internal float LineHeight => Size * LineHeights.Of(Font);
    }

    /// <summary>
    /// Every place and size of the replay list. The numbers are for a screen of 1920 x 1080; what the menu makes of other
    /// shapes is wider or higher, never less. The colours are in <see cref="ListPalette"/>.
    /// </summary>
    internal static class ListLook
    {
        // At the left: a plain part with an upright line at its edge, or the main menu's waves, which are where the menu has them.
        internal static Place Sidebar(float height) => new Place(0, 0, 397, height);

        /// <summary>It goes on below the part at the left, so that nothing shows in between.</summary>
        internal static Place Upright(float height) => new Place(0, 0, 402, height);

        /// <summary>The furthest first.</summary>
        internal static Place Wave(int wave, float height) => new Place(-8.4f - 84 * wave, 0, 821, height);

        internal static readonly Place Title = new Place(60, 38, 380, 112);
        internal static readonly TextLook TitleText = new TextLook(Lettering.Heading, 86);

        private const float FilterTop = 174, FilterStep = 94.5f, FilterHeight = 81, OffScreen = 40;
        internal const float FilterRadius = 21, FilterTextX = OffScreen + 60;
        internal static readonly TextLook FilterText = new TextLook(Lettering.Heading, 38);

        /// <summary>One of the filters. Its left corners are off the screen.</summary>
        internal static Place Filter(ListFilter filter, bool isOn) =>
            new Place(-OffScreen, FilterTop + (int)filter * FilterStep, OffScreen + (isOn ? 354 : 300), FilterHeight);

        // The squares that pick the colours, at the bottom left: those for the list, and below them those for the viewer.
        private const float SquareX = 62, SquareStep = 62, SquareSize = 48, BelowSquares = 62, BetweenChoices = 108, DotSize = 18;
        /// <summary>How many squares are beside each other, and how many lines of them each choice has.</summary>
        internal const int SquaresInLine = 4;
        private static int SquareLines => (ListPalette.Count + SquaresInLine - 1) / SquaresInLine;
        /// <summary>How round a square is, and how wide its edge.</summary>
        internal const float SquareRadius = 11, SquareLine = 2;
        /// <summary>How far the ring around the one in use goes out, how wide it is, and how round.</summary>
        internal const float SquareRing = 6, SquareRingWidth = 3, SquareRingRadius = 16;
        /// <summary>How far the frame of a controller goes out. It covers the edge, and leaves the ring free.</summary>
        internal const float SquareFocus = 2;

        /// <summary>Where the first line of a choice begins.</summary>
        private static float SquareTop(ColourChoice of, float height)
        {
            float moreLines = (SquareLines - 1) * SquareStep;
            return height - BelowSquares - SquareSize - moreLines - (of == ColourChoice.List ? BetweenChoices + moreLines : 0);
        }

        internal static Place Square(ColourChoice of, int square, float height) =>
            new Place(SquareX + square % SquaresInLine * SquareStep, SquareTop(of, height) + square / SquaresInLine * SquareStep, SquareSize, SquareSize);

        /// <summary>What the squares of a choice are for, above them.</summary>
        internal static Place SquareLabel(ColourChoice of, float height) => new Place(SquareX - 1, SquareTop(of, height) - 41, 300, 35);

        internal static readonly TextLook SquareText = new TextLook(Lettering.Heading, 27);

        /// <summary>From the square's top left.</summary>
        internal static readonly Place Dot = new Place((SquareSize - DotSize) / 2, (SquareSize - DotSize) / 2, DotSize, DotSize);

        /// <summary>How wide the line around a button, a filter and a result is.</summary>
        internal const float Outline = 3;

        // The panel is a binder: a strip with rings at its left, and beside that a page with what is seen of the list.
        private const float PanelLeft = 450, Margin = 42, BelowPanel = 165;
        internal const float PanelRadius = 24;
        private const float RowLeft = 12, RowRight = 24;

        internal static Place Panel(float width, float height) =>
            new Place(PanelLeft, Margin, width - PanelLeft - Margin, height - Margin - BelowPanel);

        private const float StripWidth = 62, RingX = -23, RingWidth = 83, RingHeight = 32, RingMargin = 34, RingStep = 96.6f;
        /// <summary>How far the page goes on to the left below the strip, where its round corners aren't seen.</summary>
        internal const float BelowStrip = 40;

        /// <summary>From the panel's top left.</summary>
        internal static Place Page(Place panel) => new Place(StripWidth, 0, panel.Width - StripWidth, panel.Height);

        /// <summary>How many rings fit on a panel, always about as close to each other.</summary>
        internal static int Rings(Place panel) => Mathf.Max(1, Mathf.RoundToInt(RingRoom(panel) / RingStep) + 1);

        private static float RingRoom(Place panel) => panel.Height - 2 * RingMargin - RingHeight;

        /// <summary>From the panel's top left. They stick out at its left.</summary>
        internal static Place Ring(int ring, Place panel) =>
            new Place(RingX, RingMargin + ring * RingRoom(panel) / Mathf.Max(1, Rings(panel) - 1), RingWidth, RingHeight);

        /// <summary>What is free above the first line and below the last.</summary>
        internal const float Edge = 16.5f;
        private const float ViewMargin = 10;

        /// <summary>From the panel's top left.</summary>
        internal static Place View(Place panel) => new Place(StripWidth, ViewMargin, panel.Width - StripWidth, panel.Height - 2 * ViewMargin);

        internal static readonly TextLook EmptyText = new TextLook(Lettering.Medium, 28, Side.Center, 2);

        internal const float TrackRadius = 5, GripRadius = 7;

        /// <summary>From the panel's top left.</summary>
        internal static Place Track(Place view) => new Place(view.Right - 17, 14, 10, view.Height - 28);

        /// <summary>How long the handle is next to its track. A long list doesn't make it too small to grab.</summary>
        internal static float Handle(float room, float height) => height <= room ? 1 : Mathf.Max(room / height, 0.08f);

        // The lines.
        internal const float HeadingHeight = 56, RowHeight = 111, RowGap = 13.5f, RowStep = RowHeight + RowGap;
        internal static readonly TextLook HeadingText = new TextLook(Lettering.Heading, 32);

        /// <param name="width">What is seen of the list is so wide.</param>
        internal static Place Heading(float y, float width) => new Place(RowLeft + 6, y, width - RowLeft - RowRight - 6, HeadingHeight - 10);

        internal static Place Row(float y, float width) => new Place(RowLeft, y, width - RowLeft - RowRight, RowHeight);

        // In a row, from its top left. What is at its right goes by its width.
        internal const float RowRadius = 19.5f, Border = 4.5f, InnerRadius = RowRadius - Border;
        internal static readonly Place Tile = new Place(Border, Border, 195, RowHeight - 2 * Border);

        /// <summary>A picture that fills the tile without being squeezed, from the tile's top left. What is too much is cut off.</summary>
        /// <param name="shape">Its width next to its height.</param>
        internal static Place Picture(float shape)
        {
            // Nothing cuts off its right side, so there it has to fit.
            float height = Mathf.Max(shape > 0 ? Tile.Width / shape : 0, Tile.Height);
            return new Place(0, (Tile.Height - height) / 2, Tile.Width, height);
        }

        private const float NameX = 220.5f, NameWidth = 280, NoteX = 514.5f, DateWidth = 200, PillWidth = 156;
        internal const float PillRadius = 15, TagRadius = 10.5f, TagPadding = 12, TagHeight = 28;

        private static float PillX(float width) => width - 22.5f - PillWidth;

        private static float DateX(float width) => PillX(width) - 21 - DateWidth;

        private static float NoteWidth(float width) => DateX(width) - 21 - NoteX;

        internal static readonly Place Name = new Place(NameX, 18, NameWidth, 46), Under = new Place(NameX, 64, NameWidth, 28);
        /// <summary>The name of a file that can't be read, and why it can't.</summary>
        internal static Place FileName(float width) => new Place(NameX, 22, DateX(width) - 21 - NameX, 34);

        internal static Place Problem(float width) => new Place(NameX, 58, DateX(width) - 21 - NameX, 30);

        /// <param name="tagLines">How many lines the tag under it has, or 0 without one.</param>
        internal static Place Note(float width, int tagLines) =>
            tagLines == 0 ? new Place(NoteX, 10, NoteWidth(width), RowHeight - 20) : new Place(NoteX, tagLines == 1 ? 20 : 8, NoteWidth(width), 34);

        /// <summary>How wide a tag may be. It has no room for less than its text, so it may come closer to the date than a note.</summary>
        internal static float MostTag(float width) => DateX(width) - 8 - NoteX;

        /// <param name="text">How wide its text is, which has one line.</param>
        internal static Place Tag(float width, float text, bool underNote) =>
            new Place(NoteX, underNote ? 59 : (RowHeight - TagHeight) / 2, Mathf.Min(text + 2 * TagPadding, MostTag(width)), TagHeight);

        // One with more lines, under a note or by itself.
        private const float TagTop = 42, TagEnd = 105.5f, TagEdge = 8;

        private static float TagHeightOf(float size, int lines) => lines * size * LineHeights.Of(Lettering.Heavy) + TagHeight - TagText.LineHeight;

        internal static int MostTagLines(float size, bool underNote) =>
            (int)(((underNote ? TagEnd - TagTop : RowHeight - 2 * TagEdge) - TagHeight + TagText.LineHeight) / (size * LineHeights.Of(Lettering.Heavy)));

        /// <param name="text">How wide its longest line is, in letters of this <paramref name="size"/>.</param>
        internal static Place Tag(float width, float text, float size, int lines, bool underNote)
        {
            float height = TagHeightOf(size, lines);
            return new Place(NoteX, ((underNote ? TagTop + TagEnd : RowHeight) - height) / 2, Mathf.Min(text + 2 * TagPadding, MostTag(width)), height);
        }

        /// <summary>Where a note is typed.</summary>
        internal static Place Field(float width) => new Place(NoteX - 14, (RowHeight - 54) / 2, NoteWidth(width) + 28, 54);

        internal const float FieldPadding = 14, FieldBorder = 3;

        internal static Place Date(float width) => new Place(DateX(width), 26, DateWidth, 30);

        internal static Place Length(float width) => new Place(DateX(width), 55, DateWidth, 28);

        internal static Place Pill(float width) => new Place(PillX(width), 25, PillWidth, 61);

        internal static readonly TextLook NameText = new TextLook(Lettering.Heading, 36), UnderText = new TextLook(Lettering.Medium, 21);
        internal static readonly TextLook FileNameText = new TextLook(Lettering.Heavy, 25), ProblemText = new TextLook(Lettering.Medium, 22);
        internal static readonly TextLook NoteText = new TextLook(Lettering.Medium, 23, lines: 3), TagText = new TextLook(Lettering.Heavy, 18.75f);
        internal static readonly TextLook DateText = new TextLook(Lettering.Medium, 21.5f, Side.Right), LengthText = new TextLook(Lettering.Medium, 20, Side.Right);
        internal static readonly TextLook PillText = new TextLook(Lettering.Heading, 29, Side.Center);

        // The buttons under the panel.
        internal const float ButtonRadius = 19.5f;
        private const float ButtonHeight = 85.5f, ButtonGap = 15;
        private static readonly float[] Widths = { 210, 151, 205, 160, 246, 143 };
        internal static readonly TextLook ButtonText = new TextLook(Lettering.Heading, 34, Side.Center);

        /// <summary>The first four are at the left, one next to the other, and the last two at the right.</summary>
        internal static Place Button(ListButton button, float width, float height)
        {
            int at = (int)button;
            bool isLeft = button < ListButton.OpenFolder;
            float x = isLeft ? PanelLeft : width - Margin;
            if (isLeft)
                for (int i = 0; i < at; i++)
                    x += Widths[i] + ButtonGap;
            else
                for (int i = Widths.Length - 1; i >= at; i--)
                    x -= Widths[i] + (i > at ? ButtonGap : 0);
            return new Place(x, height - 133.5f, Widths[at], ButtonHeight);
        }

        /// <summary>One line for what went wrong, under the buttons, on a box of its own: what is behind it can have any colour.</summary>
        /// <param name="text">How wide its text is.</param>
        internal static Place Line(float text, float width, float height) =>
            new Place(PanelLeft, height - 42, Mathf.Min(text + 2 * TagPadding, width - PanelLeft - Margin), 34);

        internal static readonly TextLook LineText = new TextLook(Lettering.Medium, 23);

        /// <summary>How far the frame around what a controller has selected goes out.</summary>
        internal const float Highlight = 6;
    }

    /// <summary>What squares pick the colours of, from top to bottom.</summary>
    internal enum ColourChoice { List, Viewer }

    /// <summary>The buttons under the list, from left to right.</summary>
    internal enum ListButton { Watch, Pin, EditNote, Delete, OpenFolder, Back }
}
