using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ReplayViewer
{
    /// <summary>
    /// The things a hole's scene brings with it and their shapes, made little by little before the hole starts: a level has
    /// dozens, and its first frame has enough to do.
    /// </summary>
    internal sealed class LevelShapes
    {
        private readonly Func<Scene, List<(string Key, GameObject Thing)>> _collect;
        private IngameSceneBootstrap _scene;
        private List<(string Key, GameObject Thing)> _things;

        /// <summary>In the order of the things, as far as they are ready. Null for one that was destroyed before its turn.</summary>
        internal readonly List<RigShape> Shapes = new List<RigShape>();

        internal LevelShapes(Func<Scene, List<(string Key, GameObject Thing)>> collect) => _collect = collect;

        internal string KeyOf(int i) => _things[i].Key;

        internal GameObject ThingOf(int i) => _things[i].Thing;

        /// <summary>Makes at least one, and goes on until all are ready or it is this late, by the <see cref="Stopwatch"/>.</summary>
        internal void Prepare(long until)
        {
            IngameSceneBootstrap scene = IngameSceneBootstrap.Instance;
            if (!ReferenceEquals(scene, _scene) || _things == null)
            {
                LetGo();
                if (scene == null)
                    return;
                _scene = scene;
                _things = _collect(scene.gameObject.scene);
            }
            while (Shapes.Count < _things.Count)
            {
                GameObject thing = _things[Shapes.Count].Thing;
                Shapes.Add(thing == null ? null : RigShape.Of(thing.transform));
                if (Stopwatch.GetTimestamp() >= until)
                    return;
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
