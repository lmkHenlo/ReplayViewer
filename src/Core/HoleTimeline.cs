using System;
using System.Collections.Generic;
using System.Linq;

namespace ReplayViewer
{
    /// <summary>A whole hole unpacked: everything that was there, with all its samples from start to end.</summary>
    internal sealed class HoleTimeline
    {
        /// <summary>What a hole's blocks may unpack to, in bytes.</summary>
        private const long MaxRaw = 256L << 20;
        /// <summary>
        /// Samples in a hole, a track counting as 10 and an entity as 20, which is about the memory they take. Ten
        /// minutes with 64 players come to about half; past it only a made-up file could go.
        /// </summary>
        private const int MaxLoad = 20_000_000;
        private const int TrackLoad = 10, EntityLoad = 20;

        private readonly HoleTracks _tracks = new HoleTracks();
        private readonly List<EntityTrack> _entities = new List<EntityTrack>();
        private readonly List<MatchEvent> _events = new List<MatchEvent>();
        /// <summary>What came after the first state. What has left again goes at the next opening.</summary>
        private readonly List<EntityTrack> _cameLater = new List<EntityTrack>();
        private int _end, _load, _openings;

        /// <summary>The hole's description. Its players include those who joined later.</summary>
        internal readonly HoleInfo Info;
        /// <summary>In ticks. A file may claim any length, so never size anything by it.</summary>
        internal int Length;
        /// <summary>Blocks that were damaged or missing. What they held isn't here.</summary>
        internal int LostBlocks;
        /// <summary>In the order they came.</summary>
        internal IReadOnlyList<EntityTrack> Entities => _entities;
        /// <summary>In order of time.</summary>
        internal IReadOnlyList<MatchEvent> Events => _events;
        /// <summary>The recording player's own view. Empty, not null, when nothing was saved.</summary>
        internal readonly CameraTrack Camera = new CameraTrack();
        internal readonly ScreenTrack Screen = new ScreenTrack();

        private HoleTimeline(HoleInfo info) => Info = info.Copy();

        /// <summary>Null for an id that never appeared.</summary>
        internal EntityTrack Entity(int id) => _tracks.Entities.TryGetValue(new TrackKey(id), out EntityTrack entity) ? entity : null;

        /// <summary>
        /// Puts a hole together from its first state and its segments, in order. Any segment may be missing: the opening
        /// of the next one makes up for it.
        /// </summary>
        internal static HoleTimeline Build(HoleInfo info, IEnumerable<SegmentData> parts)
        {
            var hole = new HoleTimeline(info);
            foreach (SegmentData part in parts)
                hole.Add(part);
            hole.Finish(hole._end);
            return hole;
        }

        /// <summary>
        /// Reads a hole from a file. Damaged segments are left out and counted; a hole that can't be shown at all is a
        /// <see cref="ReplayFormatException"/>.
        /// </summary>
        internal static HoleTimeline Load(ReplayReader reader, HoleIndex index)
        {
            long raw = 0;
            foreach (ChunkRef chunk in index.Chunks)
                raw += chunk.Raw;
            if (raw > MaxRaw)
                throw new ReplayFormatException(ReplayFormatException.HoleTooBig);

            HoleTimeline hole = LoadStart(reader, index);
            var data = new SegmentData();
            int? length = null;
            int failed = 0;
            foreach (ChunkRef chunk in index.Chunks)
            {
                if (chunk.Type != ChunkType.Segment && chunk.Type != ChunkType.HoleEnd)
                    continue;
                try
                {
                    var bytes = new ByteReader(reader.Read(chunk));
                    if (chunk.Type == ChunkType.HoleEnd)
                    {
                        length = ReadEnd(bytes);
                        continue;
                    }
                    SegmentCodec.Unpack(bytes, data);
                }
                catch (ReplayFormatException)
                {
                    if (chunk.Type == ChunkType.Segment)
                        failed++;
                    continue;
                }
                if (data.Start < hole._end)
                {
                    failed++;
                    continue;
                }
                // A block that failed leaves a gap, and so does one that isn't in the index at all.
                hole.LostBlocks += Math.Max(failed, data.Start > hole._end ? 1 : 0);
                failed = 0;
                hole.Add(data);
            }
            hole.LostBlocks += Math.Max(failed, length > hole._end ? 1 : 0);
            hole.Finish(length ?? hole._end);
            return hole;
        }

