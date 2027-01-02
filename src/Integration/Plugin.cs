using System;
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
        /// <summary>The whole version, by semver.org: a beta has more after the numbers, such as <c>Version + "-beta.2"</c>.</summary>
        public const string Release = Version;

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
                if (!new GuardedStep(GameAccess.Hazards, SpawnerLog.Listen).Run())
                {
                    GameAccess.Lose(GameAccess.Hazards);
                    GameAccess.Lose(GameAccess.ShowHazards);
                }
            Begin(GameAccess.Ice, IceBlocks.Listen);
            Begin(GameAccess.HitTees, HitTees.Listen);
            Begin(GameAccess.Effects, EffectLog.Listen);
            Begin(GameAccess.Storms, EffectLog.ListenToStorms);
            foreach (RigTables.Call call in RigTables.Calls)
                Begin(call.Recording, () => CallLog.Listen(call));
            Begin(GameAccess.Meter, MeterLog.Listen);
            Begin(GameAccess.Marks, MeterLog.ListenToMarks);
            Begin(GameAccess.Feed, EventLog.ListenToFeed);
            Begin(GameAccess.QuickChats, EventLog.ListenToQuickChat);
            Begin(GameAccess.Overhead, EventLog.ListenToOverhead);
            if (GameAccess.Works(GameAccess.Sounds))
                ListenToSounds();
            Begin(GameAccess.Matches, StartRecorder);
            if (GameAccess.Works(GameAccess.Playback) && GameAccess.Works(GameAccess.ReplayList))
                Begin(GameAccess.ReplaysButton, StartMenu);
            if (StartWords.Of(GameAccess.BrokenFeatures) is string trouble)
                MenuNotice.Say(trouble);
            if (Settings.NewProblem() is Exception problem)
            {
                Log.LogWarning($"The settings file couldn't be written ({MessageTally.Causes(problem)}).");
                MenuNotice.Say("Replay Viewer can't write its settings file, so changes to its settings won't last.");
            }
            if (Settings.LostNumberToKeep)
                MenuNotice.Say("ReplaysToKeep in Replay Viewer's settings file can't be read, so all replays are kept.");
            Log.LogInfo($"{Name} {Release} ready");
        }

        /// <summary>Starts a feature, unless this version of the game lacks something for it. One that can't be started is as good as missing.</summary>
        private static void Begin(string feature, Action start)
        {
            if (GameAccess.Works(feature) && !new GuardedStep(feature, start).Run())
                GameAccess.Lose(feature);
        }

        /// <summary>On its own, as this would be needed even for compiling the method that it stands in.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ListenToSounds()
        {
            if (!new GuardedStep(GameAccess.Sounds, SoundLog.Listen, SoundLog.Quit).Run())
                GameAccess.Lose(GameAccess.Sounds);
        }

        private void StartRecorder()
        {
            _recorder = new Recorder();
            // The game calls the last to register first. Registered before anything of the game's is, this one comes after
            // all of them, the camera included.
            BUpdate.RegisterCallback(_recorder);
            Home.AddComponent<MissedFrames>();
        }

        private static void StartMenu() => Home.AddComponent<MenuButton>();

        private void OnDestroy() => _recorder?.Dispose();
    }
}
