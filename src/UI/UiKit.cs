using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Makes boxes, texts and buttons that look like the game's, from its own sprites and fonts. Those are looked up by name
    /// in the main menu, which has all of them, and kept. One that an update has removed is done without: a box is a plain
    /// rectangle then, and a text has the letters of the menu's buttons.
    /// </summary>
    internal static class UiKit
    {
        private const string Rounded = "UI_Gen_RSquare_92", RingName = "UI_General_NotebookBinder", WaveName = "UI_MainMenu_BG_0";
        /// <summary>How round the corners of the first are in its own size.</summary>
        private const float RoundedRadius = 23;

        /// <summary>The box's sprite is clear at its very edge. This is how much bigger a small box has to be to look as big as it should.</summary>
        internal static float ClearEdge(float radius) => radius / RoundedRadius;

        /// <summary>More room than any text needs, for measuring it.</summary>
        internal const float Endless = 10000;

        private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite> { [Rounded] = null, [RingName] = null, [WaveName] = null };
        private static readonly Dictionary<Lettering, string> FontNames = new Dictionary<Lettering, string>
        {
            [Lettering.Heading] = "RacingSansOne-Regular SDF", [Lettering.Heavy] = "Gabarito-ExtraBold SDF", [Lettering.Medium] = "Gabarito-Medium SDF",
        };
        private static readonly Dictionary<Lettering, TMP_FontAsset> _fonts = new Dictionary<Lettering, TMP_FontAsset>();

        /// <summary>A ring of a binder, and the wave at the main menu's left. Null when the game doesn't have it any more.</summary>
        internal static Sprite Ring => _sprites[RingName];
        internal static Sprite Wave => _sprites[WaveName];

        /// <summary>Takes what isn't there yet, or not any more, from the main menu.</summary>
        internal static void Capture(MainMenu menu)
        {
            if (MissesSome())
                Take(menu.GetComponentsInChildren<Image>(true), menu.GetComponentsInChildren<TMP_Text>(true), true);
        }

        /// <summary>The same from the scene of a hole, whose display has them too, in case some went along with the main menu.</summary>
        internal static void CaptureFromHole()
        {
            if (MissesSome())
                Take(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None), true);
        }

        /// <summary>
        /// The font for some letters, or null while it can't be told. Anywhere but in the menu or a hole there may be only some of
        /// the game's texts, so no other font is taken in its place there.
        /// </summary>
        /// <param name="mayLook">Looks through all texts there are when it isn't known.</param>
        internal static TMP_FontAsset FontOf(Lettering letters, bool mayLook)
        {
            if ((!_fonts.TryGetValue(letters, out TMP_FontAsset font) || font == null) && mayLook)
            {
                Take(NoImages, Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None), false);
                _fonts.TryGetValue(letters, out font);
            }
            return font == null ? null : font;
        }

        private static readonly Image[] NoImages = { };

        private static bool MissesSome()
        {
            bool misses = false;
            foreach (Sprite sprite in _sprites.Values)
                misses |= sprite == null;
            foreach (Lettering kind in FontNames.Keys)
                misses |= !_fonts.TryGetValue(kind, out TMP_FontAsset font) || font == null;
            return misses;
        }

        /// <param name="isAll">These are all there will be, so what isn't among them is done without.</param>
        private static void Take(Image[] images, TMP_Text[] texts, bool isAll)
        {
            foreach (Image image in images)
                if (image.sprite != null && _sprites.ContainsKey(image.sprite.name))
                    _sprites[image.sprite.name] = image.sprite;
            TMP_FontAsset other = null;
            foreach (TMP_Text text in texts)
            {
                if (text.font == null)
                    continue;
                if (other == null)
                    other = text.font;
                foreach (KeyValuePair<Lettering, string> one in FontNames)
                    if (text.font.name == one.Value)
                        _fonts[one.Key] = text.font;
            }
            if (!isAll)
                return;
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

        /// <summary>
        /// Puts a text at a place. It stands in the middle of its height. One that is higher than its place isn't drawn at all, so
        /// a place that is too low gets more, above and below.
        /// </summary>
        /// <param name="lines">How many lines it takes there.</param>
        internal static void PutText(TextMeshProUGUI label, Place at, int lines = 1)
        {
            float more = Mathf.Max(HeightFor(label, lines) - at.Height, 0);
            Put(label.rectTransform, new Place(at.X, at.Y - more / 2, at.Width, at.Height + more));
        }

        /// <summary>
        /// The same for a text of one line in all of what it is in, whatever height that has. Nothing else may set its edges: the
        /// height hangs on them.
        /// </summary>
        /// <param name="left">What is free beside it.</param>
        internal static void FillText(TextMeshProUGUI label, float left = 0, float right = 0)
        {
            RectTransform part = label.rectTransform;
            part.anchorMin = new Vector2(0, 0.5f);
            part.anchorMax = new Vector2(1, 0.5f);
            part.pivot = new Vector2(0.5f, 0.5f);
            part.anchoredPosition = new Vector2((left - right) / 2, 0);
            part.sizeDelta = new Vector2(-left - right, HeightFor(label, 1));
        }

        /// <summary>
        /// How high the place of a text is at least: its lines with letters of any script, or as the font itself has them, which an
        /// update of the game can change.
        /// </summary>
        private static float HeightFor(TextMeshProUGUI label, int lines)
        {
            float line = 0;
            if (label.font is object && label.font.faceInfo is FaceInfo face && face.pointSize > 0)
                line = (face.ascentLine - face.descentLine) / face.pointSize * face.scale;
            return label.fontSize * Mathf.Max(line * lines, LineHeights.Room(lines)) + 1;
        }

        /// <summary>A box with round corners, or a plain one for a radius of 0. The mouse doesn't notice it.</summary>
        internal static Image Box(string name, Transform within, Place at, float radius)
        {
            Image box = Part(name, within, at).gameObject.AddComponent<Image>();
            Shape(box, radius > 0 ? _sprites[Rounded] : null, radius > 0 ? RoundedRadius / radius : 1);
            box.raycastTarget = false;
            return box;
        }

        /// <summary>A sprite of the game, stretched as its edges allow. The mouse doesn't notice it.</summary>
        internal static Image Picture(string name, Transform within, Place at, Sprite sprite)
        {
            Image picture = Part(name, within, at).gameObject.AddComponent<Image>();
            Shape(picture, sprite);
            picture.raycastTarget = false;
            return picture;
        }

        /// <summary>
        /// For what has a <see cref="PressBox"/>. The game can only take light away from a colour: what gets lighter
        /// is too light to begin with, and made as dark as it should be for as long as nothing is on it.
        /// </summary>
        /// <param name="lift">How many times brighter a box gets, or 1 for a little darker, as the game's do.</param>
        internal static ColorBlock Tints(float lift)
        {
            Color plain = lift > 1 ? Grey(1 / lift) : Color.white;
            return new ColorBlock
            {
                normalColor = plain, highlightedColor = lift > 1 ? Color.white : Grey(ListPalette.OverLight), pressedColor = Grey(lift > 1 ? ListPalette.PressedLift : ListPalette.PressedLight), selectedColor = plain, disabledColor = plain,
                colorMultiplier = 1, fadeDuration = 0.1f,
            };
        }

        private static Color Grey(float light) => new Color(light, light, light);

        /// <summary>Makes the corners of a <see cref="Box"/> as round as this.</summary>
        internal static void Round(Image box, float radius) => box.pixelsPerUnitMultiplier = RoundedRadius / radius;

        private static void Shape(Image image, Sprite sprite, float shrink = 1)
        {
            image.sprite = sprite;
            image.type = sprite == null ? Image.Type.Simple : Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = shrink;
        }

        /// <summary>A text. It shows what it is given as it is: nothing in it is taken for formatting.</summary>
        internal static TextMeshProUGUI Label(string name, Transform within, Place at, in TextLook look, string text = "")
        {
            TextMeshProUGUI label = Part(name, within, default).gameObject.AddComponent<TextMeshProUGUI>();
            SetFont(label, look.Font);
            label.richText = false;
            label.parseCtrlCharacters = false;
            label.fontSize = look.Size;
            Align(label, look.Side);
            label.verticalAlignment = VerticalAlignmentOptions.Middle;
            label.textWrappingMode = look.Lines > 1 ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.text = text;
            PutText(label, at);
            return label;
        }

        /// <summary>At which side of its place a text is.</summary>
        internal static void Align(TextMeshProUGUI label, Side side) =>
            label.horizontalAlignment = side == Side.Left ? HorizontalAlignmentOptions.Left : side == Side.Right ? HorizontalAlignmentOptions.Right : HorizontalAlignmentOptions.Center;

        internal static void SetFont(TextMeshProUGUI label, Lettering letters)
        {
            if (_fonts.TryGetValue(letters, out TMP_FontAsset font) && font != null)
                label.font = font;
        }

        /// <summary>A button with a text on it.</summary>
        internal static TextButton Button(string text, Transform within, float radius, in TextLook look, Action pressed) =>
            new TextButton(text, within, radius, look, pressed);

        /// <summary>A bar to scroll with. Its top is 1.</summary>
        internal static Scrollbar Bar(Transform within, Place at)
        {
            Image rail = Box("Bar", within, at, ListLook.TrackRadius);
            rail.raycastTarget = true;
            RectTransform area = Part("Sliding area", rail.transform, default);
            Fill(area);
            Image grip = Box("Handle", area, default, ListLook.GripRadius);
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
            Fill(seen);
            // Nothing of the letters is cut off above or below.
            seen.sizeDelta = new Vector2(-2 * padding, 0);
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
            field.caretWidth = 2;
            return field;
        }
    }

    /// <summary>
    /// The inside of something that can be pressed. Under the mouse and when it is pressed it gets a little darker, or lighter
    /// where dark on dark wouldn't be seen. There are two boxes: when the player changes to a controller, the game makes the
    /// one that the mouse was left on clear, and then the same colour has to be behind it, not the line around it.
    /// </summary>
    internal sealed class PressBox
    {
        private readonly Image _plain, _tinted;

        internal PressBox(Transform within, float beyond, float radius)
        {
            _plain = UiKit.Box("Inside", within, default, radius);
            UiKit.Fill(_plain.rectTransform, beyond);
            _tinted = UiKit.Box("Tinted inside", within, default, radius);
            UiKit.Fill(_tinted.rectTransform, beyond);
        }

        /// <summary>What the engine tints.</summary>
        internal Image Target => _tinted;

        /// <param name="lift">What <see cref="UiKit.Tints"/> was given.</param>
        /// <param name="reacts">Whether it changes under the mouse at all.</param>
        internal void Paint(Color colour, float lift, bool reacts = true)
        {
            _plain.color = colour;
            _tinted.color = new Color(colour.r * lift, colour.g * lift, colour.b * lift, colour.a);
            _tinted.enabled = reacts;
        }
    }

    /// <summary>A button of ours: a box with a line around it, its text, and a frame around it while a controller is on it.</summary>
    internal sealed class TextButton
    {
        internal readonly RectTransform Part;
        internal readonly Button Button;
        private readonly Image _frame, _frameInside, _line;
        private readonly PressBox _box;
        private readonly TextMeshProUGUI _text;
        private float _lift = 1;

        internal TextButton(string text, Transform within, float radius, in TextLook look, Action pressed)
        {
            Part = UiKit.Part(text, within, default);
            _frame = UiKit.Box("Highlight", Part, default, radius + ListLook.Highlight);
            UiKit.Fill(_frame.rectTransform, ListLook.Highlight);
            _frameInside = UiKit.Box("Inner half", _frame.transform, default, radius + ListLook.Highlight / 2);
            UiKit.Fill(_frameInside.rectTransform, -ListLook.Highlight / 2);
            CanvasGroup shown = _frame.gameObject.AddComponent<CanvasGroup>();
            shown.alpha = 0;
            _line = UiKit.Box("Line", Part, default, radius);
            UiKit.Fill(_line.rectTransform);
            _line.raycastTarget = true;
            _box = new PressBox(Part, -ListLook.Outline, radius - ListLook.Outline);
            _text = UiKit.Label("Text", Part, default, look, text);
            UiKit.FillText(_text);
            Button = Part.gameObject.AddComponent<Button>();
            Button.targetGraphic = _box.Target;
            Button.onClick.AddListener(() => pressed());
            GameParts.AddPad(Button, shown);
        }

        internal string Text { set => _text.text = value; }

        /// <summary>Moves the text to the right, for a button that begins off the screen.</summary>
        internal void Indent(float by) => UiKit.FillText(_text, by);

        internal void Paint(ListPalette palette)
        {
            _frame.color = palette.Focus;
            _frameInside.color = palette.FocusInside;
            _lift = palette.Lift;
            GameParts.Tint(Button, UiKit.Tints(_lift));
        }

        /// <param name="works">Whether it can be pressed now.</param>
        internal void Show(bool works, Color box, Color line, Color text)
        {
            Button.interactable = works;
            _box.Paint(box, _lift);
            _line.color = line;
            _text.color = text;
        }
    }

    /// <summary>A square that picks the colours of the list or the viewer, in two of them. One has a ring around it: those are in use.</summary>
    internal sealed class ColourSquare
    {
        internal readonly RectTransform Part;
        internal readonly Button Button;
        private readonly Image _ring, _gap, _line, _frame;

        internal ColourSquare(string name, Transform within, ListPalette its, Action pressed)
        {
            Part = UiKit.Part(name, within, default);
            _ring = Layer("Ring", ListLook.SquareRing, ListLook.SquareRingRadius);
            _gap = Layer("Gap", ListLook.SquareRing - ListLook.SquareRingWidth, ListLook.SquareRingRadius - ListLook.SquareRingWidth);
            _line = Layer("Line", 0, ListLook.SquareRadius);
            _line.raycastTarget = true;
            _frame = Layer("Highlight", ListLook.SquareFocus, ListLook.SquareRadius + ListLook.SquareFocus);
            CanvasGroup shown = _frame.gameObject.AddComponent<CanvasGroup>();
            shown.alpha = 0;
            float radius = ListLook.SquareRadius - ListLook.SquareLine;
            var box = new PressBox(Part, UiKit.ClearEdge(radius) - ListLook.SquareLine, radius);
            box.Paint(its.Square, 1);
            float round = ListLook.Dot.Width / 2;
            UiKit.Box("Dot", Part, ListLook.Dot.Inside(-UiKit.ClearEdge(round)), round).color = its.Dot;
            Button = Part.gameObject.AddComponent<Button>();
            Button.targetGraphic = box.Target;
            Button.colors = UiKit.Tints(1);
            Button.onClick.AddListener(() => pressed());
            GameParts.AddPad(Button, shown);
        }

        private Image Layer(string name, float beyond, float radius)
        {
            Image layer = UiKit.Box(name, Part, default, radius);
            UiKit.Fill(layer.rectTransform, beyond + UiKit.ClearEdge(radius));
            return layer;
        }

        /// <param name="now">The colours that are in use.</param>
        /// <param name="isIts">They are this square's.</param>
        internal void Paint(ListPalette now, bool isIts)
        {
            _ring.gameObject.SetActive(isIts);
            _gap.gameObject.SetActive(isIts);
            _ring.color = now.SquareRing;
            // What is around the square, seen between it and the ring.
            _gap.color = now.HasScenery && UiKit.Wave != null ? now.Waves[now.Waves.Length - 1] : now.Side;
            _line.color = now.SquareLine;
            _frame.color = now.SquareFocus;
        }
    }
}
