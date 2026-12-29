using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Moves a part of the copied display out of the way while the viewer's panels show, and back. It goes by where a point of
    /// it is at the moment, so it gets to the same place on a screen of any shape, whatever the game's own numbers are and
    /// whenever the engine lays out what is in it.
    /// </summary>
    internal sealed class MovedPart
    {
        /// <summary>So far off is left as it is, in the display's units. Rounding alone would have it move all the time.</summary>
        private const float Slack = .5f;

        private readonly ScreenCanvas _canvas;
        private readonly RectTransform _part;
        private readonly Func<Vector2> _where;
        private readonly Func<Vector2, Vector2> _wanted;
        /// <summary>Where it is by itself, and where it was put last.</summary>
        private Vector2 _home, _put;

        /// <param name="where">
        /// Measures the point of it that counts, as <see cref="ScreenCanvas.PointOf"/> does, but without
        /// what the part does by itself, such as growing. What isn't a number can't be told now, and stays as it is.
        /// </param>
        /// <param name="wanted">Where that point has to be on a screen so big, as <see cref="ViewerLook"/> says.</param>
        internal MovedPart(ScreenCanvas canvas, Transform part, Func<Vector2> where, Func<Vector2, Vector2> wanted)
        {
            _canvas = canvas;
            _part = (RectTransform)part;
            _where = where;
            _wanted = wanted;
            _home = _put = _part.anchoredPosition;
        }

        /// <summary>To be called every frame while it shows, and again once the engine has laid out what is in it.</summary>
        internal void Step(bool away)
        {
            Vector2 now = _part.anchoredPosition;
            // What it is in has laid it out anew.
            if (now != _put)
                _home = now;
            Vector2 to = away ? now + Missing() : _home;
            if (to != now)
                _part.anchoredPosition = to;
            _put = _part.anchoredPosition;
        }

        /// <summary>How far it still has to go.</summary>
        private Vector2 Missing()
        {
            Vector2 size = _canvas.Size, by = ViewerLook.Shift(_where(), _wanted(ViewerLook.Size(size.x, size.y)), size);
            if (Mathf.Abs(by.x) <= Slack && Mathf.Abs(by.y) <= Slack)
                return Vector2.zero;
            by = _canvas.Within(_part.parent, by);
            return float.IsFinite(by.x) && float.IsFinite(by.y) ? by : Vector2.zero;
        }
    }
}
