using UnityEngine.InputSystem;

namespace ReplayViewer
{
    /// <summary>
    /// Tells the key settings what is printed on the keys of this keyboard, as the game itself asks for its own key pictures
    /// (InputIconCollection). Somebody can switch to another language while a replay is open.
    /// </summary>
    internal static class KeyPrints
    {
        /// <summary>Without it the keys have the names of a US keyboard.</summary>
        private static readonly GuardedStep _look = new GuardedStep("reading what is printed on the keys", LookAgain, () => Use(null, null));
        private static Keyboard _keyboard;
        private static string _layout;

        /// <summary>To be called every frame while keys are named somewhere.</summary>
        internal static void Look() => _look.Run();

        private static void LookAgain()
        {
            Keyboard now = Keyboard.current;
            string layout = now?.keyboardLayout;
            if (!ReferenceEquals(now, _keyboard) || layout != _layout)
                Use(now, layout);
        }

        private static void Use(Keyboard keyboard, string layout)
        {
            _keyboard = keyboard;
            _layout = layout;
            KeyOrButton.Printed = keyboard == null ? null : key => keyboard[key].displayName;
            foreach (KeySetting setting in Settings.AllKeys)
                setting.Rename();
        }
    }
}
