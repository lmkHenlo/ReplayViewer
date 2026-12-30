using System;
using System.Runtime.InteropServices;
using System.Threading;
using FMOD;
using Stopwatch = System.Diagnostics.Stopwatch;
using Thread = System.Threading.Thread;

namespace ReplayViewer
{
    /// <summary>
    /// A replay's own way to the speakers: a group under the last one of the game's sound engine, past all of the game's volumes.
    /// One thread keeps 60 ms of sound ready there, and makes them anew when the replay does something else.
    /// </summary>
    internal sealed class SoundOut : IDisposable
    {
        internal const string GroupName = "ReplayViewer";
        private const int Hop = SoundMixer.Hop, Length = SoundClip.Rate, Ahead = 60 * SoundClip.Rate / 1000, Side = sizeof(float), Frame = 2 * Side;
        /// <summary>In milliseconds: how long the thread rests, and how long it is waited for.</summary>
        private const int Rest = 4, Patience = 2000;

        private readonly SoundMixer _mixer;
        private readonly Thread _writer;
        private readonly SoundFeed _feed = new SoundFeed(Length, Hop, Ahead);
        /// <summary>One hop, all that was written, and nothing.</summary>
        private readonly float[] _hop = new float[2 * Hop], _written = new float[2 * Length], _nothing = new float[2 * Length];
        private readonly object _gate = new object();
        /// <summary>What the engine may be about to play. In samples.</summary>
        private readonly int _block;
        private ChannelGroup _group;
        private FMOD.Sound _sound;
        private Channel _channel;
        private bool _paused;
        private volatile bool _stop;
        private volatile Exception _problem;
        private long _slowest;
        private int _wiped;

