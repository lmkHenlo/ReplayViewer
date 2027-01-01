using System;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What a sound belongs to, each with its own volume.</summary>
    internal enum SoundGroup { Effects, Announcer, Ambience, Music }

    /// <summary>How the low, middle and high tones of a group are changed, and how loud it is, in dB. The high ones begin at a tone in Hz.</summary>
    internal struct Tone
    {
        internal const float Usual = 4000;

        internal float Low, Middle, High, Level, From;

        internal static readonly Tone AsItIs = new Tone { From = Usual };

        internal Tone(float low, float middle, float high, float from, float level) => (Low, Middle, High, From, Level) = (low, middle, high, from, level);

        /// <summary>It changes which tones are heard, and not only how loud.</summary>
        internal bool IsFiltered => Low != 0 || Middle != 0 || High != 0;

        /// <summary>Two at once.</summary>
        internal Tone And(in Tone other) => new Tone(Low + other.Low, Middle + other.Middle, High + other.High, Math.Min(From, other.From), Level + other.Level);

        internal static Tone Between(in Tone a, in Tone b, float by) => new Tone(a.Low + (b.Low - a.Low) * by, a.Middle + (b.Middle - a.Middle) * by, a.High + (b.High - a.High) * by, a.From + (b.From - a.From) * by, a.Level + (b.Level - a.Level) * by);
    }

    /// <summary>
    /// Something that muffles what the player who recorded the replay hears. The game does it to its own groups, which a replay's
    /// sound doesn't pass through.
    /// </summary>
    internal sealed class Muffling
    {
        internal enum Kind { Water, Ice, Flash, Shield }

        private static readonly uint _inWater = NodePath.Hash("Camera In Water"), _flash = NodePath.Hash("Flash intensity");

        internal readonly Kind What;
        private readonly Sound _of;
        /// <summary>How much at each time. Null when that isn't known.</summary>
        private readonly SoundValueTrack _amount;

        private Muffling(Kind what, Sound of) => (What, _of, _amount) = (what, of, what == Kind.Water ? of.Value(_inWater) : what == Kind.Flash ? of.Value(_flash) : null);

        /// <summary>Null for a sound that muffles nothing.</summary>
        internal static Muffling By(Sound sound)
        {
            switch (sound.Key)
            {
                case "snapshot:/underwater":
                // It goes as long as the camera is under water.
                case SoundRules.UnderWater:
                    return new Muffling(Kind.Water, sound);
                case "snapshot:/ice":
                    return new Muffling(Kind.Ice, sound);
                case "snapshot:/camera flash":
                    return new Muffling(Kind.Flash, sound);
                case "snapshot:/electromagnet shield muffled":
                    return new Muffling(Kind.Shield, sound);
                default:
                    return null;
            }
        }

        /// <summary>How much it muffles at a time, from 0 to 1.</summary>
        internal float At(double time)
        {
            // In ticks: how long it takes to come and to go.
            (double comes, double goes) = What == Kind.Shield ? (Ticks.PerSecond * .5, Ticks.PerSecond * .2) : (Ticks.PerSecond * .02, Ticks.PerSecond * .02);
            int end = _of.Stopped >= 0 ? _of.Stopped : _of.To;
            if (time < _of.From || time >= end + goes)
                return 0;
            float value = _amount == null || _amount.Count == 0 ? 1 : _amount.At((int)Math.Min(time, int.MaxValue));
            return Math.Min(Math.Max(value, 0), 1) * (float)Math.Min(1, Math.Min((time - _of.From) / comes, 1 - (time - end) / goes));
        }

        // Measured in the game on December 29, 2026, for each group at half and at full.
        private static readonly Tone[] _waterHalf = { new Tone(2.8f, 0, -12.1f, 1630, -3.8f), new Tone(2.3f, 0, -12.1f, 1630, -6.3f), new Tone(0, 0, 0, Tone.Usual, -5.8f), new Tone(2.8f, 0, -12.1f, 1630, -6.3f) };
        private static readonly Tone[] _water = { new Tone(3.5f, 0, -80, 1200, -5.5f), new Tone(3, 0, -80, 1200, -10), new Tone(0, 0, 0, Tone.Usual, -9), new Tone(3.5f, 0, -80, 1200, -10) };
        private static readonly Tone[] _ice = { new Tone(-1.4f, 0, -6, 2149, -2.3f), new Tone(1.6f, 0, -6, 2149, -3.6f), new Tone(0, 0, 0, Tone.Usual, -3), new Tone(1.9f, 0, -6, 2149, -3.6f) };
        private static readonly Tone[] _flashHalf = { new Tone(0, 0, -5.9f, 4000, -3.8f), new Tone(0, 0, -3.5f, 4000, -1.6f), new Tone(0, 0, 0, Tone.Usual, -3), new Tone(0, 0, -6, 4000, -3.8f) };
        private static readonly Tone[] _flashFull = { new Tone(0, 0, -40, 4000, -10.5f), new Tone(0, 0, -9.5f, 4000, -3.5f), new Tone(0, 0, 0, Tone.Usual, -7.5f), new Tone(0, 0, -43, 4000, -10.5f) };
        private static readonly Tone _shield = new Tone(3, 3, -80, 4000, 0);

        /// <summary>What it does to a group.</summary>
        internal static Tone Of(Kind what, SoundGroup group, float amount)
        {
            switch (what)
            {
                case Kind.Water:
                    return Halfway(_waterHalf[(int)group], _water[(int)group], amount);
                case Kind.Flash:
                    return Halfway(_flashHalf[(int)group], _flashFull[(int)group], amount);
                case Kind.Ice:
                    return Tone.Between(Tone.AsItIs, _ice[(int)group], amount);
                default:
                    return Tone.Between(Tone.AsItIs, _shield, amount);
            }
        }

        private static Tone Halfway(in Tone half, in Tone full, float amount) => amount < .5f ? Tone.Between(Tone.AsItIs, half, amount * 2) : Tone.Between(half, full, amount * 2 - 1);
    }

    /// <summary>Changes how loud the low, middle and high tones of one group are. While there is nothing to change, the sound passes as it is.</summary>
    internal sealed class ToneFilter
    {
        private const float LowTo = 400;

        /// <summary>One side of one filter: 12 dB an octave.</summary>
        private struct Half
        {
            private float _a, _b;

            internal float Go(float x, in Shape by)
            {
                float y = by.B0 * x + _a;
                _a = by.B1 * x - by.A1 * y + _b;
                _b = by.B2 * x - by.A2 * y;
                return y;
            }

            /// <summary>After a sound it sinks toward 0 without getting there, and the processor is slow with such small numbers.</summary>
            internal void Settle()
            {
                if (Math.Abs(_a) < 1e-15f && Math.Abs(_b) < 1e-15f)
                    _a = _b = 0;
            }
        }

        private struct Shape
        {
            internal float B0, B1, B2, A1, A2;

            internal static Shape At(double hz, bool isHigh)
            {
                double w = 2 * Math.PI * hz / SoundClip.Rate, cos = Math.Cos(w), alpha = Math.Sin(w) / Math.Sqrt(2), all = 1 + alpha, b = (isHigh ? 1 + cos : 1 - cos) / all;
                return new Shape { B0 = (float)(b / 2), B1 = (float)(isHigh ? -b : b), B2 = (float)(b / 2), A1 = (float)(-2 * cos / all), A2 = (float)((1 - alpha) / all) };
            }
        }

        private static readonly Shape _lowBelow = Shape.At(LowTo, false), _lowAbove = Shape.At(LowTo, true);

        private sealed class Side
        {
            internal Half Low1, Low2, Rest1, Rest2, Middle1, Middle2, High1, High2;

            internal void Forget() => Low1 = Low2 = Rest1 = Rest2 = Middle1 = Middle2 = High1 = High2 = default;

            internal void Settle()
            {
                Low1.Settle();
                Low2.Settle();
                Rest1.Settle();
                Rest2.Settle();
                Middle1.Settle();
                Middle2.Settle();
                High1.Settle();
                High2.Settle();
            }
        }

        private readonly Side _left = new Side(), _right = new Side();
        private Shape _below = Shape.At(Tone.Usual, false), _above = Shape.At(Tone.Usual, true);
        private float _from = Tone.Usual;
        /// <summary>How loud each part was at the end of the last slice, and how much of the filtered sound there was.</summary>
        private float _low = 1, _middle = 1, _high = 1, _wet;

        /// <summary>It still changes something.</summary>
        internal bool IsOn => _wet > 0;

        /// <summary>What comes next has nothing to do with what was there. Without this the end of that would be heard in it.</summary>
        internal void Forget()
        {
            _left.Forget();
            _right.Forget();
        }

        internal void Go(float[] left, float[] right, in Tone to)
        {
            float wet = to.IsFiltered ? 1 : 0;
            if (wet == 0 && _wet == 0)
                return;
            if (Math.Abs(to.From - _from) > 1 && to.IsFiltered)
            {
                _from = to.From;
                _below = Shape.At(_from, false);
                _above = Shape.At(_from, true);
            }
            float low = Loud(to.Low), middle = Loud(to.Middle), high = Loud(to.High);
            if (_wet == 0)
                (_low, _middle, _high) = (low, middle, high);
            Go(_left, left, low, middle, high, wet);
            Go(_right, right, low, middle, high, wet);
            (_low, _middle, _high, _wet) = (low, middle, high, wet);
        }

        internal static float Loud(float dB) => dB == 0 ? 1 : Mathf.Pow(10, dB / 20);

        private void Go(Side of, float[] samples, float low, float middle, float high, float wet)
        {
            float part = 1f / samples.Length;
            for (int i = 0; i < samples.Length; i++)
            {
                float by = (i + 1) * part, x = samples[i];
                float rest = of.Rest2.Go(of.Rest1.Go(x, _lowAbove), _lowAbove);
                float y = (_low + (low - _low) * by) * of.Low2.Go(of.Low1.Go(x, _lowBelow), _lowBelow)
                    + (_middle + (middle - _middle) * by) * of.Middle2.Go(of.Middle1.Go(rest, _below), _below)
                    + (_high + (high - _high) * by) * of.High2.Go(of.High1.Go(rest, _above), _above);
                float share = _wet + (wet - _wet) * by;
                samples[i] = x + share * (y - x);
            }
            of.Settle();
        }
    }
}
