using System;

namespace ReplayViewer
{
    internal enum ViewKind { Player, ThirdPerson, Ball, Free }

    /// <summary>
    /// Which view is shown, and of whom. Players go by their place in the order along the top. What can't be chosen now
    /// changes nothing, and the answer is false.
    /// </summary>
    internal sealed class ViewChoice
    {
        private readonly int _players, _me;
        private readonly Func<int, bool> _here, _left, _ball;
        /// <summary>The view that the ball was looked at from.</summary>
        private ViewKind _before;

        /// <param name="me">Who recorded the replay. What they saw was saved, so it is there whatever became of them.</param>
        /// <param name="here">Whether somebody shows on the hole now.</param>
        /// <param name="left">Whether they aren't in the hole any more, or not yet. Hidden for a while isn't that.</param>
        /// <param name="ball">Whether somebody ever has a ball in the hole.</param>
        internal ViewChoice(int players, int me, Func<int, bool> here, Func<int, bool> left, Func<int, bool> ball)
        {
            _players = players;
            _me = Watched = me;
            _here = here;
            _left = left;
            _ball = ball;
        }

        internal ViewKind Kind { get; private set; }

        /// <summary>In the free camera, who was watched last.</summary>
        internal int Watched { get; private set; }

        /// <summary>What the player who recorded the replay saw on their screen.</summary>
        internal bool IsOwn => Kind == ViewKind.Player && Watched == _me;

        /// <summary>To third person, and from there back to the player's view.</summary>
        internal bool ThirdPerson() => Show(Kind == ViewKind.ThirdPerson ? ViewKind.Player : ViewKind.ThirdPerson);

        /// <summary>To the player's ball, and from there back to the view before. That is the player's when it was the free camera.</summary>
        internal bool Ball()
        {
            if (Kind == ViewKind.Ball)
                return Show(_before);
            ViewKind from = Kind == ViewKind.Free ? ViewKind.Player : Kind;
            if (!Show(ViewKind.Ball))
                return false;
            _before = from;
            return true;
        }

        /// <summary>One view of the player who is watched, or the free camera.</summary>
        internal bool Show(ViewKind kind)
        {
            if (kind != ViewKind.Free && !(kind == ViewKind.Player && Watched == _me) && _left(Watched) || kind == ViewKind.Ball && !_ball(Watched))
                return false;
            if (kind == ViewKind.Ball && Kind != ViewKind.Ball)
                _before = ViewKind.Player;
            Kind = kind;
            return true;
        }

        /// <summary>The same view of another player. From the free camera it is a player's view.</summary>
        internal bool Watch(int player)
        {
            ViewKind kind = Kind == ViewKind.Free ? ViewKind.Player : Kind;
            if (player < 0 || player >= _players)
                return false;
            if (!CanGoTo(player, kind))
            {
                if (player != _me)
                    return false;
                kind = ViewKind.Player;
            }
            Kind = kind;
            Watched = player;
            return true;
        }

        /// <summary>
        /// On to the next player who is there, or the one before; looking at a ball, to the next who has one. From the free camera it goes back to the one who was watched
        /// last, if they are there.
        /// </summary>
        internal bool Cycle(int direction)
        {
            ViewKind kind = Kind == ViewKind.Free ? ViewKind.Player : Kind;
            for (int i = Kind == ViewKind.Free ? 0 : 1; i < _players; i++)
            {
                int player = (Watched + (direction < 0 ? _players - i : i)) % _players;
                if (CanGoTo(player, kind))
                    return Watch(player);
            }
            return false;
        }

        internal void LetGo() => Kind = ViewKind.Free;

        /// <summary>Goes on from another hole. Who has no ball here is shown themselves, and what can't be shown at all is what you saw.</summary>
        internal void Begin(ViewKind kind, int player)
        {
            if (kind == ViewKind.Ball && !_ball(player))
                kind = ViewKind.Player;
            Kind = kind;
            Watched = player;
            _before = ViewKind.Player;
            if (kind == ViewKind.Free || IsOwn || !_left(player))
                return;
            Kind = ViewKind.Player;
            Watched = _me;
        }

        /// <summary>To be called every frame. True when the player who was watched has left, and the camera is free from now on.</summary>
        internal bool Refresh()
        {
            if (Kind == ViewKind.Free || IsOwn || !_left(Watched))
                return false;
            LetGo();
            return true;
        }

        private bool CanGoTo(int player, ViewKind kind) => player == _me && kind == ViewKind.Player || _here(player) && (kind != ViewKind.Ball || _ball(player));
    }
}
