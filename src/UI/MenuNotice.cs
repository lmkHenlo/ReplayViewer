using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Says something once the main menu is there. Before it, the game shows its own pictures, and a line would be gone before
    /// anybody could read it. It goes when it has nothing more to say.
    /// </summary>
    internal sealed class MenuNotice : MonoBehaviour
    {
        /// <summary>Seconds after the menu has come up, and how long to wait for one that never does.</summary>
        private const float Settled = 1, Longest = 60;

        private static MenuNotice _current;
        private readonly List<string> _lines = new List<string>();
        private float _began = -1, _menuSince = -1;

        /// <summary>It is logged right away.</summary>
        internal static void Say(string line)
        {
            Plugin.Log?.LogWarning(line);
            if (Plugin.Home == null)
                return;
            if (_current == null)
                _current = Plugin.Home.AddComponent<MenuNotice>();
            _current._lines.Add(line);
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (_began < 0)
                _began = now;
            if (!IsMenu())
                _menuSince = -1;
            else if (_menuSince < 0)
                _menuSince = now;
            if (now - _began < Longest && (_menuSince < 0 || now - _menuSince < Settled))
                return;
            foreach (string line in _lines)
                Notices.Show(line);
            _current = null;
            Destroy(this);
        }

        /// <summary>A game without the menu that the mod knows is one of the reasons to say something.</summary>
        private static bool IsMenu()
        {
            try
            {
                return HasMenu();
            }
            catch (Exception)
            {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool HasMenu() => SingletonBehaviour<MainMenu>.HasInstance;
    }
}
