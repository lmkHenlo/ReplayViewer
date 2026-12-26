using System;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The scripts that the game has on its own buttons, for ours: they play its sounds, and let its menus go from one to the
    /// next with a controller. Without them all works with the mouse, silently.
    /// </summary>
    internal static class GameParts
    {
        // Each fails only once, and then stays off.
        private static readonly GuardedStep _pads = new GuardedStep(GameAccess.ListPad, () => _pending()), _sounds = new GuardedStep(GameAccess.ListSounds, () => _pending());
        private static Action _pending;

        /// <summary>For a controller. Its object has to be off still, as the script reads what it is on when it wakes up.</summary>
        /// <param name="frame">What shows while a controller is on it. It can be null.</param>
        internal static void AddPad(Selectable on, CanvasGroup frame) => Run(_pads, () => Pad(on, frame));

        /// <summary>
        /// What a box is tinted with, from now on and not in a while: its own colour changes at once, too. The game's script sets
        /// the one for the mouse anew each time that a controller is used or put away.
        /// </summary>
        internal static void Tint(Selectable on, ColorBlock tints)
        {
            ColorBlock atOnce = tints;
            atOnce.fadeDuration = 0;
            on.colors = atOnce;
            on.colors = tints;
            Run(_pads, () => Hover(on));
        }

        /// <summary>For when a controller comes to it.</summary>
        internal static void WhenReached(Selectable part, Action reached) => Run(_pads, () => Reached(part, reached));

        internal static void AddSound(Selectable on, bool isTab = false) => Run(_sounds, () => Sound(on, isTab));

        /// <summary>Where a controller begins on a screen.</summary>
        internal static void BeginAt(MenuNavigation menu, Selectable first) => Run(_pads, () => First(menu, first));

        /// <summary>
        /// Takes a controller that is on one of these to another. Nothing happens without a controller, or without another.
        /// </summary>
        internal static void Follow(MenuNavigation menu, Predicate<Selectable> isOne, Selectable to) => Run(_pads, () => GoTo(menu, isOne, to));

        private static void Run(GuardedStep step, Action body)
        {
            if (!GameAccess.Works(step.Name))
                return;
            _pending = body;
            step.Run();
            _pending = null;
        }

        private static void Pad(Selectable on, CanvasGroup frame)
        {
            var pad = on.gameObject.AddComponent<ControllerSelectable>();
            GameAccess.PadFields.Selectable(pad) = on;
            GameAccess.PadFields.Highlight(pad) = frame;
            GameAccess.PadFields.HoverColour(pad) = on.colors.highlightedColor;
        }

        private static void Hover(Selectable on)
        {
            if (on.TryGetComponent(out ControllerSelectable pad))
                GameAccess.PadFields.HoverColour(pad) = on.colors.highlightedColor;
        }

        private static void Reached(Selectable part, Action reached)
        {
            if (part.TryGetComponent(out ControllerSelectable pad))
                pad.Selected += _ => reached();
        }

        private static void Sound(Selectable on, bool isTab) =>
            on.gameObject.AddComponent<UiSfx>().type = isTab ? UiSfx.Type.SettingsTab : UiSfx.Type.GenericButton;

        private static void First(MenuNavigation menu, Selectable first) =>
            menu.defaultSelection = first != null && first.TryGetComponent(out ControllerSelectable pad) ? pad : null;

        private static void GoTo(MenuNavigation menu, Predicate<Selectable> isOne, Selectable to)
        {
            ControllerSelectable now = menu.Selected;
            if (to == null || !InputManager.UsingGamepad || now == null || now.Selectable == to || !isOne(now.Selectable) || !menu.IsAtTopOfStack())
                return;
            if (to.TryGetComponent(out ControllerSelectable pad))
                menu.Select(pad, true);
        }
    }
}
