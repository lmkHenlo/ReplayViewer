using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The colours of the viewer's panels in one of the looks, all of them from its <see cref="ListPalette"/>. The panels can be
    /// seen through, and so can what is on them.
    /// </summary>
    internal sealed class ViewerPalette
    {
        /// <summary>What is behind a panel, about.</summary>
        private static readonly Color Match = new Color(.5f, .5f, .5f);

        private readonly bool _mixesLight;

        /// <summary>Behind the cards and the line of the hole, then behind the list and the bar, behind the options, and behind menus and lines that come up.</summary>
        internal readonly Color Ground, GroundOfMore, GroundOfOptions, GroundOnTop;
        /// <summary>The same for the card of somebody who isn't on the hole.</summary>
        internal readonly Color GroundOfGone;
        /// <summary>A part of a panel that stands out, one that does so less, and the one behind the number on a card.</summary>
        internal readonly Color Cell, FaintCell, CardCell;
        /// <summary>Behind a picture that has a shape of its own, and behind a letter.</summary>
        internal readonly Color Tile, FaintTile, LetterTile, FaintLetterTile;
        /// <summary>Thin lines between things, and the part of the time line that is still to come.</summary>
        internal readonly Color Edge, Divider, Rail;
        /// <summary>A switch that is off.</summary>
        internal readonly Color SwitchOff;
        /// <summary>The box of a key in the options, the same in a row that stands out, and with the mouse on it.</summary>
        internal readonly Color KeyBox, KeyBoxInRow, KeyBoxOver;
        /// <summary>The line around a box that is empty.</summary>
        internal readonly Color EmptyLine;
        /// <summary>What is in use, and what is written on that.</summary>
        internal readonly Color Hot, OnHot;
        /// <summary>The last is for the name of somebody who isn't on the hole.</summary>
        internal readonly Color Text, Dim, FaintText;
        /// <summary>Of what can't be used, and of an arrow that leads nowhere.</summary>
        internal readonly Color OffText, OffArrow;
        internal readonly Color Key, OnKey;
        /// <summary>The marks of events that the list leaves out.</summary>
        internal readonly Color RestMark;
        internal readonly Color Hit, Finish, Other, Record;
        /// <summary>What the picture of somebody who isn't on the hole is colored with, or the letter in its place.</summary>
        internal readonly Color PictureOfGone;
        /// <summary>How much is seen of all that is on their card.</summary>
        private const float Faint = .55f;
        private readonly Color _thin, _over, _pressed;

        /// <param name="mixesLight">The screen mixes colours as light, and not as the numbers that they are saved as.</param>
        internal ViewerPalette(ListPalette of, bool mixesLight)
        {
            _mixesLight = mixesLight;
            bool isDark = of.Lift > 1;
            Color ground = isDark ? of.Back : of.Side, thin = isDark ? Color.white : Color.black;
            float alpha = isDark ? .84f : .93f, line = isDark ? .13f : .16f;
            Ground = Over(ground, alpha, Match);
            GroundOfGone = Over(ground, alpha * .8f, Match);
            GroundOfMore = Over(ground, Mathf.Min(alpha + .06f, 1), Match);
            GroundOfOptions = Over(ground, .97f, Match);
            // They can be over the list, whose words mustn't be seen between theirs.
            GroundOnTop = ground;
            Cell = Over(of.Row, isDark ? .8f : 1, ground);
            FaintCell = Over(of.Row, isDark ? .48f : .6f, ground);
            CardCell = Over(of.Row, isDark ? .45f : .55f, ground);
            Tile = Over(of.Tile, isDark ? .55f : .75f, ground);
            FaintTile = Over(of.Tile, (isDark ? .55f : .75f) * Faint, ground);
            LetterTile = of.Tile;
            FaintLetterTile = Over(of.Tile, Faint, ground);
            PictureOfGone = Over(Color.white, Faint, Color.Lerp(ground, of.Tile, Faint));
            Edge = Over(thin, line, ground);
            Divider = Over(thin, line * 1.8f, ground);
            SwitchOff = Over(thin, line * 1.5f, ground);
            KeyBox = of.Row;
            KeyBoxInRow = Color.Lerp(of.Row, Color.white, .09f);
            KeyBoxOver = Color.Lerp(KeyBoxInRow, Color.white, .05f);
            EmptyLine = Over(thin, .2f, ground);
            Rail = Over(thin, isDark ? .22f : .24f, ground);
            Hot = isDark ? of.Selected : of.WatchText;
            OnHot = ground;
            Text = of.Text;
            Dim = of.Dim;
            FaintText = Over(of.Text, Faint, ground);
            OffText = of.OffText;
            OffArrow = of.ButtonOffText;
            Key = Over(of.Text, .9f, ground);
            OnKey = ground;
            RestMark = Over(isDark ? Color.white : of.Text, .38f, ground);
            Hit = of.Hit;
            Finish = of.Finish;
            Other = of.Other;
            Record = of.Record;
            _thin = thin;
            _over = Over(thin, .12f, ground);
            _pressed = Over(thin, .24f, ground);
        }

        internal Color Of(EventColour colour) => colour == EventColour.Hit ? Hit : colour == EventColour.Finish ? Finish : Other;

        /// <summary>The line around a square that stands for a look and has its colour, so that it is seen on any ground.</summary>
        internal Color LineAround(Color square) => Color.Lerp(square, _thin, .35f);

        /// <summary>What a box looks like with the mouse on it. One that is clear is seen then.</summary>
        internal Color Touched(Color box, Touch touch)
        {
            if (touch == Touch.None)
                return box;
            Color on = touch == Touch.Over ? _over : _pressed;
            float under = box.a * (1 - on.a), all = on.a + under;
            return new Color((on.r * on.a + box.r * under) / all, (on.g * on.a + box.g * under) / all, (on.b * on.a + box.b * under) / all, all);
        }

        /// <summary>
        /// A colour that is seen through by so much, as if the numbers of the colours were mixed, which is how the looks were
        /// picked. Mixed as light, dark on bright would be much clearer than that and bright on dark much stronger, so there it
        /// gets another alpha that comes to about the same.
        /// </summary>
        /// <param name="behind">What it is seen on, about.</param>
        private Color Over(Color colour, float alpha, Color behind)
        {
            if (_mixesLight && alpha < 1)
            {
                float sum = 0, all = 0;
                for (int i = 0; i < 3; i++)
                {
                    float from = Light(behind[i]), way = Light(colour[i]) - from;
                    sum += (Light(Mathf.Lerp(behind[i], colour[i], alpha)) - from) * way;
                    all += way * way;
                }
                if (all > 0)
                    alpha = Mathf.Clamp01(sum / all);
            }
            colour.a = alpha;
            return colour;
        }

        /// <summary>How much light a colour's number stands for, about.</summary>
        private static float Light(float number) => Mathf.Pow(number, 2.2f);
    }
}
