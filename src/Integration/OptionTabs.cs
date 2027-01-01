using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>One tab of the options window: its rows, where they are, and how far it is scrolled.</summary>
    internal class OptionTab
    {
        internal readonly string Name;
        /// <summary>What is on the button that puts all of its settings back, and what is said of that.</summary>
        internal readonly string ResetWords, ResetFoot;
        /// <summary>What is said while there is nothing else to say.</summary>
        internal virtual string General => _general;
        private readonly string _general;
        /// <summary>Another list when there are others.</summary>
        internal OptionRow[] Rows { get; private set; }
        /// <summary>Of all rows together, with what is free above and below.</summary>
        internal float Height { get; private set; }
        internal readonly Scrolling Scroll = new Scrolling();

        internal OptionTab(string name, string resetWords, string resetFoot, string general, params OptionRow[] rows)
        {
            Name = name;
            ResetWords = resetWords;
            ResetFoot = resetFoot;
            _general = general;
            Put(rows);
        }

        /// <summary>Puts them one under the other.</summary>
        private protected void Put(OptionRow[] rows)
        {
            Rows = rows;
            float y = OptionsLook.FirstRow;
            foreach (OptionRow row in rows)
            {
                row.Y = y;
                y += row.Step;
            }
            Height = y + OptionsLook.BelowRows;
        }

        /// <summary>The row at a place of what is seen of them, and which part of it. Headings are none.</summary>
        /// <returns>Its number, or -1.</returns>
        internal int At(Vector2 at, out int part)
        {
            part = OptionRow.Nothing;
            float y = at.y + Scroll.By;
            int row = at.x >= OptionsLook.RowBox.X && at.x < OptionsLook.RowBox.Right ? Array.FindIndex(Rows, one => y >= one.Y && y < one.Y + one.Step) : -1;
            if (row < 0 || Rows[row] is HeadingRow)
                return -1;
            part = Rows[row].At(at.x);
            return row;
        }

        /// <summary>To be called in every frame that it shows.</summary>
        /// <param name="now">In seconds of real time.</param>
        internal virtual void Follow(double now) { }

        /// <summary>A part of a row was clicked.</summary>
        internal virtual void Press(OptionRow row, int part) => Settings.Change(() => row.Press(part));

        /// <summary>Only what has a row here is put back.</summary>
        internal virtual void PutBack() => Settings.Change(() =>
        {
            foreach (OptionRow row in Rows)
                row.PutBack();
        });

        /// <summary>What it says at the foot whatever the mouse is on, or null.</summary>
        internal virtual string Says => null;

        /// <summary><see cref="Says"/> is a question, which <see cref="UseHere"/> or <see cref="Cancel"/> answers.</summary>
        internal virtual bool IsAsking => false;

        internal virtual void UseHere() { }

        /// <summary>Whatever it has begun ends, and nothing is changed. Can be called any time.</summary>
        internal virtual void Cancel() { }
    }

    /// <summary>What is in the options window. It stays on its tab and its place from hole to hole, until the replay closes.</summary>
    internal sealed class OptionTabs
    {
        internal readonly OptionTab[] All = { Viewer(), Sound(), new KeyTab() };

        /// <summary>The number of the one that is open.</summary>
        internal int Number;

        internal OptionTab Now => All[Number];

        private static OptionTab Viewer() => new OptionTab("Viewer", "Reset this tab", "Puts everything in this tab back to how it was at first. Your keys stay.", "Changes show right away and are saved.",
            new HeadingRow("Look"),
            new ColoursRow("Colors", Settings.ViewerColors, "The colors of the viewer. The list of replays has its own."),

            new HeadingRow("Panels"),
            new SwitchRow("Player row", Settings.ShowPlayerRow, "The players along the top."),
            new SwitchRow("Event list at the start", Settings.StartWithEventList, new FootWords("Whether the list is there when you open a replay. {0} hides or shows it any time.", Settings.EventList, "Whether the list is there when you open a replay. The arrow at its edge hides or shows it any time."), "Shown", "Hidden"),
            new SwitchRow("Hole, name and par", Settings.ShowHoleSign, "At the top right."),

            new HeadingRow("While the panels are hidden"),
            new SwitchRow("Item slots", Settings.ShowItemSlots, new FootWords("The items of the player you follow. They show once you hide the panels with {0}.", Settings.Panels, "The items of the player you follow. They show once you hide the panels.")),
            new SwitchRow("Progress bar", Settings.ShowProgressBar, "At the top left: how far everyone is from the hole, and the strokes of the player you follow."),
            new SwitchRow("Time", Settings.ShowTime, "The time of the replay, at the top right."),

            new HeadingRow("In the match"),
            new SwitchRow("Names above players", Settings.ShowNames, "In a team match they have the color of the team."),
            new SwitchRow("Texts above heads", Settings.ShowTexts, "Such as points and penalties."),
            new SwitchRow("Crosshairs", Settings.ShowCrosshairs, "And the marks on what you locked on to."),
            new SwitchRow("Swing meter", Settings.ShowSwingMeter, "That of the player you follow."),
            new SwitchRow("Screen effects", Settings.ShowScreenEffects, "In your own view and through your own eyes: the smoke bomb's tint, flashes and the old television. Also in the clean recording view."),
            new SwitchRow("Countdown", Settings.ShowCountdown, "The seconds that are left for the hole, once the match counts them down. Only in replays from this version on."),
            new SwitchRow("Wind", Settings.ShowWind, "At the top right, or at the top left while the panels are hidden. The swing meter keeps its own."),
            new SwitchRow("Distance markers", Settings.ShowDistanceMarkers, "How far away the flag is, and the ball of the player you follow."),
            new SwitchRow("Shot preview", Settings.ShowShotPreview, "The line of a shot, only for the player who recorded the replay. The game doesn't send where others aim."),

            new HeadingRow("Playback"),
            new SliderRow("Length of the long skip", Settings.LongSkipSeconds, 5, " s", new FootWords("For the two outer skip buttons, and the skip keys while you hold {0}.", Settings.SkipFurther, "For the two outer skip buttons.")),
            new SwitchRow("Finer speeds", Settings.FinerSpeeds, "Adds 1.25x and 1.75x to the speeds."),

            new HeadingRow("First person"),
            new SwitchRow("Arms, club and body", Settings.FirstPersonBody, "Those of the golfer whose eyes you look through. The head is never shown.", "Shown", "Hidden"),
            new SliderRow("Head movement", Settings.FirstPersonHeadMovement, 5, "%", "How much the picture moves with the golfer's head. 0% is the calmest. In a fall or a dive it always goes along."),

            new HeadingRow("Camera"),
            new SliderRow("Zoom step", Settings.ZoomStep, .25f, "", "How far each notch of the wheel zooms. 2 is twice as far as 1."),
            new SliderRow("Zoom smoothness", Settings.ZoomSmoothness, .05f, " s", "About how long the zoom takes to get there. 0 is at once."),
            new SliderRow("Widest free camera view", Settings.WidestFreeCamera, 5, "°", "How far the free camera zooms out. The field of view that you have set in the game is always allowed."),
            new SliderRow("Free camera speed", Settings.FreeCameraSpeed, 1, " m/s", "How fast the free camera flies."),
            new SliderRow("Free camera softness", Settings.FreeCameraSoftness, .1f, " s", "About how long the free camera takes to reach its speed. Higher floats more. With 0 it follows the keys and the mouse exactly."),
            new SliderRow("Mouse sensitivity", Settings.LookSensitivity, .1f, "", "How far the mouse turns the camera. 1 is as far as in a match."),
            new SliderRow("Glide time", Settings.GlideSeconds, .05f, " s", "How long the camera glides from one view to the next. 0 cuts straight there."));

        private static OptionTab Sound() => new SoundTab("Sound", "Reset this tab", "Puts everything in this tab back to how it was at first.", "Changes are heard right away and are saved.",
            new HeadingRow("Volume"),
            new SliderRow("Overall volume", Settings.SoundVolume, 5, "%", "How loud the replay is. The volumes that you have set in the game don't change it."),

            new HeadingRow("Balance"),
            new SliderRow("Effects", Settings.EffectsVolume, 5, "%", "Swings, steps, items, carts and everything else of the match."),
            new SliderRow("Announcer", Settings.AnnouncerVolume, 5, "%", "The voice that calls out what happens."),
            new SliderRow("Ambience", Settings.AmbienceVolume, 5, "%", "Such as wind and city noise."),

            new HeadingRow("Music"),
            new SwitchRow("Music", Settings.PlayMusic, "The music of the match. It plays forward and at normal speed, whatever the replay does."),
            new SliderRow("Music volume", Settings.MusicVolume, 5, "%", "How loud the music is while it's on."));
    }

    /// <summary>The Sound tab, which says so while nothing can be heard.</summary>
    internal sealed class SoundTab : OptionTab
    {
        internal SoundTab(string name, string resetWords, string resetFoot, string general, params OptionRow[] rows) : base(name, resetWords, resetFoot, general, rows) { }

        internal override string General => ViewerSession.IsMuted ? "The sound is muted. The speaker in the bar brings it back." : base.General;
    }
}
