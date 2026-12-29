using System.Collections.Generic;
using System.IO;
using Mirror;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Writes the check report of a replay that is watched: when it closes, and again once the menu has been back for a
    /// moment, with what is left over. It outlives the replay for that.
    /// </summary>
    internal sealed class WatchReporter : MonoBehaviour
    {
        private const float Settled = 2;

        /// <summary>Every double, ball and other model that was made.</summary>
        private readonly List<GameObject> _made = new List<GameObject>();
        private Reports _to;
        /// <summary>Of the replay's file. Those of the reports begin with it.</summary>
        private string _name;
        private bool _closed;
        /// <summary>The menu was there without a loading screen. One that comes up after that isn't the replay's.</summary>
        private bool _wasClear;
        private double _since = -1;

        internal WatchReport Report { get; private set; }

        /// <summary>Null when reports are off.</summary>
        internal static WatchReporter Begin(string file)
        {
            if (!Settings.ReportsOn)
                return null;
            var reporter = Plugin.Home.AddComponent<WatchReporter>();
            reporter._to = new Reports(Path.Combine(Recorder.Folder, Reports.FolderName));
            reporter._name = file;
            string game = "?";
            new GuardedStep("reading the game's version", () => game = GameVersionLabel.GetVersion()).Run();
            reporter.Report = new WatchReport(file, Plugin.Build, game) { ChangedSettings = Settings.Changed };
            foreach (string feature in GameAccess.BrokenFeatures)
                reporter.Report.Off(feature + " (not in this version of the game)");
            return reporter;
        }

        internal void Made(GameObject model) => _made.Add(model);

        /// <summary>The replay is over.</summary>
        /// <param name="joining">The menu goes on to join a lobby, so it can't be looked at.</param>
        internal void Close(bool joining)
        {
            _closed = true;
            WriteSheet();
            if (joining)
                End("Closed to join a lobby.");
            else
                Write("Closed.");
        }

        private void Awake() => Application.logMessageReceived += OnUnityMessage;

        private void OnDestroy() => Application.logMessageReceived -= OnUnityMessage;

        private void Update()
        {
            _to.Look();
            if (!_closed)
                return;
            bool isLoading = LoadingScreen.IsVisible;
            if (NetworkClient.active || NetworkServer.active || ViewerSession.Current is object || isLoading && _wasClear)
            {
                End("Closed. Something else began before the menu could be looked at.");
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            _wasClear |= !isLoading && SingletonBehaviour<MainMenu>.HasInstance;
            if (!SingletonBehaviour<MainMenu>.HasInstance)
                _since = -1;
            else if (_since < 0)
                _since = now;
            else if (now - _since >= Settled)
                End(LeftOver());
        }

        private string LeftOver()
        {
            var left = new List<string>();
            if (LoadingScreen.IsVisible)
                left.Add("the loading screen");
            if (IngameSceneBootstrap.HasInstance)
                left.Add("the hole's scene");
            if (SingletonNetworkBehaviour<CourseManager>.HasInstance)
                left.Add("its course manager");
            if (SingletonBehaviour<CameraModuleController>.HasInstance)
                left.Add("its camera controller");
            if (GameAccess.Works(GameAccess.ShowScreenEffects) && IsScreenCovered())
                left.Add("an effect over the screen");
            int alive = _made.FindAll(model => model != null).Count;
            if (alive > 0)
                left.Add($"{alive} of {_made.Count} players, balls and objects");
            return "Back in the menu: " + (left.Count == 0 ? "clean." : "left over are " + string.Join(", ", left) + ".");
        }

        /// <summary>A method of its own, as an update could take the types away.</summary>
        private static bool IsScreenCovered() => ScreenEffects.IsAnyOn;

        private void End(string line)
        {
            Write(line);
            Destroy(this);
        }

        private void Write(string line)
        {
            Report.End = line;
            _to.Write(_name + Reports.Watched, Report.Text());
        }

        /// <summary>Once, as nothing comes to it any more. Without a portrait, one from an earlier time goes, as it isn't of this report.</summary>
        private void WriteSheet()
        {
            PortraitSheet sheet = Report.Sheet;
            Report.Sheet = null;
            _to.Write(_name + Reports.Portraits, () => sheet?.Png());
        }

        private void OnUnityMessage(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                Report?.Errors.Add(message, stackTrace);
        }
    }
}
