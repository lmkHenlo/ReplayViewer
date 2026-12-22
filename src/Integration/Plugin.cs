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

        private void Awake()
        {
            Log = Logger;
            Harmony = new Harmony(Guid);
            Settings.Bind(Config);
            GameAccess.Init();
            Log.LogInfo($"{Name} {Version} ready");
        }
    }
}
