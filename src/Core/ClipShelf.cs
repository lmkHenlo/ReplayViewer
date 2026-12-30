using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// The copies that there are, and which one to make next. They stay from hole to hole while there is room, as every hole
    /// has steps and swings. For several threads.
    /// </summary>
    internal sealed class ClipShelf
    {
        /// <summary>In bytes.</summary>
        internal const long Most = 150_000_000;
        /// <summary>A sound that began a little earlier can still be heard.</summary>
        private const int Before = 2 * Ticks.PerSecond;

        private sealed class Place
        {
            /// <summary>Null for one that can't be copied.</summary>
            internal SoundClip Clip;
            internal long Used;
        }

        private readonly Dictionary<CopyKey, Place> _all = new Dictionary<CopyKey, Place>();
        private readonly long _most;
        /// <summary>What the hole needs that is shown now.</summary>
        private readonly HashSet<CopyKey> _needed = new HashSet<CopyKey>();
        private SoundPlan _plan;
        /// <summary>The next sound of the plan to look at, and the one it began with.</summary>
        private int _next, _first;
        /// <summary>How many places have each clip, as takes that turn out to be the same share one.</summary>
        private readonly Dictionary<SoundClip, int> _shared = new Dictionary<SoundClip, int>();
        private long _uses;
        private bool _full;

        internal ClipShelf(long most = Most) => _most = most;

        /// <summary>In bytes.</summary>
        internal long Size { get; private set; }

        /// <summary>How many clips there are.</summary>
        internal int Count { get { lock (_all) return _shared.Count; } }

        /// <summary>Copies that the hole needs and that there was no room for.</summary>
        internal bool IsFull { get { lock (_all) return _full; } }

        /// <summary>Another hole, or none. What it needs is asked for from the start on.</summary>
        internal void Want(SoundPlan plan)
        {
            lock (_all)
            {
                _plan = plan;
                _next = _first = 0;
                _full = false;
                _needed.Clear();
                if (plan != null)
                    foreach (PlannedSound sound in plan.All)
                        _needed.Add(sound.Copy);
            }
        }

        /// <summary>The replay went to another time, so what comes after it is needed first.</summary>
        internal void GoTo(int time)
        {
            lock (_all)
            {
                if (_plan == null)
                    return;
                int low = 0, high = _plan.All.Count;
                while (low < high)
                {
                    int middle = (low + high) / 2;
                    if (_plan.All[middle].From < time - Before)
                        low = middle + 1;
                    else
                        high = middle;
                }
                _next = _first = low;
            }
        }

        /// <summary>Null when it isn't there.</summary>
        internal SoundClip Find(CopyKey key)
        {
            lock (_all)
            {
                if (!_all.TryGetValue(key, out Place place))
                    return null;
                place.Used = ++_uses;
                return place.Clip;
            }
        }

        /// <summary>It is there, or can't be copied.</summary>
        internal bool IsDone(CopyKey key)
        {
            lock (_all)
                return _all.ContainsKey(key);
        }

        /// <summary>The copy to make now: of what comes next in the replay, and after its end of what comes before. Null when nothing is missing.</summary>
        internal CopyKey Next()
        {
            lock (_all)
            {
                if (_plan == null || _full)
                    return null;
                List<PlannedSound> all = _plan.All;
                for (; _next < _first + all.Count; _next++)
                {
                    CopyKey key = all[_next % all.Count].Copy;
                    if (!_all.ContainsKey(key))
                        return key;
                }
                return null;
            }
        }

        /// <summary>A copy is ready. What was used longest ago makes room for it, but nothing that this hole needs.</summary>
        internal void Put(CopyKey key, SoundClip clip)
        {
            lock (_all)
            {
                if (_all.ContainsKey(key))
                    return;
                _shared.TryGetValue(clip, out int others);
                long size = others > 0 ? 0 : clip.Bytes;
                while (Size + size > _most && LetGoOfOldest())
                {
                }
                if (Size + size > _most)
                {
                    // Making it again and again would help nobody. The replay goes on without the rest.
                    _full = true;
                    return;
                }
                // What made room can have been the last of the others.
                _shared.TryGetValue(clip, out others);
                _shared[clip] = others + 1;
                _all.Add(key, new Place { Clip = clip, Used = ++_uses });
                Size += others > 0 ? 0 : clip.Bytes;
            }
        }

        /// <summary>It can't be copied, and nobody has to try again.</summary>
        internal void Fail(CopyKey key)
        {
            lock (_all)
                if (!_all.ContainsKey(key))
                    _all.Add(key, new Place());
        }

        private bool LetGoOfOldest()
        {
            CopyKey oldest = null;
            long used = long.MaxValue;
            foreach (KeyValuePair<CopyKey, Place> one in _all)
                if (one.Value.Clip != null && one.Value.Used < used && !_needed.Contains(one.Key))
                    (oldest, used) = (one.Key, one.Value.Used);
            if (oldest == null)
                return false;
            SoundClip clip = _all[oldest].Clip;
            _all.Remove(oldest);
            if (--_shared[clip] == 0)
            {
                _shared.Remove(clip);
                Size -= clip.Bytes;
            }
            return true;
        }
    }
}
