using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Adds the Replays button to the main menu each time that comes up, and keeps the column in shape when another mod adds
    /// a button. It stays on the mod's own object, and looks after what the list has going on in the background.
    /// </summary>
    internal sealed class MenuButton : MonoBehaviour
    {
        private const string Text = "Replays";
        private const string Failure = "The Replays button couldn't be added to the main menu.";
        /// <summary>Seconds between two looks at the column.</summary>
        private const float Pause = 1;

        /// <summary>What the menu's column was like before anyone changed it. Null while there is no menu.</summary>
        private static ButtonColumn _column;
        private static MainMenu _columnOf;

        private GuardedStep _adding, _fitting;
        private MainMenu _menu;
        private float _next;

        /// <summary>Null when the button can't be there, and so nobody looks after the list either.</summary>
        internal static MenuButton Current { get; private set; }

        /// <summary>None of the menu's screens and no message is open.</summary>
        internal static bool IsMenuOnTop => _column != null && _column.IsOnTop;

        private void Awake()
        {
            Current = this;
            _adding = new GuardedStep(GameAccess.ReplaysButton, Add, GiveUp);
            MenuPatches.Watch();
        }

        private static void GiveUp()
        {
            Current = null;
            Notices.Say(Failure);
        }

        private void OnDestroy() => Current = null;

        /// <summary>The menu wakes up: nobody has touched it yet.</summary>
        internal static void Read(MainMenu menu)
        {
            _column = null;
            _columnOf = menu;
            _column = new ButtonColumn(menu);
        }

        private void Update()
        {
            ReplayListScreen.Look();
            if (!SingletonBehaviour<MainMenu>.HasInstance)
            {
                _menu = null;
                _column = null;
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (!ReferenceEquals(_menu, SingletonBehaviour<MainMenu>.Instance))
            {
                _menu = SingletonBehaviour<MainMenu>.Instance;
                // Each menu is another one: what failed in the last doesn't have to in this.
                _fitting = new GuardedStep("fitting the main menu's buttons", () => _column.Fit(), () => _column?.PutBack());
                _adding.Run();
            }
            else if (now < _next)
                return;
            _next = now + Pause;
            if (!_adding.Off)
                _fitting.Run();
        }

        private void Add()
        {
            if (_column == null || !ReferenceEquals(_columnOf, _menu))
                Read(_menu);
            UiKit.Capture(_menu);
            _column.Add(Text, () => ReplayListScreen.Open());
        }
    }
}
