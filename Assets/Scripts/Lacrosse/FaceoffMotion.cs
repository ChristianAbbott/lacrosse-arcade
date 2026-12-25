using UnityEngine;

namespace Crosse
{
    /// <summary>Hands the Faceoff V1 poses to the body driver. AthleteFaceoff.cs decides the clip, the frame and how much of it
    /// shows, and submits that once a frame. Never moves the player, the stick or the ball. Both men draw right-handed: that is
    /// how the pair was staged.</summary>
    [DisallowMultipleComponent]
    public sealed class FaceoffMotion : MonoBehaviour
    {
        public struct Mix
        {
            public FaceoffV1.Move move, from; // from = the pose being left, frozen where it was
            public float frame, fromFrame;
            public float blend;               // 0 = still on the old pose, 1 = on the new one
            public float body, legs;          // how much of the pose shows from the hips up, and in the legs
            public float turn;                // degrees the pose is turned from the way he faces now
        }

        /// <summary>Where his head ended up last time a pose was drawn, in the world.</summary>
        public Vector3 Head { get; internal set; }

        internal FaceoffV1 clips;
        Mix current;
        int submitted = -1;

        /// <summary>Once a frame, before the visual LateUpdate.</summary>
        public void Submit(in Mix mix) { current = mix; submitted = Time.frameCount; }

        internal bool ReadThisFrame(out Mix mix)
        {
            mix = current;
            return clips != null && submitted == Time.frameCount && isActiveAndEnabled;
        }

        public int LastFrame(FaceoffV1.Move move) { return clips.Count(move) - 1; }

        /// <summary>The stick and both hands.</summary>
        public FieldStickV3.Sample StickPose(in Mix m)
        {
            var to = clips.Stick(m.move, m.frame, true);
            return m.blend >= 1f ? to : Blend(clips.Stick(m.from, m.fromFrame, true), to, m.blend);
        }

        /// <summary>One bone: offset (share of body height) and turn, from rest.</summary>
        internal void Body(in Mix m, int bone, float sourceSide, out Vector3 p, out Quaternion q)
        {
            clips.Body(m.move, m.frame, true, bone, sourceSide, out p, out q);
            if (m.blend >= 1f) return;
            clips.Body(m.from, m.fromFrame, true, bone, sourceSide, out var fp, out var fq);
            p = Vector3.Lerp(fp, p, m.blend);
            q = Quaternion.Slerp(fq, q, m.blend);
        }

        // both hands stay on one straight shaft
        static FieldStickV3.Sample Blend(in FieldStickV3.Sample a, FieldStickV3.Sample b, float t)
        {
            Vector3 shaft = Vector3.Slerp(a.shaft, b.shaft, t).normalized, guide = Vector3.Lerp(a.guide, b.guide, t);
            Vector3 face = Vector3.ProjectOnPlane(Vector3.Slerp(a.face, b.face, t), shaft).normalized;
            float top = Mathf.Lerp(Vector3.Dot(a.top - a.guide, a.shaft), Vector3.Dot(b.top - b.guide, b.shaft), t);
            float pocket = Mathf.Lerp(Vector3.Dot(a.pocket - a.guide, a.shaft), Vector3.Dot(b.pocket - b.guide, b.shaft), t);
            float back = Mathf.Lerp(Vector3.Dot(a.guide - a.pocket, a.face), Vector3.Dot(b.guide - b.pocket, b.face), t);
            b.topPalm = Vector3.ProjectOnPlane(Vector3.Slerp(a.topPalm, b.topPalm, t), shaft).normalized;
            b.guidePalm = Vector3.ProjectOnPlane(Vector3.Slerp(a.guidePalm, b.guidePalm, t), shaft).normalized;
            b.topElbow = Vector3.Lerp(a.topElbow, b.topElbow, t);
            b.guideElbow = Vector3.Lerp(a.guideElbow, b.guideElbow, t);
            b.topWrist = Vector3.Lerp(a.topWrist, b.topWrist, t);
            b.guideWrist = Vector3.Lerp(a.guideWrist, b.guideWrist, t);
            b.shaft = shaft; b.guide = guide; b.face = face;
            b.top = guide + shaft * top;
            b.pocket = guide + shaft * pocket - face * back;
            return b;
        }
    }
}
