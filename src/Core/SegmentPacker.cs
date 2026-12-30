using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    using static SegmentCodec;

    /// <summary>Writes a segment's bytes, laid out as <see cref="SegmentCodec"/> says. Kept from one segment to the next for its buffers.</summary>
    internal sealed class SegmentPacker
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

        internal SegmentPacker()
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
            StartOver();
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

        internal void PackBursts(SegmentData data, ByteWriter to)
        {
            StartOver();
            _start = Math.Max(data.Start, 0);
            _end = Math.Max(data.End, _start);
            _list = BurstList;
            Begin();
            foreach (BurstSample s in data.Bursts)
            {
                if (!CanSave(s.P, s.R) || !IsSize(s.S))
                    continue;
                // Those with one key are a track. They have nothing to do with each other, so none is expected to go on from
                // the last.
                Sample(TextAt(s.Key), 0, 0, s.Time);
                Whole(InSteps(s.P.x, PlaceSteps, MaxNumber));
                Whole(InSteps(s.P.y, PlaceSteps, MaxNumber));
                Whole(InSteps(s.P.z, PlaceSteps, MaxNumber));
                Turn(s.R, moving: false);
                Whole(InSteps(s.S.x, NumberSteps, MaxNumber));
                Whole(InSteps(s.S.y, NumberSteps, MaxNumber));
                Whole(InSteps(s.S.z, NumberSteps, MaxNumber));
            }
            End();
            to.VarU((ulong)_start);
            to.VarU((ulong)(_end - _start));
            to.VarU((ulong)_texts.Count);
            to.Bytes(_textTable.Buffer, 0, _textTable.Length);
            to.Bytes(_lists.Buffer, 0, _lists.Length);
        }

        internal void PackSounds(SegmentData data, ByteWriter to)
        {
            StartOver();
            _start = Math.Max(data.Start, 0);
            _end = Math.Max(data.End, _start);
            _list = SoundList;
            Begin();
            foreach (SoundSample s in data.Sounds)
            {
                Sample(s.Id, 0, 0, s.Time);
                Whole((int)s.Change);
                Whole(TextAt(s.Key));
                Whole(Math.Max(s.Age, 0));
            }
            End();

            Begin();
            foreach (SoundPlaceSample s in data.SoundPlaces)
            {
                if (!CanSave(s.P))
                    continue;
                Sample(s.Id, 0, 0, s.Time);
                Stepped(s.P.x, SoundSteps, MaxNumber);
                Stepped(s.P.y, SoundSteps, MaxNumber);
                Stepped(s.P.z, SoundSteps, MaxNumber);
                Whole(s.On);
            }
            End();

            Begin();
            foreach (SoundValueSample s in data.SoundValues)
            {
                Sample(s.Id, s.Node, 0, s.Time);
                Number(s.Value);
            }
            End();

            Begin();
            foreach (SoundNameSample s in data.SoundNames)
            {
                Sample(TextAt(s.Key), 0, 0, s.Time);
                Whole(s.A);
                Whole(s.B);
                Whole(s.C);
                Whole(s.D);
            }
            End();
            to.VarU((ulong)_start);
            to.VarU((ulong)(_end - _start));
            to.VarU((ulong)_texts.Count);
            to.Bytes(_textTable.Buffer, 0, _textTable.Length);
            to.VarU((ulong)_hashes.Count);
            to.Bytes(_hashTable.Buffer, 0, _hashTable.Length);
            to.Bytes(_lists.Buffer, 0, _lists.Length);
        }

        private void StartOver()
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

        private void Stepped(float value, int steps, int max) => Whole(InSteps(value, steps, max), moving: true);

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

        private void Turn(Quaternion r, bool moving = true)
        {
            const int Mask = (1 << Rotation.PartBits) - 1;
            ulong bits = Rotation.Pack(r);
            Whole((int)(bits >> 3 * Rotation.PartBits));
            Whole((int)(bits >> 2 * Rotation.PartBits & Mask) - Rotation.PartMiddle, moving);
            Whole((int)(bits >> Rotation.PartBits & Mask) - Rotation.PartMiddle, moving);
            Whole((int)(bits & Mask) - Rotation.PartMiddle, moving);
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
}
