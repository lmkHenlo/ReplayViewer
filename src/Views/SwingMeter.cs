using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The swing meter with its flag, the marks of the ground and the wind beside it. <see cref="MeterState"/> says how it
    /// looks, and this sets it on a copy as SwingPowerBarUi does.
    /// </summary>
    internal sealed class SwingMeter : CopiedPart
    {
        private readonly ScreenKit _kit;
        private readonly Camera _camera;
        private readonly MeterStyle _style;
        private readonly CanvasGroup _whole, _fill, _levelGroup;
        private readonly RectTransform _level;
        private readonly Image _power, _over, _flag;
        private readonly TextMeshProUGUI _label;
        private readonly Color _powerColour, _overColour;
        private readonly GroundMarks _ground;
        private readonly GroundAhead _ahead;
        private readonly WindSign _wind;
        private int _percent = -1;

        internal SwingMeter(ScreenKit kit)
        {
            _kit = kit;
            _camera = kit.Camera;
            SwingPowerBarUi original = ScreenCanvas.Find<SwingPowerBarUi>(), copy = kit.Canvas.Copy(original);
            Shown = copy.gameObject;
            _fill = ScreenCanvas.Part<CanvasGroup>(copy, "fillGroup");
            _levelGroup = ScreenCanvas.Part<CanvasGroup>(copy, "powerLevelGroup");
            _level = ScreenCanvas.Part<RectTransform>(copy, "powerLevel");
            _power = ScreenCanvas.Part<Image>(copy, "powerFill");
            _over = ScreenCanvas.Part<Image>(copy, "overchargeFill");
            _flag = ScreenCanvas.Part<Image>(copy, "flagIcon");
            _label = ScreenCanvas.Part<TextMeshProUGUI>(copy, "powerLabel");
            _label.color = Color.white;
            _powerColour = _power.color;
            _overColour = ScreenCanvas.Part<Color>(copy, "overchargeFillColor");
            _style = new MeterStyle
            {
                OverPop = ScreenCanvas.Part<float>(copy, "overchargedPopScaleAddition"),
                OverPopSeconds = ScreenCanvas.Part<float>(copy, "overchargedPopDuration"),
                ReleasePop = ScreenCanvas.Part<float>(copy, "releasePopScaleAddition"),
                ReleasePopSeconds = ScreenCanvas.Part<float>(copy, "releasePopDuration"),
                LevelFadeSeconds = ScreenCanvas.Part<float>(copy, "powerLevelFadeDuration"),
                FlagMaxYaw = GameManager.UiSettings.SwingPowerBarFlagPreviewMaxYaw,
                FlagMaxX = ScreenCanvas.Part<float>(copy, "flagMaxYawXPosition"),
            };
            var bar = ScreenCanvas.Part<RectTransform>(copy, "terrainLayerSectionParent");
            _ground = new GroundMarks(bar, ScreenCanvas.Part<Image>(copy, "terrainLayerSectionTemplate"),
                ScreenCanvas.Part<float>(copy, "terrainLayerBrightness"));
            _ahead = Ahead(kit);
            var wind = copy.GetComponentInChildren<WindInfoUi>(true);
            if (wind != null)
                _wind = new WindSign(wind, kit.Hole.Info);
            if (!Shown.TryGetComponent(out _whole))
                _whole = Shown.AddComponent<CanvasGroup>();
            Shown.transform.localRotation = Quaternion.identity;
            kit.Canvas.Show(Shown, original.transform.parent, original.transform.GetSiblingIndex());
            Moved = new MovedPart(kit.Canvas, Shown.transform, () => MiddleOf(kit.Canvas, Shown.transform, bar), ViewerLook.MeterMiddle);
        }

        /// <summary>As it is when nothing makes it bigger or tilts it.</summary>
        private static Vector2 MiddleOf(ScreenCanvas canvas, Transform meter, RectTransform bar)
        {
            Vector3 inside = meter.InverseTransformPoint(bar.TransformPoint(bar.rect.center));
            return canvas.PointIn(meter.parent, meter.localPosition + inside);
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            ScreenTrack screen = whose.Meter;
            MeterState now = screen == null ? default : MeterState.At(screen, time, _style);
            if (!Switch(now.IsThere && now.Alpha > 0))
            {
                _ahead.Rest();
                return;
            }
            MakeRoom(_kit.Panels.IsTaken);
            _whole.alpha = now.Alpha;
            Shown.transform.localScale = Vector3.one * now.Scale;
            Shown.transform.localRotation = Quaternion.Euler(0, 0, now.Tilt);

            _fill.alpha = _levelGroup.alpha = now.LevelAlpha;
            float full = Mathf.Min(now.Power, 1);
            SetHeight(_level, full, full);
            SetHeight(_power.rectTransform, _power.rectTransform.anchorMin.y, full);
            _power.color = now.IsOver ? _overColour : _powerColour;
            _over.gameObject.SetActive(now.IsOver);
            if (now.IsOver)
                SetHeight(_over.rectTransform, 1, now.Power);
            if (now.Percent != _percent)
            {
                _percent = now.Percent;
                _label.text = now.Percent.ToString(CultureInfo.InvariantCulture);
            }

            LookAhead(time, whose, screen);
            if (_ahead.HasFlag)
                now.PutFlag(_ahead.FlagYaw, _ahead.FlagPower, _style);
            Color flag = _flag.color;
            flag.a = now.FlagAlpha;
            _flag.color = flag;
            SetHeight(_flag.rectTransform, now.FlagHeight, now.FlagHeight);
            Vector3 place = _flag.rectTransform.localPosition;
            place.x = now.FlagX;
            _flag.rectTransform.localPosition = place;

            _ground.Show(_ahead.Marks, time);
            _wind?.Show(time, _camera);
        }

        private static GroundAhead Ahead(ScreenKit kit)
        {
            GroundAhead ahead = null;
            if (GameAccess.Works(GameAccess.ShowGroundAhead))
                new GuardedStep(GameAccess.ShowGroundAhead, () => ahead = GroundGuess.Ahead(kit.Hole, kit.Cup, kit.Report?.Ground)).Run();
            if (ahead != null)
                return ahead;
            Notices.ShowMissing(GameAccess.ShowGroundAhead);
            return new GroundAhead(kit.Hole, kit.Cup, default, null);
        }

        /// <summary>The meter does without the grounds when they fail.</summary>
        private void LookAhead(int time, in WhoseScreen whose, ScreenTrack screen)
        {
            try
            {
                _ahead.Look(time, whose, screen);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Failed: {GameAccess.ShowGroundAhead} ({MessageTally.Causes(e)}).\n{e.StackTrace}");
                Notices.ShowMissing(GameAccess.ShowGroundAhead);
                _ahead.GiveUp();
            }
        }

        /// <summary>They are worked out with what is in the hole's scene, so this has to end before that goes.</summary>
        internal override void LetGo()
        {
            _ahead.GiveUp();
            base.LetGo();
        }

        internal static void SetHeight(RectTransform part, float from, float to)
        {
            part.anchorMin = new Vector2(part.anchorMin.x, from);
            part.anchorMax = new Vector2(part.anchorMax.x, to);
        }
    }

    /// <summary>The marks of the ground on the meter, in the colours and stripes of SwingPowerBarUi.SetTerrainLayersInternal.</summary>
    internal sealed class GroundMarks
    {
        /// <summary>Each goes this much further than it says, in units of the display.</summary>
        private const float Overlap = 4;
        /// <summary>The size of the stripes at the edge of the course and how fast they go.</summary>
        private const float StripeSize = 2.688f, StripeSpeed = 2;

        private readonly RectTransform _within;
        private readonly Image _model;
        private readonly float _brightness;
        private readonly List<Image> _sections = new List<Image>();

        internal GroundMarks(RectTransform within, Image model, float brightness)
        {
            _within = within;
            _model = model;
            _brightness = brightness;
        }

        /// <param name="marks">In the order the game draws them.</param>
        internal void Show(List<GroundMark> marks, int time)
        {
            int used = 0;
            float height = Mathf.Max(_within.rect.height, 1);
            foreach (GroundMark mark in marks)
            {
                if (!LooksOf(mark, out Color colour, out Texture texture, out Color over, out Vector2 offset, out float size, out bool moves))
                    continue;
                if (used == _sections.Count)
                    _sections.Add(UnityEngine.Object.Instantiate(_model, _model.transform.parent));
                Image section = _sections[used++];
                section.gameObject.SetActive(true);
                SwingMeter.SetHeight(section.rectTransform, Mathf.Clamp01(mark.Start - Overlap / height), Mathf.Clamp01(mark.End + Overlap / height));
                section.color = Color.Lerp(Color.black, colour, _brightness);
                var stripes = section.transform.GetChild(0).GetComponent<RawImage>();
                stripes.gameObject.SetActive(texture != null);
                if (texture == null)
                    continue;
                stripes.texture = texture;
                stripes.color = over;
                // The stripes go on from one mark to the next.
                stripes.rectTransform.position = _within.position;
                if (moves)
                    offset = new Vector2(-Mathf.Repeat(Eased.Seconds(time) * StripeSpeed, 1), 0);
                Vector2 area = stripes.rectTransform.sizeDelta;
                stripes.uvRect = new Rect(offset, new Vector2(size, size * (area.y / area.x * texture.width / texture.height)));
            }
            for (int i = used; i < _sections.Count; i++)
                _sections[i].gameObject.SetActive(false);
        }

        /// <summary>False for a ground that this version of the game doesn't have, which gets no mark.</summary>
        /// <param name="texture">Null for a mark without stripes.</param>
        /// <param name="moves">The stripes go sideways.</param>
        private static bool LooksOf(in GroundMark mark, out Color colour, out Texture texture, out Color over, out Vector2 offset, out float size, out bool moves)
        {
            colour = over = default;
            texture = null;
            offset = default;
            size = StripeSize;
            moves = false;
            TerrainSettings terrain = TerrainManager.Settings;
            Texture edge = GameManager.HazardSettings.SwingPowerBarOutOfBoundsHazardOVerlayTexture;
            if (mark.Layer >= 0)
            {
                if (!terrain.LayerSettings.TryGetValue((TerrainLayer)mark.Layer, out TerrainLayerSettings ground))
                    return false;
                colour = ground.SwingPowerBarColor;
                if (mark.IsOutside)
                {
                    texture = edge;
                    over = ground.SwingPowerBarOutOfBoundsOverlayColor;
                    moves = true;
                    return true;
                }
                OutOfBoundsHazardSettings lava = null;
                Color hot = default;
                if (mark.IsMaybeHazard)
                {
                    hot = terrain.OutOfBoundsHazardSettings.TryGetValue(OutOfBoundsHazard.Lava, out lava) ? lava.SwingPowerBarAlternatingHeightOverlayColor : Color.orange;
                    colour = Color.Lerp(colour, hot, .5f);
                }
                if (ground.SwingPowerBarOverlayTexture != null)
                {
                    texture = ground.SwingPowerBarOverlayTexture;
                    over = mark.IsMaybeHazard ? Color.Lerp(ground.SwingPowerBarOverlayTextureColor, hot, .5f) : ground.SwingPowerBarOverlayTextureColor;
                    offset = ground.SwingPowerBarOverlayTextureUvOffset;
                    size = ground.SwingPowerBarOverlayTextureUvScale;
                }
                else if (lava != null)
                {
                    texture = lava.SwingPowerBarOverlayTexture;
                    over = Color.Lerp(ground.SwingPowerBarColor, lava.SwingPowerBarAlternatingHeightOutOfBoundsOverlayColor, .5f);
                    moves = true;
                }
                return true;
            }
            if (mark.Hazard >= 0 && GameManager.HazardSettings.levelHazardsByType.TryGetValue((LevelHazardType)mark.Hazard, out LevelHazardSettings hazard))
            {
                if (!terrain.LayerSettings.TryGetValue(hazard.effectiveTerrainLayer, out TerrainLayerSettings under))
                    return false;
                colour = under.SwingPowerBarColor;
                over = hazard.swingPowerBarOverlayColor;
                moves = mark.IsOutside;
                texture = mark.IsOutside ? edge : hazard.swingPowerBarOverlayTexture;
                if (mark.IsOutside)
                    return true;
                offset = hazard.swingPowerBarOverlayTextureUvOffset;
                size = hazard.swingPowerBarOverlayTextureUvScale;
                return true;
            }
            if (mark.OutOfBounds < 0 || !terrain.OutOfBoundsHazardSettings.TryGetValue((OutOfBoundsHazard)mark.OutOfBounds, out OutOfBoundsHazardSettings bounds))
                return false;
            colour = bounds.SwingPowerBarColor;
            over = bounds.SwingPowerBarOutOfBoundsOverlayColor;
            texture = edge;
            moves = true;
            return true;
        }
    }
}
