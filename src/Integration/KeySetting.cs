using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace ReplayViewer
{
    /// <summary>
    /// One key setting, read into keys: those of one action, or of several alike in a list, such as watching a player. It is
    /// read again whenever the setting is edited.
    /// </summary>
    internal sealed class KeySetting
    {
        private const char Between = ',';

        internal readonly ConfigEntry<string> Entry;
        /// <summary>It counts for as long as it is down, mostly for what something else does. So it can be Ctrl, Shift or Alt alone.</summary>
        internal readonly bool Held;
        /// <summary>It has the keys of several actions, by their numbers.</summary>
        internal readonly bool IsList;
        /// <summary>
        /// It is a list of any number of keys that all do the same, with the left and right mouse buttons among them if somebody
        /// wants that. The keys that make the camera cut were that before they were like the others.
        /// </summary>
        internal readonly bool TakesAny;

        internal string Name => Entry.Definition.Key;
        /// <summary>What the setting says. Another mod can set none at all, which is as empty as no text.</summary>
        internal string Text => Entry.Value ?? "";
        /// <summary>
        /// The keys of each action: of the only one, or of the first player, the second and so on. An action without a key keeps
        /// its place. Only an empty list has none. With <see cref="TakesAny"/> the first are the two keys of the action, and what
        /// comes after them is more of its keys.
        /// </summary>
        internal KeyPair[] Actions { get; private set; }
        /// <summary>One of its actions has a key.</summary>
        internal bool HasKey { get; private set; }
        /// <summary>What the key of the first action is called on the panels. Empty without one.</summary>
        internal string Hint { get; private set; }
        /// <summary>False when the text names a key that doesn't exist, so <see cref="Actions"/> are the default ones.</summary>
        internal bool Parses { get; private set; }
        /// <summary>For the player, what is wrong with the text when it isn't understood. Null when nothing is.</summary>
        internal string Problem { get; private set; }

        internal KeySetting(ConfigEntry<string> entry, bool list, bool held, bool any)
        {
            Entry = entry;
            IsList = list;
            Held = held;
            TakesAny = any;
            Read();
            entry.SettingChanged += (_, __) => Read();
        }

        /// <summary>What it is until somebody changes it.</summary>
        internal KeyPair[] Defaults
        {
            get
            {
                TryRead((string)Entry.DefaultValue, out KeyPair[] keys, out _);
                return keys;
            }
        }

        private void Read()
        {
            Parses = TryRead(Text, out KeyPair[] keys, out string problem);
            if (!Parses)
            {
                Plugin.Log?.LogWarning($"Setting {Name}: {problem}. Using the default: {Entry.DefaultValue}.");
                keys = Defaults;
            }
            Problem = Parses ? null : $"Key setting {Name}: {problem}. It is {Entry.DefaultValue} until you change it.";
            if (!Parses)
                Notices.Show(Problem);
            Actions = keys;
            HasKey = Array.Exists(keys, one => one.HasKey);
            Hint = keys.Length == 0 ? "" : keys[0].Hint;
        }

        /// <summary>Its keys are called something else from now on. They are another list for that, so that whoever shows them sees it.</summary>
        internal void Rename()
        {
            Actions = (KeyPair[])Actions.Clone();
            Hint = Actions.Length == 0 ? "" : Actions[0].Hint;
        }

        private bool TryRead(string text, out KeyPair[] keys, out string problem)
        {
            if (TakesAny)
                return TryReadAny(text, out keys, out problem);
            problem = null;
            string[] parts = !IsList ? new[] { text } : string.IsNullOrWhiteSpace(text) ? Array.Empty<string>() : text.Split(Between);
            keys = new KeyPair[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!KeyPair.TryParse(parts[i], out keys[i], out problem))
                    return false;
            return true;
        }

        /// <summary>Commas and bars are the same here. An empty first place is one, and after it there are no gaps.</summary>
        private static bool TryReadAny(string text, out KeyPair[] keys, out string problem)
        {
            keys = null;
            var read = new List<KeyChord>();
            foreach (string part in text.Split(Between, KeyPair.Between))
            {
                KeyChord key = default;
                if (!string.IsNullOrWhiteSpace(part) && !KeyChord.TryParse(part, out key))
                {
                    problem = KeyChord.Unknown(part);
                    return false;
                }
                if (read.Count == 0 || !key.IsNone)
                    read.Add(key);
            }
            keys = new KeyPair[(read.Count + 1) / 2];
            for (int i = 0; i < read.Count; i++)
                keys[i / 2] = keys[i / 2].With(i % 2 == 1, read[i]);
            problem = null;
            return true;
        }

        /// <summary>The keys of one of its actions. None for one that the list doesn't get to.</summary>
        internal KeyPair Of(int number) => number < Actions.Length ? Actions[number] : default;

        /// <summary>
        /// The text of the setting with other keys. In a list of actions it stays as somebody wrote it for those whose keys stay, and has
        /// as many of them as there are keys.
        /// With <see cref="TakesAny"/> all of it is written anew.
        /// </summary>
        internal string With(KeyPair[] keys)
        {
            if (TakesAny)
                return Listed(keys);
            if (!IsList)
                return keys[0].ToString();
            var parts = new List<string>((Parses ? Text : (string)Entry.DefaultValue).Split(Between));
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i].Is(Of(i)))
                    continue;
                while (parts.Count <= i)
                    parts.Add(" ");
                parts[i] = (i == 0 ? "" : " ") + keys[i];
            }
            if (parts.Count > keys.Length)
                parts.RemoveRange(keys.Length, parts.Count - keys.Length);
            return string.Join(Between.ToString(), parts).TrimEnd();
        }

        /// <summary>Each of them once.</summary>
        private static string Listed(KeyPair[] keys)
        {
            var all = new List<KeyChord>();
            foreach (KeyPair pair in keys)
                foreach (KeyChord key in new[] { pair.First, pair.Second })
                    if (!key.IsNone && !all.Contains(key))
                        all.Add(key);
            string text = string.Join(Between + " ", all);
            return keys[0].First.IsNone && all.Count > 0 ? Between + " " + text : text;
        }
    }
}
