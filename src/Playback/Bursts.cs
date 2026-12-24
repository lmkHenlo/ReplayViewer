using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Shows the effects that only play once where they are: footsteps, hits, splashes. There are thousands in a hole and few
    /// at a time, so a frame only looks at those that come and go in it.
    /// </summary>
    internal sealed class Bursts
    {
        /// <summary>Several times what a match has. A file can claim far more.</summary>
        internal const int Most = 100_000, MostAtOnce = 300;

        private readonly BurstTrack _track;
        private readonly ThingModels _models;
        /// <summary>Told of a kind that has failed.</summary>
        private readonly Action<string, Exception> _failed;
        private readonly int _count;
        /// <summary>By key. Null for one that can't be shown.</summary>
        private readonly RigTracks[] _kinds;
        /// <summary>How long each kind lasts, in ticks.</summary>
        private readonly int[] _lengths;
        /// <summary>By burst. Null while it isn't shown.</summary>
        private RigPlayer[] _shown;
        private Stays _stays;

        internal Bursts(BurstTrack track, ThingModels models, Action<string, Exception> failed)
        {
            _track = track;
            _models = models;
            _failed = failed;
            _count = Math.Min(track.Count, Most);
            _kinds = new RigTracks[track.Keys.Count];
            _lengths = new int[_kinds.Length];
        }

        internal static bool AreTooMany(BurstTrack track) => track.Count > Most;

        /// <summary>Finds out how one kind looks, and says whether it can be shown.</summary>
        internal bool Enter(int kind)
        {
            string key = _track.Keys[kind];
            if (!_models.Has(EntityKind.Effect, key))
                return false;
            _kinds[kind] = _models.AsMade(EntityKind.Effect, key, out _lengths[kind]);
            return true;
        }

        /// <summary>
        /// To be called once every kind is entered. Gives how many models there have to be of each at once, up to what is ever
        /// shown at a time.
        /// </summary>
        internal int[] Arrange()
        {
            int[] from = new int[_count], to = new int[_count];
            for (int i = 0; i < _count; i++)
            {
                Burst burst = _track.All[i];
                from[i] = burst.Time;
                // One that can't be shown is there for no time.
                to[i] = (int)Math.Min((long)burst.Time + _lengths[burst.Key], int.MaxValue);
            }
            _shown = new RigPlayer[_count];
            _stays = new Stays(from, to);

            var now = new int[_kinds.Length];
            var most = new int[_kinds.Length];
            // They come in order, and those of one kind end in order.
            var first = new int[_kinds.Length];
            for (int i = 0; i < _count; i++)
            {
                int kind = _track.All[i].Key;
                if (_kinds[kind] == null)
                    continue;
                now[kind]++;
                for (; first[kind] < i && (to[first[kind]] <= from[i] || _track.All[first[kind]].Key != kind); first[kind]++)
                    if (_track.All[first[kind]].Key == kind)
                        now[kind]--;
                most[kind] = Math.Min(Math.Max(most[kind], now[kind]), MostAtOnce);
            }
            return most;
        }

        internal void Move(int time)
        {
            _stays.Move(time);
            foreach (int burst in _stays.Left)
                GiveBack(burst);
            // Of too many the newest are shown.
            List<int> now = _stays.Now;
            int first = Math.Max(now.Count - MostAtOnce, 0);
            for (int i = 0; i < first; i++)
                GiveBack(now[i]);
            for (int i = first; i < now.Count; i++)
                Show(now[i]);
        }

        private void Show(int burst)
        {
            ref Burst one = ref _track.All[burst];
            // Its kind has failed.
            if (_kinds[one.Key] == null)
                return;
            try
            {
                RigPlayer model = _shown[burst];
                if (model == null)
                {
                    model = _models.Take(EntityKind.Effect, _track.Keys[one.Key], _kinds[one.Key]);
                    if (model == null)
                        return;
                    _shown[burst] = model;
                    // Below 0, as things have the numbers above.
                    model.Play(_kinds[one.Key], one, SeedOf(one), -1L - burst);
                }
                model.ShowParticles();
            }
            catch (Exception e)
            {
                Fail(burst, e);
            }
        }

        /// <summary>When and where it was is all there is to tell one from another.</summary>
        private static uint SeedOf(in Burst burst) =>
            unchecked((uint)burst.Time * 31u + (uint)(int)(burst.P.x * SegmentCodec.PlaceSteps) * 17u + (uint)(int)(burst.P.z * SegmentCodec.PlaceSteps));

        private void GiveBack(int burst)
        {
            RigPlayer model = _shown[burst];
            if (model == null)
                return;
            _shown[burst] = null;
            try
            {
                _models.Return(EntityKind.Effect, _track.Keys[_track.All[burst].Key], model);
            }
            catch (Exception e)
            {
                Fail(burst, e);
            }
        }

        /// <summary>None of its kind are shown any more.</summary>
        private void Fail(int burst, Exception e)
        {
            int kind = _track.All[burst].Key;
            _kinds[kind] = null;
            _failed(_track.Keys[kind], e);
            foreach (int one in _stays.Now)
                if (_track.All[one].Key == kind && _shown[one] != null)
                {
                    new GuardedStep("letting go of a model", _shown[one].LetGo).Run();
                    _shown[one] = null;
                }
        }
    }
}
