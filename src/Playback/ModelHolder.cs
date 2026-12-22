using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// What the game's models are copied under. It is switched off, so none of the game's scripts on a copy ever wakes up
    /// before they are taken off it: one that did would do something when it goes, such as breaking with an effect. It is in
    /// the hole's scene.
    /// </summary>
    internal sealed class ModelHolder
    {
        private GameObject _holder;

        /// <summary>A copy that is off itself as well, so that what is copied from it can be got ready before it wakes up.</summary>
        internal GameObject Copy(GameObject model)
        {
            if (_holder == null)
            {
                _holder = new GameObject("Replay models");
                _holder.SetActive(false);
            }
            GameObject copy = Object.Instantiate(model, _holder.transform);
            copy.SetActive(false);
            return copy;
        }

        internal void Clear()
        {
            if (_holder != null)
                Object.Destroy(_holder);
        }
    }
}
