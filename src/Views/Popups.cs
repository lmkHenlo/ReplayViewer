using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The texts that pop up over heads, such as "Birdie +20", in every view and over everyone, you as well. This does for
    /// copies what TextPopupUi does. Which are there, and how each looks, depends on the time alone.
    /// </summary>
    internal sealed class Popups : ScreenPart
    {
        /// <summary>The texts of one kind: those for points, or those for a penalty.</summary>
        private sealed class Kind
        {
            internal readonly PopupStyle Style;
            internal readonly Color Colour;
            internal readonly float Size;

            internal Kind(TextPopupUiSettings from)
            {
                Colour = from.Color;
                Size = from.MaxTextSize;
                Style = new PopupStyle
                {
                    FadeStart = from.FadeStartDistance, FadeEnd = from.FadeEndDistance, MinScale = from.MinScale, MinSizeDistance = from.MinTextSizeDistance, MaxSizeDistance = from.MaxTextSizeDistance,
                    Pop = from.PopSizeFactor, PopSeconds = from.PopDuration, Seconds = from.Duration, FadeSeconds = from.FadeOutDuration, Rise = from.FinalHeightOffset, RiseSeconds = from.HeightOffsetDuration,
                };
            }
        }

        private sealed class Copy
        {
            internal GameObject Object;
            internal Transform Place;
            internal TextMeshProUGUI Label;
            /// <summary>What it says now.</summary>
            internal string Text;
            internal Kind Kind;
            /// <summary>Where its letters are, from its middle.</summary>
            internal Rect Around;
        }

        private readonly ScreenKit _kit;
        private readonly TextPopupUi _model;
        private readonly Transform _within;
        private readonly Kind _points, _penalty;
        private readonly Vector3 _fromHead, _above;
        private readonly OverheadTexts _texts;
        private readonly List<OverheadText> _now = new List<OverheadText>();
        /// <summary>As many as were needed at once so far. The first ones are in use.</summary>
        private readonly List<Copy> _copies = new List<Copy>();

        internal Popups(ScreenKit kit)
        {
            _kit = kit;
            TextPopupManager original = ScreenCanvas.Find<TextPopupManager>();
            _model = ScreenCanvas.Part<TextPopupUi>(original, "popupPrefab");
            _within = original.transform;
            _points = new Kind(ScreenCanvas.Part<TextPopupUiSettings>(original, "defaultPopupSettings"));
            _penalty = new Kind(ScreenCanvas.Part<TextPopupUiSettings>(original, "penaltyPopupSettings"));
            _fromHead = GameManager.UiSettings.PlayerTextPopupLocalOffset;
            _above = GameManager.UiSettings.PlayerTextPopupWorldOffset;
            _texts = new OverheadTexts(kit.Hole, _points.Style.Length, _penalty.Style.Length);
            // Behind the loading screen, as every one after it is made while the replay plays.
            _copies.Add(Make());
        }

        private Copy Make()
        {
            TextPopupUi copy = _kit.Canvas.Copy(_model);
            var made = new Copy { Object = copy.gameObject, Place = copy.transform, Label = ScreenCanvas.Part<TextMeshProUGUI>(copy, "text") };
            _kit.Canvas.Show(made.Object, _within);
            made.Object.SetActive(false);
            // What it says comes from a file, and tags in it must stay text. RichTextNoParse isn't enough for that: this kind of label
            // reads \u003C as the beginning of a tag, too.
            made.Label.richText = false;
            return made;
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            if (whose.IsOn)
                _texts.At(time, _now);
            else
                _now.Clear();
            int used = 0;
            foreach (OverheadText text in _now)
            {
                Kind kind = text.IsPenalty ? _penalty : _points;
                if (!StandsAt(text.Player, time, out Vector3 place))
                    continue;
                place += PopupState.Rise(kind.Style, text.Age) * Vector3.up;
                PopupState now = PopupState.At(kind.Style, text.Age, Vector3.Distance(place, _kit.Camera.transform.position));
                Vector3 at = ScreenKit.OnScreen(place);
                // Behind the camera it would be mirrored.
                if (now.Alpha <= 0 || at.z < 0)
                    continue;
                if (used == _copies.Count)
                    _copies.Add(Make());
                Copy copy = _copies[used++];
                copy.Object.SetActive(true);
                Write(copy, text.Text, kind);
                copy.Label.alpha = _kit.IsBehindPanels(at, copy.Around, now.Scale) ? 0 : now.Alpha;
                copy.Place.localScale = now.Scale * Vector3.one;
                copy.Place.position = at;
            }
            for (int i = used; i < _copies.Count; i++)
                _copies[i].Object.SetActive(false);
        }

        /// <summary>Where a player's texts begin: over the head, higher for a giant. False for one who isn't anywhere.</summary>
        private bool StandsAt(EntityTrack player, int time, out Vector3 place)
        {
            float size = Followed.SizeOf(player, time);
            Transform head = _kit.HeadOf(player.Id);
            if (head != null)
                place = head.position + head.TransformVector(_fromHead);
            else if (_kit.Hole.PlaceOf(player, time, out place, out _))
                place += (HeadNames.HeadHeight * Vector3.up + _fromHead) * size;
            else
                return false;
            place += size * _above;
            return true;
        }

        /// <summary>One that says it already is left alone, as a new text has to be laid out.</summary>
        private static void Write(Copy copy, string text, Kind kind)
        {
            if (copy.Text == text && copy.Kind == kind)
                return;
            copy.Text = text;
            copy.Kind = kind;
            copy.Label.text = text;
            copy.Label.fontSize = kind.Size;
            copy.Label.color = kind.Colour;
            copy.Around = ScreenKit.Around(copy.Label, copy.Place);
        }

        internal override void LetGo()
        {
            foreach (Copy copy in _copies)
                if (copy.Object != null)
                    Object.Destroy(copy.Object);
            _copies.Clear();
        }
    }
}
