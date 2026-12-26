namespace ReplayViewer
{
    /// <summary>
    /// Sees to it that one press of Esc goes back only one step. A text field, a message of the game's and the game's menus each
    /// notice the same press by themselves, in any order and up to a frame apart.
    /// </summary>
    internal sealed class BackSteps
    {
        private int _last = int.MinValue;

        /// <summary>Something else is on top in this frame, so a press now is for that.</summary>
        internal void Block(int frame) => _last = frame;

        /// <summary>Whether a step may be taken in this frame. If so, it counts as taken.</summary>
        internal bool Take(int frame)
        {
            bool isNew = _last == int.MinValue || frame > _last + 1;
            _last = frame;
            return isNew;
        }
    }
}
