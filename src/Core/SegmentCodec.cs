using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Packs a <see cref="SegmentData"/> into bytes and back. The bytes can be read without any other segment. Reading
    /// checks every number, place in a table, time, place on the hole and size, and refuses bytes that are cut off or left
    /// over. A kind it doesn't know is kept as it is. A segment's bursts have a block of their own, which a version that
    /// doesn't know them skips.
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
    ///
    /// bursts     number start | number end - start | number of texts | each text | a list like those above
    ///   Bursts     x, y, z in metres * 512, turn, size x, y, z * 1024, none of them ~            id = place of the key text
    ///
    /// sounds     number start | number end - start | number of texts | each text | number of hashes | each hash | four lists
    ///   Sounds       change, name text, age in ticks                                           id = the sound's own
    ///   SoundPlaces  ~x, ~y, ~z in metres * 32, on what                                        id = the sound's own
    ///   SoundValues  ~value * 1024                                                             id = the sound's own, node = which
    ///   SoundNames   the four parts of its number                                              id = place of the name text
    /// </code>
    /// </remarks>
    internal static class SegmentCodec
    {
        /// <summary>Samples in one block, the opening's included.</summary>
        internal const int MaxSamples = 4_000_000;
        /// <summary>Characters in a text.</summary>
        internal const int MaxText = 128;
        /// <summary>How big a burst can be, times what its model is.</summary>
        internal const float MaxSize = 20;
        /// <summary>Metres from the origin.</summary>
        internal const float MaxDistance = 20_000;

        internal const int MaxTexts = 1 << 16;
        internal const int PlaceSteps = 512, SoundSteps = 32, PhaseSteps = 8192, NumberSteps = 1024, FovSteps = 64;
        internal const int MaxPhase = 200_000, MaxNumber = 2_000_000;

        // The columns every list starts with.
        internal const int Track = 0, Id = 1, Node = 2, Part = 3, Time = 4, FirstValue = 5;
        internal const int MostValues = 10;
        /// <summary>How many columns of its own each list has, in the order of the lists. After those of a segment comes that of the bursts and the four of the sounds.</summary>
        internal static readonly int[] ValuesOf = { 4, 10, 6, 1, 2, 10, 4, 4, 9, 10, 1, 5, 10, 3, 4, 1, 4 };
        internal const int BurstList = 12, SoundList = 13;
        /// <summary>The lists whose own columns are all floats: Shaders and Calls.</summary>
        internal static readonly bool[] AreFloats = { false, false, false, false, false, false, true, false, true, false, false, false, false, false, false, false, false };

        // The packer keeps its buffers from one segment to the next. There is one per thread that packs.
        [ThreadStatic] private static SegmentPacker _packer;

        /// <summary>Whether a place can be saved. A sample whose place can't be is left out.</summary>
        internal static bool CanSave(Vector3 p) => (double)p.x * p.x + (double)p.y * p.y + (double)p.z * p.z <= (double)MaxDistance * MaxDistance;

        internal static bool CanSave(Vector3 p, Quaternion r) => CanSave(p) && Rotation.IsFinite(r);

        internal static bool IsSize(Vector3 s) => Math.Abs(s.x) <= MaxSize && Math.Abs(s.y) <= MaxSize && Math.Abs(s.z) <= MaxSize;

        /// <summary>A number as it is saved: in whole steps, so many to 1. Two that give the same are the same in the file.</summary>
        internal static int InSteps(float value, int steps, int max) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 0 : (int)Math.Round(Math.Min(Math.Max((double)value, -max), max) * steps);

        /// <summary>
        /// Adds a segment's bytes to <paramref name="to"/>. Never fails over what a sample holds: a place that can't be
        /// saved is left out, a bad number is saved as 0, and a time outside the segment moves to its edge.
        /// </summary>
        internal static void Pack(SegmentData data, ByteWriter to) => (_packer ??= new SegmentPacker()).Pack(data, to);

        /// <summary>
        /// Replaces what is in <paramref name="to"/> by a segment, which must use up the reader exactly. When it is
        /// refused, what is in <paramref name="to"/> is of no use.
        /// </summary>
        internal static void Unpack(ByteReader from, SegmentData to) => new SegmentUnpacker(from).Unpack(to);

        /// <summary>The same for a segment's bursts alone. One that is nowhere or far too big is left out.</summary>
        internal static void PackBursts(SegmentData data, ByteWriter to) => (_packer ??= new SegmentPacker()).PackBursts(data, to);

        /// <summary>Adds the bursts of a block to a list. When it is refused, some may be in it already.</summary>
        internal static void UnpackBursts(ByteReader from, List<BurstSample> to) => new SegmentUnpacker(from).UnpackBursts(to);

        /// <summary>The same as <see cref="Pack"/> for a segment's sounds alone.</summary>
        internal static void PackSounds(SegmentData data, ByteWriter to) => (_packer ??= new SegmentPacker()).PackSounds(data, to);

        /// <summary>Replaces the sounds in <paramref name="to"/>, its start and its end by those of a block, as <see cref="Unpack"/> does.</summary>
        internal static void UnpackSounds(ByteReader from, SegmentData to) => new SegmentUnpacker(from).UnpackSounds(to);
    }
}
