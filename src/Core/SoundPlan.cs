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

    /// <summary>For the report, from the thread that makes the sound: what became of a sound at best, however often its time comes.</summary>
    internal sealed class Outcome
    {
        internal Became Became;
        internal bool WasLate;
    }

    /// <summary>
    /// A sound of a hole that is played, or a part of one. One that goes on by itself needs several copies: of what goes on, and
    /// of how it ends.
    /// </summary>
    internal sealed class PlannedSound
    {
        /// <summary>One that nobody told to end can seem to be over this much before its copy is, in ticks, as it is only looked at now and then.</summary>
        private const int Early = Ticks.PerSecond * 3 / 10;
        internal const int Cut = Ticks.PerSecond / 100, Broken = Ticks.PerSecond / 20;

        /// <summary>It ends when its copy does.</summary>
        internal const int WithCopy = int.MinValue;

        internal readonly Sound Of;
        internal CopyKey Copy;
        internal readonly bool OnlyOwn;
        internal readonly SoundGroup Group;
        /// <summary>When its copy begins, and when it starts to fade out, or <see cref="WithCopy"/>.</summary>
        internal readonly int From, Until;
        /// <summary>All parts of a sound have the same.</summary>
        internal readonly Outcome Outcome;
        private readonly int _fadeIn, _fadeOut;
        /// <summary>Null when it was never told to be louder or quieter.</summary>
        private readonly SoundValueTrack _volume;

        /// <summary>One that ends by itself.</summary>
        internal PlannedSound(Sound of, CopyKey copy, bool onlyOwn) : this(of, copy, onlyOwn, new Outcome(), of.From, WithCopy, 0, 0) { }

        /// <summary>A part of one that goes on.</summary>
        internal PlannedSound(Sound of, CopyKey copy, bool onlyOwn, Outcome outcome, int from, int until, int fadeIn, int fadeOut)
        {
            Of = of;
            Copy = copy;
            OnlyOwn = onlyOwn;
            Group = SoundRules.GroupOf(copy.About.Name);
            Outcome = outcome;
            From = from;
            Until = until;
            _fadeIn = fadeIn;
            _fadeOut = fadeOut;
            _volume = of.Value(SoundValueSample.Volume);
            if (_volume != null && _volume.Count == 0)
                _volume = null;
        }

        /// <summary>It is a part of one that goes on.</summary>
        internal bool GoesOn => Copy.Script != null;

        /// <summary>When it can't be heard any more, in ticks.</summary>
        internal double End(SoundClip clip) => Until != WithCopy ? (double)Until + _fadeOut : From + clip.Seconds * Ticks.PerSecond;

        /// <summary>The same as far as it's known without its copy.</summary>
        internal double Latest => Until != WithCopy ? (double)Until + _fadeOut : From + (GoesOn ? (double)Copy.Script.Length * Ticks.PerSecond / SoundClip.Rate : SoundPlan.Longest);

        /// <summary>
        /// How much of it is left at a time. It fades out from when it was told to end until it was over, and quickly when it was
        /// over long before its copy is.
        /// </summary>
        /// <param name="length">The hole's. What was over with the hole was still going.</param>
        internal float Left(double time, SoundClip clip, int length)
        {
            double from, to;
            if (GoesOn)
            {
                // Where one part passes over into the next, both together are as loud as each alone.
                double left = _fadeIn > 0 && time < From + _fadeIn ? (time - From) / _fadeIn : Until != WithCopy && time > Until ? 1 - (time - Until) / _fadeOut : 1;
                return left >= 1 ? 1 : left <= 0 ? 0 : (float)Math.Sqrt(left);
            }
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

    /// <summary>What of a hole's sounds is played, and with which copies.</summary>
    internal sealed class SoundPlan
    {
        /// <summary>No short sound of the game lasts longer. In ticks.</summary>
        internal const int Longest = 15 * Ticks.PerSecond;
        /// <summary>In ticks. One that goes on for less than the first has its own way to end.</summary>
        private const int Short = 2 * Ticks.PerSecond, Over = Ticks.PerSecond / 50, Overlap = Ticks.PerSecond / 10;
        /// <summary>In ticks: how long one copy of a sound that changes may be, and how long before its part a later one begins.</summary>
        private const int MostInOne = 20 * Ticks.PerSecond, Before = Ticks.PerSecond;
        /// <summary>In samples: how long ends are, at most, when they begin in a copy of their own, and how long a copy is that goes round.</summary>
        private const int MostEnd = 5 * SoundClip.Rate, EndAfter = 3 * SoundClip.Rate / 2, Round = 10 * SoundClip.Rate;
        /// <summary>No hole has nearly as many copies for one sound alone. A file made by hand can.</summary>
        private const int MostOwn = 4000, MostMufflings = 500, MostBackdrops = 30;

        /// <summary>In the order they begin.</summary>
        internal readonly List<PlannedSound> All = new List<PlannedSound>();
        /// <summary>Those of them that can go on for more than <see cref="Longest"/>.</summary>
        internal readonly List<PlannedSound> Long = new List<PlannedSound>();
        /// <summary>What goes on behind the hole at its own pace.</summary>
        internal readonly List<Backdrop> Backdrops = new List<Backdrop>();
        /// <summary>What muffles the others, in the player's own view.</summary>
        internal readonly List<Muffling> Mufflings = new List<Muffling>();
        /// <summary>Those whose copy is for them alone.</summary>
        internal readonly List<PlannedSound> Own = new List<PlannedSound>();
        /// <summary>How many there are by name that this can't play yet, and that this version of the game doesn't have.</summary>
        internal readonly Dictionary<string, int> Kept = new Dictionary<string, int>(FileText.Keys), Unknown = new Dictionary<string, int>(FileText.Keys);
        /// <summary>How many copies it needs, and how many sounds it plays.</summary>
        internal int Copies { get; private set; }
        internal int Playable { get; private set; }
        internal int Length { get; private set; }

        /// <summary>The number of the first sound that begins at a time or later.</summary>
        internal int FirstFrom(double time) => FirstFrom(All, time);

        internal static int FirstFrom(List<PlannedSound> all, double time)
        {
            int low = 0, high = all.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (all[middle].From < time)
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
            var known = new Dictionary<string, SoundAbout>(FileText.Keys);
            var times = new Dictionary<CopyKey, int>();
            var steady = new List<(Sound Sound, CopyKey Settings, bool OnlyOwn, int End)>();
            foreach (Sound sound in sounds.All)
            {
                bool isSnapshot = sound.Key.StartsWith("snapshot:", StringComparison.Ordinal);
                if (Muffling.By(sound) is Muffling muffling && plan.Mufflings.Count < MostMufflings)
                {
                    plan.Mufflings.Add(muffling);
                    if (isSnapshot)
                    {
                        plan.Playable++;
                        continue;
                    }
                }
                if (!known.TryGetValue(sound.Key, out SoundAbout one))
                {
                    sounds.TryGetNumber(sound.Key, out SoundNameSample number);
                    known.Add(sound.Key, one = about(sound.Key, number));
                }
                if (one == null || isSnapshot)
                {
                    Count(plan.Unknown, sound.Key);
                    continue;
                }
                var copy = new CopyKey(one, Array.ConvertAll(one.Settings, setting => setting.ForCopy(FirstOf(sound, setting))), 0);
                bool onCamera = sound.Place != null && sound.Place.Count > 0 && sound.Place.Values[0].On == SoundPlaceSample.OnCamera, onlyOwn = onCamera || SoundRules.IsOnlyOwn(one.Name, one.HasPlace);
                if (one.EndsItself)
                {
                    times.TryGetValue(copy, out int often);
                    times[copy] = often + 1;
                    plan.All.Add(new PlannedSound(sound, copy, onlyOwn));
                }
                else if (SoundRules.GroupOf(one.Name) is SoundGroup group && (group == SoundGroup.Music || group == SoundGroup.Ambience && (onCamera || !one.HasPlace)))
                {
                    if (plan.Backdrops.Count == MostBackdrops)
                    {
                        Count(plan.Kept, sound.Key);
                        continue;
                    }
                    plan.Backdrops.Add(new Backdrop(sound, one));
                }
                else
                {
                    int end = Math.Min(sound.Stopped >= 0 ? sound.Stopped : sound.To, length);
                    // Over before the hole begins, or in no time at all.
                    if (end <= Math.Max(sound.From, 0))
                        continue;
                    bool isSteady = Array.TrueForAll(one.Settings, setting => StaysAsItIs(sound, setting));
                    if (isSteady && (end - (long)sound.From > Short || !Ends(sound, length)))
                        steady.Add((sound, copy, onlyOwn, end));
                    else if (isSteady)
                    {
                        // Many are as short, so a hundredth of a second is near enough.
                        int stop = (int)Math.Round((end - sound.From) / (double)Cut) * (Cut * SoundClip.Rate / Ticks.PerSecond);
                        plan.All.Add(new PlannedSound(sound, With(copy, new SoundScript(0, stop + MostEnd, stop)), onlyOwn, new Outcome(), sound.From, PlannedSound.WithCopy, 0, 0));
                    }
                    else if (!plan.Follow(sound, copy, onlyOwn, end))
                    {
                        Count(plan.Kept, sound.Key);
                        continue;
                    }
                }
                plan.Playable++;
            }
            plan.Share(steady);
            // One object for each copy, as there are thousands of steps.
            var keys = new Dictionary<CopyKey, CopyKey>();
            foreach (PlannedSound sound in plan.All)
            {
                CopyKey key = sound.GoesOn ? sound.Copy : sound.Copy.With(Pick(sound.Of, Takes(times[sound.Copy])));
                if (!keys.TryGetValue(key, out CopyKey same))
                    keys.Add(key, same = key);
                sound.Copy = same;
            }
            plan.Copies = keys.Count;
            plan.All.Sort((a, b) => a.From != b.From ? a.From.CompareTo(b.From) : a.Of.Id.CompareTo(b.Of.Id));
            foreach (PlannedSound sound in plan.All)
            {
                if (sound.Latest - sound.From > Longest)
                    plan.Long.Add(sound);
                if (sound.Copy.Script?.Of != null)
                    plan.Own.Add(sound);
            }
            return plan;
        }

        private const int Cut = PlannedSound.Cut;

        private static void Count(Dictionary<string, int> names, string name)
        {
            names.TryGetValue(name, out int before);
            names[name] = before + 1;
        }

        private static CopyKey With(CopyKey settings, SoundScript script) => new CopyKey(settings.About, settings.Values, 0, script);

        /// <summary>It was told to end, and had the time to do it in its own way.</summary>
        private static bool Ends(Sound sound, int length) => sound.Stopped >= 0 && !sound.WasCut && sound.Stopped < length;

        private static bool StaysAsItIs(Sound sound, SoundAbout.Setting setting)
        {
            SoundValueTrack values = sound.Value(setting.Node);
            if (values == null || values.Count < 2)
                return true;
            float first = setting.Clean(values.Values[0]), most = Math.Abs(setting.Most - setting.Least) / 50;
            for (int i = 1; i < values.Count; i++)
                if (Math.Abs(setting.Clean(values.Values[i]) - first) > most)
                    return false;
            return true;
        }

        /// <summary>How long a part lasts that the next one takes over from, or that ends here.</summary>
        private static int FadeOut(Sound sound, int length) => sound.WasCut && sound.Stopped >= 0 ? Cut : Ends(sound, length) ? Over : PlannedSound.Broken;

        /// <summary>
        /// Sounds that stay as they are, such as a parked engine. All with the same settings share what goes on, which is as long
        /// as the longest of them needs or goes round, and how they end.
        /// </summary>
        private void Share(List<(Sound Sound, CopyKey Settings, bool OnlyOwn, int End)> all)
        {
            var longest = new Dictionary<CopyKey, long>();
            foreach ((Sound sound, CopyKey settings, _, int end) in all)
            {
                longest.TryGetValue(settings, out long before);
                longest[settings] = Math.Max(before, (long)end - sound.From);
            }
            foreach ((Sound sound, CopyKey settings, bool onlyOwn, int end) in all)
            {
                long most = longest[settings] + Overlap;
                SoundScript body = most > 5 * Ticks.PerSecond ? new SoundScript(0, Round, -1, true) : new SoundScript(0, (most > Short ? 5 : 2) * SoundClip.Rate);
                var outcome = new Outcome();
                All.Add(new PlannedSound(sound, With(settings, body), onlyOwn, outcome, sound.From, end, 0, FadeOut(sound, Length)));
                if (Ends(sound, Length))
                    All.Add(new PlannedSound(sound, With(settings, new SoundScript(EndAfter, MostEnd, EndAfter)), onlyOwn, outcome, end, PlannedSound.WithCopy, Over, 0));
            }
        }

        /// <summary>A sound that changes, such as the engine of a cart that is driven: copies for it alone, one after the other.</summary>
        /// <returns>False when there are too many already.</returns>
        private bool Follow(Sound sound, CopyKey settings, bool onlyOwn, int end)
        {
            // What was before the hole is never heard.
            bool isLater = sound.From < -Before;
            int from = isLater ? 0 : sound.From, begin = from;
            long all = (long)end - begin;
            long parts = Math.Max((all + MostInOne - 1) / MostInOne, 1);
            if (_own + parts > MostOwn)
                return false;
            _own += (int)parts;
            var outcome = new Outcome();
            for (long i = 1; i <= parts; i++)
            {
                int to = (int)(begin + all * i / parts), before = i == 1 && !isLater ? 0 : Before, length = to - from;
                bool isLast = i == parts, ends = isLast && Ends(sound, Length);
                int skipped = Samples(before), stop = ends ? Samples(before + length) : -1;
                var script = new SoundScript(skipped, Samples(length + Overlap) + (ends ? MostEnd : 0), stop, false, sound, from - before);
                All.Add(new PlannedSound(sound, With(settings, script), onlyOwn, outcome, from, ends ? PlannedSound.WithCopy : to, i == 1 ? 0 : Overlap, isLast ? FadeOut(sound, Length) : Overlap));
                from = to;
            }
            return true;
        }

        private int _own;

        private static int Samples(int ticks) => (int)((long)ticks * SoundClip.Rate / Ticks.PerSecond);

        /// <summary>Always the same for the same sound, and no pattern that can be heard.</summary>
        private static int Pick(Sound sound, int takes) => (int)((unchecked((uint)sound.From * 2654435761u + (uint)sound.Id * 40503u) >> 16) % (uint)takes);

        private static float FirstOf(Sound sound, in SoundAbout.Setting setting)
        {
            SoundValueTrack values = sound.Value(setting.Node);
            return values == null || values.Count == 0 ? setting.First : values.Values[0];
        }
    }
}
