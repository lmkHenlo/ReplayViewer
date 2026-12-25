using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace ReplayViewer
{
    /// <summary>
    /// What all particles of a hole share: how the replay runs in this frame, and the time there is for those that have to be
    /// built anew.
    /// </summary>
    internal sealed class EffectPlayer
    {
        /// <summary>How long a frame builds after a jump, in milliseconds. What is left then comes in the next frames.</summary>
        private const double JumpTime = 50;
        /// <summary>How often a second everything is built anew while the replay goes back.</summary>
        private const int Rate = 60;
        /// <summary>How much dearer one that is hidden seems, so that none comes and goes all the time.</summary>
        private const float Reluctance = 1.25f;
        /// <summary>How much of the newest frame goes into how long a frame takes on average.</summary>
        private const float Newer = .05f;
        /// <summary>How many times as long as the clock's step a frame has to be to count as longer. The two may be rounded in different ways.</summary>
        private const float Longer = 1.01f;

        internal readonly HoleTimeline Hole;
        private readonly Gaps _gaps;
        /// <summary>Null when reports are off.</summary>
        internal readonly EffectReport Report;
        /// <summary>All that follow a thing now. While the replay goes back, the newest are first.</summary>
        private readonly List<RigParticles> _all = new List<RigParticles>();
        /// <summary>Those that this frame can't show without building them anew.</summary>
        private readonly List<RigParticles> _asked = new List<RigParticles>();
        private readonly List<int> _starts = new List<int>();
        private readonly List<float> _costs = new List<float>();
        private readonly FrameShare _share = new FrameShare(Rate);
        /// <summary>In seconds.</summary>
        private float _passed, _frame;

        internal EffectPlayer(HoleTimeline hole, Gaps gaps, EffectReport report)
        {
            Report = report;
            Hole = hole;
            _gaps = gaps;
        }

        /// <summary>The time this frame shows, and that of the frame before.</summary>
        internal int Time { get; private set; } = int.MinValue;
        internal int Before { get; private set; } = int.MinValue;
        /// <summary>The replay runs forward and has got here from the frame before by playing, so the engine can play along.</summary>
        internal bool RunsOn { get; private set; }
        /// <summary>The same in reverse: everything has its turn to be built anew, so many times a second.</summary>
        internal bool Turns { get; private set; }
        /// <summary>How fast the engine has to play in this frame to get as far as the clock.</summary>
        internal float Speed { get; private set; } = 1;

        /// <summary>To be called in every frame, before anything is moved and before the engine plays any particles.</summary>
        /// <param name="playing">The replay plays, and nobody holds its clock.</param>
        /// <param name="seconds">How far the clock has gone since the frame before, in seconds of real time.</param>
        internal void Begin(Transport clock, int time, bool playing, float seconds)
        {
            Before = Time;
            Time = time;
            // The clock's own time isn't in whole ticks.
            double step = seconds * (double)clock.Speed * Ticks.PerSecond + 2, moved = (double)Time - Before;
            RunsOn = playing && !clock.Reverse && moved >= 0 && moved <= step;
            Turns = playing && clock.Reverse && moved <= 0 && -moved <= step;
            _passed = seconds;
            _frame = _frame <= 0 ? seconds : _frame + (seconds - _frame) * Newer;
            _asked.Clear();
            // However long a frame takes, the clock goes on by a tenth of a second at most. The engine doesn't know of that.
            float took = UnityEngine.Time.deltaTime, speed = took > seconds * Longer ? clock.Speed * (seconds / took) : clock.Speed;
            if (speed == Speed)
                return;
            Speed = speed;
            for (int i = _all.Count - 1; i >= 0; i--)
                try
                {
                    _all[i].ChangeSpeed();
                }
                catch (Exception e)
                {
                    Fail(_all[i], e);
                }
        }

        /// <summary>To be called in every frame, once all is moved.</summary>
        internal void Step()
        {
            if (Turns)
                TakeTurns();
            else if (_asked.Count > 0)
                Build();
        }

        internal void Enter(RigParticles one) => _all.Add(one);

        internal void Leave(RigParticles one)
        {
            _all.Remove(one);
            _asked.Remove(one);
        }

        /// <summary>One can't show this frame without being built anew.</summary>
        internal void Ask(RigParticles one) => _asked.Add(one);

        /// <summary>
        /// The replay goes back. Everything is built anew so many times a second, some of it in each frame, and stands still in
        /// between. When that takes longer than the setting allows, the oldest have to do without.
        /// </summary>
        private void TakeTurns()
        {
            Sort(_all);
            float limit = Settings.EffectBudgetMs.Value, part = Math.Min(_frame * Rate, 1);
            _costs.Clear();
            // Those of which nothing shows are last.
            for (int i = 0; i < _all.Count && _starts[i] != int.MinValue; i++)
                _costs.Add(_all[i].Kind.Cost * part * (_all[i].IsHidden ? Reluctance : 1));
            int fit = AgePlan.Affordable(_costs, limit);
            for (int i = _costs.Count - 1; i >= fit; i--)
                Hide(_all[i]);
            Report?.Turned(_costs.Count - fit);
            (int first, int count) = _share.Next(fit, _passed);
            long from = Stopwatch.GetTimestamp();
            // What has just come into view doesn't wait: as others come and go, its turn could pass it by a few times.
            for (int i = 0; i < fit && i < _all.Count && WatchReport.Milliseconds(Stopwatch.GetTimestamp() - from) <= limit; i++)
            {
                RigParticles one = _all[i];
                if (!one.IsBlank || one.IsHidden)
                    continue;
                Build(one, true);
                // One that has failed is gone, and the others moved up.
                if (i < _all.Count && _all[i] != one)
                    i--;
            }
            for (int i = 0; i < count; i++)
            {
                // What it took before may be far from what it takes now.
                if (i > 0 && WatchReport.Milliseconds(Stopwatch.GetTimestamp() - from) > limit)
                    break;
                int at = (first + i) % fit;
                // One that has failed is gone, and the others moved up.
                if (at < _all.Count)
                    Build(_all[at], true);
            }
        }

        private void Hide(RigParticles one)
        {
            try
            {
                one.Hide();
            }
            catch (Exception e)
            {
                Fail(one, e);
            }
        }

        /// <summary>After a jump, or whenever something was going on already when it came.</summary>
        private void Build()
        {
            Sort(_asked);
            long from = Stopwatch.GetTimestamp();
            for (int i = 0; i < _asked.Count; i++)
                Build(_asked[i], i == 0 || WatchReport.Milliseconds(Stopwatch.GetTimestamp() - from) < JumpTime);
        }

        /// <param name="now">Else it has to wait, and shows nothing until then.</param>
        private void Build(RigParticles one, bool now)
        {
            try
            {
                if (now)
                {
                    long from = Stopwatch.GetTimestamp();
                    one.Build();
                    double took = WatchReport.Milliseconds(Stopwatch.GetTimestamp() - from);
                    one.Kind.Took((float)took);
                    Report?.Built(one.Kind.Key, took);
                    if (Report != null)
                        one.Compare();
                }
                else
                    one.Wait();
            }
            catch (Exception e)
            {
                Fail(one, e);
            }
        }

        /// <summary>What it is on is still shown, without its particles.</summary>
        private void Fail(RigParticles one, Exception e)
        {
            _all.Remove(one);
            one.GiveUp();
            _gaps.Failed(one.Kind.Key, e);
        }

        /// <summary>Puts the newest first. They are nearly in order each time.</summary>
        private void Sort(List<RigParticles> list)
        {
            _starts.Clear();
            foreach (RigParticles one in list)
                _starts.Add(one.Newest());
            for (int i = 1; i < list.Count; i++)
            {
                RigParticles one = list[i];
                int start = _starts[i], to = i;
                for (; to > 0 && _starts[to - 1] < start; to--)
                {
                    list[to] = list[to - 1];
                    _starts[to] = _starts[to - 1];
                }
                list[to] = one;
                _starts[to] = start;
            }
        }
    }
}
