using System;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>First person at its edges: what hangs on the head.</summary>
    internal static partial class Tests
    {
        private static void EyeEdgeTests()
        {
            EffectsOfTheHead();
            EffectsOverAHead();
        }

        private static void EffectsOfTheHead()
        {
            string[] unknown = HeadEffects.OnHead.Concat(HeadEffects.OverHead).Where(key => !Enum.IsDefined(typeof(VfxType), key)).ToArray();
            Check(HeadEffects.OnHead.Length == 5 && HeadEffects.OverHead.Length == 3 && unknown.Length == 0, "the game has an effect by each of these names, but not " + string.Join(", ", unknown));
            Check(HeadEffects.OnHead.Concat(HeadEffects.OverHead).All(HeadEffects.Concerns) && !HeadEffects.Concerns("ElectromagnetShield") && !HeadEffects.Concerns("SmokeBombHiddenIdle") && !HeadEffects.Concerns(null), "which are all that go with a head");
            // On 1 until 3 s, then on 2. Another is on 1 but not on the head.
            HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Player(2, "Mossy").Here(1, EntityKind.Player).Here(2, EntityKind.Player).Here(8, EntityKind.Effect, key: "KnockedOut").Here(9, EntityKind.Effect, key: "KnockOutShield")
                .Pose(1, 0, Somewhere).Pose(2, 0, Somewhere + Vector3.right * .2f).Pose(8, 0, Vector3.up * .25f, carrier: 1).Pose(8, 3, Vector3.up * .25f, mark: Mark.Jump, carrier: 2).Pose(9, 0, Vector3.zero, carrier: 1).Make(10);
            bool Hides(int effect, int player, double time) => HeadEffects.Hides(hole, hole.Entity(effect), Ticks.From(time), player, Somewhere + Vector3.up * HeadNames.HeadHeight, 1);
            Check(Hides(8, 1, 1) && !Hides(8, 2, 1), "stars are in the way of the one whose they are, and of nobody else, however near");
            Check(!Hides(8, 1, 4) && Hides(8, 2, 4), "whoever has them at that time");
            Check(!Hides(9, 1, 1), "a shield is around all of a body, and stays");
        }

        private static void EffectsOverAHead()
        {
            Vector3 head = Somewhere + Vector3.up * HeadNames.HeadHeight;
            bool Hides(Vector3 at, float size = 1, int carrier = 0, string key = "FirstPlaceCrown")
            {
                HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Here(1, EntityKind.Player).Here(2, EntityKind.Spawned).Here(8, EntityKind.Effect, key: key).Pose(1, 0, Somewhere).Pose(2, 0, Vector3.zero).Pose(8, 0, at, carrier: carrier).Make(5);
                return HeadEffects.Hides(hole, hole.Entity(8), Ticks.From(1), 1, head, size);
            }
            Check(HeadEffects.OverHead.All(key => Hides(head + Vector3.up * .8f, key: key)), "a crown over the head is in its way, though nothing says whose it is");
            Check(!Hides(head + new Vector3(1, .8f, 0)), "that of somebody a metre beside stays");
            Check(Hides(head + new Vector3(.4f, .8f, 0)) && !Hides(head + new Vector3(.4f, .8f, .4f)), "within half a metre of where the head is");
            Check(!Hides(head + Vector3.up * 2) && Hides(head + Vector3.up * 1.6f) && !Hides(head + Vector3.down), "and not far over it or below");
            Check(Hides(head + new Vector3(1, 3, 0), 3) && !Hides(head + new Vector3(1, 3, 0)), "further around a giant");
            Check(!Hides(head + Vector3.up * .8f, carrier: 2), "one that hangs on something is nobody's crown");
            Check(!Hides(new Vector3(float.NaN, 0, 0)), "nor is one that is nowhere");
        }
    }
}
