using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>A row of the replay list. There are only as many as fit on the screen, so each shows one replay after another.</summary>
    internal sealed class ReplayRow : Selectable, IPointerClickHandler, ISubmitHandler
    {
        /// <summary>The replay that it shows now. Null when it shows none.</summary>
        internal ReplayEntry Entry { get; private set; }
        internal RowLook Look { get; private set; }

        /// <summary>It was clicked, or a controller's button was pressed on it.</summary>
        internal Action<ReplayRow> Clicked, Submitted;

        private RectTransform _part, _tagPart;
        private Image _frame, _tile, _picture, _tag, _pill, _pillInner;
        private PressBox _inner;
        private TextMeshProUGUI _name, _under, _fileName, _problem, _note, _tagText, _date, _length, _result;
        private float _width;
        private bool _isTyped, _isSelected;
        private ListPalette _palette;

        /// <summary>Makes one that is off until it shows something.</summary>
        internal static ReplayRow Make(Transform within, ListPalette palette)
        {
            RectTransform part = UiKit.Part("Row", within, default);
            part.gameObject.SetActive(false);
            var row = part.gameObject.AddComponent<ReplayRow>();
            row._part = part;
            row.Build();
            GameParts.AddPad(row, null);
            GameParts.AddSound(row);
            row.Paint(palette);
            return row;
        }

        private void Build()
        {
            _frame = UiKit.Box("Frame", _part, default, ListLook.RowRadius);
            UiKit.Fill(_frame.rectTransform);
            _frame.raycastTarget = true;
            _inner = new PressBox(_part, -ListLook.Border, ListLook.InnerRadius);
            targetGraphic = _inner.Target;

            // Round where the row is, at its left. Its right corners are beyond the picture.
            Place tile = ListLook.Tile;
            Image shape = UiKit.Box("Picture", _part, new Place(tile.X, tile.Y, tile.Width + 2 * ListLook.InnerRadius, tile.Height), ListLook.InnerRadius);
            shape.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _tile = UiKit.Box("Tile", shape.transform, new Place(0, 0, tile.Width, tile.Height), 0);
            _picture = UiKit.Box("Thumbnail", shape.transform, default, 0);

            _name = UiKit.Label("Name", _part, ListLook.Name, ListLook.NameText);
            _under = UiKit.Label("Holes", _part, ListLook.Under, ListLook.UnderText);
            _fileName = UiKit.Label("File", _part, default, ListLook.FileNameText);
            _problem = UiKit.Label("Problem", _part, default, ListLook.ProblemText);
            _note = UiKit.Label("Note", _part, default, ListLook.NoteText);
            _tag = UiKit.Box("Tag", _part, default, ListLook.TagRadius);
            _tagPart = _tag.rectTransform;
            _tagText = UiKit.Label("Text", _tagPart, default, ListLook.TagText);
            _date = UiKit.Label("Date", _part, default, ListLook.DateText);
            _length = UiKit.Label("Length", _part, default, ListLook.LengthText);
            _pill = UiKit.Box("Result", _part, default, ListLook.PillRadius);
            _pillInner = UiKit.Box("Inside", _pill.transform, default, ListLook.PillRadius - ListLook.Outline);
            UiKit.Fill(_pillInner.rectTransform, -ListLook.Outline);
            _result = UiKit.Label("Text", _pill.transform, default, ListLook.PillText);
            UiKit.FillText(_result, 6, 6);
        }

        /// <summary>Puts it where its line is, and comes on.</summary>
        internal void MoveTo(Place at)
        {
            UiKit.Put(_part, at);
            // What is in it measures its texts, which takes that they are awake.
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            if (at.Width == _width)
                return;
            _width = at.Width;
            Lay();
        }

        /// <param name="picture">Of its first hole. Null when there is none.</param>
        internal void Show(ReplayEntry entry, RowLook look, Sprite picture)
        {
            Entry = entry;
            Look = look;
            bool isRead = look.Problem == null;
            _name.text = isRead ? look.Name : "";
            _under.text = look.Under;
            _fileName.text = isRead ? "" : look.Name;
            _problem.text = look.Problem ?? "";
            _date.text = look.Date;
            _length.text = look.Length;
            _result.text = look.Result;
            _pill.gameObject.SetActive(look.Result.Length > 0);
            _picture.gameObject.SetActive(picture != null);
            _picture.sprite = picture;
            if (picture != null)
                UiKit.Put(_picture.rectTransform, ListLook.Picture(picture.rect.width / picture.rect.height));
            Colour();
            Lay();
        }

        internal bool IsSelected
        {
            set
            {
                if (_isSelected == value)
                    return;
                _isSelected = value;
                Colour();
            }
        }

        internal void Paint(ListPalette palette)
        {
            _palette = palette;
            GameParts.Tint(this, UiKit.Tints(palette.Lift));
            _tag.color = palette.Tag;
            _tagText.color = palette.TagText;
            _problem.color = palette.Problem;
            _pillInner.color = palette.Result;
            Colour();
        }

        /// <summary>What hangs on the replay, and on whether it is selected.</summary>
        private void Colour()
        {
            if (Look == null)
                return;
            ListPalette p = _palette;
            bool isOff = !Look.CanWatch;
            Color row = isOff ? p.RowOff : _isSelected ? p.RowSelected : p.Row;
            // The mouse is usually still on the one that was clicked, and its text is read best on its own colour.
            _inner.Paint(row, p.Lift, !_isSelected);
            _frame.color = _isSelected ? p.Selected : row;
            _tile.color = isOff ? p.TileOff : p.Tile;
            _name.color = _note.color = _date.color = _fileName.color = isOff ? p.OffText : p.Text;
            _under.color = _length.color = isOff ? p.OffText : p.Dim;
            _pill.color = Look.IsWhole ? p.ResultLine : p.PartLine;
            _result.color = Look.IsWhole ? p.ResultText : p.PartText;
        }

        internal void ShowNothing()
        {
            Entry = null;
            Look = null;
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        /// <summary>While its note is typed, that is where the old one would be.</summary>
        internal bool IsTyped
        {
            set
            {
                if (_isTyped == value)
                    return;
                _isTyped = value;
                Lay();
            }
        }

        private void Lay()
        {
            if (Look == null || _width <= 0)
                return;
            bool hasTag = Look.Tag.Length > 0 && !_isTyped, hasNote = Look.Note.Length > 0 && !_isTyped;
            UiKit.PutText(_fileName, ListLook.FileName(_width));
            UiKit.PutText(_problem, ListLook.Problem(_width));
            _tag.gameObject.SetActive(hasTag);
            int tagLines = hasTag ? LayTag(hasNote) : 0;
            UiKit.PutText(_note, ListLook.Note(_width, tagLines));
            _note.text = hasNote ? Look.Note : "";
            UiKit.PutText(_date, ListLook.Date(_width));
            UiKit.PutText(_length, ListLook.Length(_width));
            UiKit.Put(_pill.rectTransform, ListLook.Pill(_width));
        }

        /// <returns>How many lines it has.</returns>
        private int LayTag(bool underNote)
        {
            // Measured in letters of the usual size.
            _tagText.fontSize = ListLook.TagText.Size;
            TagShape tag = TagShape.Of(Look.Tag, _width, underNote, text => _tagText.GetPreferredValues(text, UiKit.Endless, UiKit.Endless).x);
            _tagText.fontSize = tag.Size;
            _tagText.text = tag.Text;
            UiKit.Put(_tagPart, tag.Box);
            // A little less free at the right: a text that just fits mustn't be cut.
            UiKit.PutText(_tagText, new Place(ListLook.TagPadding, 0, tag.Box.Width - 2 * ListLook.TagPadding + 1, tag.Box.Height), tag.Lines);
            return tag.Lines;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Clicked?.Invoke(this);
        }

        public void OnSubmit(BaseEventData eventData) => Submitted?.Invoke(this);
    }
}