        private static HoleTimeline LoadStart(ReplayReader reader, HoleIndex index)
        {
            try
            {
                foreach (ChunkRef chunk in index.Chunks)
                {
                    if (chunk.Type != ChunkType.HoleStart)
                        continue;
                    var bytes = new ByteReader(reader.Read(chunk));
                    var hole = new HoleTimeline(HoleInfo.Read(bytes));
                    var first = new SegmentData();
                    SegmentCodec.Unpack(bytes, first);
                    if (first.End != 0)
                        break;
                    hole.Add(first);
                    return hole;
                }
            }
            catch (ReplayFormatException e) when (e.Message != ReplayFormatException.HoleTooBig)
            {
                throw new ReplayFormatException(ReplayFormatException.HoleDamaged, e);
            }
            throw new ReplayFormatException(ReplayFormatException.HoleDamaged);
        }

        private static int ReadEnd(ByteReader bytes)
        {
            int length = bytes.I32();
            if (length < 0 || bytes.Left != 0)
                throw new ReplayFormatException();
            return length;
        }

        private void Add(SegmentData part)
        {
            if (part.Opening != null)
            {
                _openings++;
                AddEntities(part.Opening, true);
                EndForgotten();
                AddSamples(part.Opening, true);
            }
            AddEntities(part, false);
            AddSamples(part, false);
            foreach (MatchEvent e in part.Events)
                _events.Add(e);
            _end = part.End;
        }

        private void Finish(int length)
        {
            Length = length;
            // They are in order unless a file was made not to be.
            for (int i = 1; i < _events.Count; i++)
                if (_events[i].Time < _events[i - 1].Time)
                {
                    List<MatchEvent> sorted = _events.OrderBy(e => e.Time).ToList();
                    _events.Clear();
                    _events.AddRange(sorted);
                    break;
                }
        }

        private void AddEntities(SegmentData part, bool opening)
        {
            foreach (EntitySample s in part.Entities)
            {
                var key = new TrackKey(s.Id);
                if (!_tracks.Entities.TryGetValue(key, out EntityTrack entity))
                {
                    if (!s.Here)
                        continue;
                    Carry(EntityLoad);
                    entity = new EntityTrack(_tracks, s.Id, s.Kind, !opening && part.End == 0);
                    _tracks.Entities.Add(key, entity);
                    _entities.Add(entity);
                }
                if (opening)
                    entity.LastOpening = _openings;
                if (s.Here && !entity.FromStart && !IsHereNow(entity))
                    _cameLater.Add(entity);
                entity.Presence.Add(s.Time, s.Here, opening);
                if (s.Here)
                {
                    entity.Key = s.Key ?? "";
                    entity.Owner = s.Owner;
                }
            }
            foreach (PlayerRecord player in part.Players)
            {
                int at = Info.Players.FindIndex(p => p.Id == player.Id);
                if (at >= 0)
                    Info.Players[at] = player;
                else if (Info.Players.Count < ReplayLimits.MaxPlayers)
                    Info.Players.Add(player);
            }
        }

        /// <summary>
        /// An opening lists all that came since the first state and is still here. What isn't in it left during a lost
        /// block, at a time nobody knows, so it is gone from the last moment it was known.
        /// </summary>
        private void EndForgotten() => _cameLater.RemoveAll(entity =>
        {
            if (!IsHereNow(entity))
                return true;
            if (entity.LastOpening == _openings)
                return false;
            entity.Presence.Add(_end, false, false);
            return true;
        });

        private static bool IsHereNow(EntityTrack entity) => entity.Presence.Count > 0 && entity.Presence.Values[entity.Presence.Count - 1];

