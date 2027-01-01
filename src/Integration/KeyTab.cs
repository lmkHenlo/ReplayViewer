using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace ReplayViewer
{
    /// <summary>
    /// The Controls tab of the options window: a row for each action with its two keys. A click on a box makes it wait for a key,
    /// and when something else has that one, the foot asks. What changes the settings is <see cref="KeyRebind"/>.
    /// </summary>
    internal sealed class KeyTab : OptionTab
    {
        /// <summary>For how many seconds it is said that something has no key any more.</summary>
        private const double NewsLast = 6;
        /// <summary>A match can have more players than the usual keys are for.</summary>
        private const int MostPlayers = 64;

        private readonly KeyRebind _keys = new KeyRebind();
        /// <summary>Without those of the lists that are open.</summary>
        private readonly OptionRow[] _all;
        /// <summary>What it asks or waits for, or what has just come of it. It is said wherever the mouse is.</summary>
        private string _says;
        private double _newsUntil;

        internal KeyTab() : base("Controls", "Reset all keys", "Puts the usual keys of everything back.", "Click a box, then press a key. Changes are saved right away.")
        {
            _all = new OptionRow[]
            {
                new HeadingRow("Views", hasColumns: true),
                new KeyRow(this, "Player's view or third person", Settings.ThirdPerson),
                new KeyRow(this, "First person", Settings.FirstPerson, "Through the player's own eyes. Press it again to go back to the view before."),
                new KeyRow(this, "Player or ball", Settings.Ball),
                new KeyListRow(this, "Watch players 1 to {0}", "Player", Settings.Players, 12, MostPlayers, "In their order along the top. Click for a key for each of them."),
                new KeyRow(this, "Previous player", Settings.PreviousPlayer),
                new KeyRow(this, "Next player", Settings.NextPlayer),
                new KeyRow(this, "Go to the hole", Settings.GoToHole),
                new KeyListRow(this, "Camera spots 1 to {0}", "Spot", Settings.Spots, SavedSpots.Most, SavedSpots.Most, "Places of the camera that you have saved. Click for a key for each of them."),
                new KeyRow(this, "Save a spot (hold)", Settings.SaveSpot, "Hold it and press the key of a spot to save the camera there."),
                new KeyRow(this, "Zoom (hold)", Settings.Zoom, "Hold it and turn the wheel. Press it twice to end the zoom."),
                new KeyRow(this, "Cut to the next view (hold)", Settings.CutButtons, "While you hold it, the camera cuts to another view instead of gliding there."),
                new KeyRow(this, "Hide or show the panels", Settings.Panels, "While they are hidden, the mouse turns the camera."),
                new KeyRow(this, "Hide or show the event list", Settings.EventList),
                new KeyRow(this, "Clean recording view", Settings.CleanView, "Takes everything off the picture so that you can record it, and brings it back."),
                new KeyRow(this, "Options", Settings.Options),

                new HeadingRow("Free camera"),
                new KeyRow(this, "Face the selected player", Settings.FacePlayer, "Keeps the camera on the player you watched last. Press it again to let go."),
                new KeyRow(this, "Fly forward", Settings.FlyForward),
                new KeyRow(this, "Fly left", Settings.FlyLeft),
                new KeyRow(this, "Fly back", Settings.FlyBack),
                new KeyRow(this, "Fly right", Settings.FlyRight),
                new KeyRow(this, "Fly down", Settings.FlyDown),
                new KeyRow(this, "Fly up", Settings.FlyUp),
                new KeyRow(this, "Fly faster (hold)", Settings.FlyFaster),
                new KeyRow(this, "Fly slower (hold)", Settings.FlySlower),

                new HeadingRow("Playback"),
                new KeyRow(this, "Play or pause", Settings.PlayPause),
                new KeyRow(this, "Forward or reverse", Settings.Reverse),
                new KeyRow(this, "Faster", Settings.Faster),
                new KeyRow(this, "Slower", Settings.Slower),
                new KeyRow(this, "Mute or unmute", Settings.Mute, "The volumes in the Sound tab stay as they are."),
                new KeyRow(this, "Skip back", Settings.SkipBack),
                new KeyRow(this, "Skip forward", Settings.SkipForward),
                new KeyRow(this, "Long skip (hold)", Settings.SkipFurther, "Hold it while you skip to go further. How far is in the Viewer tab."),
                new KeyRow(this, "Previous event", Settings.PreviousEvent),
                new KeyRow(this, "Next event", Settings.NextEvent),
                new KeyRow(this, "Back", Settings.Back, "Esc always closes this window and ends the waiting for a key, so only Default brings it back here."),
            };
            LayRows();
        }

        /// <summary>Whether the name of a key has no room in its box. The window knows how wide letters are.</summary>
        internal Func<string, bool> IsTooLong = _ => false;

        /// <summary>One of the boxes waits for a key, so all that is pressed is for that.</summary>
        internal bool IsWaiting => _keys.IsWaiting;

        /// <summary>Something else has the key: <see cref="UseHere"/> or <see cref="Cancel"/> answers.</summary>
        internal override bool IsAsking => _keys.Clashes.Count > 0;

        /// <summary>What <see cref="Box"/> is doing.</summary>
        internal KeyBoxState Choosing => IsWaiting ? KeyBoxState.Waits : IsAsking ? KeyBoxState.Asks : KeyBoxState.Rests;

        /// <summary>The one that waits or is asked about. It means nothing at any other time.</summary>
        internal KeyPlace Box => _keys.At;

        /// <summary>What the key is called that is asked about.</summary>
        internal string Wanted { get; private set; }

        internal override string Says => _says;

        internal override void Follow(double now)
        {
            if (_keys.Keyless.Count > 0 && _says != null)
            {
                if (_newsUntil == 0)
                    _newsUntil = now + NewsLast;
                else if (now >= _newsUntil)
                    _says = null;
            }
            // The setting can get keys for more players from elsewhere.
            int count = _all.Length;
            foreach (OptionRow row in _all)
                if (row is KeyListRow list && list.IsOpen)
                    count += list.Rows.Length;
            if (count != Rows.Length)
                LayRows();
        }

        private void LayRows()
        {
            var rows = new List<OptionRow>();
            foreach (OptionRow row in _all)
            {
                rows.Add(row);
                if (row is KeyListRow list && list.IsOpen)
                    rows.AddRange(list.Rows);
            }
            Put(rows.ToArray());
        }

        // ---- what is done with it ----

        internal override void Press(OptionRow row, int part)
        {
            var its = (RowOfKeys)row;
            // To do something else is an answer, too.
            _keys.Cancel();
            if (part == RowOfKeys.Default)
                PutBack(its);
            else if (its is KeyListRow list)
            {
                list.Toggle();
                LayRows();
            }
            else
                Click((KeyRow)its, part);
            Done();
        }

        private void PutBack(RowOfKeys row)
        {
            if (row is KeyRow one)
                _keys.PutBack(one.Setting, one.Number);
            else
                _keys.PutBack(row.Setting);
        }

        private void Click(KeyRow row, int part)
        {
            if (part == KeyRow.ClearKey || part == KeyRow.ClearAlternative)
                _keys.Clear(row.PlaceOf(part));
            else
                _keys.Wait(row.PlaceOf(part));
        }

        internal override void PutBack()
        {
            _keys.PutAllBack();
            Done();
        }

        /// <summary>A key or a button of the mouse went down while it waits for one.</summary>
        internal void PressKey(KeyOrButton key, Key modifier)
        {
            _keys.Press(key, modifier);
            Done();
        }

        internal void LetGoOfKey(KeyOrButton key)
        {
            _keys.LetGo(key);
            Done();
        }

        /// <summary>The key goes where it is wanted. It can ask again, when the settings have changed meanwhile.</summary>
        internal override void UseHere()
        {
            _keys.UseHere();
            Done();
        }

        /// <summary>It neither waits nor asks any more, and nothing is changed.</summary>
        internal override void Cancel()
        {
            _keys.Cancel();
            Done();
        }

        /// <summary>Whatever was done is done: what there is to say of it.</summary>
        private void Done()
        {
            _newsUntil = 0;
            Wanted = _keys.Wanted.Name;
            _says = IsWaiting ? Waiting() : IsAsking ? Question() : _keys.Keyless.Count > 0 ? News() : null;
        }

        // ---- what it says ----

        private string Waiting()
        {
            KeyChord refused = _keys.Refused;
            // Only what is held can be Ctrl, Shift or Alt alone, and only a spot can't be with one of those.
            return refused.IsNone ? $"Press a key for {NameOf(Box)}. Esc cancels."
                : refused.IsModifierAlone ? $"{refused.Name} alone only works for actions that you hold."
                : $"Camera spots can't use {((KeyOrButton)refused.Modifier).Name}. Holding it saves a spot.";
        }

        private string Question()
        {
            KeyPlace first = _keys.Clashes[0];
            // A key can also be in the way of the same one with Ctrl, and then that is the one to name.
            KeyChord its = first.Setting.Of(first.Number).Of(first.IsSecond);
            return $"{(its.Modifier == Key.None ? _keys.Wanted : its).Name} is already used by {FirstAndMore(_keys.Clashes, out _)}.";
        }

        private string News()
        {
            string who = FirstAndMore(_keys.Keyless, out int count);
            return $"{who} {(count == 1 ? "has" : "have")} no key now.";
        }

        /// <param name="count">How many actions they are. One that would lose both its keys is in there twice.</param>
        private string FirstAndMore(IReadOnlyList<KeyPlace> places, out int count)
        {
            count = 0;
            for (int i = 0; i < places.Count; i++)
            {
                bool isNew = true;
                for (int k = 0; k < i; k++)
                    isNew &= !places[i].IsForTheSame(places[k]);
                count += isNew ? 1 : 0;
            }
            string first = NameOf(places[0]);
            return count == 1 ? first : $"{first} and {count - 1} more";
        }

        private string NameOf(KeyPlace place)
        {
            foreach (OptionRow row in _all)
                if (row is RowOfKeys its && its.Setting == place.Setting)
                    return its is KeyListRow list ? list.NameOf(place.Number) : its.Name;
            return place.Setting.Name;
        }
    }
}
