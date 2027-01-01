using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What became of a hole's sounds, for the check report.</summary>
    internal sealed class SoundCounts
    {
        /// <summary>Those that were heard, that had no copy yet when they began, or in reverse when their end did, that never had a voice as others were louder, and that were in nobody's hearing. Each counts once.</summary>
        internal int Played, Late, Crowded, Faint;

        internal void Count(PlannedSound sound, Became now)
        {
            if (now <= sound.Outcome.Became)
                return;
            Of(sound.Outcome.Became)--;
            Of(now)++;
            sound.Outcome.Became = now;
        }

        private int _nothing;

        private ref int Of(Became what)
        {
            switch (what)
            {
                case Became.Played:
                    return ref Played;
                case Became.Crowded:
                    return ref Crowded;
                case Became.Faint:
                    return ref Faint;
                default:
                    return ref _nothing;
            }
        }
        /// <summary>The most that had something to play at once, and that did.</summary>
        internal int MostGoing, MostVoices;
    }

    /// <summary>
    /// Makes a replay's sound, 10 ms at a time: takes the copies of what can be heard now, puts each where it is around the
    /// camera and adds them up. It asks the hole itself where everything is, which any thread can do. One thread makes the
    /// sound; another says what hole it is and where the camera stands.
    /// </summary>
    internal sealed class SoundMixer
    {
        internal const int Hop = Stretcher.Hop;
        /// <summary>As many as the game's own engine plays at once.</summary>
        internal const int MostVoices = 32;
        /// <summary>How loud all of it is: what the game's own sliders begin with.</summary>
        internal const float Overall = .5f;
        private const int Longest = SoundPlan.Longest;
        /// <summary>No match has so many at once, nor so many in <see cref="Longest"/>, which all wait in reverse. A file made by hand can.</summary>
        private const int MostAtOnce = 1000, MostWaiting = 4000;
        /// <summary>One that is heard already counts this much more, or two that are about as loud would take turns.</summary>
        private const float Lead = 1.5f;
        /// <summary>-100 dB. Below it nothing is heard.</summary>
        private const float Quiet = 1e-5f;

        private sealed class Going
        {
            internal PlannedSound Sound;
            internal SoundClip Clip;
            /// <summary>Null while it isn't heard.</summary>
            internal Stretcher Voice;
            internal Gains Gains, Before;
            internal float Loudness;
            internal bool IsChosen, WasGoing, WasHeard, WasCrowded, WasMissing;
        }

        internal readonly SoundClock Clock = new SoundClock();

        private readonly ClipShelf _shelf;
        private readonly object _lock = new object();
        // What the other thread has said.
        private HoleTimeline _nextHole;
        private SoundPlan _nextPlan;
        private SoundCounts _nextCounts;
        private bool _isOther;
        private Vector3 _ear;
        private Quaternion _turn = Quaternion.identity;
        private bool _isOwn = true;
        private PanLaw _law = PanLaw.Usual();

        // Only for the thread that makes the sound.
        private HoleTimeline _hole;
        private SoundPlan _plan;
        private SoundCounts _counts = new SoundCounts();
        private int _next;
        private readonly List<Going> _going = new List<Going>();
        private readonly Stack<Going> _spares = new Stack<Going>();
        private readonly Stack<Stretcher> _voices = new Stack<Stretcher>();
        private readonly Limiter _limiter = new Limiter();
        private readonly float[] _left = new float[Hop], _right = new float[Hop], _oneLeft = new float[Hop], _oneRight = new float[Hop];

        internal SoundMixer(ClipShelf shelf)
        {
            _shelf = shelf;
            for (int i = 0; i < MostVoices; i++)
                _voices.Push(new Stretcher());
        }

        /// <summary>The way the engine places sounds, once it is known.</summary>
        internal PanLaw Law { set => Volatile.Write(ref _law, value); }

        /// <summary>Another hole, or null for none.</summary>
        internal void Play(HoleTimeline hole, SoundPlan plan, SoundCounts counts)
        {
            lock (_lock)
                (_nextHole, _nextPlan, _nextCounts, _isOther) = (hole, plan, counts ?? new SoundCounts(), true);
        }

        /// <summary>Where the camera is, and whether it is the view of the player who recorded the replay.</summary>
        internal void Ear(Vector3 at, Quaternion turn, bool isOwn)
        {
            lock (_lock)
                (_ear, _turn, _isOwn) = (at, turn, isOwn);
        }

        /// <summary>Whether what was made for a moment isn't right any more.</summary>
        internal bool IsOff(long heardAt)
        {
            lock (_lock)
                if (_isOther)
                    return true;
            return _plan != null && Clock.IsOff(heardAt);
        }

        /// <summary>The next 10 ms, left and right in turn.</summary>
        /// <param name="heardAt">When they are played, by the Stopwatch.</param>
        /// <param name="isAnew">They take the place of some that were made already, whose end the caller fades out. Else what goes on here does.</param>
        internal void Render(float[] into, long heardAt, bool isAnew)
        {
            Vector3 ear;
            Quaternion back;
            HoleTimeline hole;
            SoundPlan plan;
            SoundCounts counts;
            bool isOwn, isOther;
            lock (_lock)
            {
                (ear, back, isOwn) = (_ear, Rotation.Conjugate(_turn), _isOwn);
                (hole, plan, counts, isOther) = (_nextHole, _nextPlan, _nextCounts, _isOther);
                (_nextHole, _nextPlan, _nextCounts, _isOther) = (null, null, null, false);
            }
            Array.Clear(_left, 0, Hop);
            Array.Clear(_right, 0, Hop);
            if (isOther || isAnew)
                Clock.Stop();
            bool runs = Clock.Next(heardAt, out double time, out bool isNew);
            if (!runs || isNew)
                Drop(!isAnew);
            if (isOther)
                (_hole, _plan, _counts) = (hole, plan, counts);
            if (runs && _plan != null)
            {
                if (isNew)
                    Find(time);
                Mix(time, ear, back, isOwn);
            }
            for (int i = 0; i < Hop; i++)
            {
                into[2 * i] = Overall * _left[i];
                into[2 * i + 1] = Overall * _right[i];
            }
            _limiter.Go(into);
        }

        /// <summary>Nothing goes on from here.</summary>
        /// <param name="fades">What is heard fades out in these 10 ms.</param>
        private void Drop(bool fades)
        {
            foreach (Going one in _going)
                LetGo(one, fades);
            _going.Clear();
        }

        private bool IsBackward => Clock.Rate < 0;

        /// <summary>What can be heard at a time or from then on, wherever the clock was before. In reverse that is all that has begun by then.</summary>
        private void Find(double time)
        {
            _next = IsBackward ? _plan.FirstFrom(time) - 1 : _plan.FirstFrom(time - Longest);
            // Those that go on for longer can have begun any time before.
            foreach (PlannedSound sound in _plan.Long)
            {
                if (sound.From >= (IsBackward ? time : time - Longest))
                    break;
                if ((IsBackward || sound.Latest > time) && _going.Count < (IsBackward ? MostWaiting : MostAtOnce))
                    Go(sound);
            }
        }

        private void Mix(double time, Vector3 ear, Quaternion back, bool isOwn)
        {
            if (IsBackward)
                TakeBackward(time);
            else
                Take(time);
            // In reverse a sound is over once its beginning is, with the last slice.
            double behind = SoundClock.Step * Clock.Rate;
            int now = (int)Math.Min(Math.Max(time, 0), _plan.Length), heard = 0;
            PanLaw law = Volatile.Read(ref _law);
            for (int i = _going.Count - 1; i >= 0; i--)
            {
                Going one = _going[i];
                if (one.Clip == null)
                {
                    one.Clip = _shelf.Find(one.Sound.Copy);
                    if (one.Clip != null)
                    {
                        // In reverse this is the first that is known of when it should have begun.
                        if (IsBackward && one.WasMissing && time < one.Sound.End(one.Clip) + behind)
                            CountLate(one.Sound);
                    }
                    else if (!_shelf.IsDone(one.Sound.Copy))
                    {
                        one.WasMissing = true;
                        if (IsBackward ? time < one.Sound.From : time < one.Sound.From + Ticks.PerSecond)
                            CountLate(one.Sound);
                    }
                }
                float left = one.Clip == null ? 1 : one.Sound.Left(time, one.Clip, _plan.Length);
                // Before its time it only waits.
                bool isOut = left <= 0 && time > one.Sound.From || time >= (one.Clip == null ? one.Sound.Latest : one.Sound.End(one.Clip));
                if (IsBackward ? time < one.Sound.From + behind : isOut)
                {
                    Forget(i);
                    continue;
                }
                one.Loudness = 0;
                one.IsChosen = false;
                // In reverse it comes later.
                if (isOut)
                    continue;
                one.WasGoing |= one.Clip != null;
                if (one.Clip == null || one.Sound.OnlyOwn && !isOwn)
                    continue;
                one.Gains = GainsOf(one.Sound, now, ear, back, law) * (left * one.Sound.Volume(now));
                one.Loudness = one.Gains.Strength * one.Clip.Loudness * (one.Voice != null ? Lead : 1);
                if (one.Loudness > Quiet)
                    heard++;
                else
                    one.Loudness = 0;
            }
            _counts.MostGoing = Math.Max(_counts.MostGoing, heard);
            Choose(heard);
            // First those that end, as the others need their voices.
            foreach (Going one in _going)
                if (one.Voice != null && !one.IsChosen)
                    Silence(one, true);
            int voices = 0;
            foreach (Going one in _going)
                if (one.IsChosen)
                {
                    Add(one, time);
                    voices++;
                }
            _counts.MostVoices = Math.Max(_counts.MostVoices, voices);
        }

        /// <summary>What begins now. The lead of a clip is heard before it does, and at a high speed more of the hole goes by in a slice.</summary>
        private void Take(double time)
        {
            List<PlannedSound> all = _plan.All;
            double soon = time + 3 * SoundClock.Step * Math.Max(1, Clock.Rate);
            for (; _next < all.Count && all[_next].From < soon; _next++)
            {
                if (_going.Count == MostAtOnce)
                {
                    _counts.Count(all[_next], Became.Crowded);
                    continue;
                }
                Go(all[_next]);
            }
        }

        /// <summary>
        /// The same in reverse, where a sound begins with its end. When that is isn't known before there is a copy, so all of
        /// them wait here that can be so long.
        /// </summary>
        private void TakeBackward(double time)
        {
            List<PlannedSound> all = _plan.All;
            for (; _next >= 0 && all[_next].From > time - Longest; _next--)
                // These are here already.
                if (all[_next].Latest - all[_next].From > Longest)
                    continue;
                else if (_going.Count < MostWaiting)
                    Go(all[_next]);
                // The others wait until there is room.
                else if (all[_next].From <= time)
                    return;
                else
                    _counts.Count(all[_next], Became.Crowded);
        }

        private void CountLate(PlannedSound sound)
        {
            if (!sound.Outcome.WasLate)
                _counts.Late++;
            sound.Outcome.WasLate = true;
        }

        private void Go(PlannedSound sound)
        {
            Going one = _spares.Count > 0 ? _spares.Pop() : new Going();
            one.Sound = sound;
            _going.Add(one);
        }

        private void Choose(int heard)
        {
            for (int n = 0; n < Math.Min(heard, MostVoices); n++)
            {
                Going best = null;
                foreach (Going one in _going)
                    if (!one.IsChosen && one.Loudness > 0 && (best == null || one.Loudness > best.Loudness))
                        best = one;
                if (best == null)
                    return;
                best.IsChosen = true;
            }
            if (heard > MostVoices)
                foreach (Going one in _going)
                    one.WasCrowded |= one.Loudness > 0 && !one.IsChosen;
        }

        private void Add(Going one, double time)
        {
            if (one.Voice == null)
            {
                one.Voice = _voices.Pop();
                // Only what ends by itself has hits that the whole sound is about.
                one.Voice.Begin(one.Clip, !one.Sound.GoesOn);
                one.Before = one.Gains;
                _counts.Count(one.Sound, Became.Played);
                one.WasHeard = true;
            }
            Array.Clear(_oneLeft, 0, Hop);
            Array.Clear(_oneRight, 0, Hop);
            // The slice begins now, and its middle is what the voice is told.
            double middle = (time - one.Sound.From) / Ticks.PerSecond * SoundClip.Rate + SoundClip.Lead + Hop * Clock.Rate;
            one.Voice.Add(_oneLeft, _oneRight, middle, IsBackward ? -1 : 1, Math.Abs(Clock.Rate));
            Pour(one.Before, one.Gains);
            one.Before = one.Gains;
        }

        /// <summary>Adds one voice to all, on its way from one place to the next.</summary>
        private void Pour(in Gains from, in Gains to)
        {
            const float Part = 1f / Hop;
            float ll = from.LL, lr = from.LR, rl = from.RL, rr = from.RR;
            float dll = (to.LL - ll) * Part, dlr = (to.LR - lr) * Part, drl = (to.RL - rl) * Part, drr = (to.RR - rr) * Part;
            float[] left = _left, right = _right, oneLeft = _oneLeft, oneRight = _oneRight;
            for (int i = 0; i < left.Length; i++)
            {
                float l = oneLeft[i], r = oneRight[i];
                left[i] += ll * l + rl * r;
                right[i] += lr * l + rr * r;
                ll += dll;
                lr += dlr;
                rl += drl;
                rr += drr;
            }
        }

        /// <summary>Gives its voice back.</summary>
        private void Silence(Going one, bool fades)
        {
            Array.Clear(_oneLeft, 0, Hop);
            Array.Clear(_oneRight, 0, Hop);
            one.Voice.End(_oneLeft, _oneRight);
            if (fades)
                Pour(one.Before, one.Before);
            _voices.Push(one.Voice);
            one.Voice = null;
        }

        private void Forget(int at)
        {
            Going one = _going[at];
            int last = _going.Count - 1;
            _going[at] = _going[last];
            _going.RemoveAt(last);
            LetGo(one, true);
        }

        private void LetGo(Going one, bool fades)
        {
            if (one.Voice != null)
                Silence(one, fades);
            if (!one.WasHeard && one.WasGoing && one.Clip != null)
                _counts.Count(one.Sound, one.WasCrowded ? Became.Crowded : Became.Faint);
            one.Sound = null;
            one.Clip = null;
            one.WasGoing = one.WasHeard = one.WasCrowded = one.WasMissing = false;
            _spares.Push(one);
        }

        /// <summary>How a sound reaches the camera from where it is now. Nothing when that can't be told.</summary>
        private Gains GainsOf(PlannedSound sound, int time, Vector3 ear, Quaternion back, PanLaw law)
        {
            SoundAbout about = sound.Copy.About;
            if (!about.HasPlace || SoundRules.IsPlacedByGame(about.Name))
                return Gains.AsItIs;
            SoundPlaceTrack track = sound.Of.Place;
            if (track == null || track.Count == 0)
                return default;
            Vector3 place = track.At(time, out int on);
            if (on != SoundPlaceSample.OnCamera)
            {
                if (on != 0)
                {
                    EntityTrack thing = _hole.Entity(on);
                    if (thing == null || !_hole.PlaceOf(thing, _hole.CarrierTime(on, time), out Vector3 p, out Quaternion r))
                        return default;
                    place = p + r * place;
                }
                place = back * (place - ear);
            }
            return law.At(place, about.Nearest) * PanLaw.Fall(about.Curve, about.Nearest, about.Farthest, place.magnitude);
        }
    }
}
