using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The sets of animations that a player's body can use, by name: the usual one, and those for each item and a few
    /// conditions. They all have the same states, so what is recorded fits every one of them.
    /// </summary>
    internal sealed class AnimationSets
    {
        private readonly RuntimeAnimatorController _usual;
        private readonly Dictionary<string, RuntimeAnimatorController> _byName = new Dictionary<string, RuntimeAnimatorController>(FileText.Keys);
        internal readonly Gaps Gaps;

        /// <param name="usual">The one the body comes with.</param>
        internal AnimationSets(RuntimeAnimatorController usual, IEnumerable<RuntimeAnimatorController> others, Gaps gaps)
        {
            _usual = usual;
            Gaps = gaps;
            foreach (RuntimeAnimatorController set in others)
                if (set != null)
                    _byName[set.name] = set;
            if (usual != null)
                _byName[usual.name] = usual;
            _byName[""] = usual;
        }

        /// <summary>The usual one and the game's others. Without those, players still move, but as if they held a club.</summary>
        internal static AnimationSets Collect(RuntimeAnimatorController usual, Gaps gaps)
        {
            var others = new List<RuntimeAnimatorController>();
            if (GameAccess.Works(GameAccess.ShowItems))
                gaps.Try("the animations for items", () => Find(others));
            return new AnimationSets(usual, others, gaps);
        }

        /// <summary>The usual one for a name that is empty or that this version of the game doesn't have.</summary>
        internal RuntimeAnimatorController Get(string name)
        {
            if (_byName.TryGetValue(name, out RuntimeAnimatorController set))
                return set;
            Gaps.Add($"This version of the game has no animations \"{name}\", so the usual ones are shown.");
            _byName.Add(name, _usual);
            return _usual;
        }

        private static void Find(List<RuntimeAnimatorController> into)
        {
            ItemCollection items = GameManager.AllItems;
            for (int i = 0; i < items.Count; i++)
            {
                ItemData item = items.GetItemAtIndex(i);
                into.Add(item.AnimatorOverrideController);
                into.Add(item.AnimatorItemUseOnlyOverrideController);
            }
            ItemSettings settings = GameManager.ItemSettings;
            into.Add(settings.SmokeBombInvisibilityAnimatorController);
            into.Add(settings.JumboBurgerGiantFormAnimatorController);
            into.Add(settings.BurningAnimatorController);
        }
    }
}
