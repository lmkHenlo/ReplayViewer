using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// Keeps everything of the main menu that is below the list from being drawn, other mods' buttons among it, so that only
    /// the scenery behind the menu is seen. Nothing is switched off or moved: each part gets a script of the engine's that makes
    /// it clear, and loses it again.
    /// </summary>
    internal sealed class HiddenMenu
    {
        private readonly Transform _list;
        private readonly HashSet<CanvasGroup> _ours = new HashSet<CanvasGroup>();
        /// <summary>What had such a script already and draws something itself, with what its owner has set it to last.</summary>
        private readonly Dictionary<CanvasGroup, float> _theirs = new Dictionary<CanvasGroup, float>();

        internal HiddenMenu(Transform list) => _list = list;

        /// <summary>To be called every frame, as something can come on, or be added by another mod.</summary>
        internal void Look()
        {
            // What comes after the list is drawn over it, and is meant to be, as the game's message of the day.
            int below = _list.GetSiblingIndex();
            for (int i = 0; i < below; i++)
                Hide(_list.parent.GetChild(i));
        }

        private void Hide(Transform part)
        {
            if (!part.gameObject.activeSelf)
                return;
            if (!part.TryGetComponent(out CanvasGroup group))
            {
                group = part.gameObject.AddComponent<CanvasGroup>();
                _ours.Add(group);
            }
            else if (!_ours.Contains(group))
            {
                if (part.TryGetComponent(out Graphic _))
                {
                    // It was made clear here, so whatever else it is comes from its owner.
                    if (group.alpha != 0)
                        _theirs[group] = group.alpha;
                }
                else
                {
                    // The menu's animation may be setting it: what is in it is hidden instead.
                    for (int i = 0; i < part.childCount; i++)
                        Hide(part.GetChild(i));
                    return;
                }
            }
            if (group.alpha != 0)
                group.alpha = 0;
        }

        /// <summary>All is as it was. It can be called at any time, also when the menu is going.</summary>
        internal void PutBack()
        {
            foreach (CanvasGroup group in _ours)
                if (group != null)
                {
                    // It goes only at the end of the frame.
                    group.alpha = 1;
                    Object.Destroy(group);
                }
            _ours.Clear();
            foreach (KeyValuePair<CanvasGroup, float> one in _theirs)
                if (one.Key != null)
                    one.Key.alpha = one.Value;
            _theirs.Clear();
        }
    }
}
