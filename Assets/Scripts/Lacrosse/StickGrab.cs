using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Picking a stick up off the grass with one hand: the timing, and the way the stick travels from where it lies to where he
    /// carries it. AthleteGrab.cs plays it, BasePlayerFieldPreview puts the hands on it. Poses are in level facing space:
    /// metres from his feet, +Z the way he faces.
    /// </summary>
    internal static class StickGrab
    {
        // ---- tuning (see TUNING.md)
        internal const float DownSecs = .36f, DownMost = .46f; // from starting to bend until his hand is on it: on the run, from standing
        internal const float UpSecs = .55f;             // from there until he carries it
        internal const float Grip = .6f;                // m from the pocket down the shaft to the hand that takes it
        internal const float HandAhead = .5f, HandSide = .2f; // m from his feet to that hand on the grass: ahead, to his stick side
        internal const float Hover = .1f;               // m his hand comes in above the shaft
        internal const float OtherHandFrom = .5f;       // share of the way up at which the other hand starts for the stick
        const float Trail = .035f;                      // s: on the run the stick trails him by this much as it leaves the grass
        const float Butt = .47f;                        // m from that grip to the bottom end
        const float Clear = .05f;                       // m the bottom end stays off the grass
        static readonly Vector3 Past = new Vector3(.5f, .78f, .45f); // on the way up the hand swings out here, so the shaft clears his leg
        static readonly Vector3 Swing = new Vector3(.45f, .1f, .9f); // and a head that lay behind him comes round this way

        /// <summary>The stick on its way up.</summary>
        /// <param name="axis">The shaft, toward the head, in the stick's own space.</param>
        /// <param name="hand">1 = right-handed, -1 = left.</param>
        /// <param name="going">His speed over the grass, in the same level space.</param>
        /// <param name="k">0 = on the grass, 1 = carried.</param>
        internal static void Path(Vector3 fromGrip, Quaternion fromRot, Vector3 toGrip, Quaternion toRot, Vector3 axis, float hand, Vector3 going,
            float k, out Vector3 grip, out Quaternion rot)
        {
            k = Mathf.Clamp01(k);
            // the hand leads, the head swings up after it
            float move = Mathf.SmoothStep(0f, 1f, k), turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, 1f, k));
            Vector3 past = new Vector3(Past.x * hand, Past.y, Past.z);
            grip = Vector3.Lerp(Vector3.Lerp(fromGrip, past, move), Vector3.Lerp(past, toGrip, move), move);
            float t = k * UpSecs;
            grip -= going * (Trail * (1f - Mathf.Exp(-t / Trail)) * (1f - move));

            Vector3 a = fromRot * axis, b = toRot * axis;
            Vector3 mid = Vector3.Slerp(a, b, .5f), round = new Vector3(Swing.x * hand, Swing.y, Swing.z).normalized;
            mid = Vector3.Slerp(mid, round, Mathf.InverseLerp(.5f, -.2f, a.z));
            Vector3 d = Vector3.Slerp(Vector3.Slerp(a, mid, turn), Vector3.Slerp(mid, b, turn), turn).normalized;
            // the bottom end never digs into the grass
            float most = Mathf.Max(0f, grip.y - Clear) / Butt;
            if (k < 1f && d.y > most && most < 1f)
            {
                Vector3 flat = new Vector3(d.x, 0f, d.z);
                if (flat.sqrMagnitude > 1e-6f) d = flat.normalized * Mathf.Sqrt(1f - most * most) + Vector3.up * most;
            }
            rot = Quaternion.Slerp(fromRot, toRot, turn);
            rot = Quaternion.FromToRotation(rot * axis, d) * rot;
        }
    }
}
