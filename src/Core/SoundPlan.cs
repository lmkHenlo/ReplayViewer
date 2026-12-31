using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer
{
    /// <summary>What a replay has to know of one of the game's sounds. The sound engine says all of it.</summary>
    internal sealed class SoundAbout
    {
        /// <summary>Something that changes how it sounds, such as what a foot stepped on.</summary>
        internal struct Setting
        {
            /// <summary>Its number in the file, see <see cref="NodePath.Hash"/>.</summary>
            internal uint Node;
            internal string Name;
            internal float Least, Most, First;

            /// <summary>One that the sound can have, whatever a file says.</summary>
            internal float Clean(float value) => Math.Min(Math.Max(float.IsNaN(value) ? First : value, Least), Most);

            /// <summary>
            /// The value to make a copy with. Whole ones stay, as they stand for something. The rest go to the next eighth, or
            /// every one of them would need a copy of its own.
            /// </summary>
            internal float ForCopy(float value)
            {
                value = Clean(value);
                float whole = (float)Math.Round(value), eighth = (Most - Least) / 8;
                if (Math.Abs(value - whole) < 1e-3f)
                    return whole;
                return eighth > 0 ? Least + (float)Math.Round((value - Least) / eighth) * eighth : value;
            }
        }

        internal string Name = "";
        /// <summary>It is over after a while, whatever anybody does.</summary>
        internal bool EndsItself;
        /// <summary>It comes from somewhere, and isn't just there.</summary>
        internal bool HasPlace;
        /// <summary>In metres: up to where it is at its loudest, and from where on it can't be heard.</summary>
        internal float Nearest = 1, Farthest = 20;
        /// <summary>How it gets quieter in between, see <see cref="PanLaw.Fall"/>. Known once there is a copy.</summary>
        internal volatile int Curve;
        internal Setting[] Settings = Array.Empty<Setting>();
    }

    /// <summary>
    /// One copy: which sound, with what settings, which of its takes, as many of them never sound the same twice, and what is
    /// done to it meanwhile.
    /// </summary>
    internal sealed class CopyKey : IEquatable<CopyKey>
    {
        internal readonly SoundAbout About;
        /// <summary>In the order of its settings.</summary>
        internal readonly float[] Values;
        internal readonly int Take;
        /// <summary>Null for all of a sound that ends by itself.</summary>
        internal readonly SoundScript Script;
        private readonly int _hash;

        internal CopyKey(SoundAbout about, float[] values, int take, SoundScript script = null)
        {
            Script = script;
            About = about;
            Values = values;
            Take = take;
            int hash = StringComparer.Ordinal.GetHashCode(about.Name) * 31 + take;
            foreach (float value in values)
                hash = hash * 31 + value.GetHashCode();
            _hash = hash * 31 + (script?.GetHashCode() ?? 0);
        }

        internal CopyKey With(int take) => new CopyKey(About, Values, take, Script);

        public bool Equals(CopyKey other) => other != null && _hash == other._hash && Take == other.Take && About.Name == other.About.Name && Equals(Script, other.Script) && Values.SequenceEqual(other.Values);

        public override bool Equals(object other) => Equals(other as CopyKey);

        public override int GetHashCode() => _hash;
    }

    internal enum Became : byte { Nothing, Faint, Crowded, Played }

    /// <summary>A sound of a hole that is played.</summary>
    internal sealed class PlannedSound
    {
        /// <summary>One that nobody told to end can seem to be over this much before its copy is, in ticks, as it is only looked at now and then.</summary>
        private const int Early = Ticks.PerSecond * 3 / 10;
        private const int Cut = Ticks.PerSecond / 100, Broken = Ticks.PerSecond / 20;

        internal readonly Sound Of;
        internal CopyKey Copy;
        internal readonly bool OnlyOwn;
        /// <summary>For the report, from the thread that makes the sound: what became of it at best, however often its time comes.</summary>
        internal Became Became;
        internal bool WasLate;
        /// <summary>Null when it was never told to be louder or quieter.</summary>
        private readonly SoundValueTrack _volume;

        internal PlannedSound(Sound of, CopyKey copy, bool onlyOwn)
        {
            Of = of;
            Copy = copy;
            OnlyOwn = onlyOwn;
            _volume = of.Value(SoundValueSample.Volume);
            if (_volume != null && _volume.Count == 0)
                _volume = null;
        }

        internal int From => Of.From;

        /// <summary>When its copy has been played, in ticks.</summary>
        internal double End(SoundClip clip) => From + clip.Seconds * Ticks.PerSecond;

        /// <summary>
        /// How much of it is left at a time. It fades out from when it was told to end until it was over, and quickly when it was
        /// over long before its copy is.
        /// </summary>
        /// <param name="length">The hole's. What was over with the hole was still going.</param>
        internal float Left(double time, SoundClip clip, int length)
        {
            double from, to;
            if (Of.Stopped >= 0)
                (from, to) = (Of.Stopped, Of.WasCut || Of.To >= length ? Of.Stopped + (Of.WasCut ? Cut : Early) : Math.Max(Of.To, Of.Stopped + Cut));
            else if (Of.To < length && Of.To < End(clip) - Early)
                (from, to) = (Of.To, (double)Of.To + Broken);
            else
                return 1;
            return time <= from ? 1 : time >= to ? 0 : (float)((to - time) / (to - from));
        }

        /// <summary>As loud as the game told it to be then. More than a few times its own loudness is never meant.</summary>
        internal float Volume(int time)
        {
            float value = _volume == null ? 1 : _volume.At(time);
            return value > 0 ? Math.Min(value, 4) : 0;
        }
    }

    /// <summary>
    /// What of a hole's sounds is played, and with which copies. For now only those that end by themselves: the others need more
    /// than a copy.
    /// </summary>
    internal sealed class SoundPlan
    {
        /// <summary>In the order they begin.</summary>
        internal readonly List<PlannedSound> All = new List<PlannedSound>();
        /// <summary>How many there are by name that this can't play yet, and that this version of the game doesn't have.</summary>
        internal readonly Dictionary<string, int> Kept = new Dictionary<string, int>(), Unknown = new Dictionary<string, int>();
        /// <summary>How many copies it needs.</summary>
        internal int Copies { get; private set; }
        internal int Length { get; private set; }

        /// <summary>The number of the first sound that begins at a time or later.</summary>
        internal int FirstFrom(double time)
        {
            int low = 0, high = All.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (All[middle].From < time)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }

        /// <summary>How many different takes a sound gets that is heard so often in a hole.</summary>
        internal static int Takes(int times) => times < 3 ? 1 : times < 20 ? 3 : 6;

        /// <param name="about">Null for a sound that isn't there.</param>
        internal static SoundPlan Of(SoundBook sounds, int length, Func<string, SoundNameSample, SoundAbout> about)
        {
            var plan = new SoundPlan { Length = length };
            var known = new Dictionary<string, SoundAbout>();
            var times = new Dictionary<CopyKey, int>();
            foreach (Sound sound in sounds.All)
            {
                if (!known.TryGetValue(sound.Key, out SoundAbout one))
                {
                    sounds.TryGetNumber(sound.Key, out SoundNameSample number);
                    known.Add(sound.Key, one = about(sound.Key, number));
                }
                if (one == null || !one.EndsItself)
                {
                    Dictionary<string, int> count = one == null ? plan.Unknown : plan.Kept;
                    count.TryGetValue(sound.Key, out int before);
                    count[sound.Key] = before + 1;
                    continue;
                }
                var copy = new CopyKey(one, Array.ConvertAll(one.Settings, setting => setting.ForCopy(FirstOf(sound, setting))), 0);
                times.TryGetValue(copy, out int often);
                times[copy] = often + 1;
                bool onCamera = sound.Place != null && sound.Place.Count > 0 && sound.Place.Values[0].On == SoundPlaceSample.OnCamera;
                plan.All.Add(new PlannedSound(sound, copy, onCamera || SoundRules.IsOnlyOwn(one.Name, one.HasPlace)));
            }
            // One object for each copy, as there are thousands of steps.
            var keys = new Dictionary<CopyKey, CopyKey>();
            foreach (PlannedSound sound in plan.All)
            {
                CopyKey key = sound.Copy.With(Pick(sound.Of, Takes(times[sound.Copy])));
                if (!keys.TryGetValue(key, out CopyKey same))
                    keys.Add(key, same = key);
                sound.Copy = same;
            }
            plan.Copies = keys.Count;
            plan.All.Sort((a, b) => a.From != b.From ? a.From.CompareTo(b.From) : a.Of.Id.CompareTo(b.Of.Id));
            return plan;
        }

        /// <summary>Always the same for the same sound, and no pattern that can be heard.</summary>
        private static int Pick(Sound sound, int takes) => (int)((unchecked((uint)sound.From * 2654435761u + (uint)sound.Id * 40503u) >> 16) % (uint)takes);

        private static float FirstOf(Sound sound, in SoundAbout.Setting setting)
        {
            SoundValueTrack values = sound.Value(setting.Node);
            return values == null || values.Count == 0 ? setting.First : values.Values[0];
        }
    }
}
