using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>The holes this version of the game has.</summary>
    internal static class GameHoles
    {
        /// <summary>The hole whose scene has this asset id, or null when the game has none.</summary>
        internal static HoleData Find(string guid)
        {
            foreach (HoleData hole in GameManager.AllCourses.allHoles)
                if (hole != null && hole.Scene != null && hole.Scene.Guid == guid)
                    return hole;
            return null;
        }

        /// <summary>All of them by their scene's asset id, for when many are looked for.</summary>
        internal static Dictionary<string, HoleData> ById()
        {
            var all = new Dictionary<string, HoleData>();
            foreach (HoleData hole in GameManager.AllCourses.allHoles)
                if (hole != null && hole.Scene != null && !string.IsNullOrEmpty(hole.Scene.Guid))
                    all[hole.Scene.Guid] = hole;
            return all;
        }
    }
}
