using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Every place and size of the options window, in the same units as <see cref="ViewerLook"/>. All but the window itself is
    /// from its top left, and what is in a row is from the row's.
    /// </summary>
    internal static class OptionsLook
    {
        private const float Width = 560, Top = 180, HeaderHeight = 48, FootHeight = 50;

        /// <summary>At the right, from under the wind down to a little above the bar.</summary>
        internal static Place Window(float width, float height) => new Place(ViewerLook.RowRight(width) - Width, Top, Width, ViewerLook.MenuLimit(height) - Top);

        // The header: the tabs at the left, and at the right what puts the settings back and what closes the window.
        private const float ButtonTop = 8, ButtonHeight = 32, TabPadding = 30, TabGap = 4, ResetPadding = 8, CloseSize = 12, HeaderMiddle = HeaderHeight / 2, HeaderRight = Width - 14;
        internal static readonly TextLook TabText = new TextLook(Lettering.Heavy, 18, Side.Center), ResetText = new TextLook(Lettering.Medium, 15, Side.Center);
        internal static readonly Place HeaderLine = new Place(0, HeaderHeight, Width, 1);

        /// <param name="texts">How wide the name of each is.</param>
        internal static Place[] Tabs(IReadOnlyList<float> texts)
        {
            var tabs = new Place[texts.Count];
            float x = 12;
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i] = new Place(x, ButtonTop, texts[i] + TabPadding, ButtonHeight);
                x = tabs[i].Right + TabGap;
            }
            return tabs;
        }

        /// <summary>The line under the one that is open, in a tab.</summary>
        internal static Place TabLine(float width) => new Place(0, ButtonHeight - 2, width, 2);

        internal static readonly Place Cross = new Place(HeaderRight - CloseSize, HeaderMiddle - CloseSize / 2, CloseSize, CloseSize).Inside(-SymbolPixels.CrossLine / 2);

        /// <param name="key">How wide the name of the key that closes it is.</param>
        internal static Place CloseKey(float key)
        {
            float wide = ViewerLook.KeyWidth(key, ViewerLook.KeyHeight);
            return new Place(HeaderRight - CloseSize - 9 - wide, HeaderMiddle - ViewerLook.KeyHeight / 2, wide, ViewerLook.KeyHeight);
        }

        /// <summary>Where a click closes the window: on the key as well as on the cross.</summary>
        internal static Place Close(float key) => new Place(CloseKey(key).X - 7, ButtonTop, Width - 7 - (CloseKey(key).X - 7), ButtonHeight);

        internal static Place HeaderDivider(float key) => new Place(CloseKey(key).X - 14, 14, 1, 20);

        /// <param name="text">How wide its words are, which are in the middle of it.</param>
        internal static Place Reset(float text, float key) => new Place(HeaderDivider(key).X - 13 - text - ResetPadding, ButtonTop, text + 2 * ResetPadding, ButtonHeight);

        // The rows, and the bar that scrolls them.
        /// <summary>Where the first begins, and what is free under the last.</summary>
        internal const float FirstRow = 2, BelowRows = 10;
        internal const float HeadingStep = 36, RowStep = 32;
        /// <summary>How far one notch of the wheel goes.</summary>
        internal const float WheelStep = 2 * RowStep;

        /// <summary>What is seen of them.</summary>
        internal static Place View(Place window) => new Place(0, HeaderHeight + 2, Width, window.Height - HeaderHeight - 2 - FootHeight);

        internal static Place Rail(Place window) => new Place(Width - 11, View(window).Y + 4, 4, View(window).Height - 8);

        /// <summary>Where the mouse takes hold of it: it is thin.</summary>
        internal static Place RailArea(Place window) => new Place(RowBox.Right + 1, View(window).Y, Width - RowBox.Right - 1, View(window).Height);

        /// <summary>
        /// How many parts a row can have at most: itself, and what can be pressed in it. The window counts them through all rows,
        /// so a row with more would take those of the next one.
        /// </summary>
        internal const int PartsOfRow = 16;

        // In a row. What it changes ends at the right.
        private const float WordsLeft = 20, End = Width - 26;
        internal static readonly TextLook HeadingText = new TextLook(Lettering.Heavy, 15), RowText = new TextLook(Lettering.Medium, 16.5f), ValueText = new TextLook(Lettering.Medium, 15.5f, Side.Right);
        internal static readonly Place HeadingWords = new Place(WordsLeft - 4, 6, 480, 30), RowWords = new Place(WordsLeft, 0, 230, RowStep);
        /// <summary>Behind the row that the mouse is on.</summary>
        internal static readonly Place RowBox = new Place(8, 1, Width - 26, RowStep - 2);

        private static Place ValueBefore(float x) => new Place(x - 120, 0, 120, RowStep);

        internal static readonly Place SwitchBox = new Place(End - 36, RowStep / 2 - 8, 36, 16), SwitchWords = ValueBefore(SwitchBox.X - 10);
        internal const float KnobRadius = 1.5f;

        internal static Place SwitchKnob(bool isOn) => new Place(SwitchBox.X + (isOn ? 20 : 2), RowStep / 2 - 6, 14, 12);

        // The words of this row are short, so the name of the look may begin where those of other rows would still go on.
        private const float SquareStep = 30, SquareSize = 22;
        internal static readonly Place SquareDot = new Place(6, 6, SquareSize - 12, SquareSize - 12), SquareWords = new Place(200, 0, End - ListPalette.Count * SquareStep - 4 - 200, RowStep);

        /// <summary>One of the squares for the colours.</summary>
        internal static Place Square(int number) => new Place(End - (ListPalette.Count - number) * SquareStep + SquareStep - SquareSize, RowStep / 2 - SquareSize / 2, SquareSize, SquareSize);

        /// <summary>The line around the one in use, and what is free between.</summary>
        internal const float SquareRing = 3, SquareGap = 1.5f;

        private const float SliderWidth = 150, KnobWidth = 7;
        internal static readonly Place SliderRail = new Place(End - SliderWidth, RowStep / 2 - 2, SliderWidth, 4), SliderWords = ValueBefore(SliderRail.X - 14);
        /// <summary>Where the mouse takes hold of it: a little beyond its ends, too, so that those are easy to hit.</summary>
        internal static readonly Place SliderArea = new Place(SliderRail.X - 8, 0, SliderRail.Width + 16, RowStep);

        /// <param name="part">How far it is along, from 0 to 1.</param>
        internal static Place SliderDone(float part) => new Place(SliderRail.X, SliderRail.Y, SliderRail.Width * part, SliderRail.Height);

        internal static Place SliderKnob(float part) => new Place(SliderRail.X + SliderRail.Width * part - 3, RowStep / 2 - 8, KnobWidth, 16);

        /// <summary>How far along a place is that is picked with the mouse, from 0 to 1.</summary>
        internal static float SliderPart(float x) => Mathf.Clamp01((x - SliderRail.X) / SliderRail.Width);

        // The two boxes for the keys of an action, what is in one of them, and what is beside them.
        private const float KeyWidth = 92, KeyTop = 3, KeyHeight = RowStep - 2 * KeyTop;
        internal static readonly TextLook ColumnText = new TextLook(Lettering.Medium, 13.5f, Side.Center), KeyText = new TextLook(Lettering.Heavy, 14, Side.Center), WaitText = new TextLook(Lettering.Medium, 13.5f, Side.Center), BesideKeyText = new TextLook(Lettering.Medium, 14, Side.Right);

        internal static Place KeyBox(bool isSecond) => new Place(End - (isSecond ? KeyWidth : 2 * KeyWidth + 6), KeyTop, KeyWidth, KeyHeight);

        /// <summary>What stands over the boxes, in a heading.</summary>
        internal static Place Column(bool isSecond) => new Place(KeyBox(isSecond).X, HeadingWords.Y, KeyWidth, HeadingWords.Height);

        /// <summary>The name of the key, which moves over for the cross while the mouse is on the box.</summary>
        internal static Place KeyWords(bool isOver) => isOver ? new Place(4, 0, 70, KeyHeight) : new Place(5, 0, KeyWidth - 10, KeyHeight);

        /// <summary>From here on to the right a click on a box takes the key out.</summary>
        internal const float ClearFrom = 71;
        internal static readonly Place KeyCross = new Place(KeyWidth - 12, KeyHeight / 2, 0, 0).Inside(-4.5f), KeyPlus = new Place(KeyWidth / 2, KeyHeight / 2, 0, 0).Inside(-4);
        /// <summary>How thick the line around a box is that waits for a key or asks.</summary>
        internal const float KeyLine = 1.5f;

        internal static readonly Place DefaultWords = new Place(KeyBox(false).X - 14 - 60, 0, 60, RowStep), DefaultArea = new Place(DefaultWords.X, 0, DefaultWords.Width + 8, RowStep);
        /// <summary>At the left of a row that waits for a key or asks.</summary>
        internal static readonly Place RowMark = new Place(RowBox.X, RowBox.Y, 3, RowBox.Height);
        /// <summary>The words of a row that is one of many, and stands under those.</summary>
        internal static readonly Place InnerWords = new Place(RowWords.X + 16, 0, RowWords.Width - 16, RowStep);
        /// <summary>At the right of a row that opens.</summary>
        internal static readonly Place OneByOne = new Place(End - 22 - 74, 0, 74, RowStep);

        internal static Place OpensArrow(bool isOpen) => ViewerLook.Arrow(new Vector2(End - 10, RowStep / 2), 4.5f, isOpen ? Symbol.Up : Symbol.Down);

        // The foot: a line or two about what the mouse is on.
        internal static readonly TextLook FootText = new TextLook(Lettering.Medium, 14.5f, lines: 2);

        internal static Place FootLine(Place window) => new Place(0, window.Height - FootHeight, Width, 1);

        internal static Place FootWords(Place window) => new Place(WordsLeft, window.Height - FootHeight, Width - 44, FootHeight);

        // Or a question, with its answers at the right.
        private const float AnswerPadding = 26, AnswerHeight = 30, AnswerGap = 8;
        internal static readonly TextLook QuestionText = new TextLook(Lettering.Medium, 15.5f, lines: 2), AnswerText = new TextLook(Lettering.Heavy, 15, Side.Center);

        /// <param name="texts">How wide the words of each answer are, from the left.</param>
        internal static Place[] Answers(Place window, IReadOnlyList<float> texts)
        {
            var answers = new Place[texts.Count];
            float right = HeaderRight;
            for (int i = answers.Length - 1; i >= 0; i--)
            {
                float wide = texts[i] + AnswerPadding;
                answers[i] = new Place(right - wide, window.Height - FootHeight / 2 - AnswerHeight / 2, wide, AnswerHeight);
                right -= wide + AnswerGap;
            }
            return answers;
        }

        /// <param name="answer">The first of the answers.</param>
        internal static Place Question(Place window, Place answer) => new Place(WordsLeft, window.Height - FootHeight, answer.X - AnswerGap - WordsLeft, FootHeight);
    }
}
