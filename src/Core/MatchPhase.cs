namespace ReplayViewer
{
    /// <summary>What the game is doing, as far as recording cares.</summary>
    internal struct MatchInputs
    {
        /// <summary>There is a course manager, and a driving range manager.</summary>
        internal bool InCourse, DrivingRange;
        internal bool ChangingScene, Connected;
        /// <summary>The hole is the course's last.</summary>
        internal bool LastHole;
        /// <summary>An exit to the main menu has been announced.</summary>
        internal bool Leaving;
        /// <summary>An exit has been announced because the online login was lost: the game leaves by itself.</summary>
        internal bool LoginLost;
        /// <summary>The match state, one of the numbers in <see cref="MatchPhase"/>.</summary>
        internal int State;
        /// <summary>Which hole of the course, from 0.</summary>
        internal int CourseHole;
    }

    internal enum Signal { None, StartHole, EndHole, EndMatch }

    /// <summary>
    /// Says when a recorded hole and match start and end, and why a match isn't whole. Call <see cref="Step"/> every
    /// frame, and when a scene change or an exit is announced.
    /// </summary>
    internal sealed class MatchPhase
    {
        // The game's match states, in its order.
        internal const int Initializing = 0, HoleOverview = 1, TeeOff = 2, Ongoing = 3, CountingDownToEnd = 4, Overtime = 5, Ended = 6;

        private bool _inMatch, _inHole, _ended, _lastOfCourse, _leaving, _lost, _exiting;
        private string _joined, _stopped;

        /// <summary>The number, from 1, of the hole being recorded or last recorded.</summary>
        internal int HoleNumber;

        internal bool Partial => _joined != null || _stopped != null;

        /// <summary>False when you left the match, or lost it, before it was over.</summary>
        internal bool SeenToTheEnd => _stopped == null;

        /// <summary>The scene is being left: nothing in it counts.</summary>
        internal bool Exiting => _exiting;

        /// <summary>Null for a whole match. It stays until the next match starts.</summary>
        internal string PartialReason =>
            _joined == null ? _stopped : _stopped == null ? _joined : _joined + ", " + _stopped;

        /// <summary>At most one signal a call. Call until <see cref="Signal.None"/> to get all there are.</summary>
        internal Signal Step(in MatchInputs now)
        {
            // The scene being left stays for a while after the exit is announced, and nothing in it counts.
            if (now.Leaving || now.LoginLost)
                _exiting = true;
            else if (!now.InCourse || now.DrivingRange)
                _exiting = false;
            if (_inMatch)
            {
                _leaving |= now.Leaving;
                _lost |= !now.Connected || now.LoginLost;
            }

            if (_inHole)
            {
                if (now.InCourse && !now.DrivingRange)
                {
                    _ended |= now.State >= Ended;
                    _lastOfCourse |= now.LastHole;
                }
                if (!_leaving && !_lost && !now.ChangingScene && now.InCourse && !now.DrivingRange)
                    return Signal.None;
                _inHole = false;
                return Signal.EndHole;
            }

            // A new scene has no course manager until the server has sent it, so that alone doesn't end a match.
            if (_inMatch && (_leaving || _lost || now.DrivingRange))
            {
                End();
                return Signal.EndMatch;
            }

            if (now.InCourse && !now.DrivingRange && !now.ChangingScene && now.Connected && !_exiting && now.State >= TeeOff)
            {
                Start(now);
                return Signal.StartHole;
            }
            return Signal.None;
        }

        private void Start(in MatchInputs now)
        {
            HoleNumber = now.CourseHole + 1;
            if (!_inMatch)
            {
                _inMatch = true;
                _leaving = _lost = false;
                _stopped = null;
                _joined = now.CourseHole != 0 || now.State > TeeOff ? "joined on hole " + HoleNumber : null;
            }
            _inHole = true;
            _ended = now.State >= Ended;
            _lastOfCourse = now.LastHole;
        }

        private void End()
        {
            _inMatch = false;
            string how = _leaving ? "left" : _lost ? "connection lost" : null;
            if (!_ended)
                _stopped = (how ?? "left") + " on hole " + HoleNumber;
            else if (how != null && !_lastOfCourse)
                _stopped = how + " after hole " + HoleNumber;
        }
    }
}
