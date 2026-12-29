using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>What the viewer's panels share: their colours, the shapes that they draw themselves, and how wide a text is.</summary>
    internal sealed class PanelKit
    {
        private const int SymbolSide = 64;

        internal readonly RectTransform Root;
        private readonly List<Object> _made = new List<Object>();
        private readonly Dictionary<Symbol, Sprite> _symbols = new Dictionary<Symbol, Sprite>();
        private readonly Dictionary<Corners, Sprite> _boxes = new Dictionary<Corners, Sprite>();
        private Sprite _frame;
        /// <summary>A text that is never seen for each kind of letters, to measure with.</summary>
        private readonly Dictionary<(Lettering, float), TextMeshProUGUI> _rulers = new Dictionary<(Lettering, float), TextMeshProUGUI>();
        private readonly RectTransform _rulersIn;

        internal ViewerPalette Palette;
        /// <summary>The pixels to one unit of the panels.</summary>
        internal float Scale = 1;

        internal PanelKit(RectTransform root)
        {
            Root = root;
            // Apart from the panels, as one that fails takes only its own along.
            _rulersIn = UiKit.Part("Rulers", root, default);
        }

        /// <summary>How wide a text is in one line. To be asked only when it changes.</summary>
        internal float WidthOf(in TextLook look, string text)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            if (!_rulers.TryGetValue((look.Font, look.Size), out TextMeshProUGUI ruler))
            {
                ruler = UiKit.Label("Ruler", _rulersIn, default, new TextLook(look.Font, look.Size));
                _rulers.Add((look.Font, look.Size), ruler);
            }
            // A little more, as rounding could make the last letter go.
            return ruler.GetPreferredValues(text, UiKit.Endless, UiKit.Endless).x + 1;
        }

        /// <summary>As much of a text as has room, for what stands right after it. To be asked only when it changes.</summary>
        internal string Shorten(TextLook look, string text, float room) => Shortened.To(text, room, one => WidthOf(look, one));

        /// <param name="at">How big the shape itself is to be.</param>
        internal Image Shape(string name, Transform within, Place at, Symbol symbol)
        {
            if (!_symbols.TryGetValue(symbol, out Sprite sprite))
                _symbols.Add(symbol, sprite = Make(SymbolPixels.Of(symbol, SymbolSide), SymbolSide, 0));
            return UiKit.Picture(name, within, SymbolPixels.Around(at), sprite);
        }

        internal static void PutShape(Image shape, Place at) => UiKit.Put(shape.rectTransform, SymbolPixels.Around(at));

        /// <summary>A box, of which some corners can be round.</summary>
        internal Image Box(string name, Transform within, Place at, float radius = 0, Corners corners = Corners.All)
        {
            if (radius <= 0)
                return UiKit.Box(name, within, at, 0);
            if (!_boxes.TryGetValue(corners, out Sprite sprite))
                _boxes.Add(corners, sprite = Make(SymbolPixels.Box(corners), SymbolPixels.BoxSide, SymbolPixels.Round));
            Image box = UiKit.Picture(name, within, at, sprite);
            box.pixelsPerUnitMultiplier = SymbolPixels.Round / radius;
            return box;
        }

        /// <summary>The line around a box, and nothing in it. Its corners are as round as those of small boxes.</summary>
        internal Image Frame(string name, Transform within, Place at)
        {
            if (_frame is null)
                _frame = Make(SymbolPixels.Frame(), SymbolPixels.BoxSide, SymbolPixels.Round);
            Image frame = UiKit.Picture(name, within, at, _frame);
            frame.pixelsPerUnitMultiplier = SymbolPixels.Round / ViewerLook.SmallRadius;
            return frame;
        }

        /// <param name="alpha">Of each pixel. All of them are white, and get their colour where they are used.</param>
        /// <param name="border">How much at each side isn't stretched.</param>
        private Sprite Make(byte[] alpha, int side, int border)
        {
            var pixels = new Color32[alpha.Length];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, alpha[i]);
            // Smaller copies, as most of them are drawn much smaller.
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, border == 0) { wrapMode = TextureWrapMode.Clamp };
            _made.Add(texture);
            texture.SetPixels32(pixels);
            texture.Apply(border == 0, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, side, side), Vector2.zero, 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
            _made.Add(sprite);
            return sprite;
        }

        /// <summary>Shows a picture whose every pixel is one of the screen's, in place of what it showed before.</summary>
        /// <param name="at">In pixels, from the top left of the screen.</param>
        /// <param name="pixels">The rows go up, as the engine has them.</param>
        internal void Paint(RawImage on, RectInt at, Color32[] pixels)
        {
            var texture = on.texture as Texture2D;
            if (texture == null || texture.width != at.width || texture.height != at.height)
            {
                if (_made.Remove(texture))
                    Object.Destroy(texture);
                texture = new Texture2D(at.width, at.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                _made.Add(texture);
                on.texture = texture;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            UiKit.Put(on.rectTransform, new Place(at.x / Scale, at.y / Scale, at.width / Scale, at.height / Scale));
        }

        internal void LetGo()
        {
            foreach (Object one in _made)
                if (one != null)
                    Object.Destroy(one);
            _made.Clear();
        }
    }

    /// <summary>
    /// A box, and maybe a text in the middle of it. It is only drawn: the panels read the mouse themselves and say what it does
    /// to the box. So no key can press it, and no other window of the game's can take the mouse from it.
    /// </summary>
    internal sealed class PanelBox
    {
        internal readonly RectTransform Part;
        /// <summary>Null when it has none.</summary>
        internal readonly TextMeshProUGUI Label;
        private readonly Image _box;

        internal PanelBox(PanelKit kit, string name, Transform within, float radius = 0, Corners corners = Corners.All)
        {
            _box = kit.Box(name, within, default, radius, corners);
            Part = _box.rectTransform;
        }

        internal PanelBox(PanelKit kit, string name, Transform within, float radius, in TextLook look, string text = "") : this(kit, name, within, radius)
        {
            Label = UiKit.Label("Text", Part, default, look, text);
            UiKit.FillText(Label);
        }

        internal bool IsOn { set => Switch(Part, value); }

        internal Color Colour { set => _box.color = value; }

        internal void Put(Place at) => UiKit.Put(Part, at);

        internal static void Switch(Component part, bool on)
        {
            GameObject its = part.gameObject;
            if (its.activeSelf != on)
                its.SetActive(on);
        }
    }

    /// <summary>A key as it is on a keyboard. Without a name it isn't there.</summary>
    internal sealed class KeyCap
    {
        private readonly PanelBox _box;

        internal KeyCap(PanelKit kit, Transform within, in TextLook look) => _box = new PanelBox(kit, "Key", within, ViewerLook.SmallRadius, look);

        internal void Show(string key, Place at, ViewerPalette palette)
        {
            _box.IsOn = key.Length > 0;
            if (key.Length == 0)
                return;
            _box.Put(at);
            _box.Label.text = key;
            _box.Colour = palette.Key;
            _box.Label.color = palette.OnKey;
        }
    }

    /// <summary>What is said of a part of a panel while the mouse is on it.</summary>
    internal struct PanelTip
    {
        internal string Words;
        /// <summary>Which key does the same. Empty for none.</summary>
        internal string Key;
        /// <summary>Where it stands: its middle, or its left end when it is beside what it belongs to, and its top.</summary>
        internal float X, Y;
        internal bool IsBeside;
    }

    /// <summary>
    /// One of the viewer's panels. It is told where the mouse is and what it does, and shows what is so at the moment. One that
    /// fails is taken away, and the others go on.
    /// </summary>
    internal abstract class ViewerPanel
    {
        /// <summary>What a place hits when it isn't one of a panel's parts, whose numbers begin at 1: nothing of it, or the panel.</summary>
        internal const int Nothing = -1, Itself = 0;

        private protected readonly PanelKit Kit;
        private protected readonly ViewerSession Session;
        /// <summary>All of it is in this.</summary>
        internal readonly RectTransform Part;

        private protected ViewerPanel(string name, PanelKit kit, ViewerSession session)
        {
            Kit = kit;
            Session = session;
            Part = UiKit.Part(name, kit.Root, default);
            UiKit.Fill(Part);
        }

        private protected ViewerPalette Palette => Kit.Palette;

        /// <summary>Whether it is to be seen now. One that isn't gets no other call but to lay itself out.</summary>
        internal virtual bool IsWanted => Session.Shows.HasPanels;

        /// <summary>It is seen from now on, or isn't.</summary>
        internal virtual void Switch(bool on) => PanelBox.Switch(Part, on);

        /// <summary>The part that the mouse is on, and the one that it was pressed on and is still held down.</summary>
        private int _over = Nothing, _held = Nothing;

        /// <summary>Something looks different, so everything is to be painted again.</summary>
        private protected bool IsStale { get; private set; } = true;

        internal void Repaint() => IsStale = true;

        /// <param name="over">The part that the mouse is on.</param>
        /// <param name="pressed">Its button went down in this frame.</param>
        /// <param name="down">It is held down.</param>
        internal void Touched(int over, bool pressed, bool down)
        {
            int held = pressed ? over : down ? _held : Nothing;
            if (over == _over && held == _held)
                return;
            _over = over;
            _held = held;
            IsStale = true;
        }

        private protected int Over => _over;

        /// <summary>What the mouse is only dragged over doesn't look pressed.</summary>
        private protected Touch TouchOf(int part) => part != _over ? Touch.None : part == _held ? Touch.Pressed : Touch.Over;

        /// <summary>To be called every frame while it shows.</summary>
        internal void Show()
        {
            Update();
            IsStale = false;
        }

        /// <summary>The screen has this size now, in the panels' units. It is called before all else.</summary>
        internal abstract void Lay(float width, float height);

        /// <summary>Shows what is so now. What didn't change isn't touched.</summary>
        private protected abstract void Update();

        /// <summary>What of it is at a place.</summary>
        internal virtual int At(Vector2 at) => Nothing;

        /// <summary>What it covers now, so that no name is drawn behind it. Nothing for one that may cover some.</summary>
        internal virtual Place Covered => default;

        /// <summary>What there is to say of one of its parts.</summary>
        /// <returns>False when there is nothing.</returns>
        internal virtual bool HasTip(int part, out PanelTip tip)
        {
            tip = default;
            return false;
        }

        internal virtual void Press(int part) { }

        /// <summary>What was pressed last goes along with the mouse until the button is up.</summary>
        internal virtual bool IsHeld => false;

        /// <summary>To be called while it does: in the frame of the press, too.</summary>
        /// <param name="at">Where the mouse is, on the panel or not.</param>
        internal virtual void Drag(Vector2 at) { }

        /// <summary>The button is up, or something else ended it. Can be called any time.</summary>
        internal virtual void LetGo() { }

        /// <param name="notches">Up is above 0. It can be a part of one.</param>
        internal virtual void Wheel(float notches) { }

        /// <summary>It doesn't show from now on, for a while or for good.</summary>
        internal virtual void Rest() { }
    }

    /// <summary>Adds up a wheel's turning for what goes on by whole steps.</summary>
    internal struct WheelSteps
    {
        private float _turned;

        internal int Add(float notches)
        {
            // Some wheels turn by less than a notch at a time.
            _turned = _turned * notches < 0 ? notches : _turned + notches;
            int steps = (int)_turned;
            _turned -= steps;
            return steps;
        }

        internal void Clear() => _turned = 0;
    }
}
