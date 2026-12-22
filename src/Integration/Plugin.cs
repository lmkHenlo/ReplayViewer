using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace ReplayViewer
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.lmkhenlo.replayviewer";
        public const string Name = "Replay Viewer";
        /// <summary>The only place the version is written; AssemblyInfo.cs uses it.</summary>
        public const string Version = "0.1.0";

        internal static ManualLogSource Log;
        internal static Harmony Harmony;

        private Recorder _recorder;

        private void Awake()
        {
            Log = Logger;
            Harmony = new Harmony(Guid);
            Settings.Bind(Config);
            GameAccess.Init();
            gameObject.AddComponent<NoticeBoard>();
            new GuardedStep(GameAccess.Matches, StartRecorder).Run();
            Log.LogInfo($"{Name} {Version} ready");
        }

        private void StartRecorder()
        {
            if (!GameAccess.Works(GameAccess.Matches))
                return;
            _recorder = new Recorder();
            // The game calls the last to register first. Registered before anything of the game's is, this one comes after
            // all of them, the camera included.
            BUpdate.RegisterCallback(_recorder);
        }

        private void OnDestroy() => _recorder?.Dispose();
    }
}
