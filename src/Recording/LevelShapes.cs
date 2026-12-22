using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// The things a hole's scene brings with it and their shapes, made little by little before the hole starts: a level has
    /// dozens, and its first frame has enough to do.
    /// </summary>
    internal sealed class LevelShapes
    {
        private readonly Func<Scene, List<(string Key, GameObject Thing)>> _collect;
        /// <summary>As an object only: if its type were gone from the game, nothing at all could be recorded.</summary>
        private Object _scene;
        private List<(string Key, GameObject Thing)> _things;

        /// <summary>
        /// In the order of the things, as far as they are ready. Null for one that was destroyed before its turn, or whose
        /// shape can't be made: that is told about when it is entered.
        /// </summary>
        internal readonly List<RigShape> Shapes = new List<RigShape>();

        internal LevelShapes(Func<Scene, List<(string Key, GameObject Thing)>> collect) => _collect = collect;

        internal string KeyOf(int i) => _things[i].Key;

        internal GameObject ThingOf(int i) => _things[i].Thing;

        /// <summary>Looks for the things of the scene that is there now. False when that was done before.</summary>
        internal bool Find()
        {
            IngameSceneBootstrap scene = IngameSceneBootstrap.Instance;
            if (_things != null && ReferenceEquals(scene, _scene))
                return false;
            LetGo();
            if (scene != null)
            {
                _scene = scene;
                _things = _collect(scene.gameObject.scene);
            }
            return true;
        }

        /// <summary>Makes at least one shape, and goes on until all are ready or it is this late, by the <see cref="Stopwatch"/>.</summary>
        internal void Make(long until)
        {
            while (Shapes.Count < (_things?.Count ?? 0))
            {
                Shapes.Add(ShapeOf(_things[Shapes.Count].Thing));
                if (Stopwatch.GetTimestamp() >= until)
                    return;
            }
        }

        private static RigShape ShapeOf(GameObject thing)
        {
            if (thing == null)
                return null;
            try
            {
                return RigShape.Of(thing.transform);
            }
            catch (Exception)
            {
                // It fails again when it is entered.
                return null;
            }
        }

        /// <summary>The scene is going, and nothing of it may be held on to.</summary>
        internal void LetGo()
        {
            _scene = null;
            _things = null;
            Shapes.Clear();
        }
    }
}
