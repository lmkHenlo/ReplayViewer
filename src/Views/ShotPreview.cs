using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The line in the world that shows where a swing goes. It is only shown when the setting says so.</summary>
    internal sealed class ShotPreview : CopiedPart
    {
        /// <summary>The game draws it this much over the ground, in metres.</summary>
        private const float Height = .025f;

        private readonly HoleTimeline _hole;
        private readonly LineRenderer _line;
        private readonly float _length;
        private readonly Vector3[] _points = new Vector3[3];

        internal ShotPreview(ScreenKit kit)
        {
            _hole = kit.Hole;
            SwingTrajectoryPreview original = ScreenCanvas.Find<SwingTrajectoryPreview>();
            // It isn't a part of the display. In something that is off it can't wake up before its script is gone.
            var workshop = new GameObject("Shot preview");
            workshop.SetActive(false);
            Shown = workshop;
            SwingTrajectoryPreview copy = Object.Instantiate(original.gameObject, workshop.transform, false).GetComponent<SwingTrajectoryPreview>();
            _line = ScreenCanvas.Part<LineRenderer>(copy, "lineRenderer");
            _length = ScreenCanvas.Part<float>(copy, "distance");
            Strip.Scripts(workshop, _ => false);
            _line.gameObject.SetActive(true);
            _line.positionCount = _points.Length;
            _line.useWorldSpace = true;
            _line.enabled = true;
            // As SwingTrajectoryPreview turns it, so that the line lies flat.
            _line.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        }

        internal override void Show(int time, bool own)
        {
            PreviewState now = own && Settings.ShowShotPreview.Value ? PreviewState.At(_hole.Screen, time) : default;
            if (!Switch(now.IsShown))
                return;
            _points[0] = now.From + Height * Vector3.up;
            _points[2] = _points[0] + now.Direction * _length;
            _points[1] = Vector3.Lerp(_points[0], _points[2], .5f);
            _line.SetPositions(_points);
        }
    }
}
