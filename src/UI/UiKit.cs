using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// Makes boxes, texts and buttons that look like the game's, from its own sprites and fonts. Those are looked up by name
    /// in the main menu, which has all of them, and kept. One that an update has removed is done without: a box is a plain
    /// rectangle then, and a text has the letters of the menu's buttons.
    /// </summary>
    internal static class UiKit
    {
        private const string Rounded = "UI_Gen_RSquare_92", Rail = "UI_Gen_Scrollbar_0", Grip = "UI_Gen_Scrollbar_1";
        /// <summary>How round the corners of the first are in its own size.</summary>
        private const float RoundedRadius = 23;

        /// <summary>A box gets a little darker under the mouse and when it is pressed, as the game's do.</summary>
        internal static readonly ColorBlock Tints = new ColorBlock
        {
            normalColor = Color.white, highlightedColor = new Color(0.93f, 0.93f, 0.93f), pressedColor = new Color(0.8f, 0.8f, 0.8f), selectedColor = Color.white, disabledColor = Color.white,
            colorMultiplier = 1, fadeDuration = 0.1f,
        };

        private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite> { [Rounded] = null, [Rail] = null, [Grip] = null };
        private static readonly Dictionary<Lettering, string> FontNames = new Dictionary<Lettering, string>
        {
            [Lettering.Heading] = "RacingSansOne-Regular SDF", [Lettering.Heavy] = "Gabarito-ExtraBold SDF", [Lettering.Medium] = "Gabarito-Medium SDF",
        };
        private static readonly Dictionary<Lettering, TMP_FontAsset> _fonts = new Dictionary<Lettering, TMP_FontAsset>();

        /// <summary>Takes what isn't there yet, or not any more, from the main menu.</summary>
        internal static void Capture(MainMenu menu)
        {
            bool misses = false;
            foreach (Sprite sprite in _sprites.Values)
                misses |= sprite == null;
            foreach (Lettering kind in FontNames.Keys)
                misses |= !_fonts.TryGetValue(kind, out TMP_FontAsset font) || font == null;
            if (!misses)
                return;
            foreach (Image image in menu.GetComponentsInChildren<Image>(true))
                if (image.sprite != null && _sprites.ContainsKey(image.sprite.name))
                    _sprites[image.sprite.name] = image.sprite;
            TMP_FontAsset other = null;
            foreach (TMP_Text text in menu.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font == null)
                    continue;
                if (other == null)
                    other = text.font;
                foreach (KeyValuePair<Lettering, string> one in FontNames)
                    if (text.font.name == one.Value)
                        _fonts[one.Key] = text.font;
            }
            foreach (Lettering kind in FontNames.Keys)
                if (!_fonts.TryGetValue(kind, out TMP_FontAsset font) || font == null)
                    _fonts[kind] = other;
        }

        /// <summary>An empty part at a place.</summary>
        internal static RectTransform Part(string name, Transform within, Place at)
        {
            var part = (RectTransform)new GameObject(name, typeof(RectTransform)) { layer = within.gameObject.layer }.transform;
            part.SetParent(within, false);
            Put(part, at);
            return part;
        }

        internal static void Put(RectTransform part, Place at)
        {
            part.anchorMin = part.anchorMax = part.pivot = new Vector2(0, 1);
            part.anchoredPosition = new Vector2(at.X, -at.Y);
            part.sizeDelta = new Vector2(at.Width, at.Height);
        }

        /// <summary>As big as what it is in, and always so much bigger on every side.</summary>
        internal static void Fill(RectTransform part, float beyond = 0)
        {
            part.anchorMin = Vector2.zero;
            part.anchorMax = Vector2.one;
            part.pivot = new Vector2(0.5f, 0.5f);
            part.anchoredPosition = Vector2.zero;
            part.sizeDelta = new Vector2(2 * beyond, 2 * beyond);
        }

        /// <summary>A box with round corners, or a plain one for a radius of 0. The mouse doesn't notice it.</summary>
        internal static Image Box(string name, Transform within, Place at, float radius, Color colour)
        {
            Image box = Part(name, within, at).gameObject.AddComponent<Image>();
            Shape(box, radius > 0 ? _sprites[Rounded] : null, radius > 0 ? RoundedRadius / radius : 1);
            box.color = colour;
            box.raycastTarget = false;
            return box;
        }

        private static void Shape(Image image, Sprite sprite, float shrink = 1)
        {
            image.sprite = sprite;
            image.type = sprite == null ? Image.Type.Simple : Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = shrink;
        }

        /// <summary>A text. It shows what it is given as it is: nothing in it is taken for formatting.</summary>
        internal static TextMeshProUGUI Label(string name, Transform within, Place at, in TextLook look, string text = "")
        {
            TextMeshProUGUI label = Part(name, within, at).gameObject.AddComponent<TextMeshProUGUI>();
            if (_fonts.TryGetValue(look.Font, out TMP_FontAsset font) && font != null)
                label.font = font;
            label.richText = false;
            label.parseCtrlCharacters = false;
            label.fontSize = look.Size;
            label.color = look.Colour;
            label.horizontalAlignment = look.Side == Side.Left ? HorizontalAlignmentOptions.Left : look.Side == Side.Right ? HorizontalAlignmentOptions.Right : HorizontalAlignmentOptions.Center;
            label.verticalAlignment = look.FromTop ? VerticalAlignmentOptions.Top : VerticalAlignmentOptions.Middle;
            label.textWrappingMode = look.Lines > 1 ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        /// <summary>A button with a text on it.</summary>
        internal static TextButton Button(string text, Transform within, float radius, in TextLook look, Color colour, Action pressed) =>
            new TextButton(text, within, radius, look, colour, pressed);

        /// <summary>A bar to scroll with. Its top is 1.</summary>
        internal static Scrollbar Bar(Transform within, Place at)
        {
            Image rail = Box("Bar", within, at, 0, Color.white);
            Shape(rail, _sprites[Rail]);
            if (rail.sprite == null)
                rail.color = ListLook.Rail;
            rail.raycastTarget = true;
            RectTransform area = Part("Sliding area", rail.transform, default);
            Fill(area);
            Image grip = Box("Handle", area, default, 0, Color.white);
            Shape(grip, _sprites[Grip]);
            grip.color = ListLook.Green;
            grip.raycastTarget = true;
            var bar = rail.gameObject.AddComponent<Scrollbar>();
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            bar.targetGraphic = grip;
            bar.direction = Scrollbar.Direction.BottomToTop;
            // The bar moves its anchors along; what it is bigger by is ours.
            grip.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            grip.rectTransform.anchoredPosition = Vector2.zero;
            grip.rectTransform.sizeDelta = new Vector2(4, 0);
            bar.handleRect = grip.rectTransform;
            return bar;
        }

        /// <summary>A line to type in. It is switched off until it is needed.</summary>
        internal static TMP_InputField Field(string name, Transform within, Place at, float padding, in TextLook look, int mostLetters)
        {
            RectTransform part = Part(name, within, at);
            part.gameObject.SetActive(false);
            Image back = part.gameObject.AddComponent<Image>();
            back.color = Color.clear;
            RectTransform seen = Part("Text area", part, default);
            Fill(seen, -padding);
            seen.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI text = Label("Text", seen, default, look);
            Fill(text.rectTransform);
            text.overflowMode = TextOverflowModes.Overflow;
            var field = part.gameObject.AddComponent<TMP_InputField>();
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.targetGraphic = back;
            field.transition = Selectable.Transition.None;
            field.textViewport = seen;
            field.textComponent = text;
            if (text.font != null)
                field.fontAsset = text.font;
            field.pointSize = look.Size;
            field.richText = false;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = mostLetters;
            field.onFocusSelectAll = false;
            field.restoreOriginalTextOnEscape = true;
            field.customCaretColor = true;
            field.caretColor = look.Colour;
            field.caretWidth = 2;
            field.selectionColor = ListLook.Selection;
            return field;
        }
    }

    /// <summary>A button of ours: a box, its text, and a frame around it while a controller is on it.</summary>
    internal sealed class TextButton
    {
        internal readonly RectTransform Part;
        internal readonly Button Button;
        private readonly CanvasGroup _frame;
        private readonly Image _box;
        private readonly TextMeshProUGUI _text;

        internal TextButton(string text, Transform within, float radius, in TextLook look, Color colour, Action pressed)
        {
            Part = UiKit.Part(text, within, default);
            Image frame = UiKit.Box("Highlight", Part, default, radius + ListLook.Highlight, ListLook.Yellow);
            UiKit.Fill(frame.rectTransform, ListLook.Highlight);
            _frame = frame.gameObject.AddComponent<CanvasGroup>();
            _frame.alpha = 0;
            _box = UiKit.Box("Box", Part, default, radius, colour);
            UiKit.Fill(_box.rectTransform);
            _box.raycastTarget = true;
            _text = UiKit.Label("Text", Part, default, look, text);
            UiKit.Fill(_text.rectTransform);
            Button = Part.gameObject.AddComponent<Button>();
            Button.targetGraphic = _box;
            Button.colors = UiKit.Tints;
            Button.onClick.AddListener(() => pressed());
            GameParts.AddPad(Button, _frame);
        }

        internal string Text { set => _text.text = value; }

        /// <summary>Moves the text to the right, for a button that begins off the screen.</summary>
        internal void Indent(float by)
        {
            _text.rectTransform.offsetMin = new Vector2(by, 0);
            _text.rectTransform.offsetMax = Vector2.zero;
        }

        /// <param name="works">Whether it can be pressed now.</param>
        internal void Show(bool works, Color box, Color text)
        {
            Button.interactable = works;
            _box.color = box;
            _text.color = text;
        }
    }
}
