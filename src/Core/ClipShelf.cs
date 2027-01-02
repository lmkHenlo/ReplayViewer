using System;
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
        internal const long Most = 250_000_000;
        /// <summary>A sound that began a little earlier can still be heard.</summary>
        private const int Before = 2 * Ticks.PerSecond;
        /// <summary>
        /// In ticks: a copy for one sound alone is made when its time is at most this far away, and first of all when it's nearer
        /// than the second. Each can be as big as twenty others.
        /// </summary>
        private const int Far = 120 * Ticks.PerSecond, Near = 15 * Ticks.PerSecond;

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
        private readonly HashSet<CopyKey> _owned = new HashSet<CopyKey>();
        private SoundPlan _plan;
        /// <summary>The sound of the plan to look at first, how many have been looked at since, and whether it goes back from there.</summary>
        private int _first, _looked;
        private bool _backward;
        /// <summary>Where the replay is, and where it was when there was no room for a copy for one sound alone.</summary>
        private int _now, _noRoomAt;
        private bool _hadNoRoom;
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
        internal bool IsFull { get { lock (_all) return _full || _hadNoRoom; } }

        /// <summary>Another hole, or none. What it needs is asked for from the start on.</summary>
        internal void Want(SoundPlan plan)
        {
            lock (_all)
            {
                _plan = plan;
                _first = _looked = 0;
                _backward = false;
                _full = _hadNoRoom = false;
                _now = 0;
                _needed.Clear();
                _owned.Clear();
                if (plan != null)
                    foreach (PlannedSound sound in plan.All)
                        if (!IsForOne(sound.Copy))
                            _needed.Add(sound.Copy);
                        else
                            _owned.Add(sound.Copy);
            }
        }

        /// <summary>The replay went to another time or turned around, so what comes after it is needed first, or in reverse what came before.</summary>
        internal void GoTo(int time, bool backward)
        {
            lock (_all)
            {
                if (_plan == null)
                    return;
                _first = backward ? _plan.FirstFrom(time) - 1 : _plan.FirstFrom((double)time - Before);
                _backward = backward;
                _looked = 0;
                _now = time;
                // Somewhere else there can be room again.
                _hadNoRoom = false;
            }
        }

        /// <summary>Where the replay is by now, when it has only gone on.</summary>
        internal void At(int time)
        {
            lock (_all)
                _now = time;
        }

        private static bool IsForOne(CopyKey key) => key.Script?.Of != null;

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

        /// <summary>The copy to make now: of what comes next in the replay, and after that of the rest. Null when nothing is missing.</summary>
        internal CopyKey Next()
        {
            lock (_all)
            {
                if (_plan == null)
                    return null;
                List<PlannedSound> all = _plan.All;
                CopyKey own = NextOwn(Near);
                if (own != null)
                    return own;
                for (; !_full && _looked < all.Count; _looked++)
                {
                    CopyKey key = all[(_first + (_backward ? all.Count - _looked : _looked)) % all.Count].Copy;
                    if (!IsForOne(key) && !_all.ContainsKey(key))
                        return key;
                }
                return NextOwn(Far);
            }
        }

        /// <summary>The nearest one that is for one sound alone and isn't there, as far away as that.</summary>
        private CopyKey NextOwn(int far)
        {
            if (_plan.Own.Count == 0 || _hadNoRoom && Math.Abs((long)_now - _noRoomAt) < Near)
                return null;
            List<PlannedSound> own = _plan.Own;
            (double from, double to) = Window(far);
            for (int i = 0; i < own.Count; i++)
            {
                PlannedSound one = own[_backward ? own.Count - 1 - i : i];
                if (one.From <= to && one.Latest >= from && !_all.ContainsKey(one.Copy))
                    return one.Copy;
            }
            return null;
        }

        private (double From, double To) Window(int far) => _backward ? ((double)_now - far, (double)_now + Before) : ((double)_now - Before, (double)_now + far);

        /// <summary>A copy is ready. What was used longest ago makes room for it, but nothing that this hole needs.</summary>
        internal void Put(CopyKey key, SoundClip clip)
        {
            lock (_all)
            {
                if (_all.ContainsKey(key))
                    return;
                _shared.TryGetValue(clip, out int others);
                long size = others > 0 ? 0 : clip.Bytes;
                while (Size + size > _most && (LetGoOfOldest() || IsForOne(key) && LetGoOfLater(key)))
                {
                }
                if (Size + size > _most && IsForOne(key))
                {
                    // It was in the making when the replay went elsewhere. What is heard there still makes its own room.
                    if (Away(key) > Near && NextOwn(Near) != null)
                        return;
                    // There is room again once the replay has gone on.
                    (_hadNoRoom, _noRoomAt) = (true, _now);
                    return;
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

        /// <summary>A copy for one sound alone that is heard in that time.</summary>
        private bool IsSoon(CopyKey key, double from, double to) =>
            IsForOne(key) && _plan != null && _owned.Contains(key) && key.Script.TimeOf(key.Script.From) <= to && key.Script.TimeOf(key.Script.From + key.Script.Length) >= from;

        private bool LetGoOfOldest()
        {
            CopyKey oldest = null;
            long used = long.MaxValue;
            (double from, double to) = Window(Far);
            foreach (KeyValuePair<CopyKey, Place> one in _all)
                if (one.Value.Clip != null && one.Value.Used < used && !_needed.Contains(one.Key) && !IsSoon(one.Key, from, to))
                    (oldest, used) = (one.Key, one.Value.Used);
            return LetGo(oldest);
        }

        /// <summary>
        /// After a jump back all that is here can be for later, and what comes first has no room. So what comes last makes some. It
        /// is copied again when it is its turn.
        /// </summary>
        private bool LetGoOfLater(CopyKey key)
        {
            CopyKey last = null;
            double most = Math.Max(Away(key), Near);
            foreach (KeyValuePair<CopyKey, Place> one in _all)
                if (one.Value.Clip != null && _owned.Contains(one.Key) && Away(one.Key) is double away && away > most)
                    (last, most) = (one.Key, away);
            return LetGo(last);
        }

        /// <summary>In how many ticks a copy for one sound alone is heard. Below 0 when it is by now.</summary>
        private double Away(CopyKey key) => _backward ? _now - key.Script.TimeOf(key.Script.From + key.Script.Length) : key.Script.TimeOf(key.Script.From) - _now;

        private bool LetGo(CopyKey key)
        {
            if (key == null)
                return false;
            SoundClip clip = _all[key].Clip;
            _all.Remove(key);
            if (--_shared[clip] == 0)
            {
                _shared.Remove(clip);
                Size -= clip.Bytes;
            }
            return true;
        }
    }
}
