using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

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
        private bool _found, _entered;

        internal LevelGroup(Recorder to, RigShare share, string feature, Func<Scene, List<(string Key, GameObject Thing)>> collect) : base(to, share, feature)
        {
            _shapes = new LevelShapes(collect);
            _prepare = GameAccess.Works(feature) ? new GuardedStep("getting ready for " + feature, Prepare) : null;
        }

        internal override void NewHole()
        {
            base.NewHole();
            _entered = false;
        }

        /// <summary>
        /// Finds the things or makes some of their shapes ahead. What isn't ready when the hole starts is made then. False
        /// when this frame has done enough: finding a level's things takes longer than a frame has for this.
        /// </summary>
        /// <param name="until">When to stop, by the <see cref="Stopwatch"/>.</param>
        internal bool Prepare(long until)
        {
            _until = until;
            _found = false;
            _prepare?.Run();
            return !_found && Stopwatch.GetTimestamp() < until;
        }

        private void Prepare()
        {
            _found = _shapes.Find();
            if (!_found)
                _shapes.Make(_until);
        }

        internal void LetGoOfScene() => _shapes.LetGo();

        protected override void Meet()
        {
            if (!_entered)
            {
                _entered = true;
                _shapes.Find();
                // A practice run makes do with a few: it is about the code.
                _shapes.Make(To.Practising ? Stopwatch.GetTimestamp() + Recorder.PrepareTime : long.MaxValue);
                for (int i = 0; i < _shapes.Shapes.Count; i++)
                    if (_shapes.ThingOf(i) != null)
                        TryEnter(_shapes.ThingOf(i), (uint)i);
            }
            for (int i = All.Count - 1; i >= 0; i--)
                if (IsGone(All[i]))
                    Leave(i);
        }

        protected virtual bool IsGone(SeenThing thing) => thing.Source == null;

        /// <param name="number">Where it is in the list of the level's things.</param>
        protected override void Enter(Object source, uint number, SeenPlayer player)
        {
            var thing = (GameObject)source;
            var i = (int)number;
            // Carts and armed mines move like those that are spawned later.
            Placed placed = thing.TryGetComponent(out BPredictedRigidbody _) ? Placed.EveryFrame : Placed.AtItsTurn;
            Add(source, EntityKind.Level, _shapes.KeyOf(i), _shapes.Shapes[i] ?? RigShape.Of(thing.transform), placed);
        }
    }
}
