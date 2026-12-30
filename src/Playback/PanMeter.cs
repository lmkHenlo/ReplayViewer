using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using FMOD;
using FMOD.Studio;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Finds out how the game's sound engine puts a sound into the world. It takes one of the game's sounds in the second engine,
    /// has noise go into the effect that places it, moves it around the listener and compares what goes in with what comes out.
    /// </summary>
    internal sealed class PanMeter : IDisposable
    {
        /// <summary>The effect glides to a new place for a block or two.</summary>
        private const int Settling = 2;
        /// <summary>In metres to the front, for checking what the distance takes away.</summary>
        private static readonly float[] Checks = { 30, 75, 120 };

        private readonly SecondEngine _engine;
        // The engine calls these for as long as the effects live. The fields keep them from being collected.
        private readonly DSP_READ_CALLBACK _makes, _takes;
        private readonly System.Random _noise = new System.Random(1);
        private DSP _in, _out;
        private float[] _left = Array.Empty<float>(), _right = Array.Empty<float>(), _outLeft = Array.Empty<float>(), _outRight = Array.Empty<float>(), _all = Array.Empty<float>();
        private bool _isStereo, _ran;
        private Exception _problem;

        private PanMeter(SecondEngine engine)
        {
            _engine = engine;
            _makes = Makes;
            _takes = Takes;
            var makes = new DSP_DESCRIPTION { numinputbuffers = 1, numoutputbuffers = 1, read = _makes };
            var takes = new DSP_DESCRIPTION { numinputbuffers = 1, numoutputbuffers = 1, read = _takes };
            engine.Core.createDSP(ref makes, out _in).Must("making noise");
            engine.Core.createDSP(ref takes, out _out).Must("listening to the noise");
        }

        /// <summary>On the second engine's thread.</summary>
        /// <param name="lines">For the check report: how well it fits.</param>
        internal static PanLaw Measure(SecondEngine engine, List<string> lines)
        {
            (SoundAbout on, SoundAbout wide) = engine.ForMeasuring();
            if (on == null || on.Farthest < 2 * PanLaw.Distances[PanLaw.Distances.Length - 1])
                throw new InvalidOperationException("No sound is there to measure with.");
            var points = new List<Vector3>(PanLaw.Points);
            foreach (float distance in Checks)
                if (distance < on.Farthest * .85f)
                    points.Add(new Vector3(0, 0, distance));
            int table = points.Count;
            // Up from the listener and down, and in front and behind.
            points.Add(new Vector3(3, -3, 0));
            Gains[] found = Measure(engine, on, points, out int curve);
            var law = new List<Gains>();
            for (int i = 0; i < PanLaw.Points.Length; i++)
                law.Add(found[i] * (1 / PanLaw.Fall(curve, on.Nearest, on.Farthest, points[i].magnitude)));
            var made = new PanLaw(law.ToArray());
            for (int i = PanLaw.Points.Length; i < table; i++)
                lines.Add(FormattableString.Invariant($"at {points[i].z:0} m {Decibels(found[i])} dB, worked out {Decibels(made.At(points[i], on.Nearest) * PanLaw.Fall(curve, on.Nearest, on.Farthest, points[i].z))} dB"));
            lines.Add(FormattableString.Invariant($"below the listener {Off(found[table], made.At(points[table], on.Nearest) * PanLaw.Fall(curve, on.Nearest, on.Farthest, points[table].magnitude)):0.000} off"));
            try
            {
                if (wide != null)
                    Compare(engine, wide, made, lines);
            }
            catch (Exception e) when (!(e is OperationCanceledException || e is EngineStoppedException))
            {
                // Nearly all of the game's sounds have the same nearest distance, so the table is good without this.
                made.ByNearest = false;
                lines.Add("other nearest distances couldn't be tried: " + MessageTally.Causes(e));
            }
            return made;
        }

        /// <summary>Whether the engine goes by metres or by a sound's own nearest distance, which only a sound with another one can tell.</summary>
        private static void Compare(SecondEngine engine, SoundAbout wide, PanLaw law, List<string> lines)
        {
            var points = new List<Vector3> { new Vector3(4, 0, 0), new Vector3(wide.Nearest, 0, 0) };
            Gains[] found = Measure(engine, wide, points, out _);
            float Differs(bool byNearest)
            {
                law.ByNearest = byNearest;
                return Off(found[0], law.At(points[0], wide.Nearest)) + Off(found[1], law.At(points[1], wide.Nearest));
            }
            float metres = Differs(false), nearest = Differs(true);
            law.ByNearest = nearest < metres;
            lines.Add(FormattableString.Invariant($"with {wide.Nearest:0.#} m as the nearest distance {metres:0.000} off by metres, {nearest:0.000} by multiples of it"));
        }

        private static float Off(in Gains a, in Gains b) => Math.Max(Math.Max(Math.Abs(a.LL - b.LL), Math.Abs(a.LR - b.LR)), Math.Max(Math.Abs(a.RL - b.RL), Math.Abs(a.RR - b.RR)));

        private static string Decibels(in Gains a) => FormattableString.Invariant($"{20 * Math.Log10(Math.Max(a.Strength, 1e-6)):0.0}");

        private static Gains[] Measure(SecondEngine engine, SoundAbout about, List<Vector3> points, out int curve)
        {
            using var meter = new PanMeter(engine);
            return meter.Go(about, points, out curve);
        }

        private Gains[] Go(SoundAbout about, List<Vector3> points, out int curve)
        {
            var found = new Gains[points.Count];
            EventInstance instance = _engine.Hold(about, Array.ConvertAll(about.Settings, setting => setting.First), out ChannelGroup group, out int place);
            bool isIn = false;
            try
            {
                if (place < 0)
                    throw new InvalidOperationException("Nothing puts it into the world.");
                group.getDSP(place, out DSP pan).Must("its place");
                pan.getParameterInt((int)DSP_PAN._3D_ROLLOFF, out curve).Must("its curve");
                group.getNumDSPs(out int count).Must("its effects");
                // The one with the highest number is where the sound comes in.
                group.addDSP(place + 1 < count ? place + 1 : CHANNELCONTROL_DSP_INDEX.TAIL, _in).Must("putting noise in");
                isIn = true;
                group.addDSP(place > 0 ? place : CHANNELCONTROL_DSP_INDEX.HEAD, _out).Must("listening behind its place");
                instance.setPaused(false).Must("letting go of it");
                for (int i = 0; i < points.Count; i++)
                {
                    ATTRIBUTES_3D at = Fmod.Here;
                    at.position = new VECTOR { x = points[i].x, y = points[i].y, z = points[i].z };
                    Direct.Place(instance, at).Must("moving it");
                    for (int step = 0, ready = 0; ready <= Settling; step++)
                    {
                        if (step == 500)
                            throw new InvalidOperationException("Nothing came out.");
                        _ran = false;
                        _engine.Step();
                        if (_problem != null)
                            throw new InvalidOperationException("Listening to the noise failed.", _problem);
                        if (_ran)
                            ready++;
                    }
                    if (!_isStereo)
                        throw new InvalidOperationException("It hasn't two sides.");
                    found[i] = Gains.Between(_left, _right, _outLeft, _outRight);
                }
                return found;
            }
            finally
            {
                if (isIn && instance.getChannelGroup(out ChannelGroup still).Ok() && still.handle == group.handle)
                {
                    group.removeDSP(_in);
                    group.removeDSP(_out);
                }
                SecondEngine.End(instance);
            }
        }

        public void Dispose()
        {
            Fmod.LetGo(ref _in, _makes);
            Fmod.LetGo(ref _out, _takes);
        }

        // Nothing may get out of these into the engine.

        private RESULT Makes(ref DSP_STATE state, IntPtr from, IntPtr to, uint length, int channels, ref int channelsOut)
        {
            try
            {
                channelsOut = channels;
                _isStereo = channels == 2;
                Fit((int)length, channels);
                for (int i = 0; i < length * channels; i++)
                    _all[i] = (float)_noise.NextDouble() - .5f;
                Marshal.Copy(_all, 0, to, (int)length * channels);
                Split(_left, _right, channels);
            }
            catch (Exception e)
            {
                _problem ??= e;
            }
            return RESULT.OK;
        }

        private RESULT Takes(ref DSP_STATE state, IntPtr from, IntPtr to, uint length, int channels, ref int channelsOut)
        {
            try
            {
                channelsOut = channels;
                Fit((int)length, channels);
                Marshal.Copy(from, _all, 0, (int)length * channels);
                Marshal.Copy(_all, 0, to, (int)length * channels);
                Split(_outLeft, _outRight, channels);
                _isStereo &= channels == 2;
                _ran = true;
            }
            catch (Exception e)
            {
                _problem ??= e;
            }
            return RESULT.OK;
        }

        private void Fit(int length, int channels)
        {
            if (_all.Length < length * channels)
                _all = new float[length * channels];
            if (_left.Length != length)
                (_left, _right, _outLeft, _outRight) = (new float[length], new float[length], new float[length], new float[length]);
        }

        private void Split(float[] left, float[] right, int channels)
        {
            int second = channels > 1 ? 1 : 0;
            for (int i = 0; i < left.Length; i++)
            {
                left[i] = _all[i * channels];
                right[i] = _all[i * channels + second];
            }
        }
    }
}
