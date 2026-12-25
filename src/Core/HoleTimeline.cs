using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>A whole hole unpacked: everything that was there, with all its samples from start to end.</summary>
    internal sealed class HoleTimeline
    {
        /// <summary>What a hole's blocks may unpack to, in bytes.</summary>
        private const long MaxRaw = 256L << 20;
        /// <summary>A segment with more samples than this is unpacked in memory of its own, not kept for the next one.</summary>
        private const int BigSegment = 100_000;
        // What things take in memory beside their samples: the object, its arrays' headers, its place in the lists and
        // in the dictionary. An event counts for what putting many in order takes.
        private const int EntityBytes = 700, TrackBytes = 240, TextBytes = 100, EventBytes = 200;
        /// <summary>
        /// How many things can carry each other: ice is on a player who rides a cart. A file can hold ones that go round in
        /// circles.
        /// </summary>
        private const int MostCarriers = 4;

        private readonly HoleTracks _tracks = new HoleTracks();
        private readonly List<EntityTrack> _entities = new List<EntityTrack>();
        private readonly List<MatchEvent> _events = new List<MatchEvent>();
        /// <summary>What came after the first state, each once. What has left again goes at the next opening.</summary>
        private readonly List<EntityTrack> _cameLater = new List<EntityTrack>();
        /// <summary>Where each player is in the list.</summary>
        private readonly Dictionary<TrackKey, int> _players = new Dictionary<TrackKey, int>();
        /// <summary>One copy of every text, as each segment brings its own.</summary>
        private readonly Dictionary<string, string> _texts = new Dictionary<string, string>();
        private readonly MemoryBudget _budget = new MemoryBudget();
        private int _end, _openings;

        /// <summary>The hole's description. Its players include those who joined later.</summary>
        internal readonly HoleInfo Info;
        /// <summary>In ticks. A file may claim any length, so never size anything by it.</summary>
        internal int Length;
        /// <summary>Blocks that were damaged or missing. What they held isn't here.</summary>
        internal int LostBlocks;
        /// <summary>What it takes in memory.</summary>
        internal long Bytes => _budget.Used;
        /// <summary>In the order they came.</summary>
        internal IReadOnlyList<EntityTrack> Entities => _entities;
        /// <summary>In order of time.</summary>
        internal IReadOnlyList<MatchEvent> Events => _events;
        /// <summary>The recording player's own view. Empty, not null, when nothing was saved.</summary>
        internal readonly CameraTrack Camera = new CameraTrack();
        internal readonly ScreenTrack Screen = new ScreenTrack();
        /// <summary>The effects that only play once where they are. In order of time.</summary>
        internal readonly BurstTrack Bursts = new BurstTrack();
        /// <summary>What <see cref="PictureBook"/> has of its players.</summary>
        internal IReadOnlyDictionary<int, byte[]> Pictures = new Dictionary<int, byte[]>();

        private HoleTimeline(HoleInfo info)
        {
            Info = info.Copy();
            for (int i = 0; i < Info.Players.Count; i++)
                _players.TryAdd(new TrackKey(Info.Players[i].Id), i);
        }

        /// <summary>Null for an id that never appeared.</summary>
        internal EntityTrack Entity(int id) => _tracks.Entities.TryGetValue(new TrackKey(id), out EntityTrack entity) ? entity : null;

        /// <summary>
        /// The time to ask where a carrier is: this one while it is there, else the last moment it was, or its first when it
        /// hasn't come yet. What it carried stays there then.
        /// </summary>
        internal int CarrierTime(int carrier, int time)
        {
            HereTrack here = Entity(carrier)?.Presence;
            if (here == null)
                return time;
            int at = here.Find(time);
            return at < 0 ? here.Times[0] : here.Values[at] ? time : here.Times[at];
        }

        /// <summary>
        /// Where something is in the world, whatever carries it. False when that can't be told: it has no place, or what
        /// carries it is unknown or has none. It asks only the tracks, so it doesn't matter who is shown or moved first.
        /// </summary>
        internal bool PlaceOf(EntityTrack thing, int time, out Vector3 p, out Quaternion r)
        {
            p = Vector3.zero;
            r = Quaternion.identity;
            if (!thing.HasPlace)
                return false;
            thing.Pose.At(time, out p, out r, out int carrier, out _);
            for (int carriers = 0; carrier != 0; carriers++)
            {
                EntityTrack on = Entity(carrier);
                if (carriers == MostCarriers || on == null || !on.HasPlace)
                    return false;
                time = CarrierTime(carrier, time);
                on.Pose.At(time, out Vector3 place, out Quaternion turn, out carrier, out _);
                p = place + turn * p;
                r = turn * r;
            }
            return true;
        }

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
            var bursts = new List<BurstSample>();
            int? length = null;
            int failed = 0;
            foreach (ChunkRef chunk in index.Chunks)
            {
                if (chunk.Type == ChunkType.Bursts)
                    hole.LoadBursts(reader, chunk, bursts);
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
                    // It may have made room for far more than there was.
                    data = new SegmentData();
                    hole.LetGo(chunk);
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
                if (data.Count > BigSegment)
                {
                    data = new SegmentData();
                    hole.LetGo(chunk);
                }
            }
            hole.LostBlocks += Math.Max(failed, length > hole._end ? 1 : 0);
            hole.Finish(length ?? hole._end);
            return hole;
        }

        /// <summary>They need nothing of the segments, and a segment that is damaged needn't cost its bursts.</summary>
        private void LoadBursts(ReplayReader reader, ChunkRef chunk, List<BurstSample> bursts)
        {
            bursts.Clear();
            try
            {
                SegmentCodec.UnpackBursts(new ByteReader(reader.Read(chunk)), bursts);
                Bursts.Add(bursts, _budget);
            }
            catch (ReplayFormatException e) when (e.Message == ReplayFormatException.Damaged)
            {
                LostBlocks++;
            }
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
            catch (ReplayFormatException e) when (e.Message == ReplayFormatException.Damaged)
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
                AddSamples(part.Opening);
            }
            AddEntities(part, false);
            AddSamples(part);
            Bursts.Add(part.Bursts, _budget);
            foreach (MatchEvent e in part.Events)
            {
                MatchEvent kept = e;
                kept.Text = Shared(e.Text);
                _budget.Take(EventBytes);
                _events.Add(kept);
            }
            _end = part.End;
        }

        private void Finish(int length)
        {
            Length = length;
            Bursts.Sort();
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
                    _budget.Take(EntityBytes);
                    entity = new EntityTrack(_tracks, s.Id, s.Kind, !opening && part.End == 0);
                    _tracks.Entities.Add(key, entity);
                    _entities.Add(entity);
                }
                if (opening)
                    entity.LastOpening = _openings;
                if (s.Here && !entity.FromStart && !entity.Watched)
                {
                    entity.Watched = true;
                    _cameLater.Add(entity);
                }
                if (entity.Presence.Add(s.Time, s.Here, _budget) && s.Here)
                {
                    entity.Key = Shared(s.Key);
                    entity.Owner = s.Owner;
                }
            }
            foreach (PlayerRecord player in part.Players)
            {
                if (_players.TryGetValue(new TrackKey(player.Id), out int at))
                    Info.Players[at] = player;
                else if (Info.Players.Count < ReplayLimits.MaxPlayers)
                {
                    _players.Add(new TrackKey(player.Id), Info.Players.Count);
                    Info.Players.Add(player);
                }
            }
        }

        /// <summary>
        /// An opening lists all that came since the first state and is still here. What isn't in it left during a lost
        /// block, at a time nobody knows, so it is gone from the last moment it was known.
        /// </summary>
        private void EndForgotten() => _cameLater.RemoveAll(entity =>
        {
            bool here = entity.Presence.Values[entity.Presence.Count - 1];
            if (here && entity.LastOpening == _openings)
                return false;
            if (here)
                entity.Presence.Add(_end, false, _budget);
            entity.Watched = false;
            return true;
        });

        private void AddSamples(SegmentData part)
        {
            foreach (PoseSample s in part.Poses)
            {
                EntityTrack entity = Entity(s.Id);
                if (entity == null)
                    continue;
                if (entity.Pose == null)
                {
                    _budget.Take(TrackBytes);
                    entity.Pose = new PoseTrack();
                }
                entity.Pose.Add(s.Time, s, _budget);
            }
            // Outside of the loop, as it needs this hole.
            Func<TrackKey, AnimTrack> anim = k => new AnimTrack { Node = k.Node, Layer = k.Part, InLines = Entity(k.Id).Kind != EntityKind.Player };
            foreach (AnimSample s in part.Anims)
                Track(_tracks.Anims, new TrackKey(s.Id, s.Node, s.Layer), e => e.Anims, anim)?.Add(s.Time, s, _budget);
            foreach (NumberSample s in part.Numbers)
                Track(_tracks.Numbers, new TrackKey(s.Id, 0, s.Slot), e => e.Numbers, k => new NumberTrack { Slot = k.Part, HalfTurn = PlayerNumbers.HalfTurn(k.Part) })?.Add(s.Time, s.Value, _budget);
            foreach (StepSample s in part.Steps)
            {
                StepSample kept = s;
                kept.Text = Shared(s.Text);
                Track(_tracks.Steps, new TrackKey(s.Id, s.Node, (byte)s.Kind), e => e.Steps, k => new StepTrack { Kind = (StepKind)k.Part, Node = k.Node })?.Add(s.Time, kept, _budget);
            }
            foreach (NodeSample s in part.Nodes)
                Track(_tracks.Nodes, new TrackKey(s.Id, s.Node), e => e.Nodes, k => new NodeTrack { Node = k.Node })?.Add(s.Time, s, _budget);
            foreach (ShaderSample s in part.Shaders)
                Track(_tracks.Shaders, new TrackKey(s.Id, s.Node, s.Property), e => e.Shaders, k => new ShaderTrack { Node = k.Node, Property = k.Part })?.Add(s.Time, s.V, _budget);
            foreach (CallSample s in part.Calls)
                Track(_tracks.Calls, new TrackKey(s.Id, 0, s.Call), e => e.Calls, k => new CallTrack { Call = k.Part })?.Add(s.Time, s, _budget);
            foreach (LineSample s in part.Lines)
                Point(s)?.Add(s.Time, s, _budget);
            foreach (CameraSample s in part.Camera)
                Camera.Add(s.Time, s, _budget);
            foreach (ScreenSample s in part.Screen)
                Screen.Add(s, _budget);
        }

        /// <summary>The track with a key, made and listed under its entity when it is new; null when there is no such entity.</summary>
        private T Track<T>(Dictionary<TrackKey, T> tracks, TrackKey key, Func<EntityTrack, List<T>> listOf, Func<TrackKey, T> make) where T : class
        {
            if (tracks.TryGetValue(key, out T track))
                return track;
            EntityTrack entity = Entity(key.Id);
            if (entity == null)
                return null;
            _budget.Take(TrackBytes);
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
            _budget.Take(TrackBytes);
            point = new PointTrack { Point = s.Point };
            _tracks.Points.Add(key, point);
            int at = line.Points.FindIndex(p => p.Point > s.Point);
            line.Points.Insert(at < 0 ? line.Points.Count : at, point);
            return point;
        }

        /// <summary>A block has been dealt with. Its samples took up to about ten times its bytes.</summary>
        private void LetGo(ChunkRef chunk) => _budget.LetGo(chunk.Raw * 10L);

        /// <summary>The one copy of a text that is kept.</summary>
        private string Shared(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            if (_texts.TryGetValue(text, out string same))
                return same;
            _budget.Take(TextBytes + 2 * text.Length);
            _texts.Add(text, text);
            return text;
        }
    }
}
