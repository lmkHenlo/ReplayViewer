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

        public override string ToString() => Modifier == Key.None ? Main.ToString() : Modifier + "+" + Main;

        /// <summary>The key as it is printed on a keyboard, short enough for a button. Empty for none.</summary>
        internal string Hint => Main == Key.None ? "" : Modifier == Key.None ? NameOf(Main) : NameOf(Modifier) + "+" + NameOf(Main);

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
}
