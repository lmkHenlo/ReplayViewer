using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>The players along the top: how each is doing at the time that is shown. A click watches one.</summary>
    internal sealed class PlayerRow : ViewerPanel
    {
        private const string You = "YOU";
        private const int Before = 1, After = 2, FirstPlayer = 3;

        /// <summary>What one card shows. It is given another player when the row is scrolled.</summary>
        private sealed class Card
        {
            private readonly RectTransform _part;
            private readonly Image _ground, _cell, _tile, _letterTile, _picture, _strip, _flag, _youBox, _team;
            private readonly TextMeshProUGUI _strokes, _word, _longWord, _name, _letter, _you;
            private int _player = Nothing;
            /// <summary>It is a golfer who stands there, and not a square picture or a letter.</summary>
            private bool _isWide;

            internal Card(PanelKit kit, Transform within)
            {
                _part = UiKit.Part("Player", within, default);
                _ground = kit.Box("Background", _part, new Place(0, 0, ViewerLook.CardWidth, ViewerLook.CardHeight), ViewerLook.Radius);
                _cell = kit.Box("Cell", _part, ViewerLook.CardCell, ViewerLook.Radius, Corners.Top);
                _tile = kit.Box("Tile", _part, ViewerLook.CardTile, ViewerLook.Radius, Corners.TopRight);
                _letterTile = kit.Box("Letter's tile", _part, ViewerLook.CardSquare, ViewerLook.Radius, Corners.TopRight);
                _letter = UiKit.Label("Letter", _part, ViewerLook.CardSquare, ViewerLook.LetterText);
                _letter.color = Color.white;
                _picture = UiKit.Picture("Picture", _part, default, null);
                _strokes = UiKit.Label("Strokes", _part, default, ViewerLook.StrokesText);
                _word = UiKit.Label("Word", _part, ViewerLook.CardWord, ViewerLook.WordText);
                _longWord = UiKit.Label("Long word", _part, ViewerLook.CardLongWord, ViewerLook.LongWordText);
                _flag = kit.Shape("Flag", _part, default, Symbol.Flag);
                _youBox = kit.Box("You", _part, ViewerLook.YouBox, ViewerLook.SmallRadius);
                _you = UiKit.Label("Text", _youBox.transform, default, ViewerLook.YouText, You);
                UiKit.FillText(_you);
                _strip = kit.Box("Strip", _part, ViewerLook.CardStrip, ViewerLook.Radius, Corners.Bottom);
                _team = kit.Box("Team", _part, ViewerLook.CardTeam);
                _name = UiKit.Label("Name", _part, ViewerLook.CardName, ViewerLook.NameText);
            }

            internal bool IsOn { set => PanelBox.Switch(_part, value); }

            /// <param name="team">The colour of their team, or null without one.</param>
            internal void Show(Place at, int player, string name, Watchable who, Standing now, bool isWatched, Color? team, Touch touch, IPortraits portraits, ViewerPalette palette)
            {
                UiKit.Put(_part, at);
                if (player != _player)
                {
                    _player = player;
                    _name.text = name;
                    ShowPicture(name, portraits.Of(who.Id));
                }
                bool isMe = player == Watchables.Me, isFaint = now.IsDim, isLong = now.Words.Length > ViewerLook.ShortWord;
                PanelBox.Switch(_strokes, now.IsNumber);
                PanelBox.Switch(_flag, now.IsHoled);
                PanelBox.Switch(_word, !now.IsNumber && !now.IsHoled && !isLong);
                PanelBox.Switch(_longWord, !now.IsNumber && !now.IsHoled && isLong);
                TextMeshProUGUI words = now.IsNumber ? _strokes : isLong ? _longWord : _word;
                if (!now.IsHoled)
                    words.text = now.Words;
                Put(_strokes, ViewerLook.Strokes(isMe));
                Put(_word, ViewerLook.CardWord);
                Put(_longWord, ViewerLook.CardLongWord);
                PanelKit.PutShape(_flag, ViewerLook.InCell(ViewerLook.CardFlag(isMe), _isWide));
                UiKit.Put(_youBox.rectTransform, ViewerLook.InCell(ViewerLook.YouBox, _isWide));
                PanelBox.Switch(_youBox, isMe);
                PanelBox.Switch(_strip, isWatched);
                PanelBox.Switch(_team, team != null);

                _ground.color = isFaint ? palette.GroundOfGone : palette.Ground;
                _cell.color = palette.Touched(palette.CardCell, touch);
                _tile.color = isFaint ? palette.FaintTile : palette.Tile;
                _letterTile.color = isFaint ? palette.FaintLetterTile : palette.LetterTile;
                _picture.color = _letter.color = isFaint ? palette.PictureOfGone : Color.white;
                _strokes.color = palette.Text;
                _word.color = _longWord.color = palette.Dim;
                _flag.color = palette.Finish;
                _youBox.color = _strip.color = palette.Hot;
                _you.color = palette.OnHot;
                _name.color = isWatched ? palette.OnHot : isFaint ? palette.FaintText : palette.Text;
                if (team != null)
                    _team.color = team.Value;
            }

            /// <summary>Beside a square a text is in the middle of its room, and beside a golfer it begins at the left.</summary>
            private void Put(TextMeshProUGUI text, Place at)
            {
                UiKit.PutText(text, ViewerLook.InCell(at, _isWide));
                UiKit.Align(text, _isWide ? Side.Left : Side.Center);
            }

            private void ShowPicture(string name, Portrait portrait)
            {
                bool hasPicture = portrait.Picture != null;
                _isWide = hasPicture && portrait.IsWide;
                // The lighter ground is as wide as a golfer. Beside a square a strip of it would be left.
                PanelBox.Switch(_tile, _isWide);
                PanelBox.Switch(_picture, hasPicture);
                PanelBox.Switch(_letterTile, !hasPicture);
                PanelBox.Switch(_letter, !hasPicture);
                if (hasPicture)
                {
                    _picture.sprite = portrait.Picture;
                    UiKit.Put(_picture.rectTransform, _isWide ? ViewerLook.CardTile : ViewerLook.CardSquare);
                }
                else
                    _letter.text = StringInfo.GetNextTextElement(name.TrimStart()).ToUpperInvariant();
            }
        }

        private readonly List<Watchable> _people;
        private readonly Standings _standings;
        private readonly IPortraits _portraits;
        private readonly CardRow _row = new CardRow();
        private readonly List<Card> _cards = new List<Card>();
        private readonly RectTransform _cardsIn;
        private readonly PanelBox _before, _after;
        private readonly Image _beforeArrow, _afterArrow;
        /// <summary>The line around the card that is watched, on each side.</summary>
        private readonly Image[] _frame = new Image[4];
        private readonly string[] _names;
        /// <summary>The names that a card has no room for.</summary>
        private readonly bool[] _isCut;
        private readonly Standing[] _now;
        private readonly int[] _teams;
        private readonly PlayerRecord[] _records;
        private WheelSteps _wheel;
        private int _watched = Nothing;

        internal PlayerRow(PanelKit kit, ViewerSession session, IPortraits portraits) : base("Players", kit, session)
        {
            _portraits = portraits;
            _people = session.View.People.All;
            _standings = new Standings(session.Hole, _people);
            _names = new string[_people.Count];
            _isCut = new bool[_people.Count];
            _now = new Standing[_people.Count];
            _teams = new int[_people.Count];
            _records = new PlayerRecord[_people.Count];
            bool hasTeams = GameAccess.Works(GameAccess.ShowNames);
            for (int i = 0; i < _people.Count; i++)
            {
                int id = _people[i].Id;
                _names[i] = PanelWords.Named(_people[i].Name);
                _isCut[i] = kit.WidthOf(ViewerLook.NameText, _names[i]) > ViewerLook.CardName.Width;
                _records[i] = hasTeams && _people[i].Track != null ? session.Hole.Info.Players.Find(record => record.Id == id) : null;
            }
            _cardsIn = UiKit.Part("Cards", Part, default);
            _before = Arrow("Earlier players", ViewerLook.RowArrowAt, Symbol.Left, out _beforeArrow);
            _after = Arrow("More players", ViewerLook.RowArrowOnAt, Symbol.Right, out _afterArrow);
            for (int i = 0; i < _frame.Length; i++)
                _frame[i] = kit.Box("Frame", Part, default);
        }

        private PanelBox Arrow(string name, Place at, Symbol way, out Image arrow)
        {
            var box = new PanelBox(Kit, name, Part, ViewerLook.Radius);
            arrow = Kit.Shape("Arrow", box.Part, at, way);
            return box;
        }

        internal override Place Covered => _row.All;

        internal override bool IsWanted => base.IsWanted && Settings.ShowPlayerRow.Value;

        internal override void Lay(float width, float height)
        {
            _row.Lay(_people.Count, width);
            // Fewer can have room now than before.
            _row.Reveal(_watched);
            Repaint();
        }

        private protected override void Update()
        {
            for (int i = 0; i < _now.Length; i++)
            {
                Standing now = _standings.At(i, Session.ShownTime);
                int team = _records[i] == null ? 0 : HeadNames.TeamOf(Session.Hole, _records[i], _people[i].Track, Session.ShownTime);
                if (ReferenceEquals(now.Words, _now[i].Words) && now.IsDim == _now[i].IsDim && team == _teams[i])
                    continue;
                _now[i] = now;
                _teams[i] = team;
                Repaint();
            }
            ViewChoice choice = Session.View.Choice;
            int watched = choice.Kind == ViewKind.Free ? Nothing : choice.Watched;
            if (watched != _watched)
            {
                _watched = watched;
                _row.Reveal(watched);
                Repaint();
            }
            if (IsStale)
                Paint();
        }

        private void Paint()
        {
            int seen = _row.End - _row.First;
            while (_cards.Count < seen)
                _cards.Add(new Card(Kit, _cardsIn));
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].IsOn = i < seen;
                if (i >= seen)
                    continue;
                int player = _row.First + i;
                _cards[i].Show(_row.PlaceOf(player), player, _names[player], _people[player], _now[player], player == _watched, _teams[player] == 0 ? null : TeamColour(_teams[player]), TouchOf(FirstPlayer + player), _portraits, Palette);
            }
            bool isSeen = _watched >= _row.First && _watched < _row.End;
            for (int side = 0; side < _frame.Length; side++)
            {
                PanelBox.Switch(_frame[side], isSeen);
                if (!isSeen)
                    continue;
                UiKit.Put(_frame[side].rectTransform, ViewerLook.Frame(_row.PlaceOf(_watched), side));
                _frame[side].color = Palette.Hot;
            }
            Paint(_before, _beforeArrow, _row.ArrowBefore, Before, _row.First > 0);
            Paint(_after, _afterArrow, _row.ArrowAfter, After, _row.End < _people.Count);
        }

        /// <param name="leads">There are more players at that side.</param>
        private void Paint(PanelBox box, Image arrow, Place at, int part, bool leads)
        {
            box.IsOn = _row.HasArrows;
            box.Put(at);
            box.Colour = leads ? Palette.Touched(Palette.Ground, TouchOf(part)) : Palette.Ground;
            arrow.color = leads ? Palette.Text : Palette.OffArrow;
        }

        /// <summary>Null for a team that this version of the game doesn't have.</summary>
        private static Color? TeamColour(int team) => GameManager.TeamSettings.TryGetTeamData((Team)team, out TeamData look) ? look.NameColor : (Color?)null;

        internal override int At(Vector2 at)
        {
            int hit = _row.At(at);
            switch (hit)
            {
                case CardRow.Nothing:
                    return Nothing;
                case CardRow.Between:
                    return Itself;
                case CardRow.Before:
                    return Before;
                case CardRow.After:
                    return After;
                default:
                    return FirstPlayer + hit;
            }
        }

        internal override bool HasTip(int part, out PanelTip tip)
        {
            tip = default;
            int player = part - FirstPlayer;
            if (player < 0 || !_isCut[player])
                return false;
            Place card = _row.PlaceOf(player);
            tip = new PanelTip { Words = _names[player], Key = "", X = card.X + card.Width / 2, Y = ViewerLook.TipUnderCard };
            return true;
        }

        internal override void Press(int part)
        {
            if (part >= FirstPlayer)
                Session.Keys.Watch(part - FirstPlayer);
            else if (part != Itself)
                _row.Page(part == After);
            Repaint();
        }

        internal override void Wheel(float notches)
        {
            int steps = _wheel.Add(notches);
            if (steps == 0)
                return;
            _row.Scroll(-steps);
            Repaint();
        }

        internal override void Rest() => _wheel.Clear();
    }

    /// <summary>The number of the hole, its name and its par, in a line at the top right.</summary>
    internal sealed class HoleSign : ViewerPanel
    {
        private readonly PanelBox _box;
        private readonly TextMeshProUGUI[] _texts = new TextMeshProUGUI[3];
        private readonly Image[] _dividers = new Image[3];
        private readonly float[] _widths = new float[3];
        private readonly Place[] _places = new Place[3], _dividersAt = new Place[3];
        private Place _at;
        private float _width;
        /// <summary>Null when it isn't laid out for this screen yet.</summary>
        private float? _rowEnd;

        internal HoleSign(PanelKit kit, ViewerSession session) : base("Hole and par", kit, session)
        {
            HoleInfo hole = session.Hole.Info;
            _box = new PanelBox(kit, "Hole", Part, ViewerLook.Radius);
            string name = string.IsNullOrWhiteSpace(hole.Name) ? "" : kit.Shorten(ViewerLook.HoleNameText, hole.Name.Trim(), ViewerLook.MostHoleName);
            Make(0, ViewerLook.HoleText, NameOf(hole.Number));
            Make(1, ViewerLook.HoleNameText, name);
            Make(2, ViewerLook.HoleText, hole.Par > 0 ? "Par " + hole.Par : "");
        }

        private void Make(int number, in TextLook look, string text)
        {
            _texts[number] = UiKit.Label("Text", _box.Part, default, look, text);
            _widths[number] = Kit.WidthOf(look, text);
            _dividers[number] = Kit.Box("Divider", _box.Part, default);
        }

        internal static string NameOf(int number) => "Hole " + number;

        internal override Place Covered => _at;

        internal override bool IsWanted => base.IsWanted && Settings.ShowHoleSign.Value;

        internal override void Lay(float width, float height)
        {
            _width = width;
            _rowEnd = null;
            Repaint();
        }

        /// <param name="rowEnd">Where the players end.</param>
        private void Put(float rowEnd)
        {
            _rowEnd = rowEnd;
            _at = ViewerLook.Hole(_widths, rowEnd, _width, _places, _dividersAt);
            _box.Put(_at);
            for (int i = 0; i < _texts.Length; i++)
            {
                PanelBox.Switch(_texts[i], _places[i].Width > 0);
                PanelBox.Switch(_dividers[i], _dividersAt[i].Width > 0);
                UiKit.PutText(_texts[i], InBox(_places[i]));
                UiKit.Put(_dividers[i].rectTransform, InBox(_dividersAt[i]));
            }
        }

        private Place InBox(Place at) => new Place(at.X - _at.X, at.Y - _at.Y, at.Width, at.Height);

        private protected override void Update()
        {
            float rowEnd = Settings.ShowPlayerRow.Value ? CardRow.EndOf(Session.View.People.All.Count, _width) : 0;
            if (rowEnd != _rowEnd)
                Put(rowEnd);
            if (!IsStale)
                return;
            _box.Colour = Palette.Ground;
            foreach (Image divider in _dividers)
                divider.color = Palette.Divider;
            _texts[0].color = _texts[1].color = Palette.Text;
            _texts[2].color = Palette.Dim;
        }

        internal override int At(Vector2 at) => _at.Contains(at) ? Itself : Nothing;
    }
}
