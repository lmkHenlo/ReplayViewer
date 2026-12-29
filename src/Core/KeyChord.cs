using System;
using UnityEngine.InputSystem;

namespace ReplayViewer
{
    /// <summary>A key as the settings name it, with or without a modifier: "Space", "Digit1", "LeftCtrl+P".</summary>
    internal struct KeyChord
    {
        /// <summary>The key held with <see cref="Main"/>, or <see cref="Key.None"/>.</summary>
        internal Key Modifier;
        internal Key Main;

        internal bool IsNone => Main == Key.None;

        /// <summary>Ctrl, Shift or Alt with no other key.</summary>
        internal bool IsModifierAlone => Modifier == Key.None && IsModifier(Main);

        /// <summary>The keys that are held with others.</summary>
        internal static readonly Key[] Modifiers = { Key.LeftCtrl, Key.RightCtrl, Key.LeftShift, Key.RightShift, Key.LeftAlt, Key.RightAlt };

        internal static bool IsModifier(Key key) => Array.IndexOf(Modifiers, key) >= 0;

        /// <summary>Whether a press of it can be meant for the game, and not for the system.</summary>
        internal static bool IsUsable(Key key) => key != Key.None && key != Key.LeftMeta && key != Key.RightMeta && Enum.IsDefined(typeof(Key), key);

        public static bool operator ==(KeyChord a, KeyChord b) => a.Modifier == b.Modifier && a.Main == b.Main;

        public static bool operator !=(KeyChord a, KeyChord b) => !(a == b);

        public override bool Equals(object other) => other is KeyChord key && key == this;

        public override int GetHashCode() => (int)Modifier * 1000 + (int)Main;

        /// <summary>Reads Input System key names, any case.</summary>
        internal static bool TryParse(string text, out KeyChord chord)
        {
            chord = default;
            if (text == null)
                return false;
            string[] parts = text.Split('+');
            Key modifier = Key.None;
            if (parts.Length > 2 || (parts.Length == 2 && !TryKey(parts[0], out modifier)) || !TryKey(parts[parts.Length - 1], out Key main))
                return false;
            chord.Modifier = modifier;
            chord.Main = main;
            return true;
        }

        /// <summary>As the settings have it.</summary>
        public override string ToString() => Modifier == Key.None ? Written(Main) : Written(Modifier) + "+" + Written(Main);

        /// <summary>A few keys have several names, and which of them the runtime gives is up to it.</summary>
        private static string Written(Key key) => key == Key.RightAlt ? nameof(Key.RightAlt) : key == Key.LeftMeta ? nameof(Key.LeftMeta) : key == Key.RightMeta ? nameof(Key.RightMeta) : key.ToString();

        /// <summary>The key as it is printed on a keyboard, short enough for a button. Empty for none.</summary>
        internal string Hint => IsNone ? "" : Modifier == Key.None ? NameOf(Main) : NameOf(Modifier) + "+" + NameOf(Main);

        private static string NameOf(Key key)
        {
            switch (key)
            {
                case Key.Escape: return "Esc";
                case Key.LeftCtrl:
                case Key.RightCtrl: return "Ctrl";
                case Key.LeftShift:
                case Key.RightShift: return "Shift";
                case Key.LeftAlt:
                case Key.RightAlt: return "Alt";
                case Key.LeftArrow: return "Left";
                case Key.RightArrow: return "Right";
                case Key.UpArrow: return "Up";
                case Key.DownArrow: return "Down";
                case Key.Comma: return ",";
                case Key.Period: return ".";
                case Key.Slash: return "/";
                case Key.Backslash: return "\\";
                case Key.Semicolon: return ";";
                case Key.Quote: return "'";
                case Key.Backquote: return "`";
                case Key.LeftBracket: return "[";
                case Key.RightBracket: return "]";
                case Key.Minus: return "-";
                case Key.Equals: return "=";
            }
            string name = key.ToString();
            if (name.StartsWith("Digit", StringComparison.Ordinal))
                return name.Substring("Digit".Length);
            if (name.StartsWith("Numpad", StringComparison.Ordinal))
                return "Num " + name.Substring("Numpad".Length);
            // "PageUp" is two words. "F12" is one.
            for (int i = name.Length - 1; i > 0; i--)
                if (char.IsUpper(name[i]) && char.IsLower(name[i - 1]))
                    name = name.Insert(i, " ");
            return name;
        }

        private static bool TryKey(string text, out Key key)
        {
            key = Key.None;
            string s = text.Trim();
            // Enum.TryParse also takes numbers and comma lists: "1" would read as Space.
            return s.Length > 0 && char.IsLetter(s[0]) && s.IndexOf(',') < 0
                   && Enum.TryParse(s, true, out key) && key != Key.None && Enum.IsDefined(typeof(Key), key);
        }
    }

    /// <summary>The two keys that one action can have, which do the same: "Space | Tab". Each can be none.</summary>
    internal readonly struct KeyPair
    {
        private const char Between = '|';

        internal readonly KeyChord First, Second;

        internal KeyPair(KeyChord first, KeyChord second)
        {
            First = first;
            Second = second;
        }

        internal bool HasKey => !First.IsNone || !Second.IsNone;

        /// <summary>The first as it is printed on a keyboard, or the second without one. Empty for none.</summary>
        internal string Hint => (First.IsNone ? Second : First).Hint;

        internal KeyChord Of(bool second) => second ? Second : First;

        /// <summary>The same with another key in one of its two places.</summary>
        internal KeyPair With(bool second, KeyChord key) => second ? new KeyPair(First, key) : new KeyPair(key, Second);

        internal bool Has(KeyChord key) => !key.IsNone && (First == key || Second == key);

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
                if (!string.IsNullOrWhiteSpace(parts[i]) && !KeyChord.TryParse(parts[i], out read[i]))
                {
                    problem = $"\"{parts[i].Trim()}\" is not a key name";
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
