using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Moves a part of the copied display out of the way while the viewer's panels show, and back. Where it is by itself is
    /// measured, so it gets to the same place on a screen of any shape, whatever the game's own numbers are.
    /// </summary>
    internal sealed class MovedPart
    {
        private readonly ScreenCanvas _canvas;
        private readonly RectTransform _part;
        private readonly Func<Vector2> _where;
        private readonly Func<float, Vector2> _wanted;
        /// <summary>Where it is by itself, and where it was put last.</summary>
        private Vector2 _home, _put;
        private Vector2 _size;
        private bool _isAway;

        /// <param name="where">
        /// Measures the point of it that counts, as <see cref="ScreenCanvas.PointOf"/> does. It has just been put back where it is
        /// by itself. What isn't a number can't be told yet, and is asked for again.
        /// </param>
        /// <param name="wanted">Where that point has to be on a screen so high, as <see cref="ViewerLook"/> says.</param>
        internal MovedPart(ScreenCanvas canvas, Transform part, Func<Vector2> where, Func<float, Vector2> wanted)
        {
            _canvas = canvas;
            _part = (RectTransform)part;
            _where = where;
            _wanted = wanted;
            _home = _put = _part.anchoredPosition;
        }

        /// <summary>To be called every frame while it shows.</summary>
        internal void Step(bool away)
        {
            Vector2 size = _canvas.Size, now = _part.anchoredPosition;
            // What it is in has laid it out anew.
            bool isElsewhere = now != _put;
            if (isElsewhere)
                _home = now;
            if (away == _isAway && size == _size && !isElsewhere)
                return;
            _isAway = false;
            _size = size;
            _part.anchoredPosition = _home;
            if (away)
            {
                Vector2 own = _where();
                _isAway = float.IsFinite(own.y);
                _part.anchoredPosition = _home + _canvas.Within(_part.parent, ViewerLook.Shift(own, _wanted(ViewerLook.Size(size.x, size.y).y), size));
            }
            _put = _part.anchoredPosition;
        }
    }
}
