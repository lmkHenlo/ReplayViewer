using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Records what happened: what <see cref="EventLog"/> was told since the last frame, at the time of this one. It comes
    /// after the players, so that whoever has just arrived has an id.
    /// </summary>
    internal sealed class EventCapture
    {
        private readonly Recorder _to;
        private readonly PlayerCapture _players;

        internal EventCapture(Recorder to, PlayerCapture players)
        {
            _to = to;
            _players = players;
        }

        internal void Save()
        {
            IReadOnlyList<ToldEvent> told = EventLog.Told;
            for (int i = 0; i < told.Count; i++)
            {
                ToldEvent one = told[i];
                _to.Out.Events.Add(new MatchEvent
                {
                    Time = _to.Now, Kind = one.Kind, Actor = _players.IdOf(one.Actor), Target = _players.IdOf(one.Target), Icon = one.Icon, Number = one.Number, Text = one.Text,
                });
            }
            EventLog.Forget();
        }
    }
}
