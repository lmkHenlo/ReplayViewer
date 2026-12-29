using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>The players along the top: how each is doing at the time that is shown. A click watches one.</summary>
    internal sealed class PlayerRow : ViewerPanel
    {
        private const string You = "(you)";
        private const int Before = 1, After = 2, FirstPlayer = 3;

        /// <summary>What one card shows. It is given another player when the row is scrolled.</summary>
        private sealed class Card
        {
            private readonly RectTransform _part;
            private readonly Image _line, _inside;
            private readonly TextMeshProUGUI _name, _you, _doing;

            internal Card(Transform within)
            {
                _part = UiKit.Part("Player", within, default);
                _line = UiKit.Box("Line", _part, default, ViewerLook.CardRadius);
                UiKit.Fill(_line.rectTransform);
                _inside = UiKit.Box("Inside", _part, default, ViewerLook.CardRadius);
                _name = UiKit.Label("Name", _part, default, ViewerLook.NameText);
                _you = UiKit.Label("You", _part, default, ViewerLook.YouText, You);
                _doing = UiKit.Label("Doing", _part, default, ViewerLook.DoingText);
            }

            internal bool IsOn { set => PanelBox.Switch(_part, value); }

            /// <param name="you">How wide "(you)" is, or 0 for everyone else.</param>
            internal void Show(Place at, string name, float nameWidth, float you, Standing now, bool isWatched, Touch touch, ListPalette palette)
            {
                UiKit.Put(_part, at);
                UiKit.Put(_inside.rectTransform, ViewerLook.CardInside(at.Width, isWatched));
                UiKit.Round(_inside, isWatched ? ViewerLook.CardRadius : ViewerLook.CardRadius - ViewerLook.Line);
                UiKit.Put(_name.rectTransform, ViewerLook.Name(nameWidth));
                UiKit.Put(_doing.rectTransform, ViewerLook.Doing(at.Width - ViewerLook.CardTextX));
                PanelBox.Switch(_you, you > 0);
                if (you > 0)
                    UiKit.Put(_you.rectTransform, ViewerLook.You(nameWidth, you));
                _name.text = name;
                _doing.text = now.Words;
                _line.color = Faded(isWatched ? palette.Selected : palette.ButtonLine, now.IsDim ? ViewerLook.OffLine : 1);
                _inside.color = Faded(palette.Touched(isWatched ? palette.RowSelected : palette.Side, touch), now.IsDim ? ViewerLook.OffBox : 1);
                _name.color = now.IsDim ? palette.OffText : palette.Text;
                _you.color = now.IsDim ? palette.OffText : palette.Dim;
                _doing.color = now.IsDim ? palette.OffText : isWatched ? palette.Text : palette.Dim;
            }

            private static Color Faded(Color colour, float alpha)
            {
                colour.a *= alpha;
                return colour;
            }
        }

        private readonly List<Watchable> _people;
        private readonly Standings _standings;
        private readonly CardRow _row = new CardRow();
        private readonly List<Card> _cards = new List<Card>();
        private readonly PanelBox _before, _after;
        private readonly Image _beforeArrow, _afterArrow;
        private readonly string[] _names;
        private readonly float[] _nameWidths, _widths;
        private readonly Standing[] _now;
        /// <summary>How wide the few things that stand under a name are.</summary>
        private readonly Dictionary<string, float> _wordWidths = new Dictionary<string, float>();
        private readonly float _youWidth;
        private WheelSteps _wheel;
        private float _room;
        private int _watched = Nothing;

        internal PlayerRow(PanelKit kit, ViewerSession session) : base("Players", kit, session)
        {
            _people = session.View.People.All;
            _standings = new Standings(session.Hole, _people);
            _names = new string[_people.Count];
            _nameWidths = new float[_people.Count];
            _widths = new float[_people.Count];
            _now = new Standing[_people.Count];
            for (int i = 0; i < _people.Count; i++)
            {
                _names[i] = PanelWords.Named(_people[i].Name);
                _nameWidths[i] = Mathf.Min(kit.WidthOf(ViewerLook.NameText, _names[i]), ViewerLook.MostName);
            }
            // Without a name, "You" says it already.
            _youWidth = _people[Watchables.Me].Name == Watchables.Nobody ? 0 : kit.WidthOf(ViewerLook.YouText, You);
            _before = Arrow("Earlier players", Symbol.Left, out _beforeArrow);
            _after = Arrow("More players", Symbol.Right, out _afterArrow);
        }

        private PanelBox Arrow(string name, Symbol way, out Image arrow)
        {
            var box = new PanelBox(name, Part, ViewerLook.ArrowRadius);
            arrow = Kit.Shape("Arrow", box.Part, ViewerLook.Arrow(new Vector2(ViewerLook.ArrowWidth / 2, ViewerLook.CardHeight / 2), ViewerLook.ArrowSize, way), way);
            return box;
        }

        internal override void Lay(float width, float height)
        {
            HoleSign.Places(Kit, Session.Hole.Info, width, out Place hole, out _);
            _room = ViewerLook.RowEnd(hole);
            Measure();
        }

        private void Measure()
        {
            for (int i = 0; i < _widths.Length; i++)
                _widths[i] = ViewerLook.CardText(_nameWidths[i], i == Watchables.Me ? _youWidth : 0, WidthOf(_now[i].Words)) + ViewerLook.CardPadding;
            _row.Lay(_widths, _room);
            Repaint();
        }

        private float WidthOf(string words)
        {
            if (words == null)
                return 0;
            if (!_wordWidths.TryGetValue(words, out float width))
                _wordWidths.Add(words, width = Kit.WidthOf(ViewerLook.DoingText, words));
            return width;
        }

        private protected override void Update()
        {
            bool isOther = false;
            for (int i = 0; i < _now.Length; i++)
            {
                Standing now = _standings.At(i, Session.ShownTime);
                isOther |= !ReferenceEquals(now.Words, _now[i].Words);
                if (now.IsDim != _now[i].IsDim)
                    Repaint();
                _now[i] = now;
            }
            if (isOther)
                Measure();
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
                _cards.Add(new Card(Part));
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].IsOn = i < seen;
                if (i >= seen)
                    continue;
                int player = _row.First + i;
                _cards[i].Show(_row.PlaceOf(player), _names[player], _nameWidths[player], player == Watchables.Me ? _youWidth : 0, _now[player], player == _watched, TouchOf(FirstPlayer + player), Palette);
            }
            Paint(_before, _beforeArrow, _row.ArrowBefore, Before);
            Paint(_after, _afterArrow, _row.ArrowAfter, After);
        }

        private void Paint(PanelBox box, Image arrow, Place? at, int part)
        {
            box.IsOn = at != null;
            if (at == null)
                return;
            box.Put(at.Value);
            arrow.color = box.Paint(Palette, ButtonKind.Plain, TouchOf(part));
        }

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

    /// <summary>The number of the hole and its par, at the top right.</summary>
    internal sealed class HoleSign : ViewerPanel
    {
        private readonly PanelBox _hole, _par;
        private Place _holeAt, _parAt;

        internal HoleSign(PanelKit kit, ViewerSession session) : base("Hole and par", kit, session)
        {
            _hole = new PanelBox("Hole", Part, ViewerLook.HoleRadius, ViewerLook.HoleText, NameOf(session.Hole.Info.Number));
            _par = new PanelBox("Par", Part, ViewerLook.HoleRadius, ViewerLook.HoleText, ParOf(session.Hole.Info));
        }

        internal static string NameOf(int number) => "Hole " + number;

        private static string ParOf(HoleInfo hole) => hole.Par > 0 ? "Par " + hole.Par : "";

        /// <summary>Where the two are. The row of players ends beside them.</summary>
        internal static void Places(PanelKit kit, HoleInfo info, float width, out Place hole, out Place par) =>
            ViewerLook.HoleBoxes(kit.WidthOf(ViewerLook.HoleText, NameOf(info.Number)), kit.WidthOf(ViewerLook.HoleText, ParOf(info)), width, out hole, out par);

        internal override void Lay(float width, float height)
        {
            Places(Kit, Session.Hole.Info, width, out _holeAt, out _parAt);
            _hole.Put(_holeAt);
            _par.Put(_parAt);
            _par.IsOn = _parAt.Width > 0;
        }

        private protected override void Update()
        {
            if (!IsStale)
                return;
            foreach (PanelBox box in new[] { _hole, _par })
            {
                box.Paint(Palette.Side, Palette.ButtonLine);
                box.Label.color = Palette.Text;
            }
        }

        internal override int At(Vector2 at) => _holeAt.Contains(at) || _parAt.Contains(at) ? Itself : Nothing;
    }
}
