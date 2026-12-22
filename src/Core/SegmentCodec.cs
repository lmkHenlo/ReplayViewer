using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Packs a <see cref="SegmentData"/> into bytes and back. The bytes can be read without any other segment, and
    /// reading refuses whatever packing would never write.
    /// </summary>
    /// <remarks>
    /// The layout, little-endian. "number" is a VarU and "signed" a VarS of <see cref="ByteWriter"/>; a text is its
    /// length in bytes and its UTF-8.
    /// <code>
    /// segment    number start | number end - start | byte 1 when there is an opening, else 0
    ///            number of texts | each text              the first is empty
    ///            number of hashes | each as u32           node paths and animation states; the first is 0
    ///            the opening's lists, if there is one | the segment's own lists
    /// lists      Entities, Poses, Anims, Numbers, Steps, Nodes, Shaders, Lines, Calls, Camera, Screen, Events | players
    /// players    number of records | each as PlayerRecord.Write
    /// a list     number of samples | unless 0: each column's length in bytes as a number | each column
    ///
    /// The samples of a list with one id, node and part form a track. Every list has these five columns first:
    ///   track    signed   the sample's track - (the track of the sample before + 1). Tracks count from 0 as they turn up
    ///   id       signed   only when the track is new: its entity - that of the new track before it
    ///   node     number   only when the track is new: hash
    ///   part     number   only when the track is new: see the list below, else 0
    ///   time     signed   ticks - those of the sample before; the first one's - the segment's start (0 in an opening)
    /// The segment's own lists go on with the tracks of the opening's.
    ///
    /// Then its own columns, one signed number for each sample unless they say float: the value - what was expected.
    /// Texts and hashes go by their place in their table. A value is expected to be 0 in a track's first sample, and then
    /// the same as in its last one. Those marked ~ are expected to go on changing at the same rate, so for them
    /// change * time / time before is added, in whole numbers rounded toward 0: the last change, the time since the last
    /// sample and the time between the last two. Not when the last value is 0, either time isn't above 0, or the time is
    /// over twice the time before.
    ///   Entities   kind, here (0 or 1), key text, owner
    ///   Poses      place, turn, mark, carrier, carrier node hash
    ///   Anims      state hash, ~phase, next hash, ~next phase, ~blend, ~weight                 part = layer
    ///   Numbers    ~value * 1024                                                               part = slot
    ///   Steps      value, text                                                                 part = kind
    ///   Nodes      place, turn, ~size x, ~y, ~z * 1024
    ///   Shaders    x, y, z, w as floats                                                        part = property
    ///   Lines      place, ~width * 1024                                                        part = point
    ///   Calls      a.x, a.y, a.z, b.x, b.y, b.z, x, y, z as floats                             part = call
    ///   Camera     place, turn, ~field of view * 64, mark, first person (0 or 1)               id = 0
    ///   Screen     ~value * 1024                                                               id = 0, part = slot
    ///   Events     actor, target, icon, number, text                                           id = 0, part = kind
    /// place        ~x, ~y, ~z in metres * 512
    /// turn         which part of the rotation is largest (0 to 3), ~the other three * 16383 * sqrt 2 (see Rotation)
    /// phases, blend and weight * 8192
    /// </code>
    /// </remarks>
    internal static class SegmentCodec
    {
        /// <summary>Samples in one block, the opening's included.</summary>
        internal const int MaxSamples = 4_000_000;
        /// <summary>Characters in a text.</summary>
        internal const int MaxText = 128;
        /// <summary>Metres from the origin.</summary>
        internal const float MaxDistance = 20_000;

        private const int MaxTexts = 1 << 16;
        private const int PlaceSteps = 512, PhaseSteps = 8192, NumberSteps = 1024, FovSteps = 64;
        private const int MaxPhase = 200_000, MaxNumber = 2_000_000;

        // The columns every list starts with.
        private const int Track = 0, Id = 1, Node = 2, Part = 3, Time = 4, FirstValue = 5;
        private const int MostValues = 10;
        /// <summary>How many columns of its own each list has, in the order of the lists.</summary>
        private static readonly int[] ValuesOf = { 4, 10, 6, 1, 2, 10, 4, 4, 9, 10, 1, 5 };

        // The packer keeps its buffers from one segment to the next. There is one per thread that packs.
        [ThreadStatic] private static Packer _packer;

        /// <summary>Whether a place can be saved. A sample whose place can't be is left out.</summary>
        internal static bool CanSave(Vector3 p) => (double)p.x * p.x + (double)p.y * p.y + (double)p.z * p.z <= (double)MaxDistance * MaxDistance;

        internal static bool CanSave(Vector3 p, Quaternion r) => CanSave(p) && Rotation.IsFinite(r);

        /// <summary>
        /// Adds a segment's bytes to <paramref name="to"/>. Never fails over what a sample holds: a place that can't be
        /// saved is left out, a bad number is saved as 0, and a time outside the segment moves to its edge.
        /// </summary>
        internal static void Pack(SegmentData data, ByteWriter to) => (_packer ??= new Packer()).Pack(data, to);

        /// <summary>
        /// Replaces what is in <paramref name="to"/> by a segment, which must use up the reader exactly. When it is
        /// refused, what is in <paramref name="to"/> is of no use.
        /// </summary>
        internal static void Unpack(ByteReader from, SegmentData to) => new Unpacker(from).Unpack(to);

        /// <summary>
        /// What packing and unpacking both know of a list's tracks so far, and what they expect next. They must agree to
        /// the last bit, also between one runtime and another, so this is whole numbers only.
        /// </summary>
        private sealed class Expectation
        {
            private readonly int _values;
            private int[] _last, _change;
            private int[] _times = new int[16], _gaps = new int[16];
            private int _row, _gap, _gapBefore;

            internal Expectation(int values)
            {
                _values = values;
                _last = new int[_times.Length * values];
                _change = new int[_last.Length];
            }

            internal void AddTrack(int track, int time)
            {
                if (track == _times.Length)
                {
                    Array.Resize(ref _times, track * 2);
                    Array.Resize(ref _gaps, track * 2);
                    Array.Resize(ref _last, track * 2 * _values);
                    Array.Resize(ref _change, track * 2 * _values);
                }
                _times[track] = time;
                _gaps[track] = 0;
                Array.Clear(_last, track * _values, _values);
                Array.Clear(_change, track * _values, _values);
            }

            internal void MoveTo(int track, int time)
            {
                _row = track * _values;
                _gap = time - _times[track];
                _gapBefore = _gaps[track];
                _times[track] = time;
                _gaps[track] = _gap;
            }

            internal long Next(int value, bool moving)
            {
                long last = _last[_row + value];
                // After a rest it may move in any way, and what has gone back to 0 mostly stays there.
                if (!moving || last == 0 || _gap <= 0 || _gapBefore <= 0 || _gap > 2L * _gapBefore)
                    return last;
                return last + (long)_change[_row + value] * _gap / _gapBefore;
            }

            internal void Keep(int value, int now)
            {
                _change[_row + value] = unchecked(now - _last[_row + value]);
                _last[_row + value] = now;
            }
        }

        private sealed class Packer
        {
            private readonly Dictionary<string, int> _texts = new Dictionary<string, int>();
            private readonly Dictionary<uint, int> _hashes = new Dictionary<uint, int>();
            private readonly ByteWriter _textTable = new ByteWriter(), _hashTable = new ByteWriter(), _lists = new ByteWriter(1 << 16);

            private readonly Dictionary<TrackKey, int>[] _tracksOf = new Dictionary<TrackKey, int>[ValuesOf.Length];
            private readonly Expectation[] _expectedOf = new Expectation[ValuesOf.Length];

            // The list being packed.
            private readonly ByteWriter[] _columns = new ByteWriter[FirstValue + MostValues];
            private Dictionary<TrackKey, int> _tracks;
            private Expectation _expected;
            private int _start, _end, _list, _values, _count, _track, _id, _time, _value;

            internal Packer()
            {
                for (int i = 0; i < _columns.Length; i++)
                    _columns[i] = new ByteWriter();
                for (int i = 0; i < ValuesOf.Length; i++)
                {
                    _tracksOf[i] = new Dictionary<TrackKey, int>();
                    _expectedOf[i] = new Expectation(ValuesOf[i]);
                }
            }

            internal void Pack(SegmentData data, ByteWriter to)
            {
                _texts.Clear();
                _hashes.Clear();
                _textTable.Clear();
                _hashTable.Clear();
                _lists.Clear();
                foreach (Dictionary<TrackKey, int> tracks in _tracksOf)
                    tracks.Clear();
                TextAt("");
                HashAt(0);
                int start = Math.Max(data.Start, 0), end = Math.Max(data.End, start);
                if (data.Opening != null)
                    Lists(data.Opening, 0, start);
                Lists(data, start, end);

                to.VarU((ulong)start);
                to.VarU((ulong)(end - start));
                to.U8((byte)(data.Opening != null ? 1 : 0));
                to.VarU((ulong)_texts.Count);
                to.Bytes(_textTable.Buffer, 0, _textTable.Length);
                to.VarU((ulong)_hashes.Count);
                to.Bytes(_hashTable.Buffer, 0, _hashTable.Length);
                to.Bytes(_lists.Buffer, 0, _lists.Length);
            }

            private void Lists(SegmentData data, int start, int end)
            {
                _start = start;
                _end = end;
                _list = 0;

                Begin();
                foreach (EntitySample s in data.Entities)
                {
                    Sample(s.Id, 0, 0, s.Time);
                    Whole((int)s.Kind);
                    Whole(s.Here ? 1 : 0);
                    Whole(TextAt(s.Key));
                    Whole(s.Owner);
                }
                End();

                Begin();
                foreach (PoseSample s in data.Poses)
                {
                    if (!CanSave(s.P, s.R))
                        continue;
                    Sample(s.Id, 0, 0, s.Time);
                    Place(s.P);
                    Turn(s.R);
                    Whole((int)s.Mark);
                    Whole(s.Carrier);
                    Whole(HashAt(s.CarrierNode));
                }
                End();

                Begin();
                foreach (AnimSample s in data.Anims)
                {
                    Sample(s.Id, s.Node, s.Layer, s.Time);
                    Whole(HashAt(unchecked((uint)s.State)));
                    Stepped(s.Phase, PhaseSteps, MaxPhase);
                    Whole(HashAt(unchecked((uint)s.Next)));
                    Stepped(s.NextPhase, PhaseSteps, MaxPhase);
                    Stepped(s.Blend, PhaseSteps, MaxPhase);
                    Stepped(s.Weight, PhaseSteps, MaxPhase);
                }
                End();

                Begin();
                foreach (NumberSample s in data.Numbers)
                {
                    Sample(s.Id, 0, s.Slot, s.Time);
                    Number(s.Value);
                }
                End();

                Begin();
                foreach (StepSample s in data.Steps)
                {
                    Sample(s.Id, s.Node, (byte)s.Kind, s.Time);
                    Whole(s.Value);
                    Whole(TextAt(s.Text));
                }
                End();

                Begin();
                foreach (NodeSample s in data.Nodes)
                {
                    if (!CanSave(s.P, s.R))
                        continue;
                    Sample(s.Id, s.Node, 0, s.Time);
                    Place(s.P);
                    Turn(s.R);
                    Number(s.S.x);
                    Number(s.S.y);
                    Number(s.S.z);
                }
                End();

                Begin();
                foreach (ShaderSample s in data.Shaders)
                {
                    Sample(s.Id, s.Node, s.Property, s.Time);
                    Float(s.V.x);
                    Float(s.V.y);
                    Float(s.V.z);
                    Float(s.V.w);
                }
                End();

                Begin();
                foreach (LineSample s in data.Lines)
                {
                    if (!CanSave(s.P))
                        continue;
                    Sample(s.Id, s.Node, s.Point, s.Time);
                    Place(s.P);
                    Number(s.Width);
                }
                End();

                Begin();
                foreach (CallSample s in data.Calls)
                {
                    Sample(s.Id, 0, s.Call, s.Time);
                    Floats(s.A);
                    Floats(s.B);
                    Float(s.X);
                    Float(s.Y);
                    Float(s.Z);
                }
                End();

                Begin();
                foreach (CameraSample s in data.Camera)
                {
                    if (!CanSave(s.P, s.R))
                        continue;
                    Sample(0, 0, 0, s.Time);
                    Place(s.P);
                    Turn(s.R);
                    Stepped(s.Fov, FovSteps, MaxNumber);
                    Whole((int)s.Mark);
                    Whole(s.FirstPerson ? 1 : 0);
                }
                End();

                Begin();
                foreach (ScreenSample s in data.Screen)
                {
                    Sample(0, 0, s.Slot, s.Time);
                    Number(s.Value);
                }
                End();

                Begin();
                foreach (MatchEvent e in data.Events)
                {
                    Sample(0, 0, (byte)e.Kind, e.Time);
                    Whole(e.Actor);
                    Whole(e.Target);
                    Whole(e.Icon);
                    Whole(e.Number);
                    Whole(TextAt(e.Text));
                }
                End();

                PlayerRecord.WriteAll(data.Players, _lists);
            }

            private void Begin()
            {
                _values = ValuesOf[_list];
                _tracks = _tracksOf[_list];
                _expected = _expectedOf[_list++];
                _count = 0;
                _track = -1;
                _id = 0;
                _time = _start;
                for (int i = 0; i < FirstValue + _values; i++)
                    _columns[i].Clear();
            }

            private void End()
            {
                _lists.VarU((ulong)_count);
                if (_count == 0)
                    return;
                for (int i = 0; i < FirstValue + _values; i++)
                    _lists.VarU((ulong)_columns[i].Length);
                for (int i = 0; i < FirstValue + _values; i++)
                    _lists.Bytes(_columns[i].Buffer, 0, _columns[i].Length);
            }

            /// <summary>Starts a sample; its values follow in the order of their columns.</summary>
            private void Sample(int id, uint node, byte part, int time)
            {
                time = Math.Min(Math.Max(time, _start), _end);
                var key = new TrackKey(id, node, part);
                if (!_tracks.TryGetValue(key, out int track))
                {
                    track = _tracks.Count;
                    _tracks.Add(key, track);
                    _expected.AddTrack(track, time);
                    _columns[Id].VarS((long)id - _id);
                    _columns[Node].VarU((ulong)HashAt(node));
                    _columns[Part].VarU(part);
                    _id = id;
                }
                _columns[Track].VarS(track - (_track + 1));
                _columns[Time].VarS(time - _time);
                _expected.MoveTo(track, time);
                _track = track;
                _time = time;
                _value = 0;
                _count++;
            }

            private void Whole(int value, bool moving = false)
            {
                _columns[FirstValue + _value].VarS(value - _expected.Next(_value, moving));
                _expected.Keep(_value++, value);
            }

            private void Stepped(float value, int steps, int max) =>
                Whole(float.IsNaN(value) || float.IsInfinity(value) ? 0 : (int)Math.Round(Math.Min(Math.Max((double)value, -max), max) * steps), moving: true);

            private void Number(float value) => Stepped(value, NumberSteps, MaxNumber);

            private void Float(float value) => _columns[FirstValue + _value++].F32(float.IsFinite(value) ? value : 0);

            private void Floats(Vector3 v)
            {
                Float(v.x);
                Float(v.y);
                Float(v.z);
            }

            private void Place(Vector3 p)
            {
                Whole((int)Math.Round((double)p.x * PlaceSteps), moving: true);
                Whole((int)Math.Round((double)p.y * PlaceSteps), moving: true);
                Whole((int)Math.Round((double)p.z * PlaceSteps), moving: true);
            }

            private void Turn(Quaternion r)
            {
                const int Mask = (1 << Rotation.PartBits) - 1;
                ulong bits = Rotation.Pack(r);
                Whole((int)(bits >> 3 * Rotation.PartBits));
                Whole((int)(bits >> 2 * Rotation.PartBits & Mask) - Rotation.PartMiddle, moving: true);
                Whole((int)(bits >> Rotation.PartBits & Mask) - Rotation.PartMiddle, moving: true);
                Whole((int)(bits & Mask) - Rotation.PartMiddle, moving: true);
            }

            private int TextAt(string text)
            {
                text ??= "";
                if (_texts.TryGetValue(text, out int at))
                    return at;
                // No segment has this many; the empty text stands in.
                if (_texts.Count == MaxTexts)
                    return 0;
                at = _texts.Count;
                _texts.Add(text, at);
                _textTable.Text(text, MaxText);
                return at;
            }

            private int HashAt(uint hash)
            {
                if (_hashes.TryGetValue(hash, out int at))
                    return at;
                at = _hashes.Count;
                _hashes.Add(hash, at);
                _hashTable.U32(hash);
                return at;
            }
        }

        private sealed class Unpacker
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

            internal Unpacker(ByteReader from)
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
                to.Start = _from.Count(int.MaxValue);
                to.End = to.Start + _from.Count(int.MaxValue - to.Start);
                byte opening = _from.U8();
                if (opening > 1)
                    throw new ReplayFormatException();
                _texts = new string[_from.Count(Math.Min(MaxTexts, _from.Left))];
                for (int i = 0; i < _texts.Length; i++)
                    _texts[i] = _from.Text(MaxText);
                _hashes = new uint[_from.Count(_from.Left / 4)];
                for (int i = 0; i < _hashes.Length; i++)
                    _hashes[i] = _from.U32();
                if (opening == 1)
                {
                    to.Opening = new SegmentData { End = to.Start };
                    Lists(to.Opening);
                }
                Lists(to);
                if (_from.Left != 0)
                    throw new ReplayFormatException();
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
                // Every sample has at least a byte in each of its own columns, so a false count is caught here.
                if (count > _columns[Track].Left || count > _columns[FirstValue].Left)
                    throw new ReplayFormatException();
                list.Capacity = Math.Max(list.Capacity, count);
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

            private Vector3 Place()
            {
                const int Most = (int)MaxDistance * PlaceSteps;
                float Next() => Whole(-Most, Most, moving: true) / (float)PlaceSteps;
                var p = new Vector3(Next(), Next(), Next());
                // Rounding to a step may have put a place at the limit just over it.
                if (p.magnitude > MaxDistance + 1)
                    throw new ReplayFormatException();
                return p;
            }

            private Quaternion Turn()
            {
                ulong bits = (ulong)Whole(0, 3);
                for (int i = 0; i < 3; i++)
                    bits = bits << Rotation.PartBits | (uint)(Whole(-Rotation.PartMiddle, Rotation.PartMiddle, moving: true) + Rotation.PartMiddle);
                return Rotation.Unpack(bits);
            }
        }
    }
}
