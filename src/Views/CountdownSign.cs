using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;

namespace ReplayViewer
{
    /// <summary>
    /// The game's own countdown to the end of the hole, where the game has it. It is only shown while the viewer's panels are
    /// away: they have one of their own.
    /// </summary>
    internal sealed class CountdownSign : CopiedPart
    {
        /// <summary>What counts as the last seconds when the game can't be asked.</summary>
        private const int UsualUrgent = 10;

        private readonly ScreenTrack _screen;
        private readonly TextMeshProUGUI _time;
        private readonly GameObject _overtime;
        private readonly int _urgentFrom;
        private readonly float _popFactor;
        private readonly Ease _pop;
        private readonly Color _usual, _urgent;
        private int _shown = -1;

        internal CountdownSign(ScreenKit kit)
        {
            _screen = kit.Hole.Screen;
            MatchEndCountdown original = ScreenCanvas.Find<MatchEndCountdown>(), copy = kit.Canvas.Copy(original);
            Shown = copy.gameObject;
            _time = ScreenCanvas.Part<TextMeshProUGUI>(copy, "time");
            _overtime = ScreenCanvas.Part<GameObject>(copy, "overtimeLabel");
            if (!_time.transform.IsChildOf(copy.transform) || !_overtime.transform.IsChildOf(copy.transform))
                throw new System.InvalidOperationException("The game's countdown isn't all in one part.");
            _urgentFrom = ScreenCanvas.Part<int>(copy, "preOvertimeUrgencyThreshold");
            _popFactor = ScreenCanvas.Part<float>(copy, "urgencyPopSizeFactor");
            _pop = new Ease(ScreenCanvas.Part<float>(copy, "urgencyPopDuration"), EaseKind.In);
            _usual = _time.color;
            _urgent = ScreenCanvas.Part<Color>(copy, "urgencyColor");
            // The game only writes it once it shows, which it never does here, and its script goes.
            foreach (LocalizeStringEvent words in _overtime.GetComponentsInChildren<LocalizeStringEvent>(true))
                if (words.TryGetComponent(out TMP_Text label) && words.StringReference?.IsEmpty == false)
                    label.text = words.StringReference.GetLocalizedString();
            Transform within = original.transform.parent;
            bool isOnDisplay = kit.Canvas.Has(within);
            kit.Canvas.Show(Shown, isOnDisplay ? within : kit.Canvas.Original, isOnDisplay ? original.transform.GetSiblingIndex() : int.MaxValue);
            _time.gameObject.SetActive(true);
            Shown.SetActive(false);
        }

        /// <summary>So many seconds stand out in the game, and less.</summary>
        internal static int UrgentFrom()
        {
            int from = UsualUrgent;
            if (GameAccess.Works(GameAccess.ShowCountdown))
                new GuardedStep(GameAccess.ShowCountdown, () => from = AskGame()).Run();
            return from;
        }

        private static int AskGame()
        {
            // A hole without one is no reason to do without it in the others.
            MatchEndCountdown[] all = Object.FindObjectsByType<MatchEndCountdown>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return all.Length > 0 ? ScreenCanvas.Part<int>(all[0], "preOvertimeUrgencyThreshold") : UsualUrgent;
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            EndCountdown now = EndCountdown.At(_screen, time, _urgentFrom);
            if (!Switch(whose.IsOn && now.IsShown))
                return;
            if (now.Seconds != _shown)
                _time.text = (_shown = now.Seconds).ToString();
            _time.color = now.IsUrgent ? _urgent : _usual;
            _time.transform.localScale = Vector3.one * now.Pop(_popFactor, _pop);
            if (_overtime.activeSelf != now.IsOvertime)
                _overtime.SetActive(now.IsOvertime);
        }
    }
}
