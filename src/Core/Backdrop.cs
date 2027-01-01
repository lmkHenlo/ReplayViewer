using System;
using System.Threading;

namespace ReplayViewer
{
    /// <summary>
    /// A sound that goes on behind a hole and sits on the camera: wind, city noise, music. It plays forward at normal speed
    /// whatever the replay does, and only whether it's there and how it's set goes by the replay's time.
    /// </summary>
    internal sealed class Backdrop
    {
        internal readonly Sound Of;
        internal readonly SoundAbout About;
        internal readonly SoundGroup Group;
        private readonly SoundValueTrack _volume;

        internal Backdrop(Sound of, SoundAbout about)
        {
            Of = of;
            About = about;
            Group = SoundRules.GroupOf(about.Name);
            _volume = of.Value(SoundValueSample.Volume);
        }

        /// <summary>It was going at a time.</summary>
        /// <param name="length">The hole's. At its very end what goes on is still there.</param>
        internal bool IsThere(int time, int length) => time >= Of.From && (time < (Of.Stopped >= 0 ? Of.Stopped : Of.To) || Of.Stopped < 0 && Of.To >= length);

        internal float Volume(int time)
        {
            float value = _volume == null || _volume.Count == 0 ? 1 : _volume.At(time);
            return value > 0 ? Math.Min(value, 4) : 0;
        }

        internal float ValueAt(in SoundAbout.Setting setting, int time)
        {
            SoundValueTrack values = Of.Value(setting.Node);
            return setting.Clean(values == null || values.Count == 0 ? setting.First : values.At(time));
        }
    }

    /// <summary>
    /// The sound of the backdrops on its way from the thread that makes it to the one that mixes it. All of them are in step:
    /// the same place is the same moment in each. For two threads.
    /// </summary>
    internal sealed class BackdropFeed
    {
        /// <summary>In samples: how much there is room for. What was read stays for a while, as the mixer can go back a little.</summary>
        internal const int Room = 2 * SoundClip.Rate;
        /// <summary>How much of its loudness can change in 10 ms.</summary>
        private const float Glide = Stretcher.Hop / (.3f * SoundClip.Rate);

        internal sealed class Track
        {
            internal readonly SoundGroup Group;
            internal readonly float[] Left = new float[Room], Right = new float[Room];
            /// <summary>How loud it should be. It gets there in a moment.</summary>
            internal volatile float Volume = 1;
            /// <summary>How loud it is. Only for the mixer, but for whoever waits until it's silent.</summary>
            internal volatile float Now;

            private long _begins = long.MaxValue;

            /// <summary>The place where there is something to hear for the first time. It comes in from there, as opening a file takes a while.</summary>
            internal long Begins { get => Interlocked.Read(ref _begins); set => Interlocked.Exchange(ref _begins, value); }

            internal Track(SoundGroup group) => Group = group;
        }

        private static readonly Track[] _none = Array.Empty<Track>();
        private long _written, _read;
        private volatile Track[] _tracks = _none;

        /// <summary>What is heard of them. Another list whenever it changes.</summary>
        internal Track[] Tracks { get => _tracks; set => _tracks = value.Length == 0 ? _none : value; }

        /// <summary>Up to where there is sound, and from where on the mixer hasn't used it.</summary>
        internal long Written { get => Interlocked.Read(ref _written); set => Interlocked.Exchange(ref _written, value); }
        internal long Read { get => Interlocked.Read(ref _read); private set => Interlocked.Exchange(ref _read, value); }

        private static readonly long HalfHop = System.Diagnostics.Stopwatch.Frequency / 200;

        // Only for the thread that mixes.
        private readonly (long HeardAt, long Place)[] _last = new (long, long)[16];
        private int _newest, _kept;
        private float _gain;

        /// <summary>How often there wasn't enough.</summary>
        internal int Gaps { get; private set; }

        /// <summary>The next 10 ms of all of them.</summary>
        /// <param name="heardAt">When they are played, by the Stopwatch.</param>
        /// <param name="isAnew">As in <see cref="SoundMixer.Render"/>: the same place is heard again, and comes in while the caller fades out what was there.</param>
        /// <param name="runs">The replay goes on. Else they stand still, too.</param>
        /// <param name="add">Gets a track, the place in it, and how loud it is at the beginning and at the end.</param>
        internal void Next(long heardAt, bool isAnew, bool runs, Action<Track, int, float, float> add)
        {
            long place = Read;
            if (isAnew)
            {
                // Back to where it was for that moment.
                for (; _kept > 0 && _last[_newest].HeardAt > heardAt - HalfHop; _kept--)
                {
                    place = _last[_newest].Place;
                    _newest = (_newest + _last.Length - 1) % _last.Length;
                }
                Read = place;
                _gain = 0;
            }
            Track[] tracks = _tracks;
            if (tracks.Length == 0)
            {
                _gain = 0;
                return;
            }
            // With the last that there is it fades out.
            long ready = Written - place;
            bool isShort = ready < 2 * Stretcher.Hop;
            if (isShort && runs && _gain > 0)
                Gaps++;
            if (ready < Stretcher.Hop)
            {
                _gain = 0;
                return;
            }
            float to = runs && !isShort ? 1 : 0;
            if (_gain == 0 && to == 0)
                return;
            foreach (Track one in tracks)
            {
                float before = one.Now, aim = place + Stretcher.Hop > one.Begins ? one.Volume : 0, now = before + Math.Min(Math.Max(aim - before, -Glide), Glide);
                one.Now = now;
                if (before > 0 || now > 0)
                    add(one, (int)(place % Room), before * _gain, now * to);
            }
            _gain = to;
            if (!runs)
                return;
            _newest = (_newest + 1) % _last.Length;
            _last[_newest] = (heardAt, place);
            _kept = Math.Min(_kept + 1, _last.Length);
            Read = place + Stretcher.Hop;
        }
    }
}
