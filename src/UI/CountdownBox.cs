using TMPro;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The seconds that were left for the hole, in the middle under the players. While the panels are hidden the game's own sign
    /// shows in its place.
    /// </summary>
    internal sealed class CountdownBox : ViewerPanel
    {
        private readonly ScreenTrack _screen;
        private readonly int _urgentFrom;
        private readonly PanelBox _box;
        private readonly TextMeshProUGUI _seconds, _overtime;
        private readonly float _overtimeWidth;
        private EndCountdown _now;
        private float _width;
        private Place _at;
        /// <summary>What it says. Below 0 when that isn't laid out for this screen yet.</summary>
        private int _shown = -1;
        private bool _shownOvertime;

        internal CountdownBox(PanelKit kit, ViewerSession session) : base("Countdown", kit, session)
        {
            _screen = session.Hole.Screen;
            _urgentFrom = EndCountdown.IsIn(_screen) ? CountdownSign.UrgentFrom() : 0;
            _box = new PanelBox(kit, "Background", Part, ViewerLook.Radius);
            _seconds = UiKit.Label("Seconds", _box.Part, default, ViewerLook.CountdownText);
            _overtime = UiKit.Label("Overtime", _box.Part, default, ViewerLook.OvertimeText, "Overtime");
            _overtimeWidth = kit.WidthOf(ViewerLook.OvertimeText, _overtime.text);
        }

        internal override bool IsWanted
        {
            get
            {
                _now = base.IsWanted && Settings.ShowCountdown.Value ? EndCountdown.At(_screen, (int)Session.Clock.Time, _urgentFrom) : default;
                return _now.IsShown;
            }
        }

        internal override Place Covered => _at;

        internal override void Lay(float width, float height)
        {
            _width = width;
            _shown = -1;
        }

        private protected override void Update()
        {
            if (_now.Seconds != _shown || _now.IsOvertime != _shownOvertime)
            {
                _shown = _now.Seconds;
                _shownOvertime = _now.IsOvertime;
                _seconds.text = _shown.ToString();
                // As wide as the widest digits, or it would change with every second.
                float number = Kit.WidthOf(ViewerLook.CountdownText, new string('0', _seconds.text.Length));
                _box.Put(_at = ViewerLook.Countdown(number, _shownOvertime ? _overtimeWidth : 0, _width));
                UiKit.PutText(_seconds, ViewerLook.CountdownNumber(_at));
                PanelBox.Switch(_overtime, _shownOvertime);
                UiKit.PutText(_overtime, ViewerLook.CountdownWord(_at));
            }
            _seconds.color = _now.IsUrgent ? Palette.Hit : Palette.Text;
            if (!IsStale)
                return;
            _box.Colour = Palette.Ground;
            _overtime.color = Palette.Dim;
        }

        internal override int At(Vector2 at) => _at.Contains(at) ? Itself : Nothing;
    }
}
