using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Everything on a hole that isn't a player or a ball: carts, tees, item boxes, hazards, traffic, thrown items and ice.
    /// What can't be shown is left out, and the others play on. It names no type of the game's, as one that an update removed
    /// would take all of them along.
    /// </summary>
    internal sealed class Things : StagePart
    {
        /// <summary>Several times what a match has. A file can claim far more.</summary>
        private const int MostThings = 2000, MostAtOnce = 400;
        /// <summary>How many models are made ahead. More are made when they are needed.</summary>
        private const int MostReady = 300;
        /// <summary>How long a frame builds, in milliseconds, so that the loading screen keeps moving.</summary>
        private const double BuildTime = 8;

        private const string TooMany = "Not everything in this hole can be shown.";
        private const string NoThing = "One object can't be shown.";

        private sealed class Thing
        {
            internal EntityTrack Track;
            internal RigTracks Parts;
            /// <summary>Null while it isn't there.</summary>
            internal RigPlayer Model;
            internal bool IsHere, HasFailed;
        }

        private readonly HoleTimeline _hole;
        private readonly Func<bool> _stop;
        /// <summary>Null when reports are off.</summary>
        private readonly WatchReporter _reporter;
        private readonly ThingCounts _counts = new ThingCounts();
        private readonly Gaps _gaps;
        private readonly List<Thing> _things = new List<Thing>();
        /// <summary>Kinds of failures that were told about, and models that can't be made.</summary>
        private readonly NoticeLog _failures = new NoticeLog();
        private readonly HashSet<(EntityKind, string)> _broken = new HashSet<(EntityKind, string)>();
        private MaterialBook _book;
        private ThingModels _models;
        private int _inUse;

        /// <param name="stop">Says that the hole isn't wanted any more.</param>
        /// <param name="watched">Null when reports are off.</param>
        internal Things(HoleTimeline hole, Func<bool> stop, WatchReporter reporter, WatchedHole watched)
        {
            _hole = hole;
            _stop = stop;
            _reporter = reporter;
            if (watched != null)
                watched.Things = _counts;
            _gaps = new Gaps(reporter?.Report);
        }

        internal override IEnumerator Build()
        {
            long began = Stopwatch.GetTimestamp();
            // A hole that was recorded before these things were has none, and plays as it did.
            List<EntityTrack> wanted = Wanted();
            if (wanted.Count > 0)
            {
                yield return null;
                if (_stop())
                    yield break;
                _book = new MaterialBook(_gaps);
                yield return null;
                if (_stop())
                    yield break;
                _models = new ThingModels(_hole.Info, LevelMatch.Find(wanted.FindAll(thing => thing.Kind == EntityKind.Level), _counts), _book, _gaps, _reporter);
                yield return InSteps(wanted, Enter);
                yield return InSteps(ModelsToMake(), GetReady);
                if (_stop())
                    yield break;
                TellLost();
            }
            _counts.Building = WatchReport.Milliseconds(Stopwatch.GetTimestamp() - began);
            Note();
            IsBuilt = true;
        }

        internal override void Move(int time)
        {
            // Who leaves goes first: their models may be needed for who comes.
            foreach (Thing thing in _things)
            {
                thing.IsHere = !thing.HasFailed && thing.Track.Here(time);
                if (thing.IsHere || thing.Model == null)
                    continue;
                try
                {
                    GiveBack(thing);
                }
                catch (Exception e)
                {
                    Fail(thing, e);
                }
            }
            foreach (Thing thing in _things)
            {
                if (!thing.IsHere)
                    continue;
                try
                {
                    Move(thing, time);
                }
                catch (Exception e)
                {
                    Fail(thing, e);
                }
            }
        }

        internal override void Finish(int time)
        {
            foreach (Thing thing in _things)
            {
                if (thing.Model == null)
                    continue;
                try
                {
                    thing.Model.Finish();
                    if (_reporter != null)
                        thing.Model.Check(_reporter.Report);
                }
                catch (Exception e)
                {
                    Fail(thing, e);
                }
            }
            Note();
        }

        internal override void LetGo()
        {
            _things.Clear();
            _models?.Clear();
        }

        /// <summary>The things that can be shown as far as the game goes, up to a number. Says which kinds can't.</summary>
        private List<EntityTrack> Wanted()
        {
            var wanted = new List<EntityTrack>();
            var missing = new HashSet<string>();
            bool tooMany = false;
            foreach (EntityTrack track in _hole.Entities)
            {
                string feature = FeatureOf(track);
                if (feature == null || !track.HasPlace)
                    continue;
                _counts.Count(track.Kind);
                if (track.Kind == EntityKind.Spawned && ThingKey.NameOf(track.Key) == "Wall" && !GameAccess.Works(GameAccess.ShowWalls))
                    missing.Add(GameAccess.ShowWalls);
                if (!GameAccess.Works(feature))
                    missing.Add(feature);
                else if (wanted.Count < MostThings)
                    wanted.Add(track);
                else
                    tooMany = true;
            }
            // The log has said why at the start.
            foreach (string feature in missing)
                Notices.Show($"Not working in this hole: {feature}.");
            if (tooMany)
                Notices.SayOnce(TooMany, TooMany);
            return wanted;
        }

        /// <summary>What the game has to have for showing it. Null for what isn't shown here.</summary>
        private static string FeatureOf(EntityTrack thing)
        {
            switch (thing.Kind)
            {
                case EntityKind.Spawned:
                    return GameAccess.ShowObjects;
                case EntityKind.Level:
                    return ThingKey.ReadMade(thing.Key, out _, out _) ? GameAccess.ShowHazards : GameAccess.ShowObjects;
                case EntityKind.Thrown:
                    return thing.Key == ThingKey.HitTee ? GameAccess.ShowTees : GameAccess.ShowThrown;
                case EntityKind.Ice:
                    return GameAccess.ShowIce;
                default:
                    return null;
            }
        }

        /// <summary>Does something with each, as many in a frame as there is time for, until it is told to stop.</summary>
        private IEnumerator InSteps(List<EntityTrack> things, Action<EntityTrack> step)
        {
            yield return null;
            long from = Stopwatch.GetTimestamp();
            foreach (EntityTrack thing in things)
            {
                if (_stop())
                    yield break;
                if (!_broken.Contains((thing.Kind, thing.Key)))
                    try
                    {
                        step(thing);
                    }
                    catch (Exception e)
                    {
                        _broken.Add((thing.Kind, thing.Key));
                        Tell(thing, e);
                    }
                if (WatchReport.Milliseconds(Stopwatch.GetTimestamp() - from) < BuildTime)
                    continue;
                yield return null;
                from = Stopwatch.GetTimestamp();
            }
        }

        private void Enter(EntityTrack track)
        {
            if (_models.Has(track.Kind, track.Key))
            {
                RigTracks parts = _models.Sort(track);
                _counts.LostParts(track.Key, parts.NotFound);
                _things.Add(new Thing { Track = track, Parts = parts });
                return;
            }
            // Those of the level are counted, and told about in one line.
            if (track.Kind == EntityKind.Level || _counts.Unknown.Contains(track.Key))
                return;
            _counts.Unknown.Add(track.Key);
            string name = ThingKey.NameOf(track.Key);
            Notices.SayOnce("model:" + name, $"This version of the game has no {name}, so it isn't shown.");
        }

        /// <summary>For each model that is to be made ahead, a thing that it is for.</summary>
        private List<EntityTrack> ModelsToMake()
        {
            var needs = new Dictionary<(EntityKind, string), EntityTrack>();
            foreach (Thing thing in _things)
                needs.TryAdd((thing.Track.Kind, thing.Track.Key), thing.Track);
            var all = new List<EntityTrack>();
            foreach (KeyValuePair<(EntityKind, string), int> need in ModelNeeds.Of(_things.ConvertAll(thing => thing.Track)))
                for (int i = 0; i < need.Value && all.Count < MostReady; i++)
                    all.Add(needs[need.Key]);
            return all;
        }

        private void TellLost()
        {
            int lost = _counts.NotMatched.Count;
            if (lost == 0)
                return;
            Plugin.Log.LogWarning("Not in this version of the hole: " + ThingCounts.Listed(_counts.NotMatched) + ".");
            Notices.Show(lost == 1 ? "1 object of this hole isn't in this version of the game." : lost + " objects of this hole aren't in this version of the game.");
        }

        private void GetReady(EntityTrack thing) => _models.Prepare(thing.Kind, thing.Key);

        private void Move(Thing thing, int time)
        {
            if (!_hole.PlaceOf(thing.Track, time, out Vector3 p, out Quaternion r))
            {
                if (thing.Model != null)
                    GiveBack(thing);
                return;
            }
            if (thing.Model == null)
            {
                if (_inUse == MostAtOnce)
                {
                    Notices.SayOnce(TooMany, TooMany);
                    return;
                }
                thing.Model = _models.Take(thing.Track.Kind, thing.Track.Key);
                if (thing.Model == null)
                    return;
                _inUse++;
                thing.Model.Follow(thing.Parts);
            }
            thing.Model.Move(time, p, r);
        }

        private void GiveBack(Thing thing)
        {
            _models.Return(thing.Track.Kind, thing.Track.Key, thing.Model);
            thing.Model = null;
            _inUse--;
        }

        /// <summary>It isn't shown any more. Its model isn't used again either, as nobody knows what state it is in.</summary>
        private void Fail(Thing thing, Exception e)
        {
            thing.HasFailed = true;
            Tell(thing.Track, e);
            if (thing.Model == null)
                return;
            new GuardedStep("letting go of a model", thing.Model.LetGo).Run();
            thing.Model = null;
            _inUse--;
        }

        private void Tell(EntityTrack thing, Exception e)
        {
            string what = $"showing {ThingKey.NameOf(thing.Key)} ({MessageTally.Causes(e)})";
            if (!_failures.First(what))
                return;
            Plugin.Log.LogError($"Failed: {what}.\n{e.StackTrace}");
            _reporter?.Report.Off(what);
            Notices.Show(NoThing);
        }

        private void Note()
        {
            _counts.Models = _models?.Count ?? 0;
            _counts.MaterialsNotFound = _book?.NotFound ?? 0;
        }
    }
}
