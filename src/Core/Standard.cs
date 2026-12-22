using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// What a part of a thing is like while the recording doesn't say. The recorder saves only what isn't standard, and when
    /// it first isn't (<see cref="RigCapture"/>), so a value that was never saved, or not yet, is this one, whatever the
    /// model has. Materials, animations and the shader values of materials are always saved the first time a part is seen:
    /// before that, the first one counts, which is what their tracks give. Other shader values are part of nothing until they
    /// are first saved.
    /// </summary>
    internal static class Standard
    {
        /// <summary>A part is on and drawn. Its particles never played, and it draws no trail.</summary>
        internal static int Step(StepKind kind, StepTrack track, int time)
        {
            int i = track?.Find(time) ?? -1;
            return i >= 0 ? track.Values[i].Value : kind == StepKind.Shown || kind == StepKind.Drawn ? 1 : 0;
        }

        /// <summary>A part is where the one it is in is, not turned, at size 1.</summary>
        internal static void Place(NodeTrack track, int time, out NodePose pose)
        {
            if (track != null && track.Find(time) >= 0)
                track.At(time, out pose);
            else
                pose = new NodePose { R = Quaternion.identity, S = Vector3.one };
        }

        /// <summary>Null when they were never saved.</summary>
        internal static string Materials(StepTrack track, int time)
        {
            if (track == null || track.Count == 0)
                return null;
            int i = track.Find(time);
            return track.Values[i < 0 ? 0 : i].Text;
        }
    }
}
