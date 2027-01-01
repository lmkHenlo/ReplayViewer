using System;
using System.Collections.Generic;
using FMOD;
using FMOD.Studio;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ReplayViewer
{
    /// <summary>
    /// Records which of the game's sounds begin, change and end: no audio, only their names, places and settings. What
    /// <see cref="SoundLog"/> heard since the last frame is saved at the time of this one, and each sound that is going is looked
    /// at a few times a second. It comes after everything else, so that what a sound is on has an id.
    /// </summary>
    internal sealed class SoundCapture
    {
        /// <summary>Many times what a hole has.</summary>
        internal const int MostSounds = 100_000;
        /// <summary>How far a sound has to move to be heard there, in metres. On a thing it is mostly a hand or a foot that moves.</summary>
        private const float Moved = .1f, MovedOnThing = .5f;
        private const float Louder = .01f;
        /// <summary>The longest age that is told, in ticks: a day.</summary>
        private const double Oldest = 86400.0 * Ticks.PerSecond;

        private readonly Recorder _to;
        /// <summary>The names that this hole has already.</summary>
        private readonly HashSet<SoundKind> _named = new HashSet<SoundKind>();
        private Transform _camera;
        private int _last, _mostAtOnce, _listened;
        private float _fastest;
        private bool _isNewBlock, _saidFull;

        internal SoundCapture(Recorder to) => _to = to;

        /// <summary>What is compiled at the game's start, see <see cref="Recorder"/>.</summary>
        internal static Type[] UsedLater() => new[] { typeof(SoundCapture), typeof(SoundLog), typeof(SoundKind), typeof(HeardSound), typeof(SoundRules) };

        /// <summary>Recording sounds failed, so nobody listens any more.</summary>
        internal void Quit() => SoundLog.Quit();

        internal void Resume() => SoundLog.Resume();

        internal void NewHole()
        {
            for (int i = 0; i < SoundLog.Going.Count; i++)
                SoundLog.Going[i].Forget();
            foreach (SoundKind kind in _named)
                kind.Count = kind.Endless = 0;
            _named.Clear();
            _camera = null;
            _last = _mostAtOnce = _listened = 0;
            _fastest = 0;
            _isNewBlock = _saidFull = false;
            SoundLog.LeftOut = SoundLog.Missed = 0;
        }

        /// <summary>The next frame is the first of another block, which has to name all that goes on.</summary>
        internal void NewBlock() => _isNewBlock = true;

        /// <summary>Adds how many there were of each to the hole's numbers.</summary>
        internal void Count(HoleStats stats)
        {
            foreach (SoundKind kind in _named)
            {
                stats.CountSounds(kind.Name, kind.Count);
                stats.CountEndless(kind.Name, kind.Endless);
            }
            stats.SoundsLeftOut = SoundLog.LeftOut;
            stats.SoundsMissed = SoundLog.Missed;
            stats.SoundsAtOnce = _mostAtOnce;
            stats.FastestEar = _fastest;
            for (int i = 0; i < SoundLog.Going.Count; i++)
                if (SoundLog.Going[i].Id != 0)
                    stats.CountGoing(SoundLog.Going[i].Kind.Name);
        }

        /// <summary>What this frame cost, with what was heard before it.</summary>
        internal long Cost { get; private set; }

        internal void Save()
        {
            long from = Stopwatch.GetTimestamp();
            SoundLog.Check();
            if (_to.Practising)
                SoundLog.Meet();
            Camera camera = GameManager.Camera;
            _camera = camera == null ? null : camera.transform;
            if (_isNewBlock)
            {
                _isNewBlock = false;
                for (int i = 0; i < SoundLog.Going.Count; i++)
                    if (SoundLog.Going[i].Id != 0)
                        GoOn(SoundLog.Going[i]);
            }
            double now = Time.timeAsDouble;
            for (int i = 0; i < SoundLog.Going.Count; i++)
                if (!Follow(SoundLog.Going[i], now))
                    SoundLog.LetGo(i--);
            _mostAtOnce = Math.Max(_mostAtOnce, SoundLog.Going.Count);
            if (SoundLog.Going.Count > 0 && _to.Now - _listened >= Sound.LookEvery)
            {
                _listened = _to.Now;
                _fastest = Math.Max(_fastest, SoundLog.EarSpeed());
            }
            Cost = Stopwatch.GetTimestamp() - from + SoundLog.TakeCost();
        }

        /// <summary>False once it is over.</summary>
        private bool Follow(HeardSound sound, double now)
        {
            bool isNew = sound.Id == 0, isTurn = isNew || sound.IsReplaced || _to.Ending || _to.Now - sound.Looked >= Sound.LookEvery;
            bool isGoing = !isTurn || sound.IsGoing(now);
            if (isNew)
            {
                double age = (now - sound.At) * Ticks.PerSecond;
                // It ended before the hole began, or between two of its frames, and then it was still in it.
                if (!isGoing && age > _to.Now || !Enter(sound, age))
                    return false;
            }
            if (sound.IsStopped && !sound.SaidStopped || sound.IsCut && !sound.SaidCut)
                SayStopped(sound, _to.Now);
            if (!isTurn)
                return true;
            // Those that began together aren't all looked at together.
            sound.Looked = isNew ? _to.Now - sound.Id * 37 % Sound.LookEvery : _to.Now;
            if (isGoing || isNew)
                Look(sound);
            if (!isGoing)
                _to.Out.Sounds.Add(new SoundSample { Id = sound.Id, Time = _to.Now, Change = SoundChange.Over });
            return isGoing;
        }

        private bool Enter(HeardSound sound, double age)
        {
            if (_last == MostSounds)
            {
                if (!_saidFull)
                    _to.Note($"More than {MostSounds} sounds were played in one hole. The rest of them aren't in the replay.");
                _saidFull = true;
                return false;
            }
            sound.Id = ++_last;
            int ticks = (int)Math.Min(Math.Max(age, 0), Oldest);
            sound.Began = _to.Now - ticks;
            SoundKind kind = sound.Kind;
            kind.Count++;
            if (_named.Add(kind))
                _to.Out.SoundNames.Add(new SoundNameSample { Time = _to.Now, Key = kind.Name, A = kind.Number.Data1, B = kind.Number.Data2, C = kind.Number.Data3, D = kind.Number.Data4 });
            _to.Out.Sounds.Add(new SoundSample { Id = sound.Id, Time = _to.Now, Change = SoundChange.Starts, Key = kind.Name, Age = ticks });
            return true;
        }

        /// <summary>Tells the new block what it has to know of a sound from before it, as it was saved last.</summary>
        private void GoOn(HeardSound sound)
        {
            int time = _to.Out.Start;
            _to.Out.Sounds.Add(new SoundSample { Id = sound.Id, Time = time, Change = SoundChange.GoesOn, Key = sound.Kind.Name, Age = time - sound.Began });
            if (sound.SaidStopped)
                SayStopped(sound, time);
            if (sound.HasPlace)
            {
                SoundPlaceSample place = sound.Place;
                place.Time = time;
                _to.Out.SoundPlaces.Add(place);
            }
            if (sound.Volume != 1)
                SaveValue(sound, SoundValueSample.Volume, sound.Volume, time);
            for (int i = 0; i < sound.Kind.Settings.Length; i++)
                if (!float.IsNaN(sound.Values[i]))
                    SaveValue(sound, sound.Kind.Settings[i].Node, sound.Values[i], time);
        }

        private void SayStopped(HeardSound sound, int time)
        {
            sound.SaidStopped = true;
            sound.SaidCut = sound.IsCut;
            _to.Out.Sounds.Add(new SoundSample { Id = sound.Id, Time = time, Change = sound.IsCut ? SoundChange.IsCut : SoundChange.Stops });
        }

        private void SaveValue(HeardSound sound, uint node, float value, int time) =>
            _to.Out.SoundValues.Add(new SoundValueSample { Id = sound.Id, Time = time, Node = node, Value = value });

        /// <summary>Saves what has changed enough to be heard.</summary>
        private void Look(HeardSound sound)
        {
            EventInstance instance = sound.Instance;
            if (instance.getVolume(out float volume) == RESULT.OK)
            {
                volume = Rounded(volume, SegmentCodec.NumberSteps);
                bool isFirst = !sound.HasLooked;
                if (sound.VolumeGate.Visit(new Vector4(volume, 0, 0, 0), Louder) && !(isFirst && volume == 1))
                    SaveValue(sound, SoundValueSample.Volume, sound.Volume = volume, _to.Now);
            }
            SoundKind.Setting[] settings = sound.Kind.Settings;
            for (int i = 0; i < settings.Length; i++)
            {
                if (instance.getParameterByID(settings[i].Id, out float value) != RESULT.OK)
                    continue;
                value = Rounded(value, SegmentCodec.NumberSteps);
                if (sound.Gates[i].Visit(new Vector4(value, 0, 0, 0), settings[i].Enough))
                    SaveValue(sound, settings[i].Node, sound.Values[i] = value, _to.Now);
            }
            sound.HasLooked = true;
            SavePlace(sound);
        }

        private void SavePlace(HeardSound sound)
        {
            if (!TryPlace(sound, out Vector3 p, out int on))
                return;
            p = new Vector3(Rounded(p.x, SegmentCodec.SoundSteps), Rounded(p.y, SegmentCodec.SoundSteps), Rounded(p.z, SegmentCodec.SoundSteps));
            // Places on two things can't be compared.
            if (sound.HasPlace && sound.Place.On != on)
                sound.PlaceGate = default;
            if (!SegmentCodec.CanSave(p) || !sound.PlaceGate.Visit(p, on > 0 ? MovedOnThing : Moved))
                return;
            sound.HasPlace = true;
            _to.Out.SoundPlaces.Add(sound.Place = new SoundPlaceSample { Id = sound.Id, Time = _to.Now, P = p, On = on });
        }

        /// <summary>
        /// Where it is, and on what. One that isn't put on anything is where the game told the engine it is. False when it comes
        /// from nowhere.
        /// </summary>
        private bool TryPlace(HeardSound sound, out Vector3 p, out int on)
        {
            on = 0;
            p = Vector3.zero;
            if (sound.On == null)
            {
                if (!sound.Kind.HasPlace || sound.Instance.get3DAttributes(out ATTRIBUTES_3D place) != RESULT.OK)
                    return false;
                p = new Vector3(place.position.x, place.position.y, place.position.z);
                return true;
            }
            for (Transform up = sound.On; up != null; up = up.parent)
            {
                if (ReferenceEquals(up, _camera))
                {
                    on = SoundPlaceSample.OnCamera;
                    return true;
                }
                on = _to.EntityOf(up);
                if (on == 0)
                    continue;
                up.GetPositionAndRotation(out Vector3 from, out Quaternion turned);
                p = Rotation.Conjugate(turned) * (sound.On.position - from);
                return true;
            }
            p = sound.On.position;
            return true;
        }

        /// <summary>As it will be in the file, so that what is the same there is never saved twice.</summary>
        private static float Rounded(float value, int steps) => SegmentCodec.InSteps(value, steps, SegmentCodec.MaxNumber) / (float)steps;
    }
}
