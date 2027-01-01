using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Everything on a hole that isn't a player or a ball: carts, tees, item boxes, hazards, traffic, thrown items, ice and
    /// effects.
    /// What can't be shown is left out, and the others play on. It names no type of the game's, as one that an update removed
    /// would take all of them along.
    /// </summary>
    internal sealed class Things : StagePart
    {
        /// <summary>Several times what a match has. A file can claim far more.</summary>
        private const int MostThings = 2000, MostAtOnce = 400;
        /// <summary>The same for effects that aren't bursts.</summary>
        private const int MostEffects = 2000, MostEffectsAtOnce = 200;
        /// <summary>How often things come in all. What that takes in memory isn't counted when a file is read.</summary>
        private const int MostStays = 20_000;
        /// <summary>How many models are made ahead: of things, of effects and of bursts. More are made when they are needed.</summary>
        private const int MostReady = 300;
        /// <summary>How long the game's effects are waited for, in seconds. It loads them when it starts.</summary>
        private const float LongestWait = 5;
        /// <summary>How long a frame builds, in milliseconds, so that the loading screen keeps moving.</summary>
        private const double BuildTime = 8;

        private sealed class Thing
        {
            internal EntityTrack Track;
            internal RigTracks Parts;
            /// <summary>What says where it is: itself, or the player that it is part of.</summary>
            internal EntityTrack Place;
            /// <summary>Null while it isn't there.</summary>
            internal RigPlayer Model;
            internal bool IsEffect, HasFailed;
            /// <summary>It goes with a player's head, see <see cref="HeadEffects"/>.</summary>
            internal bool IsByHead;
            /// <summary>What a railgun charges with, see <see cref="RigPlayer.ShowThroughScope"/>.</summary>
            internal bool IsCharge;
        }

        private readonly HoleTimeline _hole;
        private readonly ShownView _view;
        /// <summary>Gives the chest of a player's double, or null when they have none now.</summary>
        private readonly Func<int, Transform> _chestOf;
        private readonly Func<bool> _stop;
        /// <summary>Null when reports are off.</summary>
        private readonly WatchReporter _reporter;
        private readonly ThingCounts _counts = new ThingCounts();
        private readonly Gaps _gaps;
        private readonly EffectPlayer _effects;
        private readonly List<Thing> _things = new List<Thing>();
        /// <summary>Whose stay each of <see cref="_stays"/> is.</summary>
        private readonly List<Thing> _whose = new List<Thing>();
        /// <summary>When each thing is there. Null until all is known.</summary>
        private Stays _stays;
        /// <summary>Null when there are none, or this version of the game can't show them.</summary>
        private Bursts _bursts;
        /// <summary>Null when nobody set one off.</summary>
        private CelebrationModels _celebrations;
        /// <summary>Those whose model can't be made.</summary>
        private readonly HashSet<(EntityKind, string)> _broken = new HashSet<(EntityKind, string)>();
        private MaterialBook _book;
        private ThingModels _models;
        /// <summary>How many models are in use, those of effects not counted: of those there are never more than fit.</summary>
        private int _inUse;

        /// <param name="view">What is shown from now on, by the time the camera is where it is.</param>
        /// <param name="chestOf">Gives the chest of a player's double, or null when they have none now.</param>
        /// <param name="stop">Says that the hole isn't wanted any more.</param>
        /// <param name="watched">Null when reports are off.</param>
        internal Things(HoleTimeline hole, EffectPlayer effects, ShownView view, Func<int, Transform> chestOf, Func<bool> stop, WatchReporter reporter, WatchedHole watched)
        {
            _hole = hole;
            _effects = effects;
            _view = view;
            _chestOf = chestOf;
            _stop = stop;
            _reporter = reporter;
            if (watched != null)
                watched.Things = _counts;
            _gaps = new Gaps(reporter?.Report);
        }

        internal override IEnumerator Build()
        {
            long began = Stopwatch.GetTimestamp();
            if (_effects.Report != null)
                CountEffects(_effects.Report);
            // A hole that was recorded before these things were has none, and plays as it did.
            List<EntityTrack> wanted = Wanted();
            bool bursts = _hole.Bursts.Count > 0 && GameAccess.Works(GameAccess.ShowEffects);
            if (wanted.Count > 0 || bursts)
            {
                yield return null;
                if (_stop())
                    yield break;
                _book = new MaterialBook(_gaps);
                yield return null;
                if (_stop())
                    yield break;
                _models = new ThingModels(_hole.Info, LevelMatch.Find(wanted.FindAll(thing => thing.Kind == EntityKind.Level), _counts), _book, _gaps, _effects,
                    LoadCelebrations(wanted), _reporter);
                yield return ViewerSession.Until(() => _stop() || AreEffectsReady(wanted) && _celebrations?.Step() != false, LongestWait);
                yield return InSteps(wanted, thing => (thing.Kind, thing.Key), Enter);
                Arrange();
                yield return InSteps(ModelsToMake(), thing => (thing.Kind, thing.Key), GetReady);
                if (bursts)
                    yield return MakeBursts();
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
            if (_stays == null)
                return;
            // Who leaves goes first: their models may be needed for who comes.
            _stays.Move(time);
            foreach (int stay in _stays.Left)
                Leave(_whose[stay]);
            // Of too many effects the newest are shown.
            int effects = 0;
            for (int i = _stays.Now.Count - 1; i >= 0; i--)
            {
                Thing thing = _whose[_stays.Now[i]];
                if (thing.IsEffect && ++effects > MostEffectsAtOnce)
                    Leave(thing);
            }
            for (int i = 0; i < _stays.Now.Count; i++)
            {
                Thing thing = _whose[_stays.Now[i]];
                if (thing.HasFailed || thing.IsEffect && effects-- > MostEffectsAtOnce)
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
            _bursts?.Move(time);
        }

        internal override void Finish(int time)
        {
            if (_stays == null)
                return;
            foreach (int stay in _stays.Now)
            {
                Thing thing = _whose[stay];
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

        internal override void Film(int time)
        {
            if (_stays == null)
                return;
            foreach (int stay in _stays.Now)
            {
                Thing thing = _whose[stay];
                if (thing.Model == null || thing.Track.Kind != EntityKind.Effect)
                    continue;
                try
                {
                    bool isHidden = thing.IsByHead && IsInTheWay(thing.Track, time);
                    thing.Model.HideDrawing(isHidden);
                    if (thing.IsCharge)
                        thing.Model.ShowThroughScope(_view.IsAtScopeOf(HeadEffects.CarrierOf(thing.Track, time)));
                    if (_reporter != null && _view.EyesOf != 0)
                        Note(thing.Track, time, isHidden);
                }
                catch (Exception e)
                {
                    Fail(thing, e);
                }
            }
        }

        /// <summary>Whether it would be right in front of the eyes that the camera is at, or near to.</summary>
        private bool IsInTheWay(EntityTrack effect, int time) =>
            IsInTheWayOf(_view.EyesOf, effect, time) || IsInTheWayOf(_view.To.Player, effect, time) || IsInTheWayOf(_view.Left.Player, effect, time);

        private bool IsInTheWayOf(int whose, EntityTrack effect, int time) =>
            _view.ClosenessOf(whose) > 0 && FindHead(whose, time, out Vector3 head, out float size) && HeadEffects.Hides(_hole, effect, time, whose, head, size);

        /// <summary>Where a player's head is, or would be without a double, and how big they are. False for one who isn't anywhere.</summary>
        private bool FindHead(int whose, int time, out Vector3 at, out float size)
        {
            at = Vector3.zero;
            size = 1;
            if (!(_hole.Entity(whose) is EntityTrack player))
                return false;
            size = Followed.SizeOf(player, time);
            Transform head = ScreenKit.HeadOn(_chestOf(whose));
            if (head != null)
            {
                at = head.position;
                return true;
            }
            if (!_hole.PlaceOf(player, time, out at, out _))
                return false;
            at += size * HeadNames.HeadHeight * Vector3.up;
            return true;
        }

        /// <summary>For the check report: what was hidden from the eyes that the view is through, and what was left right in front of them.</summary>
        private void Note(EntityTrack effect, int time, bool isHidden)
        {
            if (isHidden || FindHead(_view.EyesOf, time, out Vector3 head, out float size)
                && HeadEffects.IsNear(_hole, effect, time, _view.EyesOf, head + (EyeLook.Height - HeadNames.HeadHeight) * size * Vector3.up, size))
                _reporter.Report.Eyes.Effect(ThingKey.NameOf(effect.Key), isHidden, Time.unscaledDeltaTime);
        }

        internal override void LetGo()
        {
            _things.Clear();
            _whose.Clear();
            _stays = null;
            _bursts = null;
            _models?.Clear();
            _celebrations?.LetGo();
            _celebrations = null;
        }

        /// <summary>The things that can be shown as far as the game goes, up to a number. Says which kinds can't.</summary>
        private List<EntityTrack> Wanted()
        {
            var wanted = new List<EntityTrack>();
            var missing = new HashSet<string>();
            int things = 0, effects = 0;
            bool tooMany = Bursts.AreTooMany(_hole.Bursts);
            if (_hole.Bursts.Count > 0 && !GameAccess.Works(GameAccess.ShowEffects))
                missing.Add(GameAccess.ShowEffects);
            foreach (EntityTrack track in _hole.Entities)
            {
                string feature = FeatureOf(track);
                if (feature == null || PlaceOf(track)?.HasPlace != true)
                    continue;
                _counts.Count(track.Kind);
                if (!GameAccess.Works(feature))
                    missing.Add(feature);
                else if (IsEffect(track.Kind) ? effects++ < MostEffects : things++ < MostThings)
                    wanted.Add(track);
                else
                    tooMany = true;
            }
            foreach (string feature in missing)
                Notices.ShowMissing(feature);
            if (tooMany)
                Notices.SayTooMany();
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
                case EntityKind.PlayerExtras:
                    return GameAccess.ShowExtras;
                case EntityKind.Effect:
                    return ThingKey.ReadCelebration(thing.Key, out _) ? GameAccess.ShowCelebrations : GameAccess.ShowEffects;
                case EntityKind.Cloud:
                    return GameAccess.ShowStorms;
                default:
                    return null;
            }
        }

        private static bool IsEffect(EntityKind kind) => kind == EntityKind.Effect || kind == EntityKind.Cloud;

        /// <summary>What is part of a player is where they are.</summary>
        private EntityTrack PlaceOf(EntityTrack thing) => thing.Kind == EntityKind.PlayerExtras ? _hole.Entity(thing.Owner) : thing;

        /// <summary>Starts loading the effects that players wore for holing out. Null when there are none.</summary>
        private CelebrationModels LoadCelebrations(List<EntityTrack> wanted)
        {
            foreach (EntityTrack thing in wanted)
                if (thing.Kind == EntityKind.Effect && ThingKey.ReadCelebration(thing.Key, out string cosmetic))
                {
                    _celebrations ??= new CelebrationModels(_gaps);
                    if (!_gaps.Try(GameAccess.ShowCelebrations, () => _celebrations.Begin(cosmetic)))
                        break;
                }
            return _celebrations;
        }

        private bool AreEffectsReady(List<EntityTrack> wanted)
        {
            if (!GameAccess.Works(GameAccess.ShowEffects))
                return true;
            foreach (EntityTrack thing in wanted)
                if (thing.Kind == EntityKind.Effect && !ThingSources.IsEffectReady(thing.Key))
                    return false;
            return _hole.Bursts.Keys.TrueForAll(ThingSources.IsEffectReady);
        }

        /// <summary>Does something with each, as many in a frame as there is time for, until it is told to stop.</summary>
        /// <param name="modelOf">Which model it is about. When something fails with that, all others with it are left out.</param>
        private IEnumerator InSteps<T>(List<T> things, Func<T, (EntityKind Kind, string Key)> modelOf, Action<T> step)
        {
            yield return null;
            long from = Stopwatch.GetTimestamp();
            foreach (T thing in things)
            {
                if (_stop())
                    yield break;
                if (!_broken.Contains(modelOf(thing)))
                    try
                    {
                        step(thing);
                    }
                    catch (Exception e)
                    {
                        _broken.Add(modelOf(thing));
                        Failed(modelOf(thing).Kind, modelOf(thing).Key, e);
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
                _counts.LostParts(track.Key, parts.NotFound, parts.NotFoundWithParticles);
                if (parts.HasTooMany)
                    Notices.SayTooMany();
                _things.Add(new Thing { Track = track, Parts = parts, Place = PlaceOf(track), IsEffect = IsEffect(track.Kind), IsByHead = track.Kind == EntityKind.Effect && HeadEffects.Concerns(track.Key), IsCharge = track.Kind == EntityKind.Effect && track.Key == RebuiltCrosshair.Railgun });
                return;
            }
            // Those of the level are counted, and told about in one line.
            if (track.Kind != EntityKind.Level)
                SayUnknown(track.Kind, track.Key);
        }

        private void SayUnknown(EntityKind kind, string key)
        {
            if (ThingKey.ReadCelebration(key, out _))
            {
                _effects.Report?.NotShown(key, "couldn't be loaded");
                Notices.SayOnce("celebration", "A player's effect for holing out couldn't be loaded.");
                return;
            }
            if (IsEffect(kind))
                _effects.Report?.NotShown(key, "not in this version of the game");
            else if (!_counts.Unknown.Contains(key))
                _counts.Unknown.Add(key);
            string name = ThingKey.NameOf(key);
            Notices.SayOnce("model:" + name, $"This version of the game has no {name}, so it isn't shown.");
        }

        /// <summary>
        /// Works out when each thing is there. All of them come and go; players and balls don't. One that does so too often is
        /// left out.
        /// </summary>
        private void Arrange()
        {
            var stays = new List<(int From, int To, Thing Whose)>();
            if (_things.RemoveAll(thing => !TryArrange(thing, stays)) > 0)
                Notices.SayTooMany();
            // Those that came at the same moment stay in the order they are in the file.
            stays = stays.OrderBy(stay => stay.From).ToList();
            _whose.AddRange(stays.ConvertAll(stay => stay.Whose));
            _stays = new Stays(stays.ConvertAll(stay => stay.From).ToArray(), stays.ConvertAll(stay => stay.To).ToArray());
        }

        /// <summary>Adds each time that a thing is there. False, and none of them, when there would be too many.</summary>
        private static bool TryArrange(Thing thing, List<(int From, int To, Thing Whose)> stays)
        {
            HereTrack here = thing.Track.Presence;
            int before = stays.Count, from = -1;
            for (int i = 0; i <= here.Count; i++)
            {
                bool now = i < here.Count && here.Values[i];
                if (now == from >= 0)
                    continue;
                if (!now)
                {
                    if (stays.Count == MostStays)
                    {
                        stays.RemoveRange(before, stays.Count - before);
                        return false;
                    }
                    stays.Add((from, i < here.Count ? here.Times[i] : int.MaxValue, thing));
                }
                from = now ? here.Times[i] : -1;
            }
            return true;
        }

        /// <summary>For stepped work: gets the effects ready that only play once, and models for them.</summary>
        private IEnumerator MakeBursts()
        {
            var bursts = new Bursts(_hole.Bursts, _models, (key, e) => Failed(EntityKind.Effect, key, e));
            List<string> keys = _hole.Bursts.Keys;
            yield return InSteps(Enumerable.Range(0, keys.Count).ToList(), kind => (EntityKind.Effect, keys[kind]), kind =>
            {
                if (!bursts.Enter(kind))
                    SayUnknown(EntityKind.Effect, keys[kind]);
            });
            if (_stop())
                yield break;
            int[] needs = bursts.Arrange();
            var ready = new List<int>();
            for (int kind = 0; kind < needs.Length; kind++)
                for (int i = 0; i < needs[kind] && ready.Count < MostReady; i++)
                    ready.Add(kind);
            yield return InSteps(ready, kind => (EntityKind.Effect, keys[kind]), kind => _models.Prepare(EntityKind.Effect, keys[kind]));
            _bursts = bursts;
        }

        /// <summary>
        /// For each model that is to be made ahead, a thing that it is for. Those of which more or less is known can't share
        /// models, so they are counted apart.
        /// </summary>
        private List<EntityTrack> ModelsToMake()
        {
            var needs = new Dictionary<(EntityKind, string), EntityTrack>(FileText.Keys);
            foreach (Thing thing in _things)
                needs.TryAdd((thing.Track.Kind, thing.Track.Key), thing.Track);
            var all = new List<EntityTrack>();
            int things = 0, effects = 0;
            foreach (IGrouping<uint, Thing> alike in _things.GroupBy(thing => thing.Parts.Known))
                foreach (KeyValuePair<(EntityKind, string), int> need in ModelNeeds.Of(alike.Select(thing => thing.Track)))
                    for (int i = 0; i < need.Value; i++)
                        if ((IsEffect(needs[need.Key].Kind) ? effects++ : things++) < MostReady)
                            all.Add(needs[need.Key]);
                        else
                            break;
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
            if (!_hole.PlaceOf(thing.Place, time, out Vector3 p, out Quaternion r))
            {
                if (thing.Model != null)
                    GiveBack(thing);
                return;
            }
            if (thing.Model == null)
            {
                if (!thing.IsEffect && _inUse == MostAtOnce)
                {
                    Notices.SayTooMany();
                    return;
                }
                thing.Model = _models.Take(thing.Track.Kind, thing.Track.Key, thing.Parts);
                if (thing.Model == null)
                    return;
                CountIn(thing, 1);
                thing.Model.Follow(thing.Parts, time, (uint)thing.Track.Id, thing.Place, thing.IsEffect ? thing.Track.Id : 0);
            }
            thing.Model.Move(time, p, r);
        }

        private void CountIn(Thing thing, int change)
        {
            if (!thing.IsEffect)
                _inUse += change;
        }

        private void GiveBack(Thing thing)
        {
            _models.Return(thing.Track.Kind, thing.Track.Key, thing.Model);
            thing.Model = null;
            CountIn(thing, -1);
        }

        /// <summary>It isn't there any more, or there is no room for it.</summary>
        private void Leave(Thing thing)
        {
            if (thing.Model == null)
                return;
            try
            {
                GiveBack(thing);
            }
            catch (Exception e)
            {
                Fail(thing, e);
            }
        }

        private void Failed(EntityKind kind, string key, Exception e)
        {
            _gaps.Failed(key, e);
            if (IsEffect(kind))
                _effects.Report?.NotShown(key, MessageTally.Causes(e));
        }

        /// <summary>It isn't shown any more. Its model isn't used again either, as nobody knows what state it is in.</summary>
        private void Fail(Thing thing, Exception e)
        {
            thing.HasFailed = true;
            Failed(thing.Track.Kind, thing.Track.Key, e);
            if (thing.Model == null)
                return;
            new GuardedStep("letting go of a model", thing.Model.LetGo).Run();
            thing.Model = null;
            CountIn(thing, -1);
        }

        private void Note()
        {
            _counts.Models = _models?.Count ?? 0;
            _counts.MaterialsNotFound = _book?.NotFound ?? 0;
        }

        /// <summary>How many effects there are, for the check report.</summary>
        private void CountEffects(EffectReport report)
        {
            var kinds = new HashSet<string>(_hole.Bursts.Keys, FileText.Keys);
            // The same hole can be put up twice.
            report.Others = 0;
            foreach (EntityTrack thing in _hole.Entities)
                if (IsEffect(thing.Kind))
                {
                    kinds.Add(thing.Key);
                    report.Others++;
                }
            report.Kinds = kinds.Count;
            report.Bursts = _hole.Bursts.Count;
        }
    }
}
