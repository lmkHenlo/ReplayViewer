using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// The displays of players who didn't record the replay, as far as what is saved about everyone tells: their item slots,
    /// their swing meter and the crosshair of what they aim. Each is worked out once for the whole hole, in the same numbers
    /// that your own screen is saved in. So it is shown the same way, and depends on the time alone.
    /// </summary>
    internal sealed class RebuiltScreens
    {
        private const string SomeFailed = "Some of what other players had on their screen can't be shown in this hole.";

        private readonly HoleTimeline _hole;
        private readonly ChargeRules? _rules;
        private readonly Func<EntityTrack, ScreenTrack> _build;
        /// <summary>What charges on whom, by player.</summary>
        private readonly Dictionary<TrackKey, List<EntityTrack>> _charges;
        /// <summary>One for everyone, as a file can be made to say a lot about a lot of players.</summary>
        private readonly MemoryBudget _budget = new MemoryBudget();
        private readonly Dictionary<int, ScreenTrack> _done = new Dictionary<int, ScreenTrack>();

        private bool _told;

        /// <summary>The replay has what everyone had in their item slots. Older ones don't.</summary>
        internal readonly bool HasItems;

        /// <param name="rules">Null when this version of the game doesn't say. Then there are no meters, and nothing is charged.</param>
        /// <param name="build">Only for tests.</param>
        internal RebuiltScreens(HoleTimeline hole, ChargeRules? rules, Func<EntityTrack, ScreenTrack> build = null)
        {
            _build = build ?? Build;
            _hole = hole;
            _rules = rules;
            _charges = RebuiltCrosshair.Charges(hole);
            foreach (EntityTrack thing in hole.Entities)
                HasItems |= RebuiltSlots.Any(thing);
        }

        /// <summary>Everyone's at once, so that later none has to be waited for.</summary>
        internal void MakeAll()
        {
            foreach (EntityTrack thing in _hole.Entities)
                if (thing.Kind == EntityKind.Player)
                    Of(thing);
        }

        /// <summary>Empty for somebody whose display can't be worked out. That costs nobody else theirs.</summary>
        internal ScreenTrack Of(EntityTrack player)
        {
            if (_done.TryGetValue(player.Id, out ScreenTrack done))
                return done;
            try
            {
                done = _build(player);
            }
            catch (Exception e)
            {
                done = new ScreenTrack();
                TellOf(e);
            }
            _done.Add(player.Id, done);
            return done;
        }

        private void TellOf(Exception e)
        {
            if (!_told)
                Plugin.Log?.LogError($"Failed: working out another player's display ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            _told = true;
            Notices.SayOnce(SomeFailed, SomeFailed);
        }

        private ScreenTrack Build(EntityTrack player)
        {
            var made = new RebuiltScreen(_budget);
            RebuiltSlots.Add(made, player);
            RebuiltCrosshair.Add(made, player);
            if (_rules is ChargeRules rules)
            {
                RebuiltMeter.Add(made, player, rules);
                if (_charges.TryGetValue(new TrackKey(player.Id), out List<EntityTrack> charges))
                    RebuiltCrosshair.AddCharges(made, charges, rules);
            }
            return made.Track;
        }
    }

    /// <summary>One of them while it is worked out.</summary>
    internal sealed class RebuiltScreen
    {
        internal readonly ScreenTrack Track = new ScreenTrack();
        private readonly MemoryBudget _budget;
        /// <summary>For each slot, when it was last said to be as it was.</summary>
        private readonly int[] _still = new int[ScreenSlots.Count];

        internal RebuiltScreen(MemoryBudget budget) => _budget = budget;

        /// <summary>To be called in order of time for each slot. What is as it was takes no room.</summary>
        internal void Set(int slot, int time, float value)
        {
            NumberTrack before = Track.Slot(slot);
            int last = before == null ? -1 : before.Count - 1;
            if (last >= 0 && before.Values[last] == value)
            {
                _still[slot] = time;
                return;
            }
            // What goes smoothly to the new value begins to do so only now.
            if (last >= 0 && ScreenSlots.IsSmooth((byte)slot) && _still[slot] > before.Times[last])
                Add(slot, _still[slot], before.Values[last]);
            Add(slot, time, value);
        }

        private void Add(int slot, int time, float value) => Track.Add(new ScreenSample { Slot = (byte)slot, Time = time, Value = value }, _budget);
    }
}
