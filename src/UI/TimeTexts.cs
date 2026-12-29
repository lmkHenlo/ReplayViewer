using TMPro;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The time and how long the hole is, as two texts beside each other. They are written anew only when they change.</summary>
    internal sealed class TimeTexts
    {
        internal readonly TextMeshProUGUI Now, Length;
        private readonly PanelKit _kit;
        private readonly TextLook _nowLook, _lengthLook;
        private int _shownSecond = -1, _shownLength = -1;

        /// <summary>As wide as the time ever gets in this hole, so that what is beside it doesn't move with every second.</summary>
        internal float NowWidth { get; private set; }
        internal float LengthWidth { get; private set; }

        internal TimeTexts(PanelKit kit, Transform within, TextLook now, TextLook length)
        {
            _kit = kit;
            _nowLook = now;
            _lengthLook = length;
            Now = UiKit.Label("Time", within, default, now);
            Length = UiKit.Label("Length", within, default, length);
        }

        /// <summary>The next <see cref="Show"/> says that they are to be put in their places.</summary>
        internal void Forget() => _shownLength = -1;

        /// <returns>Whether their widths are others, so that they have to be put in their places.</returns>
        internal bool Show(Transport clock)
        {
            int second = (int)clock.Time / Ticks.PerSecond;
            if (second != _shownSecond)
            {
                _shownSecond = second;
                Now.text = TimelineLayout.Clock((int)clock.Time);
            }
            if (clock.Length == _shownLength)
                return false;
            _shownLength = clock.Length;
            string length = TimelineLayout.Clock(clock.Length);
            Length.text = "/ " + length;
            NowWidth = _kit.WidthOf(_nowLook, Widest(length));
            LengthWidth = _kit.WidthOf(_lengthLook, Length.text);
            return true;
        }

        /// <summary>Where these two end in the bar, for a hole of that length.</summary>
        internal static float EndInBar(PanelKit kit, int length, float height)
        {
            string all = TimelineLayout.Clock(length);
            return ViewerLook.Length(kit.WidthOf(ViewerLook.NowText, Widest(all)), kit.WidthOf(ViewerLook.LengthText, "/ " + all), height).Right;
        }

        /// <summary>A 0 is the widest of the digits.</summary>
        private static string Widest(string clock)
        {
            char[] all = clock.ToCharArray();
            for (int i = 0; i < all.Length; i++)
                if (char.IsDigit(all[i]))
                    all[i] = '0';
            return new string(all);
        }
    }

    /// <summary>The time by itself at the top right, while the panels are hidden and the setting asks for it.</summary>
    internal sealed class TimeAlone : ViewerPanel
    {
        private readonly PanelBox _box;
        private readonly TimeTexts _time;
        private float _width;
        private Place _at;

        internal TimeAlone(PanelKit kit, ViewerSession session) : base("Time alone", kit, session)
        {
            _box = new PanelBox(kit, "Background", Part, ViewerLook.Radius);
            _time = new TimeTexts(kit, _box.Part, ViewerLook.NowAloneText, ViewerLook.LengthAloneText);
        }

        internal override bool IsWanted => Session.Shows.HasTimeAlone && Settings.ShowTime.Value;

        internal override Place Covered => _at;

        internal override void Lay(float width, float height)
        {
            _width = width;
            _time.Forget();
        }

        private protected override void Update()
        {
            if (_time.Show(Session.Clock))
            {
                _box.Put(_at = ViewerLook.TimeAlone(_time.NowWidth, _time.LengthWidth, _width));
                UiKit.PutText(_time.Now, ViewerLook.NowAlone(_time.NowWidth));
                UiKit.PutText(_time.Length, ViewerLook.LengthAlone(_time.NowWidth, _time.LengthWidth));
            }
            if (!IsStale)
                return;
            _box.Colour = Palette.Ground;
            _time.Now.color = Palette.Text;
            _time.Length.color = Palette.Dim;
        }
    }
}
