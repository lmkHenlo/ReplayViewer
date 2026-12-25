using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// While a camera's flash blinds you, the game's display goes and comes back as the flash fades. So does what is ours of it.
    /// </summary>
    internal sealed class DisplayFade : ScreenPart
    {
        private readonly HoleTimeline _hole;
        private readonly CanvasGroup _display;

        internal DisplayFade(ScreenKit kit)
        {
            _hole = kit.Hole;
            var faded = ScreenCanvas.Part<CanvasGroup>(ScreenCanvas.Find<HudManager>(), "canvasGroup");
            _display = kit.Canvas.Group(faded.transform);
        }

        // In other views as well: what still shows there isn't to stay faded.
        internal override void Show(int time, in WhoseScreen whose) => _display.alpha = whose.IsExact ? ScreenTints.At(_hole.Screen, time).Display : 1;

        internal override void LetGo()
        {
            if (_display != null)
                _display.alpha = 1;
        }
    }
}
