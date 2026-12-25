using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The marks on what you locked on to.</summary>
    internal sealed class LockOnMarks : ScreenPart
    {
        /// <summary>About as high as a chest, for a player who has no double.</summary>
        private const float ChestHeight = 1.2f;

        private sealed class Mark
        {
            internal GameObject Object;
            internal Transform Container;
            internal PlayedMotion Motion;
        }

        private readonly ScreenKit _kit;
        private readonly LockOns _targets;
        private readonly LockOnTargetUi _model;
        private readonly Transform _within;
        /// <summary>As many as were needed at once so far. The first ones are in use.</summary>
        private readonly List<Mark> _marks = new List<Mark>();

        internal LockOnMarks(ScreenKit kit)
        {
            _kit = kit;
            _targets = new LockOns(kit.Hole);
            LockOnTargetUiManager original = ScreenCanvas.Find<LockOnTargetUiManager>();
            _model = ScreenCanvas.Part<LockOnTargetUi>(original, "targetUiPrefab");
            _within = original.transform;
            // Behind the loading screen, as every one after it is made while the replay plays.
            _marks.Add(Make());
        }

        private Mark Make()
        {
            LockOnTargetUi copy = _kit.Canvas.Copy(_model);
            var made = new Mark { Object = copy.gameObject, Container = ScreenCanvas.Part<Transform>(copy, "container") };
            _kit.Canvas.Show(made.Object, _within);
            made.Container.gameObject.SetActive(true);
            made.Motion = new PlayedMotion(made.Object);
            made.Object.SetActive(false);
            return made;
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            int used = 0;
            if (whose.Saved != null)
                foreach (LockOns.Target target in _targets.All)
                {
                    if (!target.At(time, _kit.Hole, out bool onChest, out Vector3 place, out float since))
                        continue;
                    if (onChest)
                    {
                        Transform chest = _kit.ChestOf(target.Thing.Id);
                        place = chest != null ? chest.position : place + Vector3.up * ChestHeight;
                    }
                    Vector3 at = ScreenKit.OnScreen(place);
                    // Behind the camera it would be mirrored.
                    if (at.z <= 0)
                        continue;
                    if (used == _marks.Count)
                        _marks.Add(Make());
                    Mark mark = _marks[used++];
                    mark.Object.SetActive(true);
                    mark.Motion.Show(since);
                    mark.Motion.Apply();
                    mark.Container.position = at;
                }
            for (int i = used; i < _marks.Count; i++)
                _marks[i].Object.SetActive(false);
        }

        internal override void LetGo()
        {
            foreach (Mark mark in _marks)
                if (mark.Object != null)
                    Object.Destroy(mark.Object);
            _marks.Clear();
        }
    }
}
