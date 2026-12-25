using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The bar toward the hole at the top left, with a dot for each player in place of their picture, and your strokes. It is
    /// only shown when the setting says so.
    /// </summary>
    internal sealed class ProgressBar : CopiedPart
    {
        /// <summary>The game never has more on it than a large lobby.</summary>
        private const int MostPlayers = 64;

        private sealed class Dot
        {
            internal EntityTrack Player;
            internal RectTransform Place;
            internal Image Border;
            internal float Progress;
            internal bool IsMe, Watches;
        }

        private readonly HoleTimeline _hole;
        private readonly Viewer _viewer;
        private readonly Vector3 _cup;
        private readonly float _longest, _fadeIn;
        private readonly TextMeshProUGUI _strokes;
        private readonly bool _hasTeams;
        private readonly List<Dot> _dots = new List<Dot>();
        private readonly System.Comparison<Dot> _order = Compare;
        private int _shownStrokes = -1;

        internal ProgressBar(ScreenKit kit)
        {
            _hole = kit.Hole;
            _viewer = kit.Viewer;
            _cup = kit.Cup;
            _hasTeams = _hole.Info.Mode == HoleInfo.Teams;
            _longest = LongestWay(_cup);
            HoleProgressBarUi original = ScreenCanvas.Find<HoleProgressBarUi>(), copy = kit.Canvas.Copy(original);
            Shown = copy.gameObject;
            _strokes = ScreenCanvas.Part<TextMeshProUGUI>(copy, "strokesLabel");
            _fadeIn = ScreenCanvas.Part<float>(copy, "strokesFadeInDuration");
            var within = ScreenCanvas.Part<RectTransform>(copy, "playerEntryParent");
            var model = ScreenCanvas.Part<HoleProgressBarPlayerEntryUi>(original, "playerEntryPrefab");
            // The strokes stand beside the wind. That shows in every view, so it is a copy of its own, and only its room is needed.
            var wind = copy.GetComponentInChildren<WindInfoUi>(true);
            if (wind != null)
            {
                new WindSign(wind, _hole.Info).Show(0, kit.Camera);
                Hide(wind.gameObject);
            }
            kit.Canvas.Show(Shown, original.transform.parent, original.transform.GetSiblingIndex());

            for (int i = 0; i < _hole.Info.Players.Count && _dots.Count < MostPlayers; i++)
            {
                PlayerRecord player = _hole.Info.Players[i];
                EntityTrack track = _hole.Entity(player.Id);
                if (track != null && track.Kind == EntityKind.Player)
                    _dots.Add(Make(kit.Canvas, model, within, track, player, PlayerColours.Of(i)));
            }
            Shown.SetActive(false);
        }

        private static void Hide(GameObject part)
        {
            if (!part.TryGetComponent(out CanvasGroup group))
                group = part.AddComponent<CanvasGroup>();
            // Its own script would show it again.
            foreach (UiVisibilityController hides in part.GetComponents<UiVisibilityController>())
                Object.DestroyImmediate(hides);
            group.alpha = 0;
        }

        private static Dot Make(ScreenCanvas canvas, HoleProgressBarPlayerEntryUi model, RectTransform within, EntityTrack player, PlayerRecord record, Color colour)
        {
            HoleProgressBarPlayerEntryUi copy = canvas.Copy(model);
            var made = new Dot { Player = player, IsMe = record.Me, Watches = record.Spectator, Place = (RectTransform)copy.transform, Border = ScreenCanvas.Part<Image>(copy, "teamBorder") };
            // A picture that is all of one colour. What it is in makes it round.
            var picture = ScreenCanvas.Part<Image>(copy, "playerIcon");
            picture.sprite = null;
            picture.color = colour;
            ScreenCanvas.Part<GameObject>(copy, "speakingIcon").SetActive(false);
            float size = record.Me ? ScreenCanvas.Part<float>(copy, "localPlayerScale") : 1;
            canvas.Show(copy.gameObject, within);
            made.Place.anchoredPosition = Vector2.zero;
            made.Place.localScale = Vector3.one * size;
            return made;
        }

        /// <summary>
        /// How far the tee is from the hole. The game works it out from the tees that are in use, which it may not know without
        /// a match. Then the nearest one counts, as it does there.
        /// </summary>
        private static float LongestWay(Vector3 cup)
        {
            if (GolfHoleManager.HasMaxReferenceDistance)
                return GolfHoleManager.MaxReferenceDistance;
            float nearest = float.PositiveInfinity;
            foreach (GolfTeeingPlatform tee in Object.FindObjectsByType<GolfTeeingPlatform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                nearest = Mathf.Min(nearest, Vector3.Distance(cup, tee.transform.position));
            return float.IsInfinity(nearest) ? 0 : nearest;
        }

        internal override void Show(int time, bool own)
        {
            if (!Switch(own && Settings.ShowProgressBar.Value))
                return;
            foreach (Dot dot in _dots)
            {
                Vector3 place = default;
                bool isOn = HoleProgress.IsOn(dot.Player, dot.Watches, time) && _hole.PlaceOf(dot.Player, time, out place, out _);
                dot.Place.gameObject.SetActive(isOn);
                if (!isOn)
                    continue;
                dot.Progress = HoleProgress.Place(place, _cup, _longest);
                dot.Place.anchorMin = new Vector2(dot.Progress, dot.Place.anchorMin.y);
                dot.Place.anchorMax = new Vector2(dot.Progress, dot.Place.anchorMax.y);
                ShowTeam(dot.Border, _hasTeams ? ScreenTints.TeamOf(dot.Player.Step(StepKind.Team, 0)?.At(time) ?? 0) : 0);
            }
            // Those further ahead are drawn over the others, and you over everyone.
            _dots.Sort(_order);
            for (int i = 0; i < _dots.Count; i++)
                _dots[i].Place.SetSiblingIndex(i);
            ShowStrokes(time);
        }

        private static int Compare(Dot a, Dot b) => a.IsMe != b.IsMe ? (a.IsMe ? 1 : -1) : a.Progress != b.Progress ? a.Progress.CompareTo(b.Progress) : a.Player.Id.CompareTo(b.Player.Id);

        private static void ShowTeam(Image border, int team)
        {
            border.enabled = team != 0;
            if (team != 0 && GameManager.TeamSettings.TryGetTeamData((Team)team, out TeamData look))
                border.color = look.HoleProgressBarPlayerTeamColor;
        }

        /// <summary>They come up with the first stroke and stay.</summary>
        private void ShowStrokes(int time)
        {
            StepTrack strokes = _viewer.PlayerAt(time)?.Step(StepKind.Strokes, 0);
            int now = Mathf.Clamp(strokes?.At(time) ?? 0, 0, 999);
            _strokes.alpha = 0;
            if (now == 0)
                return;
            int first = strokes.Find(time);
            while (first > 0 && strokes.Values[first - 1].Value > 0 && time - strokes.Times[first] < Ticks.PerSecond)
                first--;
            _strokes.alpha = first == 0 ? 1 : new Ease(_fadeIn, EaseKind.Out).After(time - strokes.Times[first]);
            if (now == _shownStrokes)
                return;
            _shownStrokes = now;
            _strokes.text = string.Format(Localization.UI.HOLE_INFO_Strokes, $"<size=42>{now}</size>");
        }
    }
}
