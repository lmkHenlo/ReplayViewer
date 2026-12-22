using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ReplayViewer
{
    /// <summary>F9 on the main menu opens the newest replay, for as long as there is no list to pick one from.</summary>
    internal sealed class NewestReplay : MonoBehaviour
    {
        private void Update()
        {
            if (SingletonBehaviour<MainMenu>.HasInstance && Keyboard.current?.f9Key.wasPressedThisFrame == true)
                Open();
        }

        internal static void Open()
        {
            FileInfo newest = null;
            var folder = new DirectoryInfo(Recorder.Folder);
            if (folder.Exists)
                foreach (FileInfo file in folder.GetFiles("*" + ReplayNames.Extension))
                    if (newest == null || file.LastWriteTimeUtc > newest.LastWriteTimeUtc)
                        newest = file;
            if (newest == null)
                Notices.Say("No replays yet.");
            else
                ViewerSession.Open(newest.FullName);
        }
    }
}
