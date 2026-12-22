namespace ReplayViewer
{
    /// <summary>
    /// Holds a hole's start back until you are in it, for a while at most. A hole reaches a client one object at a time,
    /// your own player last, and only then are the wind, the rules and the scenery's numbers sure to be there.
    /// </summary>
    internal sealed class ArrivalWait
    {
        /// <summary>In seconds.</summary>
        internal const double Longest = 10;

        /// <summary>When the hole could first start, or -1.</summary>
        private double _since = -1;
        /// <summary>The course that was last allowed to start a hole, and the one whose hole has ended; 0 for none.</summary>
        private int _scene, _over;

        /// <summary>The hole that was allowed to start is over. Its course can stay for some frames, with nobody in it.</summary>
        internal void HoleEnded()
        {
            _over = _scene;
            _since = -1;
        }

        /// <summary>Asked every frame while no hole is recorded: whether one may start now.</summary>
        /// <param name="exiting">The scene is being left.</param>
        /// <param name="scene">Tells one course from the next.</param>
        /// <param name="arrived">Your own player is there.</param>
        /// <param name="seconds">A clock that never stops.</param>
        internal bool Step(in MatchInputs now, bool exiting, int scene, bool arrived, double seconds)
        {
            // A course that is at the beginning again is not the one that ended.
            if (now.InCourse && now.State < MatchPhase.TeeOff)
                _over = 0;
            if (!now.InCourse || now.DrivingRange || now.ChangingScene || !now.Connected || now.Leaving || now.LoginLost
                || exiting || now.State < MatchPhase.TeeOff || scene == _over)
            {
                _since = -1;
                return false;
            }
            if (!arrived)
            {
                if (_since < 0)
                    _since = seconds;
                if (seconds - _since <= Longest)
                    return false;
            }
            _scene = scene;
            return true;
        }
    }
}
