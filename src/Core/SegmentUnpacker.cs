using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    using static SegmentCodec;

    /// <summary>Reads one segment's bytes, laid out as <see cref="SegmentCodec"/> says, and checks all of them.</summary>
    internal sealed class SegmentUnpacker
    {
        private readonly ByteReader _from;
        private readonly ByteReader[] _columns = new ByteReader[FirstValue + MostValues];
        private readonly List<TrackKey>[] _tracksOf = new List<TrackKey>[ValuesOf.Length];
        private readonly Expectation[] _expectedOf = new Expectation[ValuesOf.Length];
        private List<TrackKey> _tracks;
        private Expectation _expected;
        private string[] _texts;
        private uint[] _hashes;
        private int _start, _end, _list, _values, _samples, _track, _id, _time, _value;
        /// <summary>What the sample being read belongs to.</summary>
        private TrackKey _key;

        internal SegmentUnpacker(ByteReader from)
        {
            _from = from;
            for (int i = 0; i < ValuesOf.Length; i++)
            {
                _tracksOf[i] = new List<TrackKey>();
                _expectedOf[i] = new Expectation(ValuesOf[i]);
            }
        }

        internal void Unpack(SegmentData to)
        {
            to.Clear();
            to.Start = _from.Count(ReplayLimits.MaxTicks);
            to.End = to.Start + _from.Count(ReplayLimits.MaxTicks - to.Start);
            byte opening = _from.U8();
            if (opening > 1)
                throw new ReplayFormatException();
            Texts();
            Hashes();
            if (opening == 1)
            {
                to.Opening = new SegmentData { End = to.Start };
                Lists(to.Opening);
            }
            Lists(to);
            if (_from.Left != 0)
                throw new ReplayFormatException();
        }

        internal void UnpackBursts(List<BurstSample> to)
        {
            _start = _from.Count(ReplayLimits.MaxTicks);
            _end = _start + _from.Count(ReplayLimits.MaxTicks - _start);
            Texts();
            _hashes = new uint[1];
            _list = BurstList;
            for (int i = Begin(to); i > 0; i--)
            {
                Sample();
                if (_key.Id < 0 || _key.Id >= _texts.Length)
                    throw new ReplayFormatException();
                var burst = new BurstSample
                {
                    Time = _time, Key = _texts[_key.Id], P = Place(moving: false), R = Turn(moving: false), S = new Vector3(Whole(), Whole(), Whole()) / NumberSteps,
                };
                if (!IsSize(burst.S))
                    throw new ReplayFormatException();
                to.Add(burst);
            }
            End();
            if (_from.Left != 0)
                throw new ReplayFormatException();
        }

        internal void UnpackSounds(SegmentData to)
        {
            to.ClearSounds();
            to.Start = _start = _from.Count(ReplayLimits.MaxTicks);
            to.End = _end = _start + _from.Count(ReplayLimits.MaxTicks - _start);
            Texts();
            Hashes();
            _list = SoundList;
            for (int i = Begin(to.Sounds); i > 0; i--)
            {
                Sample();
                to.Sounds.Add(new SoundSample { Id = _key.Id, Time = _time, Change = (SoundChange)Byte(), Key = Text(), Age = Whole(0) });
            }
            End();

            for (int i = Begin(to.SoundPlaces); i > 0; i--)
            {
                Sample();
                to.SoundPlaces.Add(new SoundPlaceSample { Id = _key.Id, Time = _time, P = Place(steps: SoundSteps), On = Whole() });
            }
            End();

            for (int i = Begin(to.SoundValues); i > 0; i--)
            {
                Sample();
                to.SoundValues.Add(new SoundValueSample { Id = _key.Id, Time = _time, Node = _key.Node, Value = Number() });
            }
            End();

            for (int i = Begin(to.SoundNames); i > 0; i--)
            {
                Sample();
                if (_key.Id < 0 || _key.Id >= _texts.Length)
                    throw new ReplayFormatException();
                to.SoundNames.Add(new SoundNameSample { Time = _time, Key = _texts[_key.Id], A = Whole(), B = Whole(), C = Whole(), D = Whole() });
            }
            End();
            if (_from.Left != 0)
                throw new ReplayFormatException();
        }

        private void Texts()
        {
            _texts = new string[_from.Count(Math.Min(MaxTexts, _from.Left))];
            for (int i = 0; i < _texts.Length; i++)
                _texts[i] = _from.Text(MaxText);
        }

        private void Hashes()
        {
            _hashes = new uint[_from.Count(_from.Left / 4)];
            for (int i = 0; i < _hashes.Length; i++)
                _hashes[i] = _from.U32();
        }

        private void Lists(SegmentData to)
        {
            _start = to.Start;
            _end = to.End;
            _list = 0;

            for (int i = Begin(to.Entities); i > 0; i--)
            {
                Sample();
                to.Entities.Add(new EntitySample { Id = _key.Id, Time = _time, Kind = (EntityKind)Byte(), Here = Flag(), Key = Text(), Owner = Whole() });
            }
            End();

            for (int i = Begin(to.Poses); i > 0; i--)
            {
                Sample();
                to.Poses.Add(new PoseSample { Id = _key.Id, Time = _time, P = Place(), R = Turn(), Mark = (Mark)Byte(), Carrier = Whole(), CarrierNode = Hash() });
            }
            End();

            for (int i = Begin(to.Anims); i > 0; i--)
            {
                Sample();
                to.Anims.Add(new AnimSample
                {
                    Id = _key.Id, Time = _time, Node = _key.Node, Layer = _key.Part, State = unchecked((int)Hash()), Phase = Phase(),
                    Next = unchecked((int)Hash()), NextPhase = Phase(), Blend = Phase(), Weight = Phase(),
                });
            }
            End();

            for (int i = Begin(to.Numbers); i > 0; i--)
            {
                Sample();
                to.Numbers.Add(new NumberSample { Id = _key.Id, Time = _time, Slot = _key.Part, Value = Number() });
            }
            End();

            for (int i = Begin(to.Steps); i > 0; i--)
            {
                Sample();
                to.Steps.Add(new StepSample { Id = _key.Id, Time = _time, Kind = (StepKind)_key.Part, Node = _key.Node, Value = Whole(), Text = Text() });
            }
            End();

            for (int i = Begin(to.Nodes); i > 0; i--)
            {
                Sample();
                to.Nodes.Add(new NodeSample { Id = _key.Id, Time = _time, Node = _key.Node, P = Place(), R = Turn(), S = new Vector3(Number(), Number(), Number()) });
            }
            End();

            for (int i = Begin(to.Shaders); i > 0; i--)
            {
                Sample();
                to.Shaders.Add(new ShaderSample { Id = _key.Id, Time = _time, Node = _key.Node, Property = _key.Part, V = new Vector4(Float(), Float(), Float(), Float()) });
            }
            End();

            for (int i = Begin(to.Lines); i > 0; i--)
            {
                Sample();
                to.Lines.Add(new LineSample { Id = _key.Id, Time = _time, Node = _key.Node, Point = _key.Part, P = Place(), Width = Number() });
            }
            End();

            for (int i = Begin(to.Calls); i > 0; i--)
            {
                Sample();
                to.Calls.Add(new CallSample
                {
                    Id = _key.Id, Time = _time, Call = _key.Part, A = new Vector3(Float(), Float(), Float()), B = new Vector3(Float(), Float(), Float()),
                    X = Float(), Y = Float(), Z = Float(),
                });
            }
            End();

            for (int i = Begin(to.Camera); i > 0; i--)
            {
                Sample();
                to.Camera.Add(new CameraSample { Time = _time, P = Place(), R = Turn(), Fov = Whole(moving: true) / (float)FovSteps, Mark = (Mark)Byte(), FirstPerson = Flag() });
            }
            End();

            for (int i = Begin(to.Screen); i > 0; i--)
            {
                Sample();
                to.Screen.Add(new ScreenSample { Time = _time, Slot = _key.Part, Value = Number() });
            }
            End();

            for (int i = Begin(to.Events); i > 0; i--)
            {
                Sample();
                to.Events.Add(new MatchEvent { Time = _time, Kind = (EventKind)_key.Part, Actor = Whole(), Target = Whole(), Icon = Whole(), Number = Whole(), Text = Text() });
            }
            End();

            PlayerRecord.ReadAll(_from, to.Players);
        }

        /// <summary>Finds a list's columns and makes room for its samples; says how many there are.</summary>
        private int Begin<T>(List<T> list)
        {
            int count = _from.Count(MaxSamples - _samples);
            _samples += count;
            _values = ValuesOf[_list];
            _tracks = _tracksOf[_list];
            _expected = _expectedOf[_list++];
            _track = -1;
            _id = 0;
            _time = _start;
            Span<int> lengths = stackalloc int[FirstValue + _values];
            for (int i = 0; i < lengths.Length; i++)
                lengths[i] = count == 0 ? 0 : _from.Count(_from.Left);
            for (int i = 0; i < lengths.Length; i++)
                _columns[i] = _from.Slice(lengths[i]);
            // Room is made for as many samples as every column has bytes for, whatever number was claimed.
            for (int i = 0; i < lengths.Length; i++)
            {
                bool everySample = i == Track || i >= Time, isFloat = i >= FirstValue && AreFloats[_list - 1];
                if (everySample && _columns[i].Left < (isFloat ? 4L : 1L) * count)
                    throw new ReplayFormatException();
            }
            list.Capacity = Math.Max(list.Capacity, list.Count + count);
            return count;
        }

        private void End()
        {
            for (int i = 0; i < FirstValue + _values; i++)
                if (_columns[i].Left != 0)
                    throw new ReplayFormatException();
        }

        private void Sample()
        {
            _track = Within(_columns[Track].VarS(), _track + 1, 0, _tracks.Count);
            _time = Within(_columns[Time].VarS(), _time, _start, _end);
            if (_track == _tracks.Count)
            {
                _id = Within(_columns[Id].VarS(), _id, int.MinValue, int.MaxValue);
                _tracks.Add(new TrackKey(_id, _hashes[_columns[Node].Count(_hashes.Length - 1)], (byte)_columns[Part].Count(byte.MaxValue)));
                _expected.AddTrack(_track, _time);
            }
            _key = _tracks[_track];
            _expected.MoveTo(_track, _time);
            _value = 0;
        }

        /// <summary>A difference put back on what it was taken from, refused when it leaves its range.</summary>
        private static int Within(long difference, long from, int least, int most)
        {
            // No honest difference is anywhere near this big, and within it the sum can't overflow.
            if (difference < -(1L << 40) || difference > 1L << 40)
                throw new ReplayFormatException();
            long value = from + difference;
            if (value < least || value > most)
                throw new ReplayFormatException();
            return (int)value;
        }

        private int Whole(int least = int.MinValue, int most = int.MaxValue, bool moving = false)
        {
            int value = Within(_columns[FirstValue + _value].VarS(), _expected.Next(_value, moving), least, most);
            _expected.Keep(_value++, value);
            return value;
        }

        private byte Byte() => (byte)Whole(0, byte.MaxValue);

        private bool Flag() => Whole(0, 1) == 1;

        private float Phase() => Whole(moving: true) / (float)PhaseSteps;

        private float Number() => Whole(moving: true) / (float)NumberSteps;

        private float Float() => _columns[FirstValue + _value++].Finite();

        private string Text() => _texts[Whole(0, _texts.Length - 1)];

        private uint Hash() => _hashes[Whole(0, _hashes.Length - 1)];

        private Vector3 Place(bool moving = true, int steps = PlaceSteps)
        {
            int most = (int)MaxDistance * steps;
            float Next() => Whole(-most, most, moving) / (float)steps;
            var p = new Vector3(Next(), Next(), Next());
            // Rounding to a step may have put a place at the limit just over it.
            if (p.magnitude > MaxDistance + 1)
                throw new ReplayFormatException();
            return p;
        }

        private Quaternion Turn(bool moving = true)
        {
            ulong bits = (ulong)Whole(0, 3);
            for (int i = 0; i < 3; i++)
                bits = bits << Rotation.PartBits | (uint)(Whole(-Rotation.PartMiddle, Rotation.PartMiddle, moving) + Rotation.PartMiddle);
            return Rotation.Unpack(bits);
        }
    }
}
