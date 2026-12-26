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

        /// <summary>The same, smaller by so much on every side.</summary>
        internal Place Inside(float by) => new Place(X + by, Y + by, Width - 2 * by, Height - 2 * by);
    }

    internal enum Lettering { Heading, Heavy, Medium }

    internal enum Side { Left, Center, Right }

    /// <summary>What a text looks like. Where there is no room for all of it, it ends in "...".</summary>
    internal readonly struct TextLook
    {
        internal readonly Lettering Font;
        internal readonly float Size;
        internal readonly Color Colour;
        internal readonly Side Side;
        /// <summary>The most lines it may take.</summary>
        internal readonly int Lines;
        /// <summary>From the top of its place on, instead of in the middle.</summary>
        internal readonly bool FromTop;

        internal TextLook(Lettering font, float size, Color colour, Side side = Side.Left, int lines = 1, bool fromTop = false)
        {
            Font = font;
            Size = size;
            Colour = colour;
            Side = side;
            Lines = lines;
            FromTop = fromTop;
        }

        internal TextLook In(Color colour) => new TextLook(Font, Size, colour, Side, Lines, FromTop);
    }

    /// <summary>
    /// Every place, size and colour of the replay list. The numbers are for a screen of 1920 x 1080; what the menu makes of
    /// other shapes is wider or higher, never less.
    /// </summary>
    internal static class ListLook
    {
        internal static readonly Color Cream = Of(0xfcfadd), Navy = Of(0x2f3e57), LightGreen = Of(0x9ccb79), Green = Of(0x6f9657), Orange = Of(0xef6a2e),
            Grey = Of(0x6d7890), Brown = Of(0x50302f), Rust = Of(0xa5431a), Peach = Of(0xffe3cf), Yellow = Of(0xffe65b), Rail = Of(0xd7c29b);
        internal static readonly Color Selection = Of(0xffe65b, 0.7f);
        internal static readonly Color PanelColour = Of(0xfcfadd, 0.95f), IdleFilter = Of(0xffffff, 0.55f);
        /// <summary>What a replay that can't be watched is tinted with, and a button that does nothing now.</summary>
        internal static readonly Color Faded = Of(0xe4e2d4), ButtonOff = Of(0x857066), ButtonOffText = Of(0xfcfadd, 0.45f);

        // Behind it all: cream with two green stripes, all leaning the same way.
        /// <summary>How far right the edge of each colour is at the top, the last one first.</summary>
        internal static readonly (float At, Color Colour)[] Stripes = { (727.1f, Green), (654.4f, LightGreen), (557.4f, Cream) };
        /// <summary>How far the edges lean to the right, in degrees, and how much further left they are for each unit down.</summary>
        internal const float Lean = 25, LeanPerUnit = 0.4663f;

        internal static readonly Place Title = new Place(60, 38, 380, 112), Kept = new Place(63, 138, 300, 110);
        internal static readonly TextLook TitleText = new TextLook(Lettering.Heading, 86, Navy);
        internal static readonly TextLook KeptText = new TextLook(Lettering.Medium, 24, Grey, lines: 4, fromTop: true);

        private const float FilterTop = 264, FilterStep = 94.5f, FilterHeight = 81, OffScreen = 40;
        internal const float FilterRadius = 21, FilterTextX = OffScreen + 60;
        internal static readonly TextLook FilterText = new TextLook(Lettering.Heading, 38, Navy);

        /// <summary>One of the filters. Its left corners are off the screen.</summary>
        internal static Place Filter(ListFilter filter, bool isOn) =>
            new Place(-OffScreen, FilterTop + (int)filter * FilterStep, OffScreen + (isOn ? 354 : 300), FilterHeight);

        // The panel, and in it what is seen of the list.
        private const float PanelLeft = 450, Margin = 42, BelowPanel = 165;
        internal const float PanelRadius = 24, RowMargin = 24;

        internal static Place Panel(float width, float height) =>
            new Place(PanelLeft, Margin, width - PanelLeft - Margin, height - Margin - BelowPanel);

        /// <summary>What is free above the first line and below the last.</summary>
        internal const float Edge = 16.5f;
        private const float ViewMargin = 10;

        /// <summary>From the panel's top left.</summary>
        internal static Place View(Place panel) => new Place(0, ViewMargin, panel.Width, panel.Height - 2 * ViewMargin);

        internal static readonly TextLook EmptyText = new TextLook(Lettering.Medium, 28, Grey, Side.Center, 2);

        internal static Place Track(Place view) => new Place(view.Width - 17, 14, 10, view.Height - 28);

        /// <summary>How long the handle is next to its track. A long list doesn't make it too small to grab.</summary>
        internal static float Handle(float room, float height) => height <= room ? 1 : Mathf.Max(room / height, 0.08f);

        // The lines.
        internal const float HeadingHeight = 56, RowHeight = 111, RowGap = 13.5f, RowStep = RowHeight + RowGap;
        internal static readonly TextLook HeadingText = new TextLook(Lettering.Heading, 32, Navy);

        internal static Place Heading(float y, float width) => new Place(RowMargin + 6, y, width - 2 * RowMargin, HeadingHeight - 10);

        internal static Place Row(float y, float width) => new Place(RowMargin, y, width - 2 * RowMargin, RowHeight);

        // In a row, from its top left. What is at its right goes by its width.
        internal const float RowRadius = 19.5f, Border = 4.5f, InnerRadius = RowRadius - Border;
        internal static readonly Place Tile = new Place(Border, Border, 195, RowHeight - 2 * Border);
        internal static readonly Color TileColour = LightGreen;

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

        internal static Place Note(float width, bool overTag) => overTag ? new Place(NoteX, 20, NoteWidth(width), 34) : new Place(NoteX, 10, NoteWidth(width), RowHeight - 20);

        /// <param name="text">How wide its text is.</param>
        internal static Place Tag(float width, float text, bool underNote) =>
            new Place(NoteX, underNote ? 59 : (RowHeight - TagHeight) / 2, Mathf.Min(text + 2 * TagPadding, NoteWidth(width)), TagHeight);

        /// <summary>Where a note is typed.</summary>
        internal static Place Field(float width) => new Place(NoteX - 14, (RowHeight - 54) / 2, NoteWidth(width) + 28, 54);

        internal const float FieldPadding = 14, FieldBorder = 3;

        internal static Place Date(float width) => new Place(DateX(width), 26, DateWidth, 30);

        internal static Place Length(float width) => new Place(DateX(width), 55, DateWidth, 28);

        internal static Place Pill(float width) => new Place(PillX(width), 25, PillWidth, 61);

        internal static readonly TextLook NameText = new TextLook(Lettering.Heading, 36, Navy), UnderText = new TextLook(Lettering.Medium, 21, Grey);
        internal static readonly TextLook FileNameText = new TextLook(Lettering.Heavy, 25, Navy), ProblemText = new TextLook(Lettering.Medium, 22, Rust);
        internal static readonly TextLook NoteText = new TextLook(Lettering.Medium, 23, Navy, lines: 3), TagText = new TextLook(Lettering.Heavy, 18.75f, Rust);
        internal static readonly TextLook DateText = new TextLook(Lettering.Medium, 21.5f, Navy, Side.Right), LengthText = new TextLook(Lettering.Medium, 20, Grey, Side.Right);
        internal static readonly TextLook PillText = new TextLook(Lettering.Heading, 29, Color.white, Side.Center);

        // The buttons under the panel.
        internal const float ButtonRadius = 19.5f;
        private const float ButtonHeight = 85.5f, ButtonGap = 15;
        private static readonly float[] Widths = { 210, 151, 205, 160, 246, 143 };
        internal static readonly TextLook ButtonText = new TextLook(Lettering.Heading, 34, Navy, Side.Center);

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

        /// <summary>One line for what went wrong, under the buttons.</summary>
        internal static Place Line(float width, float height) => new Place(PanelLeft + 4, height - 42, width - PanelLeft - Margin - 8, 34);

        internal static readonly TextLook LineText = new TextLook(Lettering.Medium, 23, Cream);

        /// <summary>How far the frame around what a controller has selected goes out.</summary>
        internal const float Highlight = 6;

        /// <param name="alpha">1 can't be seen through.</param>
        private static Color Of(int rgb, float alpha = 1) => new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, alpha);
    }

    /// <summary>The buttons under the list, from left to right.</summary>
    internal enum ListButton { Watch, Pin, EditNote, Delete, OpenFolder, Back }
}
