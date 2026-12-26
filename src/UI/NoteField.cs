using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>The field that a note is typed in, right in its row. Enter or a click elsewhere ends it, and so does Esc.</summary>
    internal sealed class NoteField
    {
        /// <summary>What has come of the typing.</summary>
        internal enum Answer { Typing, Done, Cancelled }

        /// <summary>How long it may take, in seconds, until it can be typed in.</summary>
        private const float LongestStart = 1;

        private readonly RectTransform _part;
        private readonly TMP_InputField _field;
        private readonly Image _border, _inside;
        private readonly Transform _home;
        private ReplayRow _row;
        /// <summary>It can be typed in by now.</summary>
        private bool _hasBegun;
        private double _since;
        private Answer _answer;
        /// <summary>What it held when it ended.</summary>
        private string _typed = "";

        /// <param name="home">Where it is while nothing is typed.</param>
        internal NoteField(Transform home)
        {
            _home = home;
            _part = UiKit.Part("Note field", home, default);
            _part.gameObject.SetActive(false);
            _border = UiKit.Box("Border", _part, default, ListLook.ButtonRadius);
            UiKit.Fill(_border.rectTransform);
            _inside = UiKit.Box("Inside", _part, default, ListLook.ButtonRadius - ListLook.FieldBorder);
            UiKit.Fill(_inside.rectTransform, -ListLook.FieldBorder);
            _field = UiKit.Field("Field", _part, default, ListLook.FieldPadding, ListLook.NoteText, ReplayLimits.MaxNote);
            UiKit.Fill((RectTransform)_field.transform);
            _field.gameObject.SetActive(true);
            _field.onEndEdit.AddListener(_ => End());
        }

        /// <summary>What is typed stays as it is.</summary>
        internal void Paint(ListPalette palette)
        {
            _border.color = palette.FieldLine;
            _inside.color = palette.Field;
            _field.textComponent.color = _field.caretColor = palette.Text;
            _field.selectionColor = palette.Marked;
        }

        /// <summary>
        /// The field has stopped by itself. The same press of a key can still make it begin again, so what it holds counts now.
        /// </summary>
        private void End()
        {
            if (_answer != Answer.Typing)
                return;
            _answer = _field.wasCanceled ? Answer.Cancelled : Answer.Done;
            _typed = _field.text;
            // After a click elsewhere the event system is still selecting something, and this would ask it to do so again.
            if (EventSystem.current == null || !EventSystem.current.alreadySelecting)
                _field.interactable = false;
        }

        /// <summary>What was typed, once it has ended.</summary>
        internal string Text => _typed;

        /// <summary>Ends it with what is typed so far, as a click elsewhere does.</summary>
        internal void Stop()
        {
            if (_answer != Answer.Typing)
                return;
            _typed = _field.text;
            _answer = Answer.Done;
            _field.DeactivateInputField();
        }

        internal void Open(ReplayRow row, string note)
        {
            _answer = Answer.Typing;
            _hasBegun = false;
            _since = Time.realtimeSinceStartupAsDouble;
            MoveTo(row);
            _part.gameObject.SetActive(true);
            _field.interactable = true;
            _field.text = note;
            _field.ActivateInputField();
            _field.MoveTextEnd(false);
        }

        /// <summary>The list has moved its rows: the replay's is another now, or none.</summary>
        internal void MoveTo(ReplayRow row)
        {
            if (!ReferenceEquals(_row, row) && _row != null)
                _row.IsTyped = false;
            _row = row;
            if (row == null)
                return;
            row.IsTyped = true;
            _part.SetParent(row.transform, false);
            UiKit.Put(_part, ListLook.Field(((RectTransform)row.transform).sizeDelta.x));
        }

        /// <summary>To be asked every frame while it is open.</summary>
        internal Answer Look()
        {
            _hasBegun |= _field.isFocused;
            if (_answer == Answer.Typing && !_hasBegun && Time.realtimeSinceStartupAsDouble - _since > LongestStart)
                _answer = Answer.Cancelled;
            if (_answer != Answer.Typing)
                _field.interactable = false;
            return _answer;
        }

        internal void Close()
        {
            // Going off ends it as well, and that means nothing any more.
            _answer = Answer.Cancelled;
            MoveTo(null);
            _part.gameObject.SetActive(false);
            _part.SetParent(_home, false);
        }
    }
}
