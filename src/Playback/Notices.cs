using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Tells the player something in one line: on the viewer's panels while they show, else at the bottom left of the screen.
    /// There is one list of lines for both.
    /// </summary>
    internal static class Notices
    {
        /// <summary>Null when there is no screen to write on, as in the tests.</summary>
        internal static NoticeBoard Board;
        private static bool _areOnPanels;
        private const string TooMany = "Not everything in this hole can be shown.";
        private static NoticeLog _said = new NoticeLog();

        /// <summary>The viewer's panels show the lines, so they don't stand at the bottom left as well.</summary>
        internal static bool AreOnPanels
        {
            get => _areOnPanels;
            set
            {
                if (_areOnPanels == value)
                    return;
                _areOnPanels = value;
                // In this frame, or they would be there twice in it, or not at all.
                if (Board is object)
                    Board.Look();
            }
        }

        /// <summary>Shows a line and logs it.</summary>
        internal static void Say(string line)
        {
            Plugin.Log?.LogInfo(line);
            Show(line);
        }

        /// <summary>Shows and logs a line, but only the first with its key since a replay was opened.</summary>
        internal static void SayOnce(string key, string line)
        {
            if (_said.First(key))
                Say(line);
        }

        /// <summary>What was said once may be said again.</summary>
        internal static void NewReplay() => _said = new NoticeLog();

        /// <summary>Says that a feature is missing from a hole. The log has said why, at the start or when it failed.</summary>
        internal static void ShowMissing(string feature) => Show($"Not working in this hole: {feature}.");

        /// <summary>Says that there is more in a hole than is ever shown. Only a file that was made up has that much.</summary>
        internal static void SayTooMany() => SayOnce(TooMany, TooMany);

        /// <summary>Shows a line that is in the log already.</summary>
        internal static void Show(string line) => ShowInstead(null, line);

        /// <summary>Shows a line in place of one that it makes useless, if that is still there. It isn't logged.</summary>
        internal static void ShowInstead(string old, string line)
        {
            if (Board is object)
                Board.Show(line, old);
        }

        /// <summary>Takes a line away that isn't so any more, if it is still there.</summary>
        internal static void Withdraw(string line)
        {
            if (Board is object)
                Board.Withdraw(line);
        }

        /// <summary>The lines to show now, the newest last, and a number that is another one when they are others.</summary>
        internal static IReadOnlyList<string> Now(out int version)
        {
            version = 0;
            return Board is object ? Board.Now(out version) : None;
        }

        private static readonly string[] None = { };

        /// <summary>Nothing is written on the screen until <see cref="Release"/>. What there is to say waits.</summary>
        internal static void Hold()
        {
            if (Board is object)
                Board.Hold();
        }

        /// <summary>What was held back shows, for as long as it would have.</summary>
        internal static void Release()
        {
            if (Board is object)
                Board.Release();
        }
    }

    /// <summary>The lines to show now, the newest last.</summary>
    internal sealed class NoticeList
    {
        private const double Seconds = 6;
        private const int Most = 4;

        private static readonly IReadOnlyList<string> None = new string[0];
        private readonly List<string> _lines = new List<string>();
        /// <summary>When each line goes.</summary>
        private readonly List<double> _ends = new List<double>();
        private bool _isHeld;

        /// <summary>Another number whenever other lines are to be shown.</summary>
        internal int Version { get; private set; }

        /// <summary>None shows until <see cref="Release"/>. The newest wait for that, with those that are there now.</summary>
        internal void Hold(double now)
        {
            At(now);
            _isHeld = true;
            Version++;
        }

        /// <summary>They show again, and each has its full time from now on.</summary>
        internal void Release(double now)
        {
            if (!_isHeld)
                return;
            _isHeld = false;
            Version++;
            for (int i = 0; i < _ends.Count; i++)
                _ends[i] = now + Seconds;
        }

        /// <param name="instead">A line that goes for it, if it is still there.</param>
        internal void Add(string line, double now, string instead = null)
        {
            if (string.IsNullOrEmpty(line))
                return;
            if (instead != line)
                Remove(instead);
            int at = _lines.IndexOf(line);
            if (at < 0)
            {
                at = _lines.Count;
                _lines.Add(line);
                _ends.Add(0);
            }
            _ends[at] = now + Seconds;
            Version++;
            if (_lines.Count > Most)
                RemoveAt(0);
        }

        internal void Remove(string line)
        {
            int at = _lines.IndexOf(line);
            if (at >= 0)
                RemoveAt(at);
        }

        internal IReadOnlyList<string> At(double now)
        {
            if (_isHeld)
                return None;
            for (int i = _lines.Count - 1; i >= 0; i--)
                if (_ends[i] <= now)
                    RemoveAt(i);
            return _lines;
        }

        private void RemoveAt(int at)
        {
            Version++;
            _lines.RemoveAt(at);
            _ends.RemoveAt(at);
        }
    }

    /// <summary>
    /// Has the lines at the bottom left: in the viewer's look, or in plain boxes while the game's letters can't be had. It is
    /// switched off while there are none, so it costs nothing in a match.
    /// </summary>
    internal sealed class NoticeBoard : MonoBehaviour
    {
        /// <summary>Lines of text that fit on the screen's height in the plain boxes, so that they are as readable on a bigger one.</summary>
        private const float LinesOnScreen = 45;
        /// <summary>How much of the screen's width a plain one may take before it goes on below.</summary>
        private const float Widest = 0.6f;
        /// <summary>Seconds until the game's texts are looked through for its letters again.</summary>
        private const double BetweenLooks = 1;

        private readonly NoticeList _list = new NoticeList();
        private readonly GUIContent _text = new GUIContent();
        private GUIStyle _style;
        private NoticeCanvas _canvas;
        /// <summary>The lines are seen on the canvas, so the plain boxes aren't drawn.</summary>
        private bool _isOnCanvas;
        /// <summary>It failed, so there are only plain boxes until the game is started again.</summary>
        private bool _cantUseCanvas;
        private double _nextLook;

        internal void Show(string line, string instead)
        {
            _list.Add(line, Time.realtimeSinceStartupAsDouble, instead);
            enabled = true;
            // Right away, or a line that comes late in a frame would be in a plain box for the rest of it.
            Look();
        }

        internal void Withdraw(string line)
        {
            _list.Remove(line);
            Look();
        }

        internal void Hold()
        {
            _list.Hold(Time.realtimeSinceStartupAsDouble);
            Look();
        }

        internal void Release()
        {
            _list.Release(Time.realtimeSinceStartupAsDouble);
            // With nothing to draw it has switched itself off meanwhile.
            enabled = true;
            Look();
        }

        internal IReadOnlyList<string> Now(out int version)
        {
            IReadOnlyList<string> lines = _list.At(Time.realtimeSinceStartupAsDouble);
            version = _list.Version;
            return lines;
        }

        private void Awake()
        {
            Notices.Board = this;
            useGUILayout = false;
            enabled = false;
        }

        private void OnDestroy()
        {
            Notices.Board = null;
            LetGoOfCanvas();
        }

        private void LateUpdate() => Look();

        /// <summary>Shows what there is to show now.</summary>
        internal void Look()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            IReadOnlyList<string> lines = _list.At(now);
            if (lines.Count == 0)
                enabled = false;
            bool isOnCanvas = false;
            if (!_cantUseCanvas)
                try
                {
                    isOnCanvas = Draw(lines.Count > 0 && !Notices.AreOnPanels ? lines : None, now);
                }
                catch (Exception e)
                {
                    _cantUseCanvas = true;
                    Plugin.Log?.LogWarning($"The mod's messages are in plain boxes until the game is started again, as the viewer's look for them failed ({MessageTally.Causes(e)}).\n{e.StackTrace}");
                    LetGoOfCanvas();
                }
            _isOnCanvas = isOnCanvas;
        }

        private static readonly string[] None = { };

        /// <summary>On its own, as what the canvas is made of can be missing in another version of the game.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool Draw(IReadOnlyList<string> lines, double now)
        {
            if (lines.Count == 0)
            {
                _canvas?.Hide();
                return false;
            }
            bool mayLook = now >= _nextLook;
            if (mayLook)
                _nextLook = now + BetweenLooks;
            _canvas ??= new NoticeCanvas();
            return _canvas.Show(lines, _list.Version, mayLook);
        }

        private void LetGoOfCanvas()
        {
            try
            {
                _canvas?.LetGo();
            }
            catch (Exception)
            {
                // Why it failed is in the log already.
            }
            _canvas = null;
        }

        private void OnGUI()
        {
            if (_isOnCanvas || Notices.AreOnPanels || Event.current.type != EventType.Repaint)
                return;
            IReadOnlyList<string> lines = _list.At(Time.realtimeSinceStartupAsDouble);
            int size = Mathf.RoundToInt(Screen.height / LinesOnScreen), gap = size / 2;
            if (_style == null || _style.fontSize != size)
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = size,
                    padding = new RectOffset(gap, gap, gap / 2, gap / 2),
                    wordWrap = true,
                    // Names from a file can hold tags, which must stay text.
                    richText = false,
                    normal = { textColor = Color.white },
                };

            float bottom = Screen.height - 2 * gap;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                _text.text = lines[i];
                // One more, as rounding could make the last word wrap.
                float width = Mathf.Min(_style.CalcSize(_text).x + 1, Screen.width * Widest);
                float height = _style.CalcHeight(_text, width);
                var place = new Rect(2 * gap, bottom - height, width, height);
                GUI.DrawTexture(place, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.8f), 0, 0);
                GUI.Label(place, _text, _style);
                bottom -= height + gap / 2;
            }
        }
    }
}
