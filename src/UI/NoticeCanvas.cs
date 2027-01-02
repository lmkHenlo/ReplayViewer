using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The mod's lines at the bottom left, in the letters and the colors of the viewer, wherever the game is: in its menu, in a
    /// match and in a replay without the panels. It is made with the first line, stays when the scene changes and is over all
    /// that the game shows. The mouse goes through it.
    /// </summary>
    internal sealed class NoticeCanvas
    {
        internal const string Name = "Replay Viewer messages";

        /// <summary>Seconds until all of the game's texts are looked through for its letters again.</summary>
        private const double BetweenLooks = 1;

        private readonly List<PanelBox> _boxes = new List<PanelBox>();
        private GameObject _root;
        private PanelKit _kit;
        private TMP_FontAsset _font;
        private ListPreset _preset;
        private int _version = -1, _wide, _high;
        private double _nextLook;

        /// <summary>To be called every frame while there are lines to show here.</summary>
        /// <param name="version">Another one when they are others.</param>
        /// <returns>False while the game's letters can't be had. Nothing is seen of it then.</returns>
        internal bool Show(IReadOnlyList<string> lines, int version)
        {
            TMP_FontAsset font = Letters();
            if (font == null)
            {
                Hide();
                return false;
            }
            // The letters can go with a scene and come back with the next, as others.
            if (_root == null || !ReferenceEquals(font, _font))
            {
                LetGo();
                Build();
                _font = font;
            }
            // A text can only be measured once it is there.
            if (!_root.activeSelf)
                _root.SetActive(true);
            ListPreset preset = Settings.ViewerColors.Value;
            if (version == _version && preset == _preset && Screen.width == _wide && Screen.height == _high)
                return true;
            if (preset != _preset || _kit.Palette == null)
                _kit.Palette = new ViewerPalette(ListPalette.Of(preset), QualitySettings.activeColorSpace == ColorSpace.Linear);
            _wide = Screen.width;
            _high = Screen.height;
            Put(lines);
            _version = version;
            _preset = preset;
            return true;
        }

        private TMP_FontAsset Letters()
        {
            TMP_FontAsset font = UiKit.FontOf(ViewerLook.AloneText.Font, false);
            double now = Time.realtimeSinceStartupAsDouble;
            if (font != null || now < _nextLook)
                return font;
            _nextLook = now + BetweenLooks;
            return UiKit.FontOf(ViewerLook.AloneText.Font, true);
        }

        private void Build()
        {
            _root = new GameObject(Name);
            Object.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            // What the letters need. They ask for it themselves, but only once they are drawn.
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ViewerLook.Width, ViewerLook.Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _kit = new PanelKit((RectTransform)_root.transform);
            _version = -1;
        }

        private void Put(IReadOnlyList<string> lines)
        {
            Vector2 size = ViewerLook.Size(_wide, _high);
            float room = ViewerLook.AloneRoom(size.x), below = 0;
            while (_boxes.Count < lines.Count)
                _boxes.Add(new PanelBox(_kit, "Line", _root.transform, ViewerLook.Radius, ViewerLook.AloneText));
            for (int i = _boxes.Count - 1; i >= 0; i--)
            {
                PanelBox box = _boxes[i];
                box.IsOn = i < lines.Count;
                if (i >= lines.Count)
                    continue;
                float text = _kit.WidthOf(ViewerLook.AloneText, lines[i]);
                int many = text > room ? LinesOf(box.Label, lines[i], room) : 1;
                Place at = ViewerLook.Alone(Mathf.Min(text, room), many, below, size.y);
                below += at.Height + ViewerLook.SaidGap;
                box.Label.text = lines[i];
                box.Put(at);
                UiKit.PutText(box.Label, new Place(ViewerLook.SaidPadding / 2, 0, at.Width - ViewerLook.SaidPadding + 1, at.Height), many);
                box.Colour = _kit.Palette.GroundOnTop;
                box.Label.color = _kit.Palette.Text;
            }
        }

        /// <summary>How many lines a text takes that has so much room.</summary>
        private static int LinesOf(TextMeshProUGUI label, string text, float room)
        {
            float one = label.GetPreferredValues("o", UiKit.Endless, UiKit.Endless).y, all = label.GetPreferredValues(text, room, UiKit.Endless).y;
            return one > 0 && all > one ? Mathf.Clamp(Mathf.RoundToInt(all / one), 2, ViewerLook.AloneText.Lines) : 2;
        }

        internal void Hide()
        {
            if (_root != null && _root.activeSelf)
                _root.SetActive(false);
        }

        internal void LetGo()
        {
            if (_root != null)
            {
                // It is destroyed only later, and may be drawn until then.
                _root.SetActive(false);
                Object.Destroy(_root);
            }
            _root = null;
            _kit?.LetGo();
            _kit = null;
            _boxes.Clear();
        }
    }
}
