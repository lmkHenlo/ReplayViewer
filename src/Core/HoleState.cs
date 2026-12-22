using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Follows a hole while it is recorded, to write each segment's opening: the last sample of every value that was
    /// saved after the first state, for what is still here. With it, losing one segment costs only that segment.
    /// It runs on the thread that packs.
    /// </summary>
    internal sealed class HoleState
    {
        /// <summary>The last sample of every track of one type.</summary>
        private sealed class LastOf<T>
        {
            private readonly Dictionary<TrackKey, (int Time, T Sample)> _all = new Dictionary<TrackKey, (int, T)>();

            internal void Clear() => _all.Clear();

            internal void Set(TrackKey key, int time, T sample) => _all[key] = (time, sample);

            /// <summary>
            /// Forgets the values of what left. Who came back in the same segment keeps what was saved since.
            /// </summary>
            internal void Forget(Dictionary<int, int> left, List<TrackKey> keys)
            {
                keys.Clear();
                foreach (KeyValuePair<TrackKey, (int Time, T Sample)> one in _all)
                    if (left.TryGetValue(one.Key.Id, out int time) && one.Value.Time < time)
                        keys.Add(one.Key);
                foreach (TrackKey key in keys)
                    _all.Remove(key);
            }

            internal void WriteTo(List<T> list)
            {
                foreach ((int, T Sample) one in _all.Values)
                    list.Add(one.Sample);
            }
        }

        private readonly HashSet<int> _first = new HashSet<int>();
        private readonly Dictionary<int, EntitySample> _entities = new Dictionary<int, EntitySample>();
        private readonly LastOf<PoseSample> _poses = new LastOf<PoseSample>();
        private readonly LastOf<AnimSample> _anims = new LastOf<AnimSample>();
        private readonly LastOf<NumberSample> _numbers = new LastOf<NumberSample>();
        private readonly LastOf<StepSample> _steps = new LastOf<StepSample>();
        private readonly LastOf<NodeSample> _nodes = new LastOf<NodeSample>();
        private readonly LastOf<ShaderSample> _shaders = new LastOf<ShaderSample>();
        private readonly LastOf<LineSample> _lines = new LastOf<LineSample>();
        private readonly LastOf<CallSample> _calls = new LastOf<CallSample>();
        private readonly LastOf<CameraSample> _camera = new LastOf<CameraSample>();
        private readonly LastOf<ScreenSample> _screen = new LastOf<ScreenSample>();
        private readonly Dictionary<int, PlayerRecord> _players = new Dictionary<int, PlayerRecord>();
        private int _end;

        /// <summary>Who left in the segment being folded in, and up to when their values no longer count.</summary>
        private readonly Dictionary<int, int> _left = new Dictionary<int, int>();
        private readonly List<TrackKey> _keys = new List<TrackKey>();

        /// <summary>Starts a hole from its first state.</summary>
        internal void Begin(SegmentData first)
        {
            _first.Clear();
            foreach (EntitySample s in first.Entities)
                _first.Add(s.Id);
            _entities.Clear();
            _poses.Clear();
            _anims.Clear();
            _numbers.Clear();
            _steps.Clear();
            _nodes.Clear();
            _shaders.Clear();
            _lines.Clear();
            _calls.Clear();
            _camera.Clear();
            _screen.Clear();
            _players.Clear();
            _end = 0;
        }

        /// <summary>Takes in a segment, after the one before it.</summary>
        internal void Fold(SegmentData data)
        {
            foreach (PoseSample s in data.Poses)
                if (SegmentCodec.CanSave(s.P, s.R))
                    _poses.Set(new TrackKey(s.Id), s.Time, s);
            foreach (AnimSample s in data.Anims)
                _anims.Set(new TrackKey(s.Id, s.Node, s.Layer), s.Time, s);
            foreach (NumberSample s in data.Numbers)
                _numbers.Set(new TrackKey(s.Id, 0, s.Slot), s.Time, s);
            foreach (StepSample s in data.Steps)
                _steps.Set(new TrackKey(s.Id, s.Node, (byte)s.Kind), s.Time, s);
            foreach (NodeSample s in data.Nodes)
                if (SegmentCodec.CanSave(s.P, s.R))
                    _nodes.Set(new TrackKey(s.Id, s.Node), s.Time, s);
            foreach (ShaderSample s in data.Shaders)
                _shaders.Set(new TrackKey(s.Id, s.Node, s.Property), s.Time, s);
            foreach (LineSample s in data.Lines)
                if (SegmentCodec.CanSave(s.P))
                    _lines.Set(new TrackKey(s.Id, s.Node, s.Point), s.Time, s);
            foreach (CallSample s in data.Calls)
                _calls.Set(new TrackKey(s.Id, 0, s.Call), s.Time, s);
            foreach (CameraSample s in data.Camera)
                if (SegmentCodec.CanSave(s.P, s.R))
                    _camera.Set(default, s.Time, s);
            foreach (ScreenSample s in data.Screen)
                _screen.Set(new TrackKey(0, 0, s.Slot), s.Time, s);
            foreach (PlayerRecord player in data.Players)
                _players[player.Id] = player;
            FoldEntities(data.Entities);
            _end = data.End;
        }

        private void FoldEntities(List<EntitySample> entities)
        {
            _left.Clear();
            foreach (EntitySample s in entities)
            {
                if (s.Here)
                {
                    _entities[s.Id] = s;
                    // Back again: only what was saved before is out of date.
                    if (_left.ContainsKey(s.Id))
                        _left[s.Id] = s.Time;
                    continue;
                }
                _left[s.Id] = int.MaxValue;
                if (_first.Contains(s.Id))
                    _entities[s.Id] = s;
                else
                    _entities.Remove(s.Id);
            }
            if (_left.Count == 0)
                return;
            _poses.Forget(_left, _keys);
            _anims.Forget(_left, _keys);
            _numbers.Forget(_left, _keys);
            _steps.Forget(_left, _keys);
            _nodes.Forget(_left, _keys);
            _shaders.Forget(_left, _keys);
            _lines.Forget(_left, _keys);
            _calls.Forget(_left, _keys);
        }

        /// <summary>
        /// Fills <paramref name="to"/>, emptied first, with how things stand after the segments so far: the opening of
        /// the next one.
        /// </summary>
        internal void WriteOpening(SegmentData to)
        {
            to.Clear();
            to.End = _end;
            foreach (EntitySample s in _entities.Values)
                to.Entities.Add(s);
            _poses.WriteTo(to.Poses);
            _anims.WriteTo(to.Anims);
            _numbers.WriteTo(to.Numbers);
            _steps.WriteTo(to.Steps);
            _nodes.WriteTo(to.Nodes);
            _shaders.WriteTo(to.Shaders);
            _lines.WriteTo(to.Lines);
            _calls.WriteTo(to.Calls);
            _camera.WriteTo(to.Camera);
            _screen.WriteTo(to.Screen);
            foreach (PlayerRecord player in _players.Values)
                to.Players.Add(player);
        }
    }
}
