using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The looks of the replay list that a player can pick from, in the order of their squares. The names are in the settings file.</summary>
    internal enum ListPreset { Graphite, Cream, Charcoal, LightGray }

    /// <summary>What the mouse is doing with something.</summary>
    internal enum Touch { None, Over, Pressed }

    /// <summary>
    /// Every colour of the replay list and of the viewer in one of their looks. Where things are and how big is in
    /// <see cref="ListLook"/> and <see cref="ViewerLook"/>.
    /// </summary>
    internal sealed class ListPalette
    {
        /// <summary>Behind it all, and the part at the left with the upright line at its edge.</summary>
        internal Color Back, Side, Upright, Title;
        /// <summary>Behind it all is what the main menu has there, darkened by <see cref="Shade"/>, and at the left its waves, the furthest first.</summary>
        internal bool HasScenery;
        internal Color Shade;
        internal readonly Color[] Waves = new Color[3];

        internal Color FilterOn, FilterOnText, Filter, FilterLine, FilterText;

        internal Color Strip, Ring, Panel, Heading;

        /// <summary>A row, one that is selected and what is around that, and one that can't be watched.</summary>
        internal Color Row, RowSelected, Selected, RowOff;
        internal Color Tile, TileOff, Text, Dim, OffText, Problem, Tag, TagText;
        /// <summary>The result, and what is different when the replay isn't whole or can't be watched.</summary>
        internal Color Result, ResultLine, ResultText, PartLine, PartText;

        /// <summary>The field that a note is typed in. Its letters are like the row's.</summary>
        internal Color Field, FieldLine, Marked;
        internal Color Rail, Grip;

        internal Color Watch, WatchLine, WatchText, Button, ButtonLine, ButtonText, ButtonOff, ButtonOffLine, ButtonOffText;

        /// <summary>
        /// The frame around what a controller is on: its outer half, and the inner one next to the button's own line. One is
        /// dark and one light, so that it is seen on anything.
        /// </summary>
        internal Color Focus, FocusInside;
        /// <summary>The same for a square, which has it on its edge. The ring next to it has another colour.</summary>
        internal Color SquareFocus;

        /// <summary>The square that picks this look, the same in all of them.</summary>
        internal Color Square, Dot;
        /// <summary>The edge of every square, and the ring around the one that is in use.</summary>
        internal Color SquareLine, SquareRing;
        /// <summary>What a row of squares is for.</summary>
        internal Color SquareLabel;

        /// <summary>How many times brighter a box gets under the mouse, little enough to read what is on it. With 1 it gets a little darker instead, which can't be seen on dark ones.</summary>
        internal float Lift = 1;

        private const float DarkLift = 1.15f;
        /// <summary>How much of its light a box keeps under the mouse and when it is pressed, and what is left of <see cref="Lift"/> then.</summary>
        internal const float OverLight = .93f, PressedLight = .8f, PressedLift = .65f;

        /// <summary>What a box looks like with the mouse on it, for those that the engine doesn't tint by itself.</summary>
        internal Color Touched(Color colour, Touch touch)
        {
            float light = touch == Touch.None ? 1 : Lift > 1 ? touch == Touch.Over ? Lift : Lift * PressedLift : touch == Touch.Over ? OverLight : PressedLight;
            return new Color(colour.r * light, colour.g * light, colour.b * light, colour.a);
        }

        // Only in the viewer.
        /// <summary>The dots and markers of events: hits and knockouts, finishes, and the rest.</summary>
        internal Color Hit = Of(0xff7d6e), Finish = Of(0x8fd3a8), Other = Of(0xb9a2ff);
        /// <summary>The same in every look: the dot of the recording button, and what is behind panels and menus.</summary>
        internal readonly Color Record = Of(0xe5382f), Shadow = Of(0x000000, .3f), MenuShadow = Of(0x000000, .45f);

        internal Color Of(EventColour colour) => colour == EventColour.Hit ? Hit : colour == EventColour.Finish ? Finish : Other;

        private static readonly ListPalette Graphite = new ListPalette
        {
            Back = Of(0x1f2326), Side = Of(0x2d3135), Upright = Of(0x9ccb79), Title = Of(0xf2f4f4),
            FilterOn = Of(0x1f2326), FilterOnText = Of(0x9ccb79), Filter = Of(0x393f44), FilterLine = Of(0x393f44), FilterText = Of(0xd9dddf),
            Strip = Of(0x3a4146), Ring = Of(0xc4cad4), Panel = Of(0x2d3135), Heading = Of(0xb0b7bb),
            Row = Of(0x3c4348), RowSelected = Of(0x4b5258), Selected = Of(0x9ccb79), RowOff = Of(0x33383c),
            Tile = Of(0x555e64), TileOff = Of(0x454c51), Text = Of(0xf2f4f4), Dim = Of(0xb4bbbf), OffText = Of(0xa2a9ad), Problem = Of(0xffb08c), Tag = Of(0x2d3135), TagText = Of(0xcfd5d8),
            Result = Of(0x31383c), ResultLine = Of(0x9ccb79), ResultText = Of(0x9ccb79), PartLine = Of(0x7b8288), PartText = Of(0xc3c9cc),
            Field = Of(0x1f2326), FieldLine = Of(0x9ccb79), Marked = Of(0x9ccb79, 0.4f), Rail = Of(0x1f2326), Grip = Of(0x858d93),
            Watch = Of(0x262b2e), WatchLine = Of(0x9ccb79), WatchText = Of(0x9ccb79), Button = Of(0x2d3135), ButtonLine = Of(0x555e64), ButtonText = Of(0xe6e9ea),
            ButtonOff = Of(0x23272a), ButtonOffLine = Of(0x363d41), ButtonOffText = Of(0x6c757a),
            Focus = Of(0xffe65b), FocusInside = Of(0x1f2326), SquareFocus = Of(0xffe65b),
            Square = Of(0x4b5258), Dot = Of(0x9ccb79), SquareLine = Of(0x8a9298), SquareRing = Of(0x9ccb79), SquareLabel = Of(0xb0b7bb), Lift = DarkLift,
        };

        private static readonly ListPalette Cream = new ListPalette
        {
            Back = Of(0x50302f), Side = Of(0xfcfadd), Upright = Of(0x9ccb79), Title = Of(0x2f3e57),
            HasScenery = true, Shade = Of(0x241513, 0.35f), Waves = { [0] = Of(0x9cca76, 0x77 / 255f), [1] = Of(0x9cca76), [2] = Of(0xfdfcdd) },
            FilterOn = Of(0x2f3e57), FilterOnText = Of(0xfdfcdd), Filter = Of(0xfffdf0), FilterLine = Of(0xc9bd8f), FilterText = Of(0x2f3e57),
            Strip = Of(0xe6dcb4), Ring = Of(0xffffff), Panel = Of(0xf6f1d3), Heading = Of(0x6d7890),
            Row = Of(0xfffdf2), RowSelected = Of(0xffffff), Selected = Of(0xef6a2e), RowOff = Of(0xe9e2c3),
            Tile = Of(0x9ccb79), TileOff = Of(0xb1b2a3), Text = Of(0x2f3e57), Dim = Of(0x6d7890), OffText = Of(0x58637b), Problem = Of(0x9c3d17), Tag = Of(0xffe3cf), TagText = Of(0xa5431a),
            Result = Of(0xffffff), ResultLine = Of(0x6f9657), ResultText = Of(0x4f7a37), PartLine = Of(0xa7afbf), PartText = Of(0x6d7890),
            Field = Of(0xffffff), FieldLine = Of(0xef6a2e), Marked = Of(0xffe65b, 0.7f), Rail = Of(0xe6dcb4), Grip = Of(0x6f9657),
            Watch = Of(0xfffdf2), WatchLine = Of(0xef6a2e), WatchText = Of(0xd9561c), Button = Of(0xfcfadd), ButtonLine = Of(0xc9bd8f), ButtonText = Of(0x2f3e57),
            ButtonOff = Of(0xd6cda9), ButtonOffLine = Of(0xb9ae85), ButtonOffText = Of(0x908a75),
            Focus = Of(0xfcfadd), FocusInside = Of(0x2f3e57), SquareFocus = Of(0xd9561c),
            Square = Of(0xfcfadd), Dot = Of(0xef6a2e), SquareLine = Of(0xc9bd8f), SquareRing = Of(0x2f3e57), SquareLabel = Of(0x2f3e57),
            Hit = Of(0xd9453a), Finish = Of(0x4f8f3f), Other = Of(0x7d5fd0),
        };

        private static readonly ListPalette Charcoal = new ListPalette
        {
            Back = Of(0x070a0d), Side = Of(0x181b1d), Upright = Of(0x86d15c), Title = Of(0xf4f6f6),
            FilterOn = Of(0x070a0d), FilterOnText = Of(0x86d15c), Filter = Of(0x272c30), FilterLine = Of(0x272c30), FilterText = Of(0xdfe3e5),
            Strip = Of(0x262b2f), Ring = Of(0xd3d9e3), Panel = Of(0x181b1d), Heading = Of(0xa9b1b5),
            Row = Of(0x272c30), RowSelected = Of(0x32383d), Selected = Of(0x86d15c), RowOff = Of(0x1f2326),
            Tile = Of(0x3c4349), TileOff = Of(0x2e3439), Text = Of(0xf4f6f6), Dim = Of(0xa3abb0), OffText = Of(0x929a9f), Problem = Of(0xffa784), Tag = Of(0x181b1d), TagText = Of(0xc9cfd2),
            Result = Of(0x1c1f22), ResultLine = Of(0x86d15c), ResultText = Of(0x86d15c), PartLine = Of(0x6b747b), PartText = Of(0xb9c0c4),
            Field = Of(0x070a0d), FieldLine = Of(0x86d15c), Marked = Of(0x86d15c, 0.4f), Rail = Of(0x070a0d), Grip = Of(0x6b747b),
            Watch = Of(0x101416), WatchLine = Of(0x86d15c), WatchText = Of(0x86d15c), Button = Of(0x181b1d), ButtonLine = Of(0x485056), ButtonText = Of(0xf4f6f6),
            ButtonOff = Of(0x0e1113), ButtonOffLine = Of(0x282e32), ButtonOffText = Of(0x5d666c),
            Focus = Of(0xffe65b), FocusInside = Of(0x070a0d), SquareFocus = Of(0xffe65b),
            Square = Of(0x070a0d), Dot = Of(0x86d15c), SquareLine = Of(0x7a838a), SquareRing = Of(0x86d15c), SquareLabel = Of(0xa9b1b5), Lift = DarkLift,
        };

        private static readonly ListPalette LightGray = new ListPalette
        {
            Back = Of(0x565c61), Side = Of(0xeceeef), Upright = Of(0x5fa63f), Title = Of(0x2a2e31),
            FilterOn = Of(0xffffff), FilterOnText = Of(0x4a8a2e), Filter = Of(0xd7dbdd), FilterLine = Of(0xd7dbdd), FilterText = Of(0x2f3438),
            Strip = Of(0xc4cacd), Ring = Of(0xf1f5ff), Panel = Of(0xdde0e2), Heading = Of(0x545c62),
            Row = Of(0xf3f5f5), RowSelected = Of(0xffffff), Selected = Of(0x5fa63f), RowOff = Of(0xcfd4d7),
            Tile = Of(0xb3babf), TileOff = Of(0xa7afb4), Text = Of(0x2a2e31), Dim = Of(0x6a7278), OffText = Of(0x50575d), Problem = Of(0x96340f), Tag = Of(0xd7dbdd), TagText = Of(0x454c51),
            Result = Of(0xffffff), ResultLine = Of(0x5fa63f), ResultText = Of(0x4a8a2e), PartLine = Of(0x9aa1a6), PartText = Of(0x6a7278),
            Field = Of(0xffffff), FieldLine = Of(0x5fa63f), Marked = Of(0x5fa63f, 0.4f), Rail = Of(0xc4cacd), Grip = Of(0x737c82),
            Watch = Of(0xffffff), WatchLine = Of(0x5fa63f), WatchText = Of(0x4a8a2e), Button = Of(0xe6e9ea), ButtonLine = Of(0xaab1b5), ButtonText = Of(0x2a2e31),
            ButtonOff = Of(0x6a7177), ButtonOffLine = Of(0x7e868c), ButtonOffText = Of(0xa5acb1),
            Focus = Of(0xffe65b), FocusInside = Of(0x2a2e31), SquareFocus = Of(0xd9561c),
            Square = Of(0xeceeef), Dot = Of(0x5fa63f), SquareLine = Of(0x9aa1a6), SquareRing = Of(0x5fa63f), SquareLabel = Of(0x545c62),
            Hit = Of(0xd9453a), Finish = Of(0x4f8f3f), Other = Of(0x7d5fd0),
        };

        private static readonly ListPalette[] _all = { Graphite, Cream, Charcoal, LightGray };

        internal static int Count => _all.Length;

        /// <summary>A number in the settings file that stands for none of them gives the first.</summary>
        internal static ListPalette Of(ListPreset preset) => preset >= 0 && (int)preset < _all.Length ? _all[(int)preset] : Graphite;

        /// <param name="alpha">1 can't be seen through.</param>
        private static Color Of(int rgb, float alpha = 1) => new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, alpha);
    }
}
