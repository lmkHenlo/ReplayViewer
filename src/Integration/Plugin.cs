using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace ReplayViewer
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.lmkhenlo.replayviewer";
        public const string Name = "Replay Viewer";
        /// <summary>What BepInEx is told. It takes numbers only, and doesn't load a plugin with anything else in it.</summary>
        public const string Version = "0.1.0";
        /// <summary>The whole version, by semver.org: before a release it says which beta this is.</summary>
        public const string Release = Version + "-beta.2";

        /// <summary>The same with the label of a test build.</summary>
        internal static readonly string Build = TestBuild.Name(Release, TestBuild.Label(typeof(Plugin).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()));

        internal static ManualLogSource Log;
        internal static Harmony Harmony;
        /// <summary>What the mod's own components go on. It stays when scenes change.</summary>
        internal static GameObject Home;

        private Recorder _recorder;

        private void Awake()
        {
            Log = Logger;
            if (Build != Release)
                Log.LogInfo($"ReplayViewer {Build}");
            Harmony = new Harmony(Guid);
            Home = gameObject;
            Settings.Bind(Config);
            GameAccess.Init();
            Home.AddComponent<NoticeBoard>();
            // These only listen, from before the first scene on. A replay needs the first of them, too.
            if (GameAccess.Works(GameAccess.Hazards) || GameAccess.Works(GameAccess.ShowHazards))
                new GuardedStep(GameAccess.Hazards, SpawnerLog.Listen).Run();
            if (GameAccess.Works(GameAccess.Ice))
                new GuardedStep(GameAccess.Ice, IceBlocks.Listen).Run();
            if (GameAccess.Works(GameAccess.HitTees))
                new GuardedStep(GameAccess.HitTees, HitTees.Listen).Run();
            if (GameAccess.Works(GameAccess.Effects))
                new GuardedStep(GameAccess.Effects, EffectLog.Listen).Run();
            if (GameAccess.Works(GameAccess.Storms))
                new GuardedStep(GameAccess.Storms, EffectLog.ListenToStorms).Run();
            foreach (RigTables.Call call in RigTables.Calls)
                if (GameAccess.Works(call.Recording))
                    new GuardedStep(call.Recording, () => CallLog.Listen(call)).Run();
            if (GameAccess.Works(GameAccess.Meter))
                new GuardedStep(GameAccess.Meter, MeterLog.Listen).Run();
            if (GameAccess.Works(GameAccess.Feed))
                new GuardedStep(GameAccess.Feed, EventLog.ListenToFeed).Run();
            if (GameAccess.Works(GameAccess.QuickChats))
                new GuardedStep(GameAccess.QuickChats, EventLog.ListenToQuickChat).Run();
            if (GameAccess.Works(GameAccess.Overhead))
                new GuardedStep(GameAccess.Overhead, EventLog.ListenToOverhead).Run();
            if (GameAccess.Works(GameAccess.Sounds))
                ListenToSounds();
            new GuardedStep(GameAccess.Matches, StartRecorder).Run();
            new GuardedStep(GameAccess.ReplaysButton, StartMenu).Run();
            Log.LogInfo($"{Name} {Release} ready");
        }

        /// <summary>On its own, as this would be needed even for compiling the method that it stands in.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ListenToSounds() => new GuardedStep(GameAccess.Sounds, SoundLog.Listen, SoundLog.Quit).Run();

        private void StartRecorder()
        {
            if (!GameAccess.Works(GameAccess.Matches))
                return;
            _recorder = new Recorder();
            // The game calls the last to register first. Registered before anything of the game's is, this one comes after
            // all of them, the camera included.
            BUpdate.RegisterCallback(_recorder);
        }

        private static void StartMenu()
        {
            if (GameAccess.Works(GameAccess.Playback) && GameAccess.Works(GameAccess.ReplaysButton) && GameAccess.Works(GameAccess.ReplayList))
                Home.AddComponent<MenuButton>();
        }

        private void OnDestroy() => _recorder?.Dispose();
    }
}
