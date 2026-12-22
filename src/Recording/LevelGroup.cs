using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ReplayViewer
{
    /// <summary>
    /// Things that a hole's scene brings with it. They are entered when the hole starts and stay until they are destroyed: a
    /// client has those that the host hasn't brought in yet, or has taken out again, but they are off.
    /// </summary>
    internal class LevelGroup : ThingGroup
    {
        private readonly LevelShapes _shapes;
        private readonly GuardedStep _prepare;
        private long _until;
        private bool _entered;

        internal LevelGroup(Recorder to, RigShare share, string feature, Func<Scene, List<(string Key, GameObject Thing)>> collect) : base(to, share, feature)
        {
            _shapes = new LevelShapes(collect);
            _prepare = GameAccess.Works(feature) ? new GuardedStep("getting ready for " + feature, () => _shapes.Prepare(_until)) : null;
        }

        internal override void NewHole()
        {
            base.NewHole();
            _entered = false;
        }

        /// <summary>Makes some of the shapes ahead. What isn't ready when the hole starts is made then.</summary>
        /// <param name="until">When to stop, by the <see cref="Stopwatch"/>.</param>
        internal void Prepare(long until)
        {
            _until = until;
            _prepare?.Run();
        }

        internal void LetGoOfScene() => _shapes.LetGo();

        protected override void Meet()
        {
            if (!_entered)
            {
                _entered = true;
                // A practice run makes do with a few: it is about the code.
                _shapes.Prepare(To.Practising ? Stopwatch.GetTimestamp() + Recorder.PrepareTime : long.MaxValue);
                for (int i = 0; i < _shapes.Shapes.Count; i++)
                    if (_shapes.Shapes[i] != null && _shapes.ThingOf(i) != null)
                        Enter(i);
            }
            for (int i = All.Count - 1; i >= 0; i--)
                if (IsGone(All[i]))
                    Leave(i);
        }

        protected virtual bool IsGone(SeenThing thing) => thing.Source == null;

        private void Enter(int i)
        {
            GameObject thing = _shapes.ThingOf(i);
            // Carts and armed mines move like those that are spawned later.
            Placed placed = thing.TryGetComponent(out BPredictedRigidbody _) ? Placed.EveryFrame : Placed.AtItsTurn;
            Enter(thing, EntityKind.Level, _shapes.KeyOf(i), _shapes.Shapes[i], placed);
        }
    }
}
