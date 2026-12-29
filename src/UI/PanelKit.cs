using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>What the viewer's panels share: their colours, the shapes that the game has no picture of, and how wide a text is.</summary>
    internal sealed class PanelKit
    {
        private const int SymbolSide = 64;

        internal readonly RectTransform Root;
        private readonly List<Object> _made = new List<Object>();
        private readonly Dictionary<Symbol, Sprite> _symbols = new Dictionary<Symbol, Sprite>();
        /// <summary>A text that is never seen for each kind of letters, to measure with.</summary>
        private readonly Dictionary<(Lettering, float), TextMeshProUGUI> _rulers = new Dictionary<(Lettering, float), TextMeshProUGUI>();
        private readonly RectTransform _rulersIn;
        private Sprite _shadow;

        internal ListPalette Palette;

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

        /// <param name="at">How big the shape itself is to be.</param>
        internal Image Shape(string name, Transform within, Place at, Symbol symbol) => UiKit.Picture(name, within, SymbolPixels.Around(at), Of(symbol));

        internal static void PutShape(Image shape, Place at) => UiKit.Put(shape.rectTransform, SymbolPixels.Around(at));

        private Sprite Of(Symbol symbol)
        {
            if (!_symbols.TryGetValue(symbol, out Sprite sprite))
                _symbols.Add(symbol, sprite = Make(SymbolPixels.Of(symbol, SymbolSide), SymbolSide, 0));
            return sprite;
        }

        /// <summary>A soft shadow under a box. It has to be made before the box, and put again when that is.</summary>
        internal Image Shadow(Transform within)
        {
            if (_shadow == null)
                _shadow = Make(SymbolPixels.Shadow(out int side, out int border), side, border);
            return UiKit.Picture("Shadow", within, default, _shadow);
        }

        internal static void PutShadow(Image shadow, Place under)
        {
            Place at = under.Inside(-ViewerLook.ShadowBeyond);
            UiKit.Put(shadow.rectTransform, new Place(at.X, at.Y + ViewerLook.ShadowBelow, at.Width, at.Height));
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

        internal void LetGo()
        {
            foreach (Object one in _made)
                if (one != null)
                    Object.Destroy(one);
            _made.Clear();
        }
    }

    /// <summary>What a button of the panels is for: anything, the one that is meant most, or one that is on.</summary>
    internal enum ButtonKind { Plain, Main, On }

    /// <summary>
    /// A box with a line around it, and maybe a text on it. It is only drawn: the panels read the mouse themselves and say what
    /// it does to the box. So no key can press it, and no other window of the game's can take the mouse from it.
    /// </summary>
    internal sealed class PanelBox
    {
        internal readonly RectTransform Part;
        /// <summary>Null when it has none.</summary>
        internal readonly TextMeshProUGUI Label;
        private readonly Image _line, _inside;
        private readonly float _radius;
        private float _thick = -1;

        internal PanelBox(string name, Transform within, float radius)
        {
            _radius = radius;
            Part = UiKit.Part(name, within, default);
            _line = UiKit.Box("Line", Part, default, radius);
            UiKit.Fill(_line.rectTransform);
            _inside = UiKit.Box("Inside", Part, default, radius - ViewerLook.Line);
        }

        internal PanelBox(string name, Transform within, float radius, in TextLook look, string text = "") : this(name, within, radius)
        {
            Label = UiKit.Label("Text", Part, default, look, text);
            UiKit.Fill(Label.rectTransform);
        }

        internal bool IsOn { set => Switch(Part, value); }

        internal void Put(Place at) => UiKit.Put(Part, at);

        internal void Paint(Color box, Color line, float thick = ViewerLook.Line)
        {
            _inside.color = box;
            _line.color = line;
            if (thick == _thick)
                return;
            _thick = thick;
            UiKit.Fill(_inside.rectTransform, -thick);
            UiKit.Round(_inside, _radius - thick);
        }

        /// <summary>Gives it the colours of a button.</summary>
        /// <returns>The colour of what is written on it.</returns>
        internal Color Paint(ListPalette palette, ButtonKind kind, Touch touch)
        {
            Color text;
            if (kind == ButtonKind.Plain)
            {
                Paint(palette.Touched(palette.Button, touch), palette.ButtonLine);
                text = palette.ButtonText;
            }
            else if (kind == ButtonKind.Main)
            {
                Paint(palette.Touched(palette.Watch, touch), palette.WatchLine, ViewerLook.Thick);
                text = palette.WatchText;
            }
            else
            {
                Paint(palette.Touched(palette.FilterOn, touch), palette.Selected, ViewerLook.Thick);
                text = palette.FilterOnText;
            }
            if (Label is object)
                Label.color = text;
            return text;
        }

        internal static void Switch(Component part, bool on)
        {
            GameObject its = part.gameObject;
            if (its.activeSelf != on)
                its.SetActive(on);
        }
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

        private protected ListPalette Palette => Kit.Palette;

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

        internal virtual void Press(int part) { }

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
