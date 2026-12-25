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
