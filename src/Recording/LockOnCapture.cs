using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>Records what you locked on to, by the marks the game shows on it: they say it for swings and all items alike.</summary>
    internal sealed class LockOnCapture
    {
        private struct Seen
        {
            internal int Id, Round;
            internal bool OnChest;
            /// <summary>The place on it that was saved.</summary>
            internal Vector3 At;
        }

        /// <summary>In metres. Less than this isn't seen.</summary>
        private const float Moved = .05f;

        private readonly Recorder _to;
        private readonly List<Seen> _all = new List<Seen>();
        private int _round;
        private bool _toldOfUnknown;

        internal LockOnCapture(Recorder to) => _to = to;

        internal void NewHole()
        {
            _all.Clear();
            _toldOfUnknown = false;
        }

        internal void Save()
        {
            if (!SingletonBehaviour<LockOnTargetUiManager>.HasInstance)
                return;
            _round++;
            Dictionary<LockOnTarget, LockOnTargetUi> marks = GameAccess.LockOnFields.Marks(SingletonBehaviour<LockOnTargetUiManager>.Instance);
            foreach (KeyValuePair<LockOnTarget, LockOnTargetUi> mark in marks)
                // It can be destroyed in the frame in which it goes.
                if (mark.Key != null)
                    Meet(mark.Key);
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                if (_all[i].Round == _round)
                    continue;
                Add(new CallSample { Id = _all[i].Id });
                _all.RemoveAt(i);
            }
        }

        /// <param name="mark">As a component only, like below: the methods here are looked at when the game starts, which ends it if one names a type that is gone.</param>
        private void Meet(Component mark)
        {
            var target = (LockOnTarget)mark;
            int id = _to.EntityOf(target.transform);
            if (id == 0)
            {
                if (!_toldOfUnknown && !_to.Practising)
                    _to.Note($"You locked on to something that isn't recorded, {NodePath.Plain(target.name)}, so a replay won't show it.");
                _toldOfUnknown = true;
                return;
            }
            int at = IndexOf(id);
            // On a player it goes along with the chest. In a cart it is where that has it.
            bool onChest = target.AsEntity.IsPlayer && !target.AsEntity.PlayerInfo.ActiveGolfCartSeat.IsValid();
            bool isNew = at < 0 || _all[at].OnChest != onChest;
            var seen = new Seen { Id = id, Round = _round, OnChest = onChest, At = isNew ? Vector3.zero : _all[at].At };
            // Who rides can change seats, or isn't in theirs yet, and the mark stays on the cart.
            bool canMove = !isNew && !onChest && target.AsEntity.IsPlayer && _to.SlowScreenTick;
            if (!onChest && (isNew || canMove))
            {
                Vector3 now = PlaceOn(target);
                isNew |= (now - seen.At).sqrMagnitude > Moved * Moved;
                if (isNew)
                    seen.At = now;
            }
            if (isNew)
                Add(new CallSample { Id = id, X = 1, Y = onChest ? 1 : 0, A = seen.At });
            if (at < 0)
                _all.Add(seen);
            else
                _all[at] = seen;
        }

        private int IndexOf(int id)
        {
            for (int i = 0; i < _all.Count; i++)
                if (_all[i].Id == id)
                    return i;
            return -1;
        }

        /// <summary>From the thing's own place, as it is turned.</summary>
        private static Vector3 PlaceOn(Component target)
        {
            new DrawnPlace(target.transform).Get(out Vector3 p, out Quaternion r);
            return Rotation.Conjugate(r) * (((LockOnTarget)target).GetLockOnPosition() - p);
        }

        private void Add(CallSample now)
        {
            now.Time = _to.Now;
            now.Call = RigTables.LockedOn;
            _to.Out.Calls.Add(now);
        }
    }
}
