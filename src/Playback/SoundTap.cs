using System;
using System.Runtime.InteropServices;
using FMOD;

namespace ReplayViewer
{
    /// <summary>
    /// Listens in on one point of the hidden engine and keeps what passes. FMOD skips it while nothing plays, so each piece
    /// goes where the engine's clock says, not after the one before.
    /// </summary>
    internal sealed class SoundTap : IDisposable
    {
        // FMOD calls these for as long as the DSP lives. The fields keep them from being collected.
        private readonly DSP_READ_CALLBACK _read;
        private readonly DSP_SHOULDIPROCESS_CALLBACK _should;
        private DSP _dsp;
        private readonly Room _room;
        /// <summary>Below this nothing is heard: -100 dB.</summary>
        internal const float Quiet = 1e-5f;
        private float[] _passing = Array.Empty<float>();
        private bool _on;
        private Action<float[], int, int, long> _passes;
        private long _base, _next;
        private int _used;

        /// <param name="room">Null for one that only passes on what it hears, see <see cref="Passes"/>.</param>
        /// <param name="isLast">It hears everything, so no sound waits for it. It goes on in silence too.</param>
        internal SoundTap(FMOD.System system, Room room, bool isLast = false)
        {
            _room = room;
            _read = Read;
            _should = isLast ? null : (DSP_SHOULDIPROCESS_CALLBACK)Should;
            var about = new DSP_DESCRIPTION { numinputbuffers = 1, numoutputbuffers = 1, read = _read, shouldiprocess = _should };
            system.createDSP(ref about, out _dsp).Must("making a tap");
        }

        internal DSP Dsp => _dsp;
        /// <summary>Gets each piece in place of the room: the samples, how many there are on each channel, how many channels, and when the first of them is by the engine's clock.</summary>
        internal Action<float[], int, int, long> Passes { set { _passes = value; _on = true; } }
        /// <summary>1 or 2, or more if the sound has more, of which only the first two are kept. 0 before anything passed.</summary>
        internal int Channels { get; private set; }
        /// <summary>What went wrong inside a call. Nothing may be thrown into FMOD.</summary>
        internal Exception Problem { get; private set; }

        internal void Begin(ulong clock)
        {
            _room.Clear();
            _used = 0;
            _base = (long)clock;
            _next = _base;
            FirstLoud = LastLoud = -1;
            Channels = 0;
            Problem = null;
            _on = true;
        }

        /// <summary>Before each piece the engine makes.</summary>
        internal void At(ulong clock) => _next = (long)clock;

        internal void End() => _on = false;

        /// <summary>Both sides, cut or filled up to a length. A sound with one channel is on both.</summary>
        internal (float[] Left, float[] Right) Take(int from, int length)
        {
            var left = new float[length];
            var right = new float[length];
            int count = Math.Max(0, Math.Min(length, _used - from));
            Array.Copy(_room.Left, from, left, 0, count);
            Array.Copy(_room.Right, from, right, 0, count);
            return (left, right);
        }

        /// <summary>The first and the last sample that weren't quiet, counted from the beginning. -1 before the first.</summary>
        internal int FirstLoud { get; private set; }
        internal int LastLoud { get; private set; }

        public void Dispose()
        {
            _on = false;
            Fmod.LetGo(ref _dsp, this);
        }

        /// <summary>Where a tap keeps what passes. One tap at a time uses it, and the next one again.</summary>
        internal sealed class Room
        {
            internal float[] Left = new float[4 * SoundClip.Rate], Right = new float[4 * SoundClip.Rate];

            internal int Used;

            internal void Clear()
            {
                Array.Clear(Left, 0, Used);
                Array.Clear(Right, 0, Used);
                Used = 0;
            }

            internal void Fit(int length)
            {
                if (length <= Left.Length)
                    return;
                int size = Math.Max(length, 2 * Left.Length);
                Array.Resize(ref Left, size);
                Array.Resize(ref Right, size);
            }
        }

        /// <summary>
        /// Says that nothing comes out when nothing goes in. Without this FMOD takes the tap for an effect that still rings,
        /// and a sound with such an effect never ends.
        /// </summary>
        private static RESULT Should(ref DSP_STATE state, bool isIdle, uint length, CHANNELMASK mask, int channels, SPEAKERMODE speakers) =>
            isIdle ? RESULT.ERR_DSP_SILENCE : RESULT.OK;

        private RESULT Read(ref DSP_STATE state, IntPtr from, IntPtr to, uint length, int channels, ref int channelsOut)
        {
            try
            {
                int count = (int)length * channels;
                if (_passing.Length < count)
                    _passing = new float[count];
                Marshal.Copy(from, _passing, 0, count);
                Marshal.Copy(_passing, 0, to, count);
                channelsOut = channels;
                if (_on && channels > 0)
                    Keep((int)length, channels);
            }
            catch (Exception e)
            {
                Problem ??= e;
            }
            return RESULT.OK;
        }

        private void Keep(int length, int channels)
        {
            Channels = Math.Max(Channels, channels);
            if (_passes != null)
            {
                _passes(_passing, length, channels, _next);
                _next += length;
                return;
            }
            int at = (int)(_next - _base);
            _next += length;
            if (at < 0)
                return;
            _room.Fit(at + length);
            int second = channels > 1 ? 1 : 0;
            for (int i = 0; i < length; i++)
            {
                _room.Left[at + i] = _passing[i * channels];
                _room.Right[at + i] = _passing[i * channels + second];
                if (Math.Abs(_passing[i * channels]) >= Quiet || Math.Abs(_passing[i * channels + second]) >= Quiet)
                {
                    LastLoud = Math.Max(LastLoud, at + i);
                    if (FirstLoud < 0)
                        FirstLoud = at + i;
                }
            }
            _used = Math.Max(_used, at + length);
            _room.Used = Math.Max(_room.Used, _used);
        }
    }
}
