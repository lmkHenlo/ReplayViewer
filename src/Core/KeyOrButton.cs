using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ReplayViewer
{
    /// <summary>What can be pressed for an action: a key, or a button of the mouse. It is neither until it is set.</summary>
    internal readonly struct KeyOrButton
    {
        /// <summary>The buttons as they are counted on a mouse, from 1.</summary>
        private static readonly MouseButton[] Buttons = { MouseButton.Left, MouseButton.Right, MouseButton.Middle, MouseButton.Back, MouseButton.Forward };

        /// <summary><see cref="UnityEngine.InputSystem.Key.None"/> for a button.</summary>
        internal readonly Key Key;
        /// <summary>Null for a key.</summary>
        internal readonly MouseButton? Button;

        private KeyOrButton(Key key, MouseButton? button)
        {
            Key = key;
            Button = button;
        }

        public static implicit operator KeyOrButton(Key key) => new KeyOrButton(key, null);

        public static implicit operator KeyOrButton(MouseButton button) => new KeyOrButton(Key.None, button);

        internal bool IsNone => Key == Key.None && Button == null;

        /// <summary>It presses what is on the screen and lets go of the player. Only what cuts to the next view can have it, from the file.</summary>
        internal bool IsClick => Button == MouseButton.Left || Button == MouseButton.Right;

        /// <summary>Ctrl, Shift or Alt.</summary>
        internal bool IsModifier => Array.IndexOf(KeyChord.Modifiers, Key) >= 0;

        /// <summary>Whether a press of it can be meant for an action, and not for the system or for what the mouse is on.</summary>
        internal bool IsUsable => Button != null ? !IsClick : IsKey(Key) && Key != Key.LeftMeta && Key != Key.RightMeta;

        /// <summary>
        /// Whether it is one that a keyboard has. The engine counts one more among them, which is down for as long as an input
        /// method for other scripts is on.
        /// </summary>
#pragma warning disable CS0618 // It warns whoever names that one.
        internal static bool IsKey(Key key) => key != Key.None && key != Key.IMESelected && Enum.IsDefined(typeof(Key), key);
#pragma warning restore CS0618

        public static bool operator ==(KeyOrButton a, KeyOrButton b) => a.Key == b.Key && a.Button == b.Button;

        public static bool operator !=(KeyOrButton a, KeyOrButton b) => !(a == b);

        public override bool Equals(object other) => other is KeyOrButton key && key == this;

        public override int GetHashCode() => Button == null ? (int)Key : -1 - (int)Button.Value;

        /// <summary>
        /// Reads Input System key names and names like "BackButton", any case. What the viewer calls them counts as well, such as "Esc",
        /// "1" and "Mouse 4", as that is what people see.
        /// </summary>
        internal static bool TryParse(string text, out KeyOrButton read)
        {
            string name = text.Trim();
            foreach (MouseButton button in Buttons)
                if (string.Equals(name, Written(button), StringComparison.OrdinalIgnoreCase) || string.Equals(Plain(name), Plain(Numbered(button)), StringComparison.OrdinalIgnoreCase))
                {
                    read = button;
                    return true;
                }
            bool isKey = TryKey(name, out Key key);
            read = key;
            return isKey;
        }

        internal static bool TryKey(string text, out Key key)
        {
            key = Key.None;
            string s = Plain(text);
            // Enum.TryParse also takes numbers and comma lists: "1" would read as Space.
            return s.Length > 0 && char.IsLetter(s[0]) && s.IndexOf(',') < 0
                   && Enum.TryParse(s, true, out key) && IsKey(key) || TryShown(s, out key);
        }

        /// <summary>
        /// The other way round from <see cref="NameOf"/> and <see cref="MarkOf"/>, with a few names that are on many keyboards. Of two keys
        /// with one name it is the left one, or the one that isn't on the number pad. Letters go by their places on a US keyboard, as all
        /// names in the file do.
        /// </summary>
        private static bool TryShown(string text, out Key key)
        {
            key = Key.None;
            foreach (Key marked in Marked)
                if (text == MarkOf(marked))
                    key = marked;
            if (key != Key.None)
                return true;
            if (_shown == null)
            {
                _shown = new Dictionary<string, Key>(StringComparer.OrdinalIgnoreCase) { { "Control", Key.LeftCtrl }, { "Return", Key.Enter }, { "Del", Key.Delete }, { "Ins", Key.Insert } };
                foreach (Key one in (Key[])Enum.GetValues(typeof(Key)))
                    if (IsKey(one) && !_shown.ContainsKey(Plain(NameOf(one))))
                        _shown.Add(Plain(NameOf(one)), one);
            }
            return _shown.TryGetValue(text, out key);
        }

        private static Dictionary<string, Key> _shown;

        /// <summary>"Page Up" is PageUp.</summary>
        private static string Plain(string name) => name.Trim().Replace(" ", "");

        /// <summary>As the settings have it.</summary>
        public override string ToString() => Button != null ? Written(Button.Value) : Written(Key);

        private static string Written(MouseButton button) => button + "Button";

        private static string Numbered(MouseButton button) => "Mouse " + (Array.IndexOf(Buttons, button) + 1);

        /// <summary>A few keys have several names, and which of them the runtime gives is up to it.</summary>
        private static string Written(Key key) => key == Key.RightAlt ? nameof(Key.RightAlt) : key == Key.LeftMeta ? nameof(Key.LeftMeta) : key == Key.RightMeta ? nameof(Key.RightMeta) : key.ToString();

        /// <summary>
        /// What is printed on a key of the keyboard that is used now, or null. The engine names keys by their place on a US
        /// keyboard, and on others something else is there: where that has its M, a French one has a comma.
        /// </summary>
        internal static Func<Key, string> Printed;

        /// <summary>The key as it is printed on a keyboard, short enough for a button, or the number of a mouse button.</summary>
        internal string Hint => Button != null ? Numbered(Button.Value) : PrintOf(Key) ?? MarkOf(Key) ?? NameOf(Key);

        /// <summary>The same with marks in words, for where they stand by themselves: "Comma" is easier to see than ",".</summary>
        internal string Name => Button != null ? Hint : PrintOf(Key) is string print ? WordFor(print) : NameOf(Key);

        /// <summary>
        /// A letter or a mark, for the keys that have those. Null for others, whose names are the same on most keyboards, and when
        /// the keyboard only has a long name for it.
        /// </summary>
        private static string PrintOf(Key key)
        {
            if (!(key >= Key.A && key <= Key.Z || key >= Key.OEM1 && key <= Key.OEM5 || MarkOf(key) != null))
                return null;
            string print = Printed?.Invoke(key)?.Trim();
            return print?.Length == 1 && !char.IsControl(print[0]) ? print.ToUpperInvariant() : null;
        }

        private static string WordFor(string print)
        {
            foreach (Key key in Marked)
                if (MarkOf(key) == print)
                    return NameOf(key);
            return print == ":" ? "Colon" : print;
        }

        private static readonly Key[] Marked =
        {
            Key.Comma, Key.Period, Key.Slash, Key.Backslash, Key.Semicolon, Key.Quote, Key.Backquote, Key.LeftBracket, Key.RightBracket, Key.Minus, Key.Equals,
        };

        /// <summary>What is on a key that has only a mark, or null.</summary>
        private static string MarkOf(Key key)
        {
            switch (key)
            {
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
                default: return null;
            }
        }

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
    }
}
