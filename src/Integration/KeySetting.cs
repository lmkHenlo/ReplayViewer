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

        internal string Name => Entry.Definition.Key;
        /// <summary>
        /// The keys of each action: of the only one, or of the first player, the second and so on. An action without a key keeps
        /// its place. Only an empty list has none.
        /// </summary>
        internal KeyPair[] Actions { get; private set; }
        /// <summary>One of its actions has a key.</summary>
        internal bool HasKey { get; private set; }
        /// <summary>The key of the first action as it is printed on a keyboard. Empty without one.</summary>
        internal string Hint { get; private set; }
        /// <summary>False when the text names a key that doesn't exist, so <see cref="Actions"/> are the default ones.</summary>
        internal bool Parses { get; private set; }

        internal KeySetting(ConfigEntry<string> entry, bool list, bool held)
        {
            Entry = entry;
            IsList = list;
            Held = held;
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
            Parses = TryRead(Entry.Value, out KeyPair[] keys, out string problem);
            if (!Parses)
            {
                Plugin.Log?.LogWarning($"Setting {Name}: {problem}. Using the default: {Entry.DefaultValue}.");
                keys = Defaults;
            }
            Actions = keys;
            HasKey = Array.Exists(keys, one => one.HasKey);
            Hint = keys.Length == 0 ? "" : keys[0].Hint;
        }

        private bool TryRead(string text, out KeyPair[] keys, out string problem)
        {
            problem = null;
            string[] parts = !IsList ? new[] { text } : string.IsNullOrWhiteSpace(text) ? Array.Empty<string>() : text.Split(Between);
            keys = new KeyPair[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!KeyPair.TryParse(parts[i], out keys[i], out problem))
                    return false;
            return true;
        }

        /// <summary>The keys of one of its actions. None for one that the list doesn't get to.</summary>
        internal KeyPair Of(int number) => number < Actions.Length ? Actions[number] : default;

        /// <summary>The text of the setting with other keys for one of its actions. What it says of the others stays as somebody wrote it.</summary>
        internal string With(int number, KeyPair keys)
        {
            if (!IsList)
                return keys.ToString();
            var parts = new List<string>((Parses ? Entry.Value : (string)Entry.DefaultValue).Split(Between));
            while (parts.Count <= number)
                parts.Add(" ");
            parts[number] = (number == 0 ? "" : " ") + keys;
            return string.Join(Between.ToString(), parts).TrimEnd();
        }
    }
}
