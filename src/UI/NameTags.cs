using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Everyone's name over their head, but not that of the player whose own view it is. This does for copies what the game's
    /// NameTagUi does, by the time alone. What the game knows and a replay doesn't is left out: names don't fade behind walls
    /// or for somebody who lies on the ground, and opponents have no sign beside theirs.
    /// </summary>
    internal sealed class NameTags : ScreenPart
    {
        /// <summary>Several times the largest lobby. A file can hold more.</summary>
        private const int Most = 200;

        private sealed class Tag
        {
            internal PlayerRecord Record;
            internal EntityTrack Player;
            internal GameObject Object;
            internal Transform Place;
            internal CanvasGroup Group;
            internal TextMeshProUGUI Label;
            /// <summary>Where its letters are, from its middle.</summary>
            internal Rect Around;
            /// <summary>Whose colour it has now, by the game's number. -1 for none yet.</summary>
            internal int Team = -1;
        }

        private readonly ScreenKit _kit;
        private readonly NameStyle _style;
        private readonly List<Tag> _all = new List<Tag>();

        internal NameTags(ScreenKit kit)
        {
            _kit = kit;
            NameTagManager original = ScreenCanvas.Find<NameTagManager>();
            var model = ScreenCanvas.Part<NameTagUi>(original, "nameTagPrefab");
            var settings = ScreenCanvas.Part<NameTagUiSettings>(original, "playerNameTagSettings");
            _style = new NameStyle
            {
                FadeStart = settings.FadeStartDistance, FadeEnd = settings.FadeEndDistance, MinScale = settings.MinScale, MinSizeDistance = settings.MinTextSizeDistance, MaxSizeDistance = settings.MaxTextSizeDistance,
                Local = GameManager.UiSettings.PlayerNameTagLocalOffset, World = GameManager.UiSettings.PlayerNameTagWorldOffset,
            };
            // Behind the loading screen, so that nobody who comes into view has to wait for theirs.
            foreach (PlayerRecord player in kit.Hole.Info.Players)
                if (_all.Count < Most && kit.Hole.Entity(player.Id) is EntityTrack track && track.Kind == EntityKind.Player && track.HasPlace)
                    _all.Add(Make(model, original.transform, settings.MaxTextSize, player, track));
        }

        private Tag Make(NameTagUi model, Transform within, float size, PlayerRecord player, EntityTrack track)
        {
            NameTagUi copy = _kit.Canvas.Copy(model);
            var made = new Tag { Record = player, Player = track, Object = copy.gameObject, Place = copy.transform, Label = ScreenCanvas.Part<TextMeshProUGUI>(copy, "tag") };
            if (!made.Object.TryGetComponent(out made.Group))
                made.Group = made.Object.AddComponent<CanvasGroup>();
            // Should they have a canvas of their own in the game, or no place on this one, they are behind all else on ours.
            if (_kit.Canvas.Has(within))
                _kit.Canvas.Show(made.Object, within);
            else
                _kit.Canvas.Show(made.Object, _kit.Canvas.Original, int.MinValue);
            made.Label.fontSize = size;
            // The name comes from a file, so nothing in it is formatting. One that is too long is cut as the game does it.
            made.Label.richText = false;
            made.Label.parseCtrlCharacters = false;
            made.Label.textWrappingMode = TextWrappingModes.Normal;
            made.Label.overflowMode = TextOverflowModes.Ellipsis;
            made.Label.text = player.Name ?? "";
            made.Around = ScreenKit.Around(made.Label, made.Place);
            made.Object.SetActive(false);
            return made;
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            bool isOn = whose.IsOn && Settings.ShowNames.Value;
            foreach (Tag tag in _all)
            {
                Vector3 place = default;
                bool isThere = isOn && HeadNames.Shows(tag.Player, whose.Own, time) && StandsAt(tag, time, out place);
                if (tag.Object.activeSelf != isThere)
                    tag.Object.SetActive(isThere);
                // Its text is made anew each time it is switched on, so one that is only out of sight is just clear.
                if (isThere && !Put(tag, place, time))
                    tag.Group.alpha = 0;
            }
        }

        private bool StandsAt(Tag tag, int time, out Vector3 place)
        {
            Transform head = HeadNames.Rides(tag.Player, time) ? _kit.HeadOf(tag.Player.Id) : null;
            return HeadNames.StandsAt(_kit.Hole, tag.Player, time, head == null ? (Vector3?)null : head.position, _style, out place);
        }

        /// <returns>False when it is behind the camera or the panels, or too far away.</returns>
        private bool Put(Tag tag, Vector3 place, int time)
        {
            NameState now = NameState.At(_style, Vector3.Distance(place, _kit.Camera.transform.position));
            if (now.Alpha <= 0)
                return false;
            Vector3 at = ScreenKit.OnScreen(place);
            // Behind the camera it would be mirrored.
            if (at.z < 0 || _kit.IsBehindPanels(at, tag.Around, now.Scale))
                return false;
            Colour(tag, time);
            tag.Group.alpha = now.Alpha;
            tag.Place.localScale = now.Scale * Vector3.one;
            tag.Place.position = at;
            return true;
        }

        private void Colour(Tag tag, int time)
        {
            int team = HeadNames.TeamOf(_kit.Hole, tag.Record, tag.Player, time);
            if (team == tag.Team)
                return;
            tag.Team = team;
            tag.Label.color = team != 0 && GameManager.TeamSettings.TryGetTeamData((Team)team, out TeamData look) ? look.NameColor : Color.white;
        }

        internal override void LetGo()
        {
            foreach (Tag tag in _all)
                if (tag.Object != null)
                    Object.Destroy(tag.Object);
            _all.Clear();
        }
    }
}
