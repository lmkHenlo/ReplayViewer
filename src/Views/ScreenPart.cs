using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What the parts of the screen share.</summary>
    internal sealed class ScreenKit
    {
        /// <summary>The way along the bones of the game's player.</summary>
        private const string HeadFromChest = "Spine2/Chest/Neck/Head";

        internal readonly HoleTimeline Hole;
        internal readonly Viewer Viewer;
        internal readonly Camera Camera;
        /// <summary>Where the hole itself is.</summary>
        internal readonly Vector3 Cup;
        /// <summary>Gives the chest of a player's double, or null when they have none now.</summary>
        internal readonly System.Func<int, Transform> ChestOf;
        internal readonly PlayerPictures Pictures;
        /// <summary>The displays of everyone else.</summary>
        internal readonly RebuiltScreens Others;
        /// <summary>Null when reports are off.</summary>
        internal WatchReport Report;
        /// <summary>What the viewer's panels take up of the screen, for whatever they would cover.</summary>
        internal PanelRoom Panels = new PanelRoom();
        private ScreenCanvas _canvas;
        /// <summary>What was made since the last <see cref="Begin"/>. It isn't known yet to the part that it is for.</summary>
        private readonly List<GameObject> _made = new List<GameObject>();

        internal ScreenKit(HoleTimeline hole, Camera camera, Vector3 cup, System.Func<int, Transform> chestOf)
        {
            Hole = hole;
            Pictures = new PlayerPictures(hole);
            Viewer = new Viewer(hole);
            Others = new RebuiltScreens(hole, ReadRules());
            Camera = camera;
            Cup = cup;
            ChestOf = chestOf;
        }

        private static ChargeRules? ReadRules()
        {
            ChargeRules? rules = null;
            if (GameAccess.Works(GameAccess.ShowCharges))
                new GuardedStep(GameAccess.ShowCharges, () => rules = GameRules.Charges()).Run();
            if (rules == null)
                Notices.ShowMissing(GameAccess.ShowCharges);
            return rules;
        }

        /// <summary>Made for the first part that needs it.</summary>
        internal ScreenCanvas Canvas => _canvas ??= new ScreenCanvas(_made);

        /// <summary>A part is about to be made or shown.</summary>
        internal void Begin() => _made.Clear();

        /// <summary>That has failed: takes away what it had put on the display by then.</summary>
        internal void Undo()
        {
            foreach (GameObject one in _made)
                if (one != null)
                    Object.Destroy(one);
            _made.Clear();
        }

        /// <summary>The head of a player's double, or null like the chest.</summary>
        internal Transform HeadOf(int player) => HeadOn(ChestOf(player));

        /// <param name="chest">What <see cref="ChestOf"/> gives.</param>
        internal static Transform HeadOn(Transform chest) => chest == null ? null : chest.Find(HeadFromChest);

        /// <summary>
        /// Where something is on the screen, in pixels, and how far ahead of the camera. The game's own answer, which goes by the
        /// same camera and counts that the old television bends the picture.
        /// </summary>
        internal static Vector3 OnScreen(Vector3 place) => CameraModuleController.WorldToScreenPoint(place);

        /// <summary>
        /// Where the letters of a text are, from the middle of the part that it is on and in that part's units. To be asked once,
        /// when it has been written.
        /// </summary>
        internal static Rect Around(TextMeshProUGUI text, Transform part)
        {
            Rect place = text.rectTransform.rect;
            Vector2 size = text.GetPreferredValues();
            // It is cut where its place ends, unless it may go on beyond.
            if (text.overflowMode != TextOverflowModes.Overflow)
                size = Vector2.Min(size, place.size);
            float x = text.horizontalAlignment == HorizontalAlignmentOptions.Left ? place.xMin : text.horizontalAlignment == HorizontalAlignmentOptions.Right ? place.xMax - size.x : place.center.x - size.x / 2;
            float y = text.verticalAlignment == VerticalAlignmentOptions.Bottom ? place.yMin : text.verticalAlignment == VerticalAlignmentOptions.Top ? place.yMax - size.y : place.center.y - size.y / 2;
            Transform its = text.transform;
            Vector3 from = part.InverseTransformPoint(its.TransformPoint(new Vector3(x, y, 0))), to = part.InverseTransformPoint(its.TransformPoint(new Vector3(x + size.x, y + size.y, 0)));
            return Rect.MinMaxRect(from.x, from.y, to.x, to.y);
        }

        /// <summary>Whether such a text would be behind the viewer's panels, where its letters would be among theirs.</summary>
        /// <param name="at">Where the part is on the screen, in pixels.</param>
        /// <param name="around">What <see cref="Around"/> says.</param>
        /// <param name="scale">How big the part is.</param>
        internal bool IsBehindPanels(Vector3 at, Rect around, float scale)
        {
            if (!Panels.CanCover)
                return false;
            scale *= Canvas.Scale;
            return Panels.Covers(new Place(at.x + around.xMin * scale, Screen.height - at.y - around.yMax * scale, around.width * scale, around.height * scale));
        }

        internal void LetGo()
        {
            _canvas?.LetGo();
            Pictures.LetGo();
        }
    }

    /// <summary>One thing on a player's screen. It is given the time and shows what there was then, and keeps nothing.</summary>
    internal abstract class ScreenPart
    {
        /// <summary>To be called every frame, once the camera and everyone on the hole are where they belong.</summary>
        /// <param name="whose">Whose display it is now, which says what there is of it.</param>
        internal abstract void Show(int time, in WhoseScreen whose);

        /// <summary>The engine has laid out what was shown, and draws it next.</summary>
        internal virtual void Settle() { }

        /// <summary>Takes it off the screen and gives back what it took. It can come after a failure.</summary>
        internal abstract void LetGo();
    }

    /// <summary>One that is made of copies of the game's own display.</summary>
    internal abstract class CopiedPart : ScreenPart
    {
        /// <summary>The copy, once it is on the display.</summary>
        private protected GameObject Shown;
        /// <summary>What of it the viewer's panels would cover. Null when nothing has to move for them.</summary>
        private protected MovedPart Moved;
        private bool _isAway;

        /// <summary>Switches the whole of it on or off, and says which.</summary>
        private protected bool Switch(bool on)
        {
            if (Shown.activeSelf != on)
                Shown.SetActive(on);
            return on;
        }

        /// <summary>To be called every frame while it is on.</summary>
        /// <param name="hasPanels">The panels are on the screen, so it has to be somewhere else.</param>
        private protected void MakeRoom(bool hasPanels)
        {
            _isAway = hasPanels;
            Moved.Step(hasPanels);
        }

        /// <summary>A text that got longer may have moved what is beside it, so it is put right before anybody sees it.</summary>
        internal override void Settle()
        {
            // The scene can be gone already when somebody else has the canvases laid out.
            if (Moved != null && Shown != null && Shown.activeSelf)
                MakeRoom(_isAway);
        }

        internal override void LetGo()
        {
            if (Shown != null)
                Object.Destroy(Shown);
        }
    }
}
