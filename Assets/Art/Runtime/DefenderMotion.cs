using UnityEngine;

namespace Crosse
{
    /// <summary>Lays the Defender V1 clips over each other for one player: footwork, then the raised stick, then a check.
    /// The game owns the clocks and the weights (DefensePoser) and submits one Mix a frame; the stick and the body are both read
    /// from it, so they are always on the same frame. Never moves the player, the stick or the ball.</summary>
    [DisallowMultipleComponent]
    public sealed class DefenderMotion : MonoBehaviour
    {
        /// <summary>What the defender is doing this frame. Every weight runs from 0 to 1.</summary>
        public struct Mix
        {
            public float body;            // how much of the defender shows at all
            public float guard;           // ... because he is in the defensive stance: his feet then go the way he moves
            public float feet;            // how much the clips' own feet apply; the stride moves them otherwise
            public float right, left;     // shuffle weights, the player's own right and left
            public float lead;            // the foot he is stepping out with: 1 right, -1 left
            public float step, idleTime;  // the shuffle cycle (0 to 1), and seconds for the loops
            public DefenderV1.Move turn;  // a drop step, or the close-out
            public float turnFrame, turnIn;
            public float up, deny;        // how far the stick is raised, and how much of the raised loop shows
            public DefenderV1.Move check;
            public float checkFrame, checkIn;
            public float hand;            // 1 right-handed, -1 left-handed, between while the stick changes sides
        }

        internal DefenderV1 clips;
        Mix current;
        int submitted = -1;

        public DefenderV1 Clips { get { return clips; } }

        /// <summary>Once a frame, before the visual LateUpdate.</summary>
        public void Submit(in Mix mix) { current = mix; submitted = Time.frameCount; }

        internal bool ReadThisFrame(out Mix mix)
        {
            mix = current;
            return clips != null && submitted == Time.frameCount && isActiveAndEnabled;
        }

        // the raise starts from guard, so it takes over from whatever the feet are doing in its first few frames
        static float Raised(in Mix m) => Mathf.SmoothStep(0f, 1f, m.up / .3f);
        float RaiseFrame(in Mix m) => m.up * (clips.Count(DefenderV1.Move.Raise) - 1);

        // ---------------------------------------------------------------- stick and arms

        /// <summary>The stick and hands for this mix, in right-handed terms.</summary>
        public FieldStickV3.Sample StickPose(in Mix m)
        {
            bool right = m.hand >= 0f;
            FieldStickV3.Sample At(DefenderV1.Move move, float frame)
            {
                var s = clips.Stick(move, frame, right);
                return right ? s : CarryShootV41.Mirror(s);
            }
            var p = At(DefenderV1.Move.Guard, m.idleTime * DefenderV1.Fps);
            float cycle = m.step * clips.Count(DefenderV1.Move.ShuffleRight);
            if (m.right > 0f) p = Blend(p, At(DefenderV1.Move.ShuffleRight, cycle), m.right);
            if (m.left > 0f) p = Blend(p, At(DefenderV1.Move.ShuffleLeft, cycle), m.left);
            if (m.turnIn > 0f) p = Blend(p, At(m.turn, m.turnFrame), m.turnIn);
            if (m.up > 0f)
            {
                var up = At(DefenderV1.Move.Raise, RaiseFrame(m));
                if (m.deny > 0f) up = Blend(up, At(DefenderV1.Move.Deny, m.idleTime * DefenderV1.Fps), m.deny);
                p = Blend(p, up, Raised(m));
            }
            if (m.checkIn > 0f) p = Blend(p, At(m.check, m.checkFrame), m.checkIn);
            return p;
        }

