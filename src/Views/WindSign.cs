using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The arrow and the number of the wind, which doesn't change during a hole. The game has them at the top left and once
    /// more beside the swing meter. This does for a copy what WindInfoUi does.
    /// </summary>
    internal sealed class WindSign
    {
        /// <summary>The player can change these while a replay is open. It takes so many frames until that is seen.</summary>
        private const int FramesPerLook = 30;

        private readonly WindInfoUiSettings _style;
        private readonly TextMeshProUGUI _label;
        private readonly RectTransform _arrow, _outline, _within;
        private readonly RawImage _stripes;
        private readonly int _speed;
        private readonly Vector3 _direction;
        private int _untilLook;

        /// <param name="copy">Still has its script. It is on the display before anything is shown.</param>
        internal WindSign(WindInfoUi copy, HoleInfo hole)
        {
            _style = ScreenCanvas.Part<WindInfoUiSettings>(copy, "settings");
            _label = ScreenCanvas.Part<TextMeshProUGUI>(copy, "windSpeedLabel");
            _stripes = ScreenCanvas.Part<RawImage>(copy, "arrowStripes");
            _within = ScreenCanvas.Part<RectTransform>(copy, "parent");
            var arrow = ScreenCanvas.Part<Image>(copy, "arrow");
            var outline = ScreenCanvas.Part<Image>(copy, "arrowOutline");
            _arrow = arrow.rectTransform;
            _outline = outline.rectTransform;
            // As the hole's own wind has it.
            _speed = Mathf.Clamp(hole.WindSpeed, 0, 999);
            _direction = Quaternion.Euler(0, hole.WindAngle, 0) * Vector3.forward;

            ScreenCanvas.Part<GameObject>(copy, "windDirectionObject").SetActive(_speed > 0);
            ScreenCanvas.Part<GameObject>(copy, "windSpeedObject").SetActive(_speed > 0);
            // Those are for no wind, and then nothing shows at all.
            ScreenCanvas.Part<Image>(copy, "backgroundStripes").gameObject.SetActive(false);
            arrow.gameObject.SetActive(true);
            outline.gameObject.SetActive(true);
            bool isLow = _speed <= _style.lowWindThreshold, isMedium = _speed <= _style.mediumWindThreshold;
            arrow.color = isLow ? _style.arrowColorA : isMedium ? _style.arrowColorB : _style.arrowColorC;
            _stripes.color = isLow ? _style.arrowStripeColorA : isMedium ? _style.arrowStripeColorB : _style.arrowStripeColorC;
            outline.color = isLow ? _style.arrowOutlineColorA : isMedium ? _style.arrowOutlineColorB : _style.arrowOutlineColorC;
            CourseData course = GameHoles.Find(hole.Guid)?.ParentCourse;
            if (course != null)
                ScreenCanvas.Part<Image>(copy, "background").color = course.WindBackroundColor;
        }

        internal void Show(int time, Camera camera)
        {
            if (_speed == 0)
                return;
            if (_untilLook-- <= 0)
            {
                _untilLook = FramesPerLook;
                Write();
            }
            Vector3 ahead = camera.transform.forward;
            ahead.y = 0;
            _arrow.localRotation = _outline.localRotation = Quaternion.Euler(0, 0, -Vector3.SignedAngle(ahead, _direction, Vector3.up));
            Rect stripes = _stripes.uvRect;
            // The picture repeats, so whole rounds don't show.
            stripes.y = -Mathf.Repeat(Eased.Seconds(time) * _speed * _style.arrowWindScrollSpeedScale, 1);
            _stripes.uvRect = stripes;
        }

        /// <summary>As WindInfoUi.UpdateWindSpeedText has it: the unit is small, before the number or after it.</summary>
        private void Write()
        {
            string unit = GameSettings.All.General.GetLocalizedSpeedUnitName();
            int speed = GameSettings.All.General.GetSpeedInCurrentUnits(_speed);
            string[] around = unit.Split("{0}");
            string text = around.Length != 2 ? string.Format(unit, speed)
                : string.IsNullOrWhiteSpace(around[1]) ? $"<size=30>{around[0]}</size>{speed}" : $"{speed}<size=30>{around[1]}</size>";
            if (_label.text == text)
                return;
            _label.text = text;
            if (_within != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(_within);
        }
    }

    /// <summary>The wind at the top left, which is the same for everyone, so it shows in every view. It is only shown when the setting says so.</summary>
    internal sealed class WindDisplay : CopiedPart
    {
        private readonly ScreenKit _kit;
        private readonly MovedCorner _place;
        private readonly Camera _camera;
        private readonly WindSign _sign;

        internal WindDisplay(ScreenKit kit)
        {
            _kit = kit;
            _camera = kit.Camera;
            HoleProgressBarUi original = ScreenCanvas.Find<HoleProgressBarUi>(), copy = kit.Canvas.Copy(original);
            Shown = copy.gameObject;
            var wind = copy.GetComponentInChildren<WindInfoUi>(true);
            _sign = new WindSign(wind, kit.Hole.Info);
            // It is a part of the bar toward the hole, which isn't shown here. The number of strokes beside it keeps its place.
            Transform sign = wind.transform, beside = sign.parent, bar = beside.parent;
            if (bar.TryGetComponent(out Image frame))
                frame.enabled = false;
            foreach (Transform part in bar)
                if (part != beside)
                    part.gameObject.SetActive(false);
            ScreenCanvas.Part<TextMeshProUGUI>(copy, "strokesLabel").alpha = 0;
            kit.Canvas.Show(Shown, original.transform.parent, original.transform.GetSiblingIndex());
            _place = new MovedCorner(kit.Canvas, Shown.transform, sign);
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            if (!Switch(Settings.ShowWind.Value))
                return;
            _place.Step(_kit.HasPanels);
            _sign.Show(time, _camera);
        }
    }

    /// <summary>
    /// The top left of the display, which the players' names would cover: the bar toward the hole, and under it the wind with the
    /// strokes beside it. The bar and the wind are two copies of the same part of the display, and both go the same way.
    /// </summary>
    internal sealed class MovedCorner
    {
        private readonly MovedPart _bar, _row;

        /// <param name="whole">The copy.</param>
        /// <param name="wind">The wind sign in it, which stands in a row with the strokes, and that in the bar.</param>
        internal MovedCorner(ScreenCanvas canvas, Transform whole, Transform wind)
        {
            Transform row = wind.parent;
            var bar = (RectTransform)row.parent;
            var sign = (RectTransform)wind;
            _bar = new MovedPart(canvas, whole, () => canvas.PointOf(bar, Vector2.zero), ViewerLook.ProgressBar);
            _row = new MovedPart(canvas, row, () => canvas.PointOf(sign, Vector2.zero), ViewerLook.WindRow);
        }

        internal void Step(bool away)
        {
            _bar.Step(away);
            // It goes along with the bar, and then the rest of the way.
            _row.Step(away);
        }
    }
}
