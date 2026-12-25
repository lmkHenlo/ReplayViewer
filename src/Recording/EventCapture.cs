using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Records what happened: what <see cref="EventLog"/> was told since the last frame, at the time of this one. It comes
    /// after the players, so that whoever has just arrived has an id.
    /// </summary>
    internal sealed class EventCapture
    {
        /// <summary>Many times what a hole has. With no end to it, a host could make a replay that nobody can open.</summary>
        internal const int Most = 20_000;

        private readonly Recorder _to;
        private readonly PlayerCapture _players;
        /// <summary>If players can't be recorded in this version of the game, everyone is unknown, and nobody is looked for.</summary>
        private readonly bool _knowsPlayers = GameAccess.Works(GameAccess.Players);
        private int _saved;

        internal EventCapture(Recorder to, PlayerCapture players)
        {
            _to = to;
            _players = players;
        }

        internal void NewHole()
        {
            _saved = 0;
            // What happened between two holes is in neither.
            EventLog.Forget();
        }

        internal void Save()
        {
            IReadOnlyList<ToldEvent> told = EventLog.Told;
            if (told.Count == 0)
                return;
            MeetNewcomers(told);
            for (int i = 0; i < told.Count && _saved <= Most; i++)
            {
                if (_saved++ == Most)
                {
                    _to.Note($"More than {Most} things happened in one hole. The rest of them aren't in the replay.");
                    break;
                }
                ToldEvent one = told[i];
                _to.Out.Events.Add(new MatchEvent
                {
                    Time = _to.Now, Kind = one.Kind, Actor = _players.IdOf(one.Actor), Target = _players.IdOf(one.Target), Icon = one.Icon, Number = one.Number, Text = one.Text,
                });
            }
            EventLog.Forget();
        }

        /// <summary>Players are looked for 30 times a second, and somebody can have come since.</summary>
        private void MeetNewcomers(IReadOnlyList<ToldEvent> told)
        {
            for (int i = 0; _knowsPlayers && i < told.Count; i++)
                if (IsUnknown(told[i].Actor) || IsUnknown(told[i].Target))
                {
                    _players.MeetNewcomers();
                    return;
                }
        }

        private bool IsUnknown(ulong guid) => guid != 0 && _players.IdOf(guid) == 0;
    }
}