        /// <summary>Between two holds on the stick, both hands staying on one straight shaft.</summary>
        static FieldStickV3.Sample Blend(in FieldStickV3.Sample a, in FieldStickV3.Sample b, float t)
        {
            if (t >= 1f) return b;
            Vector3 shaft = Vector3.Slerp(a.shaft, b.shaft, t).normalized, guide = Vector3.Lerp(a.guide, b.guide, t);
            Vector3 face = Vector3.ProjectOnPlane(Vector3.Slerp(a.face, b.face, t), shaft).normalized;
            float top = Mathf.Lerp(Vector3.Dot(a.top - a.guide, a.shaft), Vector3.Dot(b.top - b.guide, b.shaft), t);
            float pocket = Mathf.Lerp(Vector3.Dot(a.pocket - a.guide, a.shaft), Vector3.Dot(b.pocket - b.guide, b.shaft), t);
            float back = Mathf.Lerp(Vector3.Dot(a.guide - a.pocket, a.face), Vector3.Dot(b.guide - b.pocket, b.face), t);
            return new FieldStickV3.Sample
            {
                shaft = shaft, guide = guide, face = face, top = guide + shaft * top, pocket = guide + shaft * pocket - face * back,
                topElbow = Vector3.Lerp(a.topElbow, b.topElbow, t), guideElbow = Vector3.Lerp(a.guideElbow, b.guideElbow, t),
                topWrist = Vector3.Lerp(a.topWrist, b.topWrist, t), guideWrist = Vector3.Lerp(a.guideWrist, b.guideWrist, t),
                topPalm = Vector3.ProjectOnPlane(Vector3.Slerp(a.topPalm, b.topPalm, t), shaft).normalized,
                guidePalm = Vector3.ProjectOnPlane(Vector3.Slerp(a.guidePalm, b.guidePalm, t), shaft).normalized,
                rightHanded = true
            };
        }

        // ---------------------------------------------------------------- body

        /// <summary>One bone: offset (share of body height) and turn, both from rest. sourceSide is -1 when the rig's R bones are
        /// on the player's left.</summary>
        internal void Body(in Mix m, int bone, float sourceSide, out Vector3 p, out Quaternion q)
        {
            float left = Mathf.Clamp01((1f - m.hand) * .5f);
            p = Vector3.zero; q = Quaternion.identity;
            if (left < 1f) Hand(m, true, bone, sourceSide, out p, out q);
            if (left <= 0f) return;
            Hand(m, false, bone, sourceSide, out var lp, out var lq);
            p = Vector3.Lerp(p, lp, left);
            q = Quaternion.Slerp(q, lq, left);
        }

        void Hand(in Mix m, bool right, int bone, float sourceSide, out Vector3 p, out Quaternion q)
        {
            clips.Body(DefenderV1.Move.Guard, m.idleTime * DefenderV1.Fps, right, bone, sourceSide, out p, out q);
            float cycle = m.step * clips.Count(DefenderV1.Move.ShuffleRight);
            Over(DefenderV1.Move.ShuffleRight, cycle, m.right, ref p, ref q);
            Over(DefenderV1.Move.ShuffleLeft, cycle, m.left, ref p, ref q);
            Over(m.turn, m.turnFrame, m.turnIn, ref p, ref q);
            // the raise and the checks are made standing: they leave the feet to a shuffle or a drop step
            float over = bone < 4 ? 1f : 1f - Mathf.Clamp01(Mathf.Max(m.right + m.left, m.turnIn));
            if (over <= 0f) return;
            if (m.up > 0f)
            {
                clips.Body(DefenderV1.Move.Raise, RaiseFrame(m), right, bone, sourceSide, out var up, out var uq);
                Over(DefenderV1.Move.Deny, m.idleTime * DefenderV1.Fps, m.deny, ref up, ref uq);
                float w = Raised(m) * over;
                p = Vector3.Lerp(p, up, w);
                q = Quaternion.Slerp(q, uq, w);
            }
            Over(m.check, m.checkFrame, m.checkIn * over, ref p, ref q);

            void Over(DefenderV1.Move move, float frame, float w, ref Vector3 to, ref Quaternion turn)
            {
                if (w <= 0f) return;
                clips.Body(move, frame, right, bone, sourceSide, out var dp, out var dq);
                to = Vector3.Lerp(to, dp, w);
                turn = Quaternion.Slerp(turn, dq, w);
            }
        }
    }
}
