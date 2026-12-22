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
    }
}
