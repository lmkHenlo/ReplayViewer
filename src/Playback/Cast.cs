using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Everyone on a hole: a double for each player who had a body, and the balls. Who can't be shown is left out, and the
    /// others play on. It names no type of the game's, as one that an update removed would take all of them along.
    /// </summary>
    internal sealed class Cast
    {
        /// <summary>Several times what a match has. A file can claim far more.</summary>
        private const int MostPlayers = 200, MostBalls = 400;
        private const int BallsPerFrame = 8;
        /// <summary>How long outfits are waited for, in seconds.</summary>
        private const float LongestLoading = 10;

        private const string NoModel = "This version of the game has no player model, so players aren't shown.";
        private const string TooMany = "Not everyone in this hole can be shown.";
        private const string NoPlayer = "One player can't be shown.", NoBall = "One ball can't be shown.";

        private readonly HoleTimeline _hole;
        private readonly Func<bool> _stop;
        /// <summary>The two are null when reports are off.</summary>
        private readonly WatchReporter _reporter;
        private readonly WatchedHole _watched;
        private readonly PartLoads _loads = new PartLoads();
        private readonly CastKit _kit;
        private readonly Dictionary<int, StandIn> _players = new Dictionary<int, StandIn>();
        private readonly List<BallModel> _balls = new List<BallModel>();
        /// <summary>One for each player and ball, so that one that fails doesn't take the others along.</summary>
        private readonly List<GuardedStep> _moves = new List<GuardedStep>(), _finishes = new List<GuardedStep>();
        private int _time;
        private bool _firstPerson;

        /// <param name="stop">Says that the hole isn't wanted any more.</param>
        internal Cast(HoleTimeline hole, Func<bool> stop, WatchReporter reporter, WatchedHole watched)
        {
            _hole = hole;
            _stop = stop;
            _reporter = reporter;
            _watched = watched;
            if (watched != null)
                watched.Parts = _loads;
            _kit = new CastKit(hole.Info.Mode == HoleInfo.Teams, _loads, new Gaps(reporter?.Report));
        }

        /// <summary>Whether everyone is there who can be.</summary>
        internal bool IsBuilt { get; private set; }

        /// <summary>For stepped work behind the loading screen. Gives up when it is told to stop.</summary>
        internal IEnumerator Build()
        {
            long from = Stopwatch.GetTimestamp();
            foreach (string feature in new[] { GameAccess.ShowOutfits, GameAccess.ShowItems, GameAccess.ShowBalls, GameAccess.NearFade })
                // The log has said why at the start.
                if (!GameAccess.Works(feature))
                    Notices.Show($"Not working in this hole: {feature}.");
            yield return MakePlayers();
            yield return MakeBalls();
            if (_watched != null)
            {
                _watched.Players = _players.Count;
                _watched.Balls = _balls.Count;
                _watched.Bodies = Since(ref from);
            }
            yield return ViewerSession.Until(() => _loads.Done || _stop(), LongestLoading);
            if (_stop())
                yield break;
            _loads.StopWaiting();
            if (_watched != null)
                _watched.Outfits = Since(ref from);
            if (_loads.Line != null)
                Notices.Say(_loads.Line);
            IsBuilt = true;
        }

        /// <summary>To be called before the animations run.</summary>
        internal void Move(int time)
        {
            _time = time;
            _hole.Camera.At(time, out CameraPose view);
            _firstPerson = view.FirstPerson;
            foreach (GuardedStep move in _moves)
                move.Run();
            _kit.Fade?.Send();
        }

        /// <summary>To be called every frame once the animations have run.</summary>
        internal void Finish(int time)
        {
            _time = time;
            foreach (GuardedStep finish in _finishes)
                finish.Run();
        }

        /// <summary>To be called while the hole's scene is still there. Whatever goes wrong, all of them are let go of.</summary>
        internal void LetGo()
        {
            foreach (StandIn player in _players.Values)
                LetGo("a player", player.LetGo);
            foreach (BallModel ball in _balls)
                LetGo("a ball", ball.LetGo);
            LetGo("the models", _kit.Models.Clear);
            if (_kit.Fade != null)
                LetGo("the players' places", _kit.Fade.LetGo);
            _players.Clear();
            _balls.Clear();
            _moves.Clear();
            _finishes.Clear();
        }

        private IEnumerator MakePlayers()
        {
            // Someone who only watched has no body.
            List<EntityTrack> wanted = Wanted(EntityKind.Player, MostPlayers);
            if (wanted.Count == 0)
                yield break;
            if (!GameAccess.Works(GameAccess.ShowPlayers) || !_kit.Models.Has(EntityKind.Player, ModelShop.Player))
            {
                Notices.Say(NoModel);
                yield break;
            }
            foreach (EntityTrack track in wanted)
            {
                if (_stop())
                    yield break;
                string name = "showing player " + track.Id;
                PlayerRecord player = _hole.Info.Players.Find(record => record.Id == track.Id) ?? new PlayerRecord { Id = track.Id };
                yield return SteppedWork.Apart(StandIn.Create(player, track, _kit, made => Add(track.Id, name, made)), e => Fails(name, NoPlayer, e));
            }
        }

        private IEnumerator MakeBalls()
        {
            List<EntityTrack> wanted = Wanted(EntityKind.Ball, MostBalls);
            if (wanted.Count == 0 || !GameAccess.Works(GameAccess.ShowBalls))
                yield break;
            for (int i = 0; i < wanted.Count; i++)
            {
                if (_stop())
                    yield break;
                try
                {
                    Add(wanted[i]);
                }
                catch (Exception e)
                {
                    Fails("showing ball " + wanted[i].Id, NoBall, e);
                }
                if (i % BallsPerFrame == BallsPerFrame - 1)
                    yield return null;
            }
        }

        /// <summary>Those of a kind that were somewhere, up to a number.</summary>
        private List<EntityTrack> Wanted(EntityKind kind, int most)
        {
            var wanted = new List<EntityTrack>();
            foreach (EntityTrack track in _hole.Entities)
            {
                if (track.Kind != kind || !PlayerLook.HasPlace(track))
                    continue;
                if (wanted.Count == most)
                {
                    Notices.Say(TooMany);
                    break;
                }
                wanted.Add(track);
            }
            return wanted;
        }

        private void Add(int id, string name, StandIn player)
        {
            _players.Add(id, player);
            if (_reporter == null)
                Add(name, NoPlayer, () => player.Move(_time, _firstPerson), () => player.Finish(_time), player.Leave);
            else
            {
                _reporter.Made(player.Body);
                Add(name, NoPlayer, () => player.Move(_time, _firstPerson), () =>
                {
                    player.Finish(_time);
                    player.Check(_time, _reporter.Report);
                }, player.Leave);
            }
        }

        private void Add(EntityTrack track)
        {
            GameObject model = _kit.Models.Take(EntityKind.Ball, track.Key);
            if (model == null)
            {
                _kit.Gaps.Add($"This version of the game has no ball \"{track.Key}\".");
                Notices.Show(NoBall);
                return;
            }
            var ball = new BallModel(track, model);
            _balls.Add(ball);
            if (_players.TryGetValue(track.Owner, out StandIn owner))
                owner.DressBall(model);
            Action finish = null;
            if (_reporter != null)
            {
                _reporter.Made(model);
                finish = () => ball.Check(_time, _reporter.Report);
            }
            Add("showing ball " + track.Id, NoBall, () => ball.Move(_time), finish, ball.Leave);
        }

        /// <param name="finish">Null when there is nothing to do.</param>
        /// <param name="leave">Takes it out when either of the two has failed.</param>
        private void Add(string name, string line, Action move, Action finish, Action leave)
        {
            GuardedStep moves = null, finishes = null;
            void Fail()
            {
                Notices.Show(line);
                _reporter?.Report.Off($"{name} ({moves.Problem ?? finishes.Problem})");
                leave();
            }
            _moves.Add(moves = new GuardedStep(name, move, Fail));
            if (finish != null)
                _finishes.Add(finishes = new GuardedStep(name, finish, Fail));
        }

        private void Fails(string name, string line, Exception e)
        {
            Plugin.Log.LogError($"Failed: {name} ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            _reporter?.Report.Off($"{name} ({MessageTally.Causes(e)})");
            Notices.Show(line);
        }

        private static void LetGo(string what, Action step)
        {
            try
            {
                step();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Letting go of {what} failed ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            }
        }

        /// <summary>Milliseconds since then, and starts counting anew.</summary>
        private static double Since(ref long from)
        {
            long now = Stopwatch.GetTimestamp();
            double taken = WatchReport.Milliseconds(now - from);
            from = now;
            return taken;
        }
    }
}
