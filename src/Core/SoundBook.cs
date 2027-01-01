using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>One of a sound's values over its time: its volume or a setting.</summary>
    internal sealed class SoundValueTrack : Track<float>
    {
        internal const int Bytes = 4 + 4;
        /// <summary>Which it is, see <see cref="SoundValueSample.Node"/>.</summary>
        internal uint Node;

        internal SoundValueTrack() : base(Bytes) { }

        /// <summary>For a track that isn't empty.</summary>
        internal float At(int time)
        {
            int i = Math.Max(Find(time), 0);
            float fraction = i + 1 < Count ? Sound.Fraction(Times[i], Times[i + 1], time) : 0;
            return fraction == 0 ? Values[i] : Stretch.Blend(Values[i], Values[i + 1], fraction);
        }
    }

    /// <summary>Where a sound was over its time.</summary>
    internal sealed class SoundPlaceTrack : Track<SoundPlaceSample>
    {
        internal SoundPlaceTrack() : base(4 + 24) { }

        /// <summary>For a track that isn't empty.</summary>
        /// <param name="on">What the place is relative to, as in <see cref="SoundPlaceSample.On"/>.</param>
        internal Vector3 At(int time, out int on)
        {
            int i = Math.Max(Find(time), 0);
            on = Values[i].On;
            // From one thing to another there is no way between the two places.
            float fraction = i + 1 < Count && Values[i + 1].On == on ? Sound.Fraction(Times[i], Times[i + 1], time) : 0;
            return fraction == 0 ? Values[i].P : Stretch.Blend(Values[i].P, Values[i + 1].P, fraction);
        }
    }

    /// <summary>One sound of a hole, from when it began to when it was over.</summary>
    internal sealed class Sound
    {
        /// <summary>
        /// How often the sounds that are going are looked at, in ticks. A value that changed is saved then, so it holds until
        /// just before its next sample.
        /// </summary>
        internal const int LookEvery = Ticks.PerSecond / 10;
        /// <summary>The same, as late as a look can come when the frames are long.</summary>
        private const int Glide = LookEvery * 5 / 4;

        internal int Id;
        internal string Key = "";
        /// <summary>When it began. Below 0 for one that was going when the hole began.</summary>
        internal int From;
        /// <summary>When it was told to end, or -1.</summary>
        internal int Stopped = -1;
        /// <summary>It was cut off then, instead of fading out.</summary>
        internal bool WasCut;
        /// <summary>When it was over. One that nobody heard the end of is over with the hole.</summary>
        internal int To = int.MaxValue;
        /// <summary>Null for one that has no place.</summary>
        internal SoundPlaceTrack Place;
        internal readonly List<SoundValueTrack> Values = new List<SoundValueTrack>();

        internal SoundValueTrack Value(uint node)
        {
            // Asked for all the time while a replay is heard, so it leaves nothing behind.
            foreach (SoundValueTrack one in Values)
                if (one.Node == node)
                    return one;
            return null;
        }

        /// <summary>How much of the way from one sample to the next is behind.</summary>
        internal static float Fraction(int from, int to, int time)
        {
            int moving = Math.Min(to - from, Glide), passed = time - (to - moving);
            return passed > 0 ? passed / (float)moving : 0;
        }
    }

    /// <summary>
    /// All the sounds of a hole, put together from its blocks in order. Every block names the sounds that go on, so what was
    /// lost with one costs only that part: a sound that isn't named any more ended in it.
    /// </summary>
    internal sealed class SoundBook
    {
        /// <summary>Many times what a real hole has. More of them are left out.</summary>
        internal const int Most = 200_000;
        /// <summary>Several times what the recorder follows at once. With no end to it, a small file could keep a hole loading for minutes.</summary>
        internal const int MostAtOnce = 10_000;
        /// <summary>Different settings that one sound can have. The game's have two at most.</summary>
        private const int MostValues = 16;
        private const int SoundBytes = 250, TrackBytes = 120, NameBytes = 300;

        private readonly List<Sound> _all = new List<Sound>();
        /// <summary>Those that aren't over yet, by their id.</summary>
        private readonly Dictionary<TrackKey, Sound> _going = new Dictionary<TrackKey, Sound>();
        private readonly HashSet<TrackKey> _named = new HashSet<TrackKey>();
        private readonly List<TrackKey> _gone = new List<TrackKey>();
        private readonly Dictionary<string, SoundNameSample> _names = new Dictionary<string, SoundNameSample>(FileText.Keys);
        /// <summary>One copy of every name, as each block brings its own.</summary>
        private readonly Dictionary<string, string> _keys = new Dictionary<string, string>(FileText.Keys);
        /// <summary>Up to when it is known what was going.</summary>
        private int _known;
        /// <summary>Whether the last segment brought its sounds, or lost them. One without any says that nothing goes on.</summary>
        private bool _heard = true;
        /// <summary>What seems to be over has its end already, so that many empty segments don't each go through all of it.</summary>
        private bool _hasEnds;

        /// <summary>In the order they were first heard.</summary>
        internal IReadOnlyList<Sound> All => _all;
        internal int Count => _all.Count;

        /// <summary>The sound engine's own number for a name. False when none was saved.</summary>
        internal bool TryGetNumber(string key, out SoundNameSample number) => _names.TryGetValue(key, out number);

        internal void Add(SegmentData block, MemoryBudget budget)
        {
            _heard = true;
            _hasEnds = false;
            _named.Clear();
            foreach (SoundSample s in block.Sounds)
                if (s.Change == SoundChange.GoesOn && _going.ContainsKey(new TrackKey(s.Id)))
                    _named.Add(new TrackKey(s.Id));
            EndForgotten();
            foreach (SoundNameSample s in block.SoundNames)
            {
                string key = Shared(s.Key, budget);
                _names[key] = new SoundNameSample { Time = s.Time, Key = key, A = s.A, B = s.B, C = s.C, D = s.D };
            }
            foreach (SoundSample s in block.Sounds)
                if (s.Change == SoundChange.GoesOn || s.Change == SoundChange.Starts)
                    Begin(s, budget);
            // Before any of them is over, as its last values are in the same block.
            foreach (SoundPlaceSample s in block.SoundPlaces)
                if (_going.TryGetValue(new TrackKey(s.Id), out Sound sound))
                {
                    if (sound.Place == null)
                    {
                        budget.Take(TrackBytes);
                        sound.Place = new SoundPlaceTrack();
                    }
                    sound.Place.Add(s.Time, s, budget);
                }
            foreach (SoundValueSample s in block.SoundValues)
                if (_going.TryGetValue(new TrackKey(s.Id), out Sound sound))
                    ValueOf(sound, s.Node, budget)?.Add(s.Time, s.Value, budget);
            foreach (SoundSample s in block.Sounds)
                if (s.Change != SoundChange.GoesOn && s.Change != SoundChange.Starts)
                    End(s);
            _known = block.End;
        }

        /// <summary>The block that belongs to the segment before is damaged.</summary>
        internal void Lost() => _heard = true;

        /// <summary>
        /// Another segment, or the end of the hole. Its sounds come after it. When the one before had none, nothing was going any
        /// more: what seems to be ended in a block that was lost. Unless a later block names it again, as then only the block that
        /// was between them is missing.
        /// </summary>
        internal void NextSegment()
        {
            if (!_heard && !_hasEnds)
            {
                foreach (Sound sound in _going.Values)
                    sound.To = Math.Max(_known, sound.From);
                _hasEnds = true;
            }
            _heard = false;
        }

        /// <summary>The hole is over, and all of its sounds with it.</summary>
        internal void End(int length)
        {
            foreach (Sound sound in _all)
                sound.To = Math.Min(sound.To, Math.Max(length, sound.From));
            _going.Clear();
        }

        private void Begin(in SoundSample s, MemoryBudget budget)
        {
            var key = new TrackKey(s.Id);
            if (_going.TryGetValue(key, out Sound there))
            {
                there.To = int.MaxValue;
                return;
            }
            if (_all.Count == Most || _going.Count == MostAtOnce)
                return;
            budget.Take(SoundBytes);
            var sound = new Sound { Id = s.Id, Key = Shared(s.Key, budget), From = s.Time - s.Age };
            _all.Add(sound);
            _going.Add(key, sound);
        }

        private void End(in SoundSample s)
        {
            var key = new TrackKey(s.Id);
            if (!_going.TryGetValue(key, out Sound sound))
                return;
            if (s.Change == SoundChange.Over)
            {
                sound.To = Math.Max(s.Time, sound.From);
                _going.Remove(key);
            }
            else if (sound.Stopped < 0 || s.Change == SoundChange.IsCut && !sound.WasCut)
            {
                sound.Stopped = s.Time;
                sound.WasCut = s.Change == SoundChange.IsCut;
            }
        }

        private void EndForgotten()
        {
            foreach (KeyValuePair<TrackKey, Sound> one in _going)
                if (!_named.Contains(one.Key))
                    _gone.Add(one.Key);
            foreach (TrackKey key in _gone)
            {
                Sound sound = _going[key];
                sound.To = Math.Max(_known, sound.From);
                _going.Remove(key);
            }
            _gone.Clear();
        }

        private static SoundValueTrack ValueOf(Sound sound, uint node, MemoryBudget budget)
        {
            foreach (SoundValueTrack value in sound.Values)
                if (value.Node == node)
                    return value;
            if (sound.Values.Count == MostValues)
                return null;
            budget.Take(TrackBytes);
            var made = new SoundValueTrack { Node = node };
            sound.Values.Add(made);
            return made;
        }

        private string Shared(string key, MemoryBudget budget)
        {
            key ??= "";
            if (_keys.TryGetValue(key, out string same))
                return same;
            budget.Take(NameBytes);
            _keys.Add(key, key);
            return key;
        }
    }
}