        private void AddSamples(SegmentData part, bool opening)
        {
            Carry(part.Count);
            foreach (PoseSample s in part.Poses)
            {
                EntityTrack entity = Entity(s.Id);
                if (entity == null)
                    continue;
                if (entity.Pose == null)
                {
                    Carry(TrackLoad);
                    entity.Pose = new PoseTrack();
                }
                entity.Pose.Add(s.Time, s, opening);
            }
            foreach (AnimSample s in part.Anims)
                Track(_tracks.Anims, new TrackKey(s.Id, s.Node, s.Layer), e => e.Anims, k => new AnimTrack { Node = k.Node, Layer = k.Part })?.Add(s.Time, s, opening);
            foreach (NumberSample s in part.Numbers)
                Track(_tracks.Numbers, new TrackKey(s.Id, 0, s.Slot), e => e.Numbers, k => new NumberTrack { Slot = k.Part })?.Add(s.Time, s.Value, opening);
            foreach (StepSample s in part.Steps)
                Track(_tracks.Steps, new TrackKey(s.Id, s.Node, (byte)s.Kind), e => e.Steps, k => new StepTrack { Kind = (StepKind)k.Part, Node = k.Node })?.Add(s.Time, s, opening);
            foreach (NodeSample s in part.Nodes)
                Track(_tracks.Nodes, new TrackKey(s.Id, s.Node), e => e.Nodes, k => new NodeTrack { Node = k.Node })?.Add(s.Time, s, opening);
            foreach (ShaderSample s in part.Shaders)
                Track(_tracks.Shaders, new TrackKey(s.Id, s.Node, s.Property), e => e.Shaders, k => new ShaderTrack { Node = k.Node, Property = k.Part })?.Add(s.Time, s.V, opening);
            foreach (CallSample s in part.Calls)
                Track(_tracks.Calls, new TrackKey(s.Id, 0, s.Call), e => e.Calls, k => new CallTrack { Call = k.Part })?.Add(s.Time, s, opening);
            foreach (LineSample s in part.Lines)
                Point(s)?.Add(s.Time, s, opening);
            foreach (CameraSample s in part.Camera)
                Camera.Add(s.Time, s, opening);
            foreach (ScreenSample s in part.Screen)
            {
                NumberTrack slot = Screen.Slot(s.Slot);
                if (slot == null)
                    Screen.Slots.Add(slot = new NumberTrack { Slot = s.Slot });
                slot.Add(s.Time, s.Value, opening);
            }
        }

        /// <summary>The track with a key, made and listed under its entity when it is new; null when there is no such entity.</summary>
        private T Track<T>(Dictionary<TrackKey, T> tracks, TrackKey key, Func<EntityTrack, List<T>> listOf, Func<TrackKey, T> make) where T : class
        {
            if (tracks.TryGetValue(key, out T track))
                return track;
            EntityTrack entity = Entity(key.Id);
            if (entity == null)
                return null;
            Carry(TrackLoad);
            track = make(key);
            tracks.Add(key, track);
            listOf(entity).Add(track);
            return track;
        }

        private PointTrack Point(LineSample s)
        {
            var key = new TrackKey(s.Id, s.Node, s.Point);
            if (_tracks.Points.TryGetValue(key, out PointTrack point))
                return point;
            LineTrack line = Track(_tracks.Lines, new TrackKey(s.Id, s.Node), e => e.Lines, k => new LineTrack { Node = k.Node });
            if (line == null)
                return null;
            Carry(TrackLoad);
            point = new PointTrack { Point = s.Point };
            _tracks.Points.Add(key, point);
            int at = line.Points.FindIndex(p => p.Point > s.Point);
            line.Points.Insert(at < 0 ? line.Points.Count : at, point);
            return point;
        }

        /// <summary>Counts what is about to be kept, and stops before it is too much.</summary>
        private void Carry(int load)
        {
            _load += load;
            if (_load > MaxLoad)
                throw new ReplayFormatException(ReplayFormatException.HoleTooBig);
        }
    }
}
