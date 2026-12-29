using System;

namespace ReplayViewer
{
    /// <summary>Something that can be higher than the room there is for it: how far it is scrolled, and the handle beside it.</summary>
    internal sealed class Scrolling
    {
        /// <summary>Something very long doesn't make the handle too small to grab.</summary>
        private const float LeastHandle = 24;

        private float _height, _room;
        /// <summary>How far below the top of the handle the mouse holds it.</summary>
        private float _grip;

        /// <summary>How much of it is above what is seen.</summary>
        internal float By { get; private set; }

        internal bool IsNeeded => _height > _room;

        /// <summary>Has to be called when one of them changes. What is seen stays in view as far as it can.</summary>
        internal void Fit(float height, float room)
        {
            _height = height;
            _room = room;
            To(By);
        }

        internal void To(float by) => By = Math.Max(Math.Min(by, _height - _room), 0);

        /// <summary>It is as long, next to what it slides on, as what is seen is next to all.</summary>
        internal Place Handle(Place rail)
        {
            if (!IsNeeded)
                return rail;
            float high = Math.Max(rail.Height * _room / _height, LeastHandle);
            return new Place(rail.X, rail.Y + (rail.Height - high) * By / (_height - _room), rail.Width, high);
        }

        /// <summary>The mouse is pressed at a height of the rail. Beside the handle its middle comes there.</summary>
        internal void Grab(float y, Place rail)
        {
            Place handle = Handle(rail);
            _grip = y >= handle.Y && y < handle.Bottom ? y - handle.Y : handle.Height / 2;
            Drag(y, rail);
        }

        internal void Drag(float y, Place rail)
        {
            float free = rail.Height - Handle(rail).Height;
            if (free > 0)
                To((y - _grip - rail.Y) / free * (_height - _room));
        }
    }
}
