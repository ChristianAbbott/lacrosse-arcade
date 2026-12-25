using UnityEngine;

namespace Crosse
{
    /// <summary>Hands the Ground Ball Scoop V4 poses to the body driver. AthleteScoop.cs decides the clip, the frame and how much
    /// of it shows, and submits that once a frame. Never moves the player, the stick or the ball.</summary>
    [DisallowMultipleComponent]
    public sealed class ScoopMotion : MonoBehaviour
    {
        public struct Mix
        {
            public GroundBallScoopV1.Move move, from; // from = the scoop being left, frozen where it was
            public float frame, fromFrame;
            public float blend;                       // 0 = still on the old pose, 1 = on the new one
            public float body, legs;                  // how much of the pose shows from the hips up, and in the legs
            public float turn;                        // degrees the pose is turned from the way he faces, to his right
            public bool right;                        // the hand he plays with: the whole pose is mirrored for a lefty
        }

        internal GroundBallScoopV1 clips;
        Mix current;
        int submitted = -1;

        /// <summary>Once a frame, before the visual LateUpdate.</summary>
        public void Submit(in Mix mix) { current = mix; submitted = Time.frameCount; }

        internal bool ReadThisFrame(out Mix mix)
        {
            mix = current;
            return clips != null && submitted == Time.frameCount && isActiveAndEnabled;
        }

        /// <summary>One bone: offset (share of body height) and turn, from rest.</summary>
        internal void Body(in Mix m, int bone, float sourceSide, out Vector3 p, out Quaternion q)
        {
            clips.Body(m.move, m.frame, m.right, bone, sourceSide, out p, out q);
            if (m.blend >= 1f) return;
            clips.Body(m.from, m.fromFrame, m.right, bone, sourceSide, out var fp, out var fq);
            p = Vector3.Lerp(fp, p, m.blend);
            q = Quaternion.Slerp(fq, q, m.blend);
        }
    }
}
