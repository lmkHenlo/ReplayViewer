using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The engine calls this by itself, whatever goes wrong in the game's own parts.</summary>
    internal sealed class MissedFrames : MonoBehaviour
    {
        private void Update() => Recorder.Current?.CatchUp();
    }
}
