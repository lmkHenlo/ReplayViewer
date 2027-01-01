namespace ReplayViewer
{
    /// <summary>What a press of the key that leads back is for.</summary>
    internal enum BackStep { None, Menu, CleanView, Options, Panels, Replay }

    /// <summary>
    /// What of the viewer is on the screen: the panels can be put away, and the clean recording view takes everything off the
    /// picture. It goes on from hole to hole and is gone with the replay.
    /// </summary>
    internal sealed class WhatShows
    {
        private readonly BackSteps _steps = new BackSteps();

        /// <summary>The player has put the panels away. In the clean view this is what comes back after it.</summary>
        internal bool IsHidden { get; private set; }

        /// <summary>Only the match is seen: no panels, no display, no lines of the mod's and no pointer.</summary>
        internal bool IsClean { get; private set; }

        /// <summary>The panels are there.</summary>
        internal bool HasPanels => !IsHidden && !IsClean;

        private bool _hasOptions;

        /// <summary>
        /// The options window is open. It can be without the panels, and stays open from hole to hole. The clean view takes it off
        /// the picture as well, and it is there again after that.
        /// </summary>
        internal bool HasOptions => _hasOptions && !IsClean;

        /// <summary>The mouse is a pointer, for what is there to be clicked. Without that it turns the camera.</summary>
        internal bool HasPointer => HasPanels || HasOptions;

        /// <summary>The time can stand by itself, as the bar that has it is hidden.</summary>
        internal bool HasTimeAlone => IsHidden && !IsClean;

        /// <summary>The player has put the list of events away, until the replay closes.</summary>
        internal bool IsListHidden { get; private set; }

        /// <summary>A replay opens.</summary>
        internal void Begin(bool withList) => IsListHidden = !withList;

        /// <param name="feature">A part of the display, by its feature's name.</param>
        /// <param name="hasPanels">The panels are really on the screen. They can have failed.</param>
        internal bool Has(string feature, bool hasPanels)
        {
            switch (feature)
            {
                // Flashes and the smoke's tint are a part of the picture.
                case GameAccess.ShowScreenEffects:
                case GameAccess.ShowSparkles:
                    return true;
                // The cards say the strokes, and the time line is in the place of the slots.
                case GameAccess.ShowSlots:
                case GameAccess.ShowProgress:
                // The game has the wind on the bar toward the hole.
                case GameAccess.ShowWindSign:
                // The panels have a countdown of their own.
                case GameAccess.ShowCountdown:
                    return !IsClean && !hasPanels;
                default:
                    return !IsClean;
            }
        }

        /// <summary>The key for it was pressed. In the clean view it does nothing.</summary>
        internal void TogglePanels()
        {
            if (!IsClean)
                IsHidden = !IsHidden;
        }

        /// <summary>The key for the options or one of their buttons was pressed. In the clean view it does nothing.</summary>
        internal void ToggleOptions()
        {
            if (!IsClean)
                _hasOptions = !_hasOptions;
        }

        /// <summary>There is no window any more, so nothing may wait for it to be closed.</summary>
        internal void CloseOptions() => _hasOptions = false;

        /// <summary>The key for the list or the arrow at its edge was pressed. Without the panels there is no list to be seen.</summary>
        internal void ToggleList()
        {
            if (HasPanels)
                IsListHidden = !IsListHidden;
        }

        /// <summary>Its key or its button was pressed.</summary>
        /// <returns>False when the same press has done something already.</returns>
        internal bool ToggleClean(int frame)
        {
            if (!_steps.Take(frame))
                return false;
            IsClean = !IsClean;
            return true;
        }

        /// <summary>A window of the game's is open in this frame. It may close with the key that leads back, and that press is only for it.</summary>
        internal void Block(int frame) => _steps.Block(frame);

        /// <summary>The key that leads back was pressed: one step for each press.</summary>
        /// <param name="hasMenu">One of the panels' menus is open, or the options ask something.</param>
        /// <param name="hasKey">
        /// There is a key for the panels. Without one nothing else brings them back. Also when they couldn't be seen now anyway.
        /// </param>
        /// <param name="isSeen">False behind the loading screen, where nobody would see that the options close.</param>
        internal BackStep Back(bool hasMenu, bool hasKey, int frame, bool isSeen)
        {
            if (!_steps.Take(frame))
                return BackStep.None;
            if (IsClean)
            {
                IsClean = false;
                return BackStep.CleanView;
            }
            if (hasMenu)
                return BackStep.Menu;
            if (_hasOptions && isSeen)
            {
                _hasOptions = false;
                return BackStep.Options;
            }
            if (!IsHidden || hasKey)
                return BackStep.Replay;
            IsHidden = false;
            return BackStep.Panels;
        }

        /// <summary>The replay is over.</summary>
        internal void End() => IsClean = false;
    }
}
