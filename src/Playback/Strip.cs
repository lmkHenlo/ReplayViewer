using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Makes a copy of one of the game's things into something to look at. To be done while it is switched off, so that
    /// what goes never wakes up.
    /// </summary>
    internal static class Strip
    {
        /// <summary>Removes the scripts that aren't kept, and all physics.</summary>
        internal static void Scripts(GameObject root, Func<Type, bool> keep)
        {
            // One that another needs can only go after that one has. When a round removes nothing, nothing more can go.
            MonoBehaviour[] scripts = root.GetComponentsInChildren<MonoBehaviour>(true);
            int before;
            do
            {
                before = scripts.Length;
                foreach (MonoBehaviour script in scripts)
                    // Null when its script is missing.
                    if (script != null && !keep(script.GetType()) && !IsNeeded(script))
                        Object.DestroyImmediate(script);
                scripts = root.GetComponentsInChildren<MonoBehaviour>(true);
            } while (scripts.Length < before);

            foreach (Joint joint in root.GetComponentsInChildren<Joint>(true))
                Object.DestroyImmediate(joint);
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
                if (IsNeeded(collider))
                    collider.enabled = false;
                else
                    Object.DestroyImmediate(collider);
            foreach (Rigidbody body in root.GetComponentsInChildren<Rigidbody>(true))
                if (IsNeeded(body))
                    body.isKinematic = true;
                else
                    Object.DestroyImmediate(body);
        }

        /// <summary>Whether something else on the same object says that it can't be without it. Unity keeps it then, and logs an error.</summary>
        private static bool IsNeeded(Component part)
        {
            foreach (Component other in part.GetComponents<Component>())
            {
                if (other == null || ReferenceEquals(other, part))
                    continue;
                foreach (RequireComponent needs in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                    if (Is(part, needs.m_Type0) || Is(part, needs.m_Type1) || Is(part, needs.m_Type2))
                        return true;
            }
            return false;
        }

        private static bool Is(Component part, Type type) => type != null && type.IsInstanceOfType(part);
    }
}
