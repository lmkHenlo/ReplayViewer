using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The bar toward the hole at the top left, with each player's picture, or a dot for one without, and the strokes of the
    /// player who is followed. It is only shown when the setting says so.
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

        private readonly ScreenKit _kit;
        /// <summary>Isn't seen, and null when there is none.</summary>
        private readonly WindSign _wind;
        private readonly HoleTimeline _hole;
        private readonly Vector3 _cup;
        private readonly float _longest, _fadeIn;
        private readonly TextMeshProUGUI _strokes;
        private readonly bool _hasTeams;
        private readonly List<Dot> _dots = new List<Dot>();
        private readonly System.Comparison<Dot> _order = Compare;
        private int _shownStrokes = -1;

        internal ProgressBar(ScreenKit kit)
        {
            _kit = kit;
            _hole = kit.Hole;
            _cup = kit.Cup;
            _hasTeams = _hole.Info.Mode == HoleInfo.Teams;
            _longest = LongestWay(_hole, _cup);
            HoleProgressBarUi original = ScreenCanvas.Find<HoleProgressBarUi>(), copy = kit.Canvas.Copy(original);
            Shown = copy.gameObject;
            _strokes = ScreenCanvas.Part<TextMeshProUGUI>(copy, "strokesLabel");
            _fadeIn = ScreenCanvas.Part<float>(copy, "strokesFadeInDuration");
            var within = ScreenCanvas.Part<RectTransform>(copy, "playerEntryParent");
            var model = ScreenCanvas.Part<HoleProgressBarPlayerEntryUi>(original, "playerEntryPrefab");
            // The strokes stand beside the wind. That shows in every view, so it is a copy of its own, and only its room is needed.
            var wind = copy.GetComponentInChildren<WindInfoUi>(true);
            // Its script goes when the copy is shown.
            Transform sign = wind == null ? null : wind.transform;
            if (wind != null)
            {
                _wind = new WindSign(wind, _hole.Info);
                Hide(wind.gameObject);
            }
            kit.Canvas.Show(Shown, original.transform.parent, original.transform.GetSiblingIndex());
            if (sign != null)
                Moved = WindDisplay.Corner(kit.Canvas, Shown.transform, sign);

            for (int i = 0; i < _hole.Info.Players.Count && _dots.Count < MostPlayers; i++)
            {
                PlayerRecord player = _hole.Info.Players[i];
                EntityTrack track = _hole.Entity(player.Id);
                if (track != null && track.Kind == EntityKind.Player)
                    _dots.Add(Make(kit, model, within, track, player, PlayerColours.Of(i)));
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

        private static Dot Make(ScreenKit kit, HoleProgressBarPlayerEntryUi model, RectTransform within, EntityTrack player, PlayerRecord record, Color colour)
        {
            HoleProgressBarPlayerEntryUi copy = kit.Canvas.Copy(model);
            var made = new Dot { Player = player, IsMe = record.Me, Watches = record.Spectator, Place = (RectTransform)copy.transform, Border = ScreenCanvas.Part<Image>(copy, "teamBorder") };
            // What it is in makes it round. Without a sprite it is all of one colour.
            var picture = ScreenCanvas.Part<Image>(copy, "playerIcon");
            picture.sprite = kit.Pictures.Of(player.Id);
            if (picture.sprite == null)
                picture.color = colour;
            ScreenCanvas.Part<GameObject>(copy, "speakingIcon").SetActive(false);
            float size = record.Me ? ScreenCanvas.Part<float>(copy, "localPlayerScale") : 1;
            kit.Canvas.Show(copy.gameObject, within);
            made.Place.anchoredPosition = Vector2.zero;
            made.Place.localScale = Vector3.one * size;
            return made;
        }

        /// <summary>
        /// The game works this out from the tees that a match switches on. Without one they are all in the scene, but off.
        /// </summary>
        private static float LongestWay(HoleTimeline hole, Vector3 cup)
        {
            var tees = new List<(float, int)>();
            foreach (GolfTeeingPlatform tee in Object.FindObjectsByType<GolfTeeingPlatform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                tees.Add((Vector3.Distance(cup, tee.transform.position), tee.MinPlayerCount));
            return HoleProgress.LongestWay(tees, hole, cup);
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            if (!Switch(whose.IsOn && Settings.ShowProgressBar.Value))
                return;
            // The unit can be changed while a replay is open, and then it takes up another room.
            _wind?.Show(time, _kit.Camera);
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
            ShowStrokes(whose.Player, time);
            MakeRoom(_kit.HasPanels);
        }

        private static int Compare(Dot a, Dot b) => a.IsMe != b.IsMe ? (a.IsMe ? 1 : -1) : a.Progress != b.Progress ? a.Progress.CompareTo(b.Progress) : a.Player.Id.CompareTo(b.Player.Id);

        private static void ShowTeam(Image border, int team)
        {
            border.enabled = team != 0;
            if (team != 0 && GameManager.TeamSettings.TryGetTeamData((Team)team, out TeamData look))
                border.color = look.HoleProgressBarPlayerTeamColor;
        }

        /// <summary>They come up with the first stroke and stay.</summary>
        private void ShowStrokes(EntityTrack player, int time)
        {
            StepTrack strokes = player?.Step(StepKind.Strokes, 0);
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
