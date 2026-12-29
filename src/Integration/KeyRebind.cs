using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace ReplayViewer
{
    /// <summary>What became of a key that was pressed for an action.</summary>
    internal enum Rebound
    {
        /// <summary>It still waits for a key.</summary>
        Waits,
        /// <summary>It doesn't wait any more, and all keys are what they were.</summary>
        Nothing,
        Changed,
        /// <summary>Something else has that key. See <see cref="KeyRebind.Clashes"/>.</summary>
        Clash,
    }

    /// <summary>
    /// Changes the keys in the settings: waits for one to be pressed, asks when something else has it, clears one and puts back
    /// the usual ones. It is told which keys and mouse buttons go down and up, and doesn't look for them itself.
    /// </summary>
    internal sealed class KeyRebind
    {
        private static readonly KeyPlace[] None = { };

        /// <summary>What is to be done with a table of all keys. It says which places have got another key by it.</summary>
        private Func<KeyTable, List<KeyPlace>> _change;
        /// <summary>Ctrl, Shift or Alt that went down with no other key since.</summary>
        private Key _alone;

        /// <summary>A key is to be pressed for <see cref="At"/>.</summary>
        internal bool IsWaiting { get; private set; }

        /// <summary>The place that waits for a key, or whose new key something else has. It means nothing at any other time.</summary>
        internal KeyPlace At { get; private set; }

        /// <summary>The key that is to go there, while there are <see cref="Clashes"/>.</summary>
        internal KeyChord Wanted { get; private set; }

        /// <summary>
        /// Every place that would lose its key. The first is in the way of <see cref="Wanted"/>; when several keys are put back at
        /// once, the others can be in the way of another one. While there are any, <see cref="UseHere"/> or <see cref="Cancel"/>
        /// comes next.
        /// </summary>
        internal IReadOnlyList<KeyPlace> Clashes { get; private set; } = None;

        /// <summary>The actions that the last <see cref="UseHere"/> has left without any key, each by its first place, until something else is done.</summary>
        internal IReadOnlyList<KeyPlace> Keyless { get; private set; } = None;

        /// <summary>Why the last change couldn't be written to the file, or null. It counts all the same until the game closes.</summary>
        internal Exception Problem { get; private set; }

        /// <summary>The next key that is pressed is for this place.</summary>
        internal void Wait(KeyPlace at)
        {
            Cancel();
            At = at;
            IsWaiting = true;
        }

        /// <summary>All stays as it is.</summary>
        internal void Cancel()
        {
            IsWaiting = false;
            _alone = Key.None;
            _change = null;
            Clashes = Keyless = None;
        }

        /// <summary>
        /// Which of the keys that are held with others is down now, for <see cref="Press"/>. An action can have only one. When the
        /// press is one for the system together with one of them, it is that, whatever else is down.
        /// </summary>
        internal static Key ModifierOf(KeyOrButton pressed, Func<Key, bool> isDown)
        {
            Key found = Key.None;
            foreach (Key key in KeyChord.Modifiers)
                if (isDown(key) && (found == Key.None || IsForTheSystem(pressed, key)))
                    found = key;
            return found;
        }

        /// <summary>
        /// Alt+Tab goes to another program and Alt+F4 closes the game. The press can still arrive here, before the focus is lost,
        /// and an action on it would happen each time.
        /// </summary>
        private static bool IsForTheSystem(KeyOrButton key, Key modifier) => (key == Key.Tab || key == Key.F4) && (modifier == Key.LeftAlt || modifier == Key.RightAlt);

        /// <summary>
        /// A key or a mouse button goes down. The left and the right one are never taken, and what a click elsewhere means is up
        /// to whoever tells of it.
        /// </summary>
        /// <param name="modifier">What <see cref="ModifierOf"/> says. It can be the same key.</param>
        internal Rebound Press(KeyOrButton key, Key modifier)
        {
            if (!IsWaiting)
                return Rebound.Nothing;
            if (key == Key.Escape)
            {
                Cancel();
                return Rebound.Nothing;
            }
            if (key.IsModifier)
            {
                // Two of them are none.
                _alone = _alone == Key.None && (modifier == Key.None || modifier == key.Key) ? key.Key : Key.None;
                return Rebound.Waits;
            }
            if (IsForTheSystem(key, modifier))
            {
                // Alt that goes up after it isn't Alt alone.
                _alone = Key.None;
                return Rebound.Waits;
            }
            return key.IsUsable ? Take(new KeyChord { Modifier = modifier, Main = key }) : Rebound.Waits;
        }

        /// <summary>A key or a mouse button goes up. Ctrl, Shift or Alt counts by itself only then, as another key could have come.</summary>
        internal Rebound LetGo(KeyOrButton key)
        {
            if (!IsWaiting)
                return Rebound.Nothing;
            bool counts = _alone != Key.None && key == _alone && At.Setting.Held;
            _alone = Key.None;
            return counts ? Take(new KeyChord { Main = key }) : Rebound.Waits;
        }

        private Rebound Take(KeyChord key)
        {
            KeyPlace at = At;
            // It has that key already, or could never have it.
            if (!new KeyTable().Fits(at, key))
            {
                Cancel();
                return Rebound.Nothing;
            }
            return Change(keys =>
            {
                keys.Put(at, key);
                return new List<KeyPlace> { at };
            });
        }

        /// <summary>Takes the key out of a place.</summary>
        internal Rebound Clear(KeyPlace at) => Change(keys =>
        {
            keys.Put(at, default);
            return new List<KeyPlace>();
        });

        /// <summary>Puts the usual keys of one action back. By now something else can have them.</summary>
        internal Rebound PutBack(KeySetting setting, int number) => !setting.IsList ? PutBack(setting) : Change(keys =>
        {
            KeyPair[] usual = setting.Defaults;
            KeyPair its = number < usual.Length ? usual[number] : default;
            var places = new List<KeyPlace> { new KeyPlace(setting, number, false), new KeyPlace(setting, number, true) };
            foreach (KeyPlace place in places)
                keys.Put(place, its.Of(place.IsSecond));
            return places;
        });

        /// <summary>The same for all actions of a setting.</summary>
        internal Rebound PutBack(KeySetting setting) => Change(keys =>
        {
            keys.Put(setting, setting.Defaults);
            return new List<KeyPlace>(keys.PlacesOf(setting));
        });

        /// <summary>Puts the usual keys of everything back.</summary>
        internal void PutAllBack()
        {
            Cancel();
            Problem = Settings.Change(() =>
            {
                foreach (KeySetting setting in Settings.AllKeys)
                    setting.Entry.Value = (string)setting.Entry.DefaultValue;
            });
        }

        /// <summary>Does it if nothing else has one of the keys, or else asks.</summary>
        private Rebound Change(Func<KeyTable, List<KeyPlace>> change)
        {
            Cancel();
            var keys = new KeyTable();
            List<KeyPlace> clashes = InTheWay(keys, change(keys), out KeyPlace first);
            if (clashes.Count > 0)
            {
                At = first;
                Wanted = keys[first];
                Clashes = clashes;
                _change = change;
                return Rebound.Clash;
            }
            Write(keys);
            return Rebound.Changed;
        }

        /// <summary>What has the keys of these places now.</summary>
        /// <param name="first">The place that the first of them is in the way of.</param>
        private static List<KeyPlace> InTheWay(KeyTable keys, List<KeyPlace> places, out KeyPlace first)
        {
            first = default;
            var found = new List<KeyPlace>();
            foreach (KeyPlace place in places)
            {
                if (found.Count == 0)
                    first = place;
                found.AddRange(keys.Against(place));
            }
            return found;
        }

        /// <summary>
        /// The keys go where they are wanted, and all of <see cref="Clashes"/> lose theirs. They get the ones that were there, as
        /// far as they can have those, and <see cref="Keyless"/> says who has none then. Afterwards nothing clashes with them.
        /// </summary>
        /// <returns>A clash when the settings have changed since and something else would lose a key: then it asks again.</returns>
        internal Rebound UseHere()
        {
            if (_change == null)
                return Rebound.Nothing;
            KeyTable keys = new KeyTable(), before = new KeyTable();
            List<KeyPlace> places = _change(keys), clashes = InTheWay(keys, places, out _), named = new List<KeyPlace>(Clashes);
            if (!clashes.TrueForAll(one => named.Exists(one.Is)))
                return Change(_change);
            var free = new List<KeyChord>();
            foreach (KeyPlace place in places)
                if (!before[place].IsNone && !keys.Of(place.Setting, place.Number).Has(before[place]))
                    free.Add(before[place]);
            foreach (KeyPlace other in clashes)
                keys.Put(other, default);
            foreach (KeyPlace other in clashes)
                HandOn(keys, other, free);
            Cancel();
            var keyless = new List<KeyPlace>();
            foreach (KeyPlace other in clashes)
                if (!keys.HasKey(other) && !keyless.Exists(other.IsForTheSame))
                    keyless.Add(new KeyPlace(other.Setting, other.Setting.TakesAny ? 0 : other.Number, false));
            Keyless = keyless;
            Write(keys);
            return Rebound.Changed;
        }

        private static void HandOn(KeyTable keys, KeyPlace to, List<KeyChord> free)
        {
            foreach (KeyChord key in free)
            {
                // Esc always leads out of whatever is open, so it is only for that.
                if (key.Main == Key.Escape || !keys.Fits(to, key))
                    continue;
                keys.Put(to, key);
                if (keys.Against(to).Count == 0)
                {
                    free.Remove(key);
                    return;
                }
                keys.Put(to, default);
            }
        }

        private void Write(KeyTable keys) => Problem = Settings.Change(keys.Write);
    }
}
