using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace ReplayViewer
{
    /// <summary>
    /// <see cref="RebuiltAim"/> for everyone in a hole but you. For one player that can take longer than a frame, so it is
    /// done beside the game, all of them as soon as the hole shows. It only reads the hole's tracks.
    /// </summary>
    internal sealed class RebuiltAims
    {
        /// <summary>
        /// Moments for all of them together: 64 players in a hole of an hour and a half. Each takes memory for as long as the hole
        /// shows, and a file can have a thousand players who all stay for days.
        /// </summary>
        internal const int Most = 10_000_000;

        private readonly HoleTimeline _hole;
        private readonly List<Watchable> _people;
        private readonly float _restingPitch;
        private readonly Func<HoleTimeline, EntityTrack, float, AimTrack> _build;
        /// <summary>For each player. Written once each, on the other thread; the second for one whose aim couldn't be worked out.</summary>
        private readonly AimTrack[] _aims;
        private readonly Exception[] _failures;
        /// <summary>Who is waited for. They are next.</summary>
        private volatile int _wanted;
        private volatile bool _stopped, _done;
        private volatile Exception _problem;
        private volatile int _count;
        private long _took;
        private int _moments;

        /// <param name="restingPitch">How far down the game's camera looks when nobody has turned it.</param>
        /// <param name="build">Only for tests.</param>
        internal RebuiltAims(HoleTimeline hole, Watchables people, float restingPitch, Func<HoleTimeline, EntityTrack, float, AimTrack> build = null)
        {
            _hole = hole;
            _people = people.All;
            _restingPitch = restingPitch;
            _build = build ?? RebuiltAim.Build;
            _aims = new AimTrack[_people.Count];
            _failures = new Exception[_people.Count];
        }

        /// <summary>The first thing that went wrong, or null.</summary>
        internal Exception Problem => _problem;

        /// <summary>Nothing is worked out any more.</summary>
        internal bool IsDone => _done;

        /// <summary>How many have been worked out, and how long that took.</summary>
        internal int Count => _count;
        internal double Milliseconds => WatchReport.Milliseconds(Interlocked.Read(ref _took));

        internal void Begin() => Task.Run(Work);

        /// <summary>The hole goes. Whoever is being worked out now is still finished.</summary>
        internal void Stop() => _stopped = true;

        /// <summary>False while it isn't known yet. Then they are next.</summary>
        /// <param name="aim">Null when it can't be worked out.</param>
        internal bool TryGet(int player, out AimTrack aim)
        {
            aim = Volatile.Read(ref _aims[player]);
            if (aim != null || Volatile.Read(ref _failures[player]) != null)
                return true;
            _wanted = player;
            return false;
        }

        internal void Work()
        {
            while (!_stopped && Next() is int player)
            {
                long from = Stopwatch.GetTimestamp();
                try
                {
                    _moments += RebuiltAim.CountFor(_hole, _people[player].Track);
                    if (_moments > Most)
                        throw new ReplayFormatException(ReplayFormatException.HoleTooBig);
                    Volatile.Write(ref _aims[player], _build(_hole, _people[player].Track, _restingPitch));
                    _count++;
                }
                catch (Exception e)
                {
                    _problem ??= e;
                    Volatile.Write(ref _failures[player], e);
                }
                Interlocked.Add(ref _took, Stopwatch.GetTimestamp() - from);
            }
            _done = true;
        }

        private int? Next()
        {
            int wanted = _wanted;
            if (IsMissing(wanted))
                return wanted;
            for (int i = 0; i < _people.Count; i++)
                if (IsMissing(i))
                    return i;
            return null;
        }

        /// <summary>Yours is never needed, as your camera was recorded.</summary>
        private bool IsMissing(int player) => player != Watchables.Me && _people[player].Track != null && _aims[player] == null && _failures[player] == null;
    }
}
