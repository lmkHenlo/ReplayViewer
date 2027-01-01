namespace ReplayViewer
{
    /// <summary>What an open replay is doing.</summary>
    internal enum State { Closed, Loading, Showing, Closing }

    /// <summary>
    /// Decides what an open replay does next when holes are asked for, turn out not to be playable, or the replay is
    /// closed, in any order. The last request wins, and closing wins over all. It only decides; the session does it.
    /// </summary>
    internal sealed class SessionFlow
    {
        /// <summary>The hole being loaded, which may no longer be the one that is wanted.</summary>
        private int _loading;
        private bool _hasShown, _closeAsked;

        internal State State { get; private set; }

        /// <summary>The hole to show and the time in it. Null unless something is loading.</summary>
        internal (int Hole, double Time)? Wanted { get; private set; }

        /// <summary>The id of who is to be watched there, or 0.</summary>
        internal int WantedPlayer { get; private set; }

        /// <summary>
        /// What is being loaded isn't wanted any more. To be asked before the old scene is taken down for it.
        /// </summary>
        internal bool Stale => State == State.Loading && (_closeAsked || Wanted.Value.Hole != _loading);

        /// <summary>A hole was shown, and all that happens is that another one loads. Not once closing was asked for.</summary>
        internal bool IsChangingHole => State == State.Loading && _hasShown && !_closeAsked;

        /// <summary>False when a replay is open already.</summary>
        internal bool Open(int hole, double time)
        {
            if (State != State.Closed)
                return false;
            _hasShown = _closeAsked = false;
            Load(hole, time);
            return true;
        }

        /// <summary>False when it is too late for that.</summary>
        internal bool GoTo(int hole, double time, int player = 0)
        {
            if (State == State.Showing)
                Load(hole, time);
            else if (State == State.Loading && !_closeAsked)
                Wanted = (hole, time);
            else
                return false;
            WantedPlayer = player;
            return true;
        }

        /// <summary>What was being loaded is ready, or was dropped because it was stale.</summary>
        internal void Loaded() => LoadingEnded(State.Showing);

        /// <summary>What was being loaded can't be shown, and nothing was taken down for it yet.</summary>
        internal void Missed() => LoadingEnded(_hasShown ? State.Showing : State.Closing);

        /// <summary>While something loads, that has to end first.</summary>
        internal void Close()
        {
            if (State == State.Loading)
                _closeAsked = true;
            else if (State == State.Showing)
                End(State.Closing);
        }

        /// <summary>Everything of the replay is gone.</summary>
        internal void Gone()
        {
            if (State == State.Closing)
                State = State.Closed;
        }

        private void Load(int hole, double time)
        {
            State = State.Loading;
            _loading = hole;
            Wanted = (hole, time);
        }

        /// <param name="rest">What follows when closing wasn't asked and no other hole is wanted.</param>
        private void LoadingEnded(State rest)
        {
            if (State != State.Loading)
                return;
            if (_closeAsked)
                End(State.Closing);
            else if (Stale)
                _loading = Wanted.Value.Hole;
            else
                End(rest);
        }

        private void End(State next)
        {
            State = next;
            Wanted = null;
            WantedPlayer = 0;
            _hasShown |= next == State.Showing;
        }
    }
}
