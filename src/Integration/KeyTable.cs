using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace ReplayViewer
{
    /// <summary>One of the two places for a key that an action has.</summary>
    internal readonly struct KeyPlace
    {
        internal readonly KeySetting Setting;
        /// <summary>Which action of a list it is, from 0. 0 for a setting with only one.</summary>
        internal readonly int Number;
        internal readonly bool IsSecond;

        internal KeyPlace(KeySetting setting, int number, bool isSecond)
        {
            Setting = setting;
            Number = number;
            IsSecond = isSecond;
        }

        /// <summary>A key here and one there do the same.</summary>
        internal bool IsForTheSame(KeyPlace other) => Setting == other.Setting && (Number == other.Number || Setting.TakesAny);

        internal bool Is(KeyPlace other) => Setting == other.Setting && Number == other.Number && IsSecond == other.IsSecond;

        public override string ToString() => $"{Setting?.Name}[{Number}]{(IsSecond ? " second" : "")}";
    }

    /// <summary>
    /// All keys of all actions, as the settings have them, to try changes on: which get in each other's way, and which can go
    /// where. Nothing of it is in the settings before <see cref="Write"/>.
    /// </summary>
    internal sealed class KeyTable
    {
        private readonly Dictionary<KeySetting, KeyPair[]> _all = new Dictionary<KeySetting, KeyPair[]>();
        private readonly List<KeySetting> _changed = new List<KeySetting>();

        internal KeyTable()
        {
            foreach (KeySetting setting in Settings.AllKeys)
                _all.Add(setting, setting.Actions);
        }

        internal KeyPair Of(KeySetting setting, int number) => number < _all[setting].Length ? _all[setting][number] : default;

        internal KeyChord this[KeyPlace at] => Of(at.Setting, at.Number).Of(at.IsSecond);

        /// <summary>The action that a place is of has any key.</summary>
        internal bool HasKey(KeyPlace at) => at.Setting.TakesAny ? Array.Exists(_all[at.Setting], one => one.HasKey) : Of(at.Setting, at.Number).HasKey;

        internal void Put(KeyPlace at, KeyChord key)
        {
            KeyPair[] was = _all[at.Setting];
            var now = new KeyPair[Math.Max(was.Length, at.Number + 1)];
            was.CopyTo(now, 0);
            now[at.Number] = now[at.Number].With(at.IsSecond, key);
            Put(at.Setting, now);
        }

        internal void Put(KeySetting setting, KeyPair[] actions)
        {
            _all[setting] = actions;
            if (!_changed.Contains(setting))
                _changed.Add(setting);
        }

        /// <summary>Every place of a setting, whether or not there is a key in it.</summary>
        internal IEnumerable<KeyPlace> PlacesOf(KeySetting setting)
        {
            for (int i = 0; i < _all[setting].Length; i++)
            {
                yield return new KeyPlace(setting, i, false);
                yield return new KeyPlace(setting, i, true);
            }
        }

        /// <summary>The places of other actions whose keys can't be told from the one in this.</summary>
        internal List<KeyPlace> Against(KeyPlace at)
        {
            var found = new List<KeyPlace>();
            foreach (KeySetting setting in Settings.AllKeys)
                foreach (KeyPlace other in PlacesOf(setting))
                    if (!other.IsForTheSame(at) && Clash(at, other))
                        found.Add(other);
            return found;
        }

        /// <param name="a">The one that is asked for, and <paramref name="b"/> what may be in its way.</param>
        private bool Clash(KeyPlace a, KeyPlace b)
        {
            KeyChord one = this[a], other = this[b];
            if (one.IsNone || other.IsNone)
                return false;
            // Shift can make you fly faster and skip further. Those two only change what another key does.
            if (one == other)
                return !(one.IsModifierAlone && (OnlyHelps(a.Setting) || OnlyHelps(b.Setting)));
            // Of the three that are in this, the one for saving isn't in the way of the others.
            return a.Setting == Settings.SaveSpot ? TakesSaving(one, b) : IsSaving(a, b) || IsSaving(b, a);
        }

        private static bool OnlyHelps(KeySetting setting) => setting == Settings.SaveSpot || setting == Settings.SkipFurther;

        /// <summary>With this key for saving a spot, something else is where a spot is saved.</summary>
        private bool TakesSaving(KeyChord save, KeyPlace other)
        {
            KeyChord key = this[other];
            if (save.Modifier != Key.None || key.Modifier != save.Main)
                return false;
            // A spot whose own key needs the one for saving could only be saved.
            if (other.Setting == Settings.Spots)
                return true;
            foreach (KeyPlace spot in PlacesOf(Settings.Spots))
                if (this[spot] == new KeyChord { Main = key.Main })
                    return true;
            return false;
        }

        /// <summary>The key of a spot together with the one for saving is the key of something else: Ctrl+1.</summary>
        private bool IsSaving(KeyPlace spot, KeyPlace other)
        {
            KeyChord key = this[other];
            return spot.Setting == Settings.Spots && this[spot] == new KeyChord { Main = key.Main } && IsForSaving(key.Modifier);
        }

        private bool IsForSaving(Key key) => key != Key.None && Of(Settings.SaveSpot, 0).Has(new KeyChord { Main = key });

        /// <summary>Whether a key can be in a place at all, whoever else has it.</summary>
        internal bool Fits(KeyPlace at, KeyChord key) =>
            (at.Setting.Held || !key.IsModifierAlone) && (at.Setting.TakesAny || !key.Main.IsClick) && !Of(at.Setting, at.Number).Has(key) && !(at.Setting == Settings.Spots && IsForSaving(key.Modifier));

        /// <summary>Puts what has changed into the settings.</summary>
        internal void Write()
        {
            foreach (KeySetting setting in _changed)
            {
                KeyPair[] now = setting.IsList ? WithoutEmptyEnd(_all[setting], setting.Defaults.Length) : _all[setting];
                if (setting.Parses && AreSame(now, setting.Actions))
                    continue;
                bool isUsual = Array.Exists(now, one => one.HasKey) && AreSame(now, setting.Defaults);
                string text = isUsual ? (string)setting.Entry.DefaultValue : setting.With(now);
                if (!setting.Parses)
                    Plugin.Log?.LogWarning($"Setting {setting.Name}: \"{setting.Text}\" couldn't be read, and a key of it was changed. It is now \"{text}\".");
                setting.Entry.Value = text;
            }
        }

        /// <summary>A list that is longer than usual gets shorter with its last keys, so that it doesn't go on to players or spots that have none.</summary>
        private static KeyPair[] WithoutEmptyEnd(KeyPair[] keys, int usual)
        {
            int count = keys.Length;
            while (count > usual && !keys[count - 1].HasKey)
                count--;
            Array.Resize(ref keys, count);
            return keys;
        }

        private static bool AreSame(KeyPair[] some, KeyPair[] others)
        {
            if (some.Length != others.Length)
                return false;
            for (int i = 0; i < some.Length; i++)
                if (!some[i].Is(others[i]))
                    return false;
            return true;
        }
    }
}