        /// <summary>On the game's thread.</summary>
        internal SoundOut(FMOD.System core, SoundMixer mixer)
        {
            _mixer = mixer;
            core.getSoftwareFormat(out int rate, out _, out _).Must("the sound engine's rate");
            if (rate != SoundClip.Rate)
                throw new NotSupportedException($"The game's sound runs at {rate} Hz.");
            core.getDSPBufferSize(out uint block, out _).Must("the sound engine's blocks");
            _block = (int)block;
            try
            {
                core.createChannelGroup(GroupName, out _group).Must("making the replay's own group");
                Make(core, _nothing, out _sound).Must("making its buffer");
                core.playSound(_sound, _group, true, out _channel).Must("playing its buffer");
                // The game may use all of the channels that are really played. This one never gives way.
                _channel.setPriority(0).Must("its priority");
                _feed.Look(0, Now);
                while (_feed.IsDue)
                    WriteNext(false);
                _channel.setPaused(false).Must("starting its buffer");
                _writer = new Thread(Work) { IsBackground = true, Name = "ReplayViewer sound", Priority = ThreadPriority.AboveNormal };
                _writer.Start();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>How often nothing was ready while a replay played.</summary>
        internal int Gaps { get; private set; }
        /// <summary>The least that was still ready, in ms.</summary>
        internal double Least => Math.Min(_feed.Least, Ahead) * 1000.0 / SoundClip.Rate;
        /// <summary>The longest that making 10 ms of sound took, in ms.</summary>
        internal double Slowest => Interlocked.Read(ref _slowest) * 1000.0 / Stopwatch.Frequency;
        /// <summary>What ended the writing, if something did.</summary>
        internal Exception Problem => _problem;

        private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

        /// <summary>While the game's sound engine is suspended, nothing may call it.</summary>
        internal void Pause(bool on)
        {
            lock (_gate)
                _paused = on;
        }

        /// <summary>On the game's thread. When it throws, the group stays until the game closes, silent.</summary>
        public void Dispose()
        {
            _stop = true;
            // A buffer that is still written to must not be let go of.
            if (_writer != null && _writer.IsAlive && !_writer.Join(Patience))
            {
                _channel.stop();
                throw new TimeoutException("The thread that writes the sound didn't end, so its buffer stays.");
            }
            if (_channel.hasHandle())
                _channel.stop();
            _channel.clearHandle();
            if (_sound.hasHandle())
                _sound.release();
            _sound.clearHandle();
            if (_group.hasHandle())
                _group.release();
            _group.clearHandle();
        }

        private void Work()
        {
            try
            {
                while (!_stop)
                {
                    lock (_gate)
                        if (!_paused)
                            Go();
                    Thread.Sleep(Rest);
                }
            }
            catch (Exception e)
            {
                _problem = e;
            }
        }

        private void Go()
        {
            _channel.getPosition(out uint position, TIMEUNIT.PCM).Must("where its buffer plays");
            int gaps = _feed.Gaps;
            _feed.Look((int)position, Now);
            if (_feed.Gaps > gaps && _mixer.Clock.Runs)
                Gaps++;
            Wipe((int)position);
            if (_mixer.IsOff(HeardAt) && _feed.TakeBack(_block + Hop / 2) > 0)
                WriteNext(true);
            while (_feed.IsDue && !_stop)
                WriteNext(false);
        }

        /// <summary>When the next hop is played, as the replay's clock counts.</summary>
        private long HeardAt => (long)(_feed.NextAt * Stopwatch.Frequency);

        /// <summary>What was played is silenced, so that a late writer leaves silence and not the sound of a second ago.</summary>
        private void Wipe(int position)
        {
            int count = (position - _wiped + Length) % Length;
            if (count == 0)
                return;
            Write(_sound, _wiped, _nothing, count);
            _wiped = position;
        }

        /// <param name="isAnew">In place of some that is there already, which fades out into it.</param>
        private void WriteNext(bool isAnew)
        {
            long before = Stopwatch.GetTimestamp();
            int at = _feed.WriteAt;
            _mixer.Render(_hop, HeardAt, isAnew);
            if (isAnew)
                for (int i = 0; i < Hop; i++)
                {
                    float left = 1 - (i + 1f) / Hop;
                    _hop[2 * i] = Limiter.Cut(_hop[2 * i] + left * _written[2 * (at + i)]);
                    _hop[2 * i + 1] = Limiter.Cut(_hop[2 * i + 1] + left * _written[2 * (at + i) + 1]);
                }
            Array.Copy(_hop, 0, _written, 2 * at, 2 * Hop);
            long took = Stopwatch.GetTimestamp() - before;
            if (took > _slowest)
                Interlocked.Exchange(ref _slowest, took);
            Write(_sound, at, _hop, Hop);
            _feed.Wrote();
        }

        /// <summary>A buffer that goes round, from samples, left and right in turn.</summary>
        private static RESULT Make(FMOD.System core, float[] mix, out FMOD.Sound sound)
        {
            var about = new CREATESOUNDEXINFO
            {
                cbsize = Marshal.SizeOf<CREATESOUNDEXINFO>(),
                length = (uint)(mix.Length * Side),
                numchannels = 2,
                defaultfrequency = SoundClip.Rate,
                format = SOUND_FORMAT.PCMFLOAT
            };
            RESULT result = core.createSound(IntPtr.Zero, MODE.OPENUSER | MODE._2D | MODE.CREATESAMPLE | MODE.LOOP_NORMAL, ref about, out sound);
            if (result.Ok())
                Write(sound, 0, mix, mix.Length / 2);
            return result;
        }

        private static void Write(FMOD.Sound sound, int at, float[] samples, int count)
        {
            sound.@lock((uint)(at * Frame), (uint)(count * Frame), out IntPtr first, out IntPtr second, out uint firstLength, out uint secondLength).Must("writing sound");
            try
            {
                Marshal.Copy(samples, 0, first, (int)firstLength / Side);
                if (secondLength > 0)
                    Marshal.Copy(samples, (int)firstLength / Side, second, (int)secondLength / Side);
            }
            finally
            {
                sound.unlock(first, second, firstLength, secondLength);
            }
        }
    }
}
