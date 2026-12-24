using System.Runtime.CompilerServices;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// The stars over someone who is knocked out. The game copies them from one that is off, one for each second that it
    /// lasts, so its prefab has none. A model gets enough of them when it is made, made and named as the game does it, so
    /// that each has the number that it has in recordings.
    /// </summary>
    internal static class StarModels
    {
        /// <summary>A knockout lasts 3 seconds. Of one with more stars than this, which only a changed game can have, the rest are missing.</summary>
        internal const int Most = 6;

        private const string Script = "KnockedOutVfx";

        /// <summary>Whether that is the effect with the stars.</summary>
        internal static bool AreOn(GameObject model) => GameAccess.TypeOf(Script) is System.Type script && model.TryGetComponent(script, out Component _);

        /// <summary>To be called while the model is off, and before its parts are looked at.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Add(GameObject model)
        {
            var effect = model.GetComponent<KnockedOutVfx>();
            GameObject star = GameAccess.StarFields.Template(effect).gameObject;
            Transform container = GameAccess.StarFields.Container(effect);
            for (int i = 0; i < Most; i++)
                Object.Instantiate(star, container);
            // It is only there to be copied, and the game switches it off.
            star.SetActive(false);
        }
    }
}
