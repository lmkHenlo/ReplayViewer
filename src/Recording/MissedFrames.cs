using System.Collections;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The engine goes on with this by itself, whatever goes wrong in the game's own parts.</summary>
    internal sealed class MissedFrames : MonoBehaviour
    {
        private IEnumerator Start()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                Recorder.Current?.CatchUp();
            }
        }
    }
}
