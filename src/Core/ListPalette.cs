using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The looks of the replay list that a player can pick from, in the order of their squares. The names are in the settings file.</summary>
    internal enum ListPreset { Graphite, Cream, Charcoal, LightGray, Peach, Mint, Sky, Lava }

    /// <summary>What the mouse is doing with something.</summary>
    internal enum Touch { None, Over, Pressed }

    /// <summary>
    /// Every colour of the replay list and of the viewer in one of their looks. <see cref="ViewerPalette"/> says what the viewer
    /// uses them for. Where things are and how big is in <see cref="ListLook"/> and <see cref="ViewerLook"/>.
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
        /// <summary>What the squares of a choice are for.</summary>
        internal Color SquareLabel;

        /// <summary>How many times brighter a box gets under the mouse, little enough to read what is on it. With 1 it gets a little darker instead, which can't be seen on dark ones.</summary>
        internal float Lift = 1;

        private const float DarkLift = 1.15f;
        /// <summary>How much of its light a box keeps under the mouse and when it is pressed, and what is left of <see cref="Lift"/> then.</summary>
        internal const float OverLight = .93f, PressedLight = .8f, PressedLift = .65f;

        // Only in the viewer.
        /// <summary>The marks of events: hits and knockouts, finishes, and the rest.</summary>
        internal Color Hit = Of(0xff7d6e), Finish = Of(0x8fd3a8), Other = Of(0xb9a2ff);
        /// <summary>The dot of the recording button, the same in every look.</summary>
        internal readonly Color Record = Of(0xe5382f);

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

        // The four below go by four palettes: cream to pink, soft greens, blues with yellow and pink, reds with yellow and black. Their texts are darker, or lighter, than those.
        private static readonly ListPalette Peach = new ListPalette
        {
            Back = Of(0xf8bbb2), Side = Of(0xffe4d9), Upright = Of(0xb02a4c), Title = Of(0x4a1f2b),
            FilterOn = Of(0xb02a4c), FilterOnText = Of(0xfffbf0), Filter = Of(0xfffbf0), FilterLine = Of(0xf0b3a6), FilterText = Of(0x4a1f2b),
            Strip = Of(0xffc8c2), Ring = Of(0xffffff), Panel = Of(0xffd7ca), Heading = Of(0x7a3f49),
            Row = Of(0xfffbf0), RowSelected = Of(0xffffff), Selected = Of(0xb02a4c), RowOff = Of(0xf7cfc2),
            Tile = Of(0xffbfb8), TileOff = Of(0xdcb3a9), Text = Of(0x4a1f2b), Dim = Of(0x75434a), OffText = Of(0x6e444a), Problem = Of(0x86240c), Tag = Of(0xffe4d5), TagText = Of(0x8c2c1c),
            Result = Of(0xffffff), ResultLine = Of(0xb02a4c), ResultText = Of(0xa32446), PartLine = Of(0xb99aa0), PartText = Of(0x75434a),
            Field = Of(0xffffff), FieldLine = Of(0xb02a4c), Marked = Of(0xffbfb8, 0.8f), Rail = Of(0xffc4bd), Grip = Of(0xb2606a),
            Watch = Of(0xfffbf0), WatchLine = Of(0xb02a4c), WatchText = Of(0xa32446), Button = Of(0xfff1e0), ButtonLine = Of(0xc9766f), ButtonText = Of(0x4a1f2b),
            ButtonOff = Of(0xf0aea5), ButtonOffLine = Of(0xdd978f), ButtonOffText = Of(0x8a4a4c),
            Focus = Of(0x4a1f2b), FocusInside = Of(0xfffbf0), SquareFocus = Of(0x4a1f2b),
            Square = Of(0xffcfca), Dot = Of(0xb02a4c), SquareLine = Of(0xd99a90), SquareRing = Of(0xb02a4c), SquareLabel = Of(0x7a3f49),
            Hit = Of(0xb52f16), Finish = Of(0x0b5f52), Other = Of(0x6a4fc4),
        };

        private static readonly ListPalette Mint = new ListPalette
        {
            Back = Of(0x86cc92), Side = Of(0xdcf6de), Upright = Of(0x1c7446), Title = Of(0x12382b),
            FilterOn = Of(0x1c6b42), FilterOnText = Of(0xf4faf4), Filter = Of(0xf4faf4), FilterLine = Of(0x9fd6a5), FilterText = Of(0x12382b),
            Strip = Of(0xa3dba8), Ring = Of(0xffffff), Panel = Of(0xcbf2cd), Heading = Of(0x35604a),
            Row = Of(0xf4faf4), RowSelected = Of(0xffffff), Selected = Of(0x1c7446), RowOff = Of(0xbbe2be),
            Tile = Of(0xace1af), TileOff = Of(0x9cc6a0), Text = Of(0x12382b), Dim = Of(0x385c4a), OffText = Of(0x3a5c4b), Problem = Of(0x842c0c), Tag = Of(0xd9f3db), TagText = Of(0x24543b),
            Result = Of(0xffffff), ResultLine = Of(0x1c7446), ResultText = Of(0x186a3f), PartLine = Of(0x9fb3a6), PartText = Of(0x4a6b5a),
            Field = Of(0xffffff), FieldLine = Of(0x1c7446), Marked = Of(0xace1af, 0.8f), Rail = Of(0xa3dba8), Grip = Of(0x3f8a5c),
            Watch = Of(0xf4faf4), WatchLine = Of(0x1c7446), WatchText = Of(0x186a3f), Button = Of(0xe3fae4), ButtonLine = Of(0x4f9a66), ButtonText = Of(0x12382b),
            ButtonOff = Of(0x7fc18b), ButtonOffLine = Of(0x6bb079), ButtonOffText = Of(0x2f6644),
            Focus = Of(0x12382b), FocusInside = Of(0xffffff), SquareFocus = Of(0x12382b),
            Square = Of(0x8fd29a), Dot = Of(0x0f4a2c), SquareLine = Of(0x79b885), SquareRing = Of(0x1c7446), SquareLabel = Of(0x35604a),
            Hit = Of(0xb52f16), Finish = Of(0x0a6468), Other = Of(0x6a4fc4),
        };

        private static readonly ListPalette Sky = new ListPalette
        {
            Back = Of(0x78c1ec), Side = Of(0xd1ebf6), Upright = Of(0xfefbba), Title = Of(0x12304f),
            FilterOn = Of(0x14588f), FilterOnText = Of(0xfefbba), Filter = Of(0xf8fcfe), FilterLine = Of(0x9fcfe6), FilterText = Of(0x12304f),
            Strip = Of(0x9ccfe6), Ring = Of(0xffffff), Panel = Of(0xc6e5f3), Heading = Of(0x30567a),
            Row = Of(0xf8fcfe), RowSelected = Of(0xfefbc8), Selected = Of(0x1566a8), RowOff = Of(0xb5d5e4),
            Tile = Of(0xf6d4e3), TileOff = Of(0x9dbfd0), Text = Of(0x12304f), Dim = Of(0x334e6b), OffText = Of(0x34506b), Problem = Of(0x8c2410), Tag = Of(0xf6d4e3), TagText = Of(0x7a2450),
            Result = Of(0xffffff), ResultLine = Of(0x1566a8), ResultText = Of(0x145c98), PartLine = Of(0x9dafbf), PartText = Of(0x4f677f),
            Field = Of(0xffffff), FieldLine = Of(0x1566a8), Marked = Of(0xfef27a, 0.9f), Rail = Of(0x9ccfe6), Grip = Of(0x2f7fb8),
            Watch = Of(0xfefbba), WatchLine = Of(0x14588f), WatchText = Of(0x14588f), Button = Of(0xf0f9fd), ButtonLine = Of(0x1f78b4), ButtonText = Of(0x12304f),
            ButtonOff = Of(0x98d1ef), ButtonOffLine = Of(0x5fabd6), ButtonOffText = Of(0x245f8a),
            Focus = Of(0x12304f), FocusInside = Of(0xfefbba), SquareFocus = Of(0x12304f),
            Square = Of(0x4cb4f0), Dot = Of(0xfefbba), SquareLine = Of(0x7fb4d0), SquareRing = Of(0x1566a8), SquareLabel = Of(0x345a7a),
            Hit = Of(0xb52f16), Finish = Of(0x0a6350), Other = Of(0x8a3fb8),
        };

        private static readonly ListPalette Lava = new ListPalette
        {
            Back = Of(0x0a0303), Side = Of(0xa80000), Upright = Of(0xfff200), Title = Of(0xffffff),
            FilterOn = Of(0x0a0303), FilterOnText = Of(0xfff200), Filter = Of(0x6e0000), FilterLine = Of(0x6e0000), FilterText = Of(0xfff1ec),
            Strip = Of(0xd40000), Ring = Of(0xf3dcd6), Panel = Of(0x1f0707), Heading = Of(0xe8a89a),
            Row = Of(0x3a0f0d), RowSelected = Of(0x561511), Selected = Of(0xfff200), RowOff = Of(0x2a1210),
            Tile = Of(0x862a20), TileOff = Of(0x44211d), Text = Of(0xfff4f0), Dim = Of(0xe3b5ab), OffText = Of(0xbd9890), Problem = Of(0xffb866), Tag = Of(0x1f0707), TagText = Of(0xffcfc2),
            Result = Of(0x1f0707), ResultLine = Of(0xfff200), ResultText = Of(0xfff200), PartLine = Of(0x9a6a62), PartText = Of(0xdbb5ac),
            Field = Of(0x0a0303), FieldLine = Of(0xfff200), Marked = Of(0xed2603, 0.6f), Rail = Of(0x0a0303), Grip = Of(0xed2603),
            Watch = Of(0xc40000), WatchLine = Of(0xfff200), WatchText = Of(0xffffff), Button = Of(0x2a0a08), ButtonLine = Of(0xd42410), ButtonText = Of(0xfff4f0),
            ButtonOff = Of(0x160706), ButtonOffLine = Of(0x3d1a16), ButtonOffText = Of(0x8a6660),
            Focus = Of(0xffffff), FocusInside = Of(0x0a0303), SquareFocus = Of(0xffffff),
            Square = Of(0xd40000), Dot = Of(0xfff200), SquareLine = Of(0xe07a6a), SquareRing = Of(0xfff200), SquareLabel = Of(0xffe0d8), Lift = DarkLift,
            Hit = Of(0xff5a3c), Finish = Of(0x7fe0b0), Other = Of(0xb9a2ff),
        };

        private static readonly ListPalette[] _all = { Graphite, Cream, Charcoal, LightGray, Peach, Mint, Sky, Lava };

        internal static int Count => _all.Length;

        /// <summary>A number in the settings file that stands for none of them gives the first.</summary>
        internal static ListPalette Of(ListPreset preset) => preset >= 0 && (int)preset < _all.Length ? _all[(int)preset] : Graphite;

        /// <param name="alpha">1 can't be seen through.</param>
        private static Color Of(int rgb, float alpha = 1) => new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, alpha);
    }
}
