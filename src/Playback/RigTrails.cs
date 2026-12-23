using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The trails that parts of one model draw behind them: only while the replay runs forward, as they can't be drawn
    /// backward. They age by the game's clock, so at any other speed they are given back what is too much.
    /// </summary>
    internal sealed class RigTrails
    {
        /// <summary>How long a plain one lasts while the replay stands still, in seconds.</summary>
        private const float Endless = 1e6f;

        private struct Trail
        {
            /// <summary>Which part it is on.</summary>
            internal int At;
            /// <summary>One of the two is null.</summary>
            internal Component Ara;
            internal TrailRenderer Plain;
            /// <summary>How long a plain one lasts.</summary>
            internal float Lasts;
            /// <summary>Whether it emits. Null when that was never recorded: it doesn't.</summary>
            internal StepTrack Emits;
            internal bool IsOn;
        }

        private readonly Trail[] _trails;
        private readonly EffectPlayer _player;

        private RigTrails(Trail[] trails, EffectPlayer player)
        {
            _trails = trails;
            _player = player;
        }

        /// <summary>Null for a model without any.</summary>
        internal static RigTrails Of(RigShape shape, EffectPlayer player)
        {
            var trails = new List<Trail>();
            for (int i = 0; i < shape.Parts.Length; i++)
            {
                ref RigPart part = ref shape.Parts[i];
                // Tyres have both, and the plain one is never used.
                if (!(part.Trail is null))
                    trails.Add(new Trail { At = i, Ara = part.Trail });
                else if (!(part.PlainTrail is null))
                    trails.Add(new Trail { At = i, Plain = part.PlainTrail, Lasts = part.PlainTrail.time });
            }
            return trails.Count == 0 ? null : new RigTrails(trails.ToArray(), player);
        }

        /// <summary>Follows another thing from now on.</summary>
        internal void Follow(RigTracks thing)
        {
            Leave();
            int next = 0;
            for (int i = 0; i < _trails.Length; i++)
            {
                while (next < thing.Parts.Length && thing.Parts[next].At < _trails[i].At)
                    next++;
                _trails[i].Emits = next < thing.Parts.Length && thing.Parts[next].At == _trails[i].At ? thing.Parts[next].Trail : null;
            }
        }

        /// <summary>Nothing of them is left.</summary>
        internal void Leave()
        {
            for (int i = 0; i < _trails.Length; i++)
                End(ref _trails[i]);
        }

        /// <summary>To be called in every frame, once the model is in its place.</summary>
        internal void Show(int time)
        {
            bool stands = _player.Time == _player.Before;
            for (int i = 0; i < _trails.Length; i++)
            {
                ref Trail trail = ref _trails[i];
                if (trail.Emits == null)
                    continue;
                if (_player.RunsOn)
                    Draw(ref trail, trail.Emits.At(time) != 0);
                else if (!stands)
                    End(ref trail);
                if (trail.IsOn)
                    KeepAge(trail, _player.RunsOn ? _player.Speed : 0);
            }
        }

        private static void Draw(ref Trail trail, bool emits)
        {
            // One that isn't on has nothing to draw until it emits.
            if (!emits && !trail.IsOn)
                return;
            trail.IsOn = true;
            if (!(trail.Ara is null))
            {
                AraTrails.Draw(trail.Ara, emits);
                return;
            }
            trail.Plain.enabled = true;
            trail.Plain.emitting = emits;
        }

        private static void End(ref Trail trail)
        {
            if (!trail.IsOn)
                return;
            trail.IsOn = false;
            if (!(trail.Ara is null))
            {
                AraTrails.End(trail.Ara);
                return;
            }
            trail.Plain.Clear();
            trail.Plain.emitting = false;
            trail.Plain.enabled = false;
        }

        /// <param name="speed">How fast it should age.</param>
        private static void KeepAge(in Trail trail, float speed)
        {
            if (trail.Plain is null)
            {
                if (speed != 1)
                    AraTrails.Lengthen(trail.Ara, Time.deltaTime * (1 - speed));
                return;
            }
            float lasts = speed > 0 ? trail.Lasts / speed : Endless;
            if (trail.Plain.time != lasts)
                trail.Plain.time = lasts;
        }
    }
}
