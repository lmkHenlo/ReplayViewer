using System.Collections.Generic;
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
        /// <summary>The viewer's panels are on the screen, so what they would cover is somewhere else.</summary>
        internal bool HasPanels;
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
        internal Transform HeadOf(int player)
        {
            Transform chest = ChestOf(player);
            return chest == null ? null : chest.Find(HeadFromChest);
        }

        /// <summary>
        /// Where something is on the screen, in pixels, and how far ahead of the camera. The game's own answer, which goes by the
        /// same camera and counts that the old television bends the picture.
        /// </summary>
        internal static Vector3 OnScreen(Vector3 place) => CameraModuleController.WorldToScreenPoint(place);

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
        /// <summary>What of it the viewer's panels would cover, from the outside in.</summary>
        private protected MovedPart[] Moved = { };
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
            foreach (MovedPart part in Moved)
                part.Step(hasPanels);
        }

        /// <summary>Texts that got longer have moved what is beside them, or the whole row, so all of it is put right before anybody sees it.</summary>
        internal override void Settle()
        {
            // The scene can be gone already when somebody else has the canvases laid out.
            if (Moved.Length > 0 && Shown != null && Shown.activeSelf)
                MakeRoom(_isAway);
        }

        internal override void LetGo()
        {
            if (Shown != null)
                Object.Destroy(Shown);
        }
    }
}
