using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// The sounds of a made-up hole where a lot goes on, saved as the recorder does it: a step for each footprint, wind, music and
    /// carts that never stop, and every second a few hits, voices and explosions. For seeing what they take in a file.
    /// </summary>
    internal sealed class SampleSounds
    {
        private const int Carts = 8, Brief = Ticks.PerSecond * 2 / 5;
        private static readonly string[] _others =
        {
            "event:/SFX/Player/Jump", "event:/SFX/Player/Swing Hit", "event:/SFX/Player/Normal Club Swing", "event:/SFX/Projectile/Projectile hit", "event:/SFX/Item/Rocket Launcher/rocket explode",
            "event:/SFX/Player/Knocked out", "event:/SFX/Emote/Player/Golf Clap", "event:/SFX/Golf Cart/Golf cart hit", "event:/SFX/Announcer/In Game/Nice Shot", "event:/SFX/General/Jump Pad",
        };
        private static readonly uint _material = NodePath.Hash("MaterialType"), _object = NodePath.Hash("Object"), _intensity = NodePath.Hash("intensity"), _wind = NodePath.Hash("Wind Speed");

        private readonly System.Random _random;
        private readonly HashSet<string> _named = new HashSet<string>();
        private readonly List<(int Id, int From, int To, string Key, Vector3 P, uint Setting, float Value)> _going = new List<(int, int, int, string, Vector3, uint, float)>();
        private readonly float[] _runs = new float[Carts];
        private int _last;

        internal SampleSounds(int seed) => _random = new System.Random(seed);

        internal int Count => _last;

        /// <summary>Adds the sounds of a part, whose bursts are there already.</summary>
        internal void Add(SegmentData to)
        {
            if (to.End == 0)
            {
                Start(to, 0, int.MaxValue, "event:/Ambience/Wind", default, _wind, .6f, false);
                Start(to, 0, int.MaxValue, "event:/Music/Coastal Theme", default, 0, 1, false);
                for (int i = 0; i < Carts; i++)
                    Start(to, 0, int.MaxValue, "event:/SFX/Golf Cart/Engine", default, _intensity, 0, true, 100 + i);
                return;
            }
            foreach (var one in _going)
            {
                to.Sounds.Add(new SoundSample { Id = one.Id, Time = to.Start, Change = SoundChange.GoesOn, Key = one.Key, Age = to.Start - one.From });
                Say(to, to.Start, one.Id, one.P, one.Setting, one.Value, one.Id > 2, one.Id > 2 && one.Id <= 2 + Carts ? 98 + one.Id : 0);
            }
            var starts = new List<(int Time, string Key, Vector3 P, uint Setting, float Value)>();
            foreach (BurstSample burst in to.Bursts)
                if (burst.Key == "CharacterFootprint")
                    starts.Add((burst.Time, "event:/SFX/Player/Footstep", burst.P, _material, _random.Next(3)));
            for (int time = to.Start; time < to.End; time += Ticks.PerSecond / 6)
            {
                string key = _others[_random.Next(_others.Length)];
                starts.Add((time, key, new Vector3(_random.Next(300), 4, _random.Next(300)), key.Contains("it") ? _object : 0, key.Contains("it") ? _random.Next(6) : 1));
            }
            for (int time = to.Start + Sound.LookEvery; time <= to.End; time += Sound.LookEvery)
                for (int i = 0; i < Carts; i++)
                {
                    // Half of the time a cart speeds up or slows down.
                    if ((time / (2 * Ticks.PerSecond) + i) % 2 == 0)
                        continue;
                    _runs[i] = Math.Min(1, Math.Max(0, _runs[i] + (float)(_random.NextDouble() - .5) * .3f));
                    to.SoundValues.Add(new SoundValueSample { Id = 3 + i, Time = time, Node = _intensity, Value = _runs[i] });
                }
            starts.Sort((a, b) => a.Time.CompareTo(b.Time));
            foreach (var one in starts)
            {
                End(to, one.Time);
                Start(to, one.Time, one.Time + Brief, one.Key, one.P, one.Setting, one.Value, true);
            }
            End(to, to.End);
        }

        private void End(SegmentData to, int until)
        {
            for (int i = 0; i < _going.Count; i++)
                if (_going[i].To < until)
                {
                    to.Sounds.Add(new SoundSample { Id = _going[i].Id, Time = _going[i].To, Change = SoundChange.Over });
                    _going.RemoveAt(i--);
                }
        }

        private void Start(SegmentData to, int time, int end, string key, Vector3 p, uint setting, float value, bool hasPlace, int on = 0)
        {
            int id = ++_last;
            if (_named.Add(key))
                to.SoundNames.Add(new SoundNameSample { Time = time, Key = key, A = _random.Next(), B = _random.Next(), C = _random.Next(), D = _random.Next() });
            to.Sounds.Add(new SoundSample { Id = id, Time = time, Change = SoundChange.Starts, Key = key });
            Say(to, time, id, p, setting, value, hasPlace, on);
            _going.Add((id, time, end, key, p, setting, value));
        }

        private static void Say(SegmentData to, int time, int id, Vector3 p, uint setting, float value, bool hasPlace, int on)
        {
            if (hasPlace)
                to.SoundPlaces.Add(new SoundPlaceSample { Id = id, Time = time, P = p, On = on });
            if (setting != 0)
                to.SoundValues.Add(new SoundValueSample { Id = id, Time = time, Node = setting, Value = value });
        }
    }
}
