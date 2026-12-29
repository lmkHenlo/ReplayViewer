using UnityEngine;
using UnityEngine.InputSystem;

namespace ReplayViewer
{
    /// <summary>Whether the mouse is a pointer or turns the camera. However a replay ends, the menu has to have its pointer back.</summary>
    internal sealed class PointerLock
    {
        /// <summary>
        /// Degrees for each step of the mouse, as in a match: the game counts a thousandth of a step, takes 0.6 of that, and its
        /// camera turns by 200 degrees for each.
        /// </summary>
        private const float DegreesPerStep = .001f * .6f * 200;
        /// <summary>The pointer is put in the middle when it is locked, and what it moved while the window had no focus comes all at once.</summary>
        private const int FramesToSettle = 3;

        private int _settling;
        private bool _hadFocus = true;

        /// <summary>It has been what it is for a moment, in a window that has the focus. A click before that was for something else.</summary>
        internal bool IsSettled => _settling == 0;

        /// <summary>The mouse turns the camera, and there is no pointer.</summary>
        internal bool IsOn { get; private set; }

        internal void Set(bool on)
        {
            if (on == IsOn)
                return;
            IsOn = on;
            _settling = FramesToSettle;
            Apply();
        }

        /// <summary>To be called every frame. How far the mouse has turned the camera, in degrees to the right and down.</summary>
        internal Vector2 Turned()
        {
            bool focus = Application.isFocused;
            if (focus && !_hadFocus && IsOn)
                Apply();
            _hadFocus = focus;
            if (!focus)
                _settling = FramesToSettle;
            else if (_settling > 0)
                _settling--;
            if (!IsOn || !IsSettled || Mouse.current == null)
                return Vector2.zero;
            Vector2 moved = Mouse.current.delta.ReadValue();
            if (GameAccess.Works(GameAccess.MouseFeel))
                moved = AsInAMatch(moved);
            // The mouse counts up, the camera down.
            return new Vector2(moved.x, -moved.y) * (DegreesPerStep * Settings.LookSensitivity.Value);
        }

        /// <summary>The same for a frame with nothing to turn. What the mouse does then, and for a moment after it, is for nothing.</summary>
        internal void Idle()
        {
            Turned();
            _settling = FramesToSettle;
        }

        /// <summary>With the player's own settings of the game.</summary>
        private static Vector2 AsInAMatch(Vector2 moved) => GameSettings.All.Controls.Mouse.ScaleInput(moved, false);

        private void Apply()
        {
            if (GameAccess.Works(GameAccess.Pointer))
                TellTheGame(IsOn);
            else
            {
                Cursor.lockState = IsOn ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !IsOn;
            }
        }

        /// <summary>The game sets the pointer itself whenever its windows open and close, so it has to know.</summary>
        private static void TellTheGame(bool on) => InputManager.SetCursorForceLocked(on);
    }
}
