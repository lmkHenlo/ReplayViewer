using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The markers over the flag and over the ball of the player who is followed, with how far away they are. They are only
    /// shown when the setting says so.
    /// </summary>
    internal sealed class DistanceMarkers : ScreenPart
    {
        private sealed class Marker
        {
            internal GameObject Object;
            internal RectTransform Place, Icon, ArrowPivot, Arrow;
            internal GameObject ArrowDown;
            internal CanvasGroup Group;
            internal TextMeshProUGUI Label;
            internal MarkerStyle Style;
            internal Vector3 Offset, TurnedOffset;
            internal float Pivot, ArrowDistance;
            internal int Distance = -1;
            internal string Unit;
        }

        /// <summary>How often the unit is looked up, as its name is a translated one. Somebody can change it in the game's settings.</summary>
        private const int FramesPerLook = 30;

        private readonly ScreenKit _kit;
        private string _unit;
        private int _untilLook;
        private readonly Marker _flag, _ball;
        private readonly List<EntityTrack> _balls = new List<EntityTrack>();

        internal DistanceMarkers(ScreenKit kit)
        {
            _kit = kit;
            foreach (EntityTrack thing in kit.Hole.Entities)
                if (thing.Kind == EntityKind.Ball)
                    _balls.Add(thing);
            WorldspaceIconManager original = ScreenCanvas.Find<WorldspaceIconManager>();
            var model = ScreenCanvas.Part<WorldspaceIconUi>(original, "worldspaceIconPrefab");
            _flag = Make(model, original.transform, ScreenCanvas.Part<Sprite>(original, "holeIcon"), ScreenCanvas.Part<WorldspaceIconUiSettings>(original, "holeIconSettings"));
            _ball = Make(model, original.transform, ScreenCanvas.Part<Sprite>(original, "ballIcon"), ScreenCanvas.Part<WorldspaceIconUiSettings>(original, "ballIconSettings"));
        }

        private Marker Make(WorldspaceIconUi model, Transform within, Sprite picture, WorldspaceIconUiSettings style)
        {
            WorldspaceIconUi copy = _kit.Canvas.Copy(model);
            var icon = ScreenCanvas.Part<Image>(copy, "icon");
            var sideways = ScreenCanvas.Part<Image>(copy, "offscreenArrow");
            var down = ScreenCanvas.Part<Image>(copy, "onscreenArrow");
            var made = new Marker
            {
                Object = copy.gameObject,
                Place = (RectTransform)copy.transform,
                Icon = icon.rectTransform,
                ArrowPivot = ScreenCanvas.Part<RectTransform>(copy, "offscreenArrowPivot"),
                Arrow = sideways.rectTransform,
                ArrowDown = down.gameObject,
                Group = ScreenCanvas.Part<CanvasGroup>(copy, "canvasGroup"),
                Label = ScreenCanvas.Part<TextMeshProUGUI>(copy, "distanceLabel"),
                Offset = style.WorldOffset,
                TurnedOffset = style.LocalOffset,
                Pivot = style.OnscreenIconYPivot,
                ArrowDistance = style.OffscreenArrowDistance,
                Style = new MarkerStyle
                {
                    IsHiddenOnscreen = style.InvisibleOnscreen,
                    FadeStart = style.FadeStartDistance, FadeEnd = style.FadeEndDistance,
                    MinSize = style.MinSize, MaxSize = style.MaxSize, MinSizeDistance = style.MinSizeDistance, MaxSizeDistance = style.MaxSizeDistance,
                    MinIconY = style.OnscreenMinIconLocalYPosition, MaxIconY = style.OnscreenMaxIconLocalYPosition,
                    OffscreenSize = style.OffscreenSize, EdgeDistance = style.OffscreenDistanceFromScreenEdge,
                },
            };
            icon.sprite = picture;
            made.Label.color = style.DistanceLabelColor;
            sideways.color = down.color = style.ArrowColor;
            _kit.Canvas.Show(made.Object, within);
            made.Object.SetActive(false);
            return made;
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            if (whose.IsOn && _untilLook-- <= 0)
            {
                _untilLook = FramesPerLook;
                string unit = GameSettings.All.General.GetLocalizedDistanceUnitName();
                if (unit != _unit)
                    _unit = unit;
            }
            Vector3 from = default;
            bool measures = whose.IsOn && whose.MeasuresFrom(time, _kit.Camera.transform.position, out from);
            Show(_flag, whose.IsOn, _kit.Cup, Quaternion.identity, measures, from);
            Vector3 place = default;
            Quaternion turn = default;
            EntityTrack ball = whose.IsOn && whose.HasBall ? BallOf(whose.Player, time) : null;
            Show(_ball, ball != null && _kit.Hole.PlaceOf(ball, time, out place, out turn), place, turn, measures, from);
        }

        /// <summary>
        /// The ball that has a marker. The game takes it away once its player is done and out of sight, and while something that
        /// was shot is on its way to it, which isn't recorded.
        /// </summary>
        private EntityTrack BallOf(EntityTrack player, int time)
        {
            if (HoleProgress.IsDone(player, time) && ((Look)(player.Step(StepKind.Look, 0)?.At(time) ?? 0) & Look.Visible) == 0)
                return null;
            foreach (EntityTrack ball in _balls)
                if (ball.Owner == player.Id && PlayerLook.OfBall(ball, time))
                    return ball;
            return null;
        }

        private void Show(Marker marker, bool isOn, Vector3 place, Quaternion turn, bool measures, Vector3 from)
        {
            if (marker.Object.activeSelf != isOn)
                marker.Object.SetActive(isOn);
            if (!isOn)
                return;
            place += marker.Offset + turn * marker.TurnedOffset;
            Transform camera = _kit.Camera.transform;
            MarkerState now = MarkerState.At(marker.Style, ScreenKit.OnScreen(place), camera.InverseTransformPoint(place), Vector3.Distance(place, camera.position),
                _kit.Camera.pixelWidth, _kit.Camera.pixelHeight, _kit.Canvas.Scale);
            marker.Group.alpha = now.Alpha;
            if (now.Alpha <= 0)
                return;
            marker.ArrowPivot.gameObject.SetActive(now.IsOffscreen);
            marker.ArrowDown.SetActive(!now.IsOffscreen);
            marker.Icon.pivot = new Vector2(.5f, now.IsOffscreen ? 0 : marker.Pivot);
            marker.Icon.sizeDelta = new Vector2(now.Size, now.Size);
            marker.Icon.anchoredPosition = new Vector2(marker.Icon.anchoredPosition.x, now.IconY);
            marker.Place.position = now.Place;
            if (now.IsOffscreen)
            {
                marker.ArrowPivot.localRotation = Quaternion.Euler(0, 0, now.Angle);
                marker.Arrow.localPosition = new Vector3(now.Size / 2 + marker.ArrowDistance, 0, 0);
            }
            marker.Label.gameObject.SetActive(measures);
            if (measures)
                Write(marker, Vector3.Distance(place, from));
        }

        private void Write(Marker marker, float metres)
        {
            int distance = GameSettings.All.General.GetDistanceInCurrentUnits(metres);
            if (distance == marker.Distance && ReferenceEquals(_unit, marker.Unit))
                return;
            marker.Distance = distance;
            marker.Unit = _unit;
            marker.Label.text = string.Format(_unit, distance);
        }

        internal override void LetGo()
        {
            foreach (Marker marker in new[] { _flag, _ball })
                if (marker != null && marker.Object != null)
                    Object.Destroy(marker.Object);
        }
    }
}
