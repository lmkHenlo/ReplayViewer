using System;
using UnityEngine.InputSystem;

namespace ReplayViewer
{
    /// <summary>A key or a mouse button as the settings name it, with or without a modifier: "Space", "LeftCtrl+P", "BackButton".</summary>
    internal struct KeyChord
    {
        /// <summary>The key held with <see cref="Main"/>, or <see cref="Key.None"/>.</summary>
        internal Key Modifier;
        internal KeyOrButton Main;

        internal bool IsNone => Main.IsNone;

        /// <summary>Ctrl, Shift or Alt with no other key.</summary>
        internal bool IsModifierAlone => Modifier == Key.None && Main.IsModifier;

        /// <summary>The keys that are held with others.</summary>
        internal static readonly Key[] Modifiers = { Key.LeftCtrl, Key.RightCtrl, Key.LeftShift, Key.RightShift, Key.LeftAlt, Key.RightAlt };

        public static bool operator ==(KeyChord a, KeyChord b) => a.Modifier == b.Modifier && a.Main == b.Main;

        public static bool operator !=(KeyChord a, KeyChord b) => !(a == b);

        public override bool Equals(object other) => other is KeyChord key && key == this;

        public override int GetHashCode() => (int)Modifier * 1000 + Main.GetHashCode();

        /// <summary>Reads the names of keys and mouse buttons, any case. Only a key can be the one that is held.</summary>
        internal static bool TryParse(string text, out KeyChord chord)
        {
            chord = default;
            if (text == null)
                return false;
            string[] parts = text.Split('+');
            Key modifier = Key.None;
            if (parts.Length > 2 || (parts.Length == 2 && !KeyOrButton.TryKey(parts[0], out modifier)) || !KeyOrButton.TryParse(parts[parts.Length - 1], out KeyOrButton main))
                return false;
            chord.Modifier = modifier;
            chord.Main = main;
            return true;
        }

        /// <summary>As the settings have it.</summary>
        public override string ToString() => Modifier == Key.None ? Main.ToString() : (KeyOrButton)Modifier + "+" + Main;

        /// <summary>What is wrong with a text that isn't one, for the log.</summary>
        internal static string Unknown(string text) => $"\"{text.Trim()}\" is not the name of a key or a mouse button";

        /// <summary>The key as it is printed on a keyboard, or the button by its number, short enough for the panels. Empty for none.</summary>
        internal string Hint => WithModifier(Main.Hint);

        /// <summary>The same with marks in words: "Shift+Comma".</summary>
        internal string Name => WithModifier(Main.Name);

        private string WithModifier(string main) => IsNone ? "" : Modifier == Key.None ? main : ((KeyOrButton)Modifier).Hint + "+" + main;
    }

    /// <summary>The two keys that one action can have, which do the same: "Space | Tab". Each can be none, or a mouse button.</summary>
    internal readonly struct KeyPair
    {
        internal const char Between = '|';

        internal readonly KeyChord First, Second;

        internal KeyPair(KeyChord first, KeyChord second)
        {
            First = first;
            Second = second;
        }

        internal bool HasKey => !First.IsNone || !Second.IsNone;

        /// <summary>What the first is called on the panels, or the second without one. Empty for none.</summary>
        internal string Hint => (First.IsNone ? Second : First).Hint;

        internal KeyChord Of(bool second) => second ? Second : First;

        /// <summary>The same with another key in one of its two places.</summary>
        internal KeyPair With(bool second, KeyChord key) => second ? new KeyPair(First, key) : new KeyPair(key, Second);

        internal bool Has(KeyChord key) => !key.IsNone && (First == key || Second == key);

        internal bool Is(KeyPair other) => First == other.First && Second == other.Second;

        /// <param name="problem">What is wrong with it, for the log. Null when nothing is.</param>
        internal static bool TryParse(string text, out KeyPair keys, out string problem)
        {
            keys = default;
            string[] parts = text.Split(Between);
            if (parts.Length > 2)
            {
                problem = $"\"{text.Trim()}\" has more than two keys";
                return false;
            }
            var read = new KeyChord[2];
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(parts[i]))
                    continue;
                bool isRead = KeyChord.TryParse(parts[i], out read[i]);
                if (isRead && !read[i].Main.IsClick)
                    continue;
                problem = isRead ? $"\"{parts[i].Trim()}\" is for clicking" : KeyChord.Unknown(parts[i]);
                return false;
            }
            keys = new KeyPair(read[0], read[1]);
            problem = null;
            return true;
        }

        /// <summary>As the settings have it. Empty without a key.</summary>
        public override string ToString() =>
            (First.IsNone ? "" : First.ToString()) + (Second.IsNone ? "" : (First.IsNone ? "" : " ") + Between + " " + Second);
    }
}
