using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The keeper's body against the ball. The art tells where his helmet, chest, arms, legs and feet are drawn, and a shot
    /// that meets one of them comes off it: hard off the helmet and shoes, dead off the chest pad. His stick is looked at in the
    /// same sweep (AthleteGoalieContact.cs), so whatever the ball reaches first is what stops it. Slow balls and a keeper with
    /// no model use the plain capsule.
    /// </summary>
    public partial class Athlete
    {
        /// <summary>One piece of him: a rounded rod between two spots, and how much of the speed into it comes back.</summary>
        internal struct BodyPart
        {
            public Vector3 a, b;    // metres from where he stands, not turned
            public float radius, bounce;
        }

        const float BodyRub = 0.75f;            // share of the speed along him that is kept
        const float BodyFast = 5f;              // m/s: slower than this the plain capsule does it
        const float JoltMost = 9f, JoltSecs = 0.28f; // degrees a hard shot rocks him back, and for how long

        BodyPart[] bodyWas, bodyNow;
        int bodyCount;
        float bodySeenAt = -9f;
        bool bodySolid;                         // the ball meets the drawn body, not the capsule
        float joltAt = -9f, joltFrom;

        bool BodySeen { get { return bodyCount > 0 && Time.time - bodySeenAt < 0.12f; } }

        /// <summary>The art has posed him: this is where his body is this frame (world space).</summary>
        internal void SeeBody(BodyPart[] parts, int count)
        {
            if (bodyNow == null || bodyNow.Length < parts.Length) { bodyNow = new BodyPart[parts.Length]; bodyWas = new BodyPart[parts.Length]; }
            var old = bodyWas;
            bodyWas = bodyNow;
            bodyNow = old;
            Vector3 at = Pos;
            for (int i = 0; i < count; i++)
            {
                bodyNow[i] = parts[i];
                bodyNow[i].a -= at;
                bodyNow[i].b -= at;
            }
            if (bodyCount != count || Time.time - bodySeenAt > 0.12f) System.Array.Copy(bodyNow, bodyWas, count);
            bodyCount = count;
            bodySeenAt = Time.time;
        }

        /// <summary>Which of the two bodies a flying ball meets. Asked for again every frame: switching the ball's collider on forgets it.</summary>
        void SolidBody(Ball b)
        {
            bool free = b.holder == null && !b.rb.isKinematic && b.col.enabled;
            if (!free) return;
            Vector3 off = b.rb.position - Pos;
            off.y = 0f;
            bool drawn = BodySeen && !Stunned && (b.Velocity.magnitude > BodyFast || bodySolid && off.magnitude < cc.radius + 0.25f);
            if (drawn || bodySolid) Physics.IgnoreCollision(cc, b.col, drawn);
            bodySolid = drawn;
        }

        /// <summary>Is the ball against him here, and going into him?</summary>
        bool BumpsBody(Vector3 q, Vector3 going, float u, out Vector3 normal, out float bounce)
        {
            normal = Vector3.zero;
            bounce = 0f;
            float best = 0f;
            for (int i = 0; i < bodyCount; i++)
            {
                BodyPart w = bodyWas[i], n = bodyNow[i];
                Vector3 p = OnLine(q, Pos + Vector3.Lerp(w.a, n.a, u), Pos + Vector3.Lerp(w.b, n.b, u)), d = q - p;
                float deep = n.radius + BallR - d.magnitude;
                if (deep <= best || Vector3.Dot(d, going) >= 0f) continue;
                best = deep;
                normal = d.sqrMagnitude > 1e-8f ? d.normalized : -going.normalized;
                bounce = n.bounce;
            }
            return best > 0f;
        }

        void KnockOffBody(Ball b, float t, Vector3 at, Vector3 normal, float bounce)
        {
            knockedAt = Time.time;
            Vector3 v = b.PathVelocity(t) - velocity;
            float into = Vector3.Dot(v, normal);
            v = (v - normal * into) * BodyRub - normal * (into * bounce);
            b.KnockAway(at, v + velocity, t);
            b.OffKeeper(this);
            float hard = Mathf.Clamp01(-into / 28f);
            joltAt = Time.time;
            joltFrom = hard;
            Sfx.Play(Sfx.Keeper, hard);
        }

        /// <summary>Degrees he is rocked back by a shot he took on the body.</summary>
        float Jolt
        {
            get
            {
                float u = (Time.time - joltAt) / JoltSecs;
                return u >= 1f || u < 0f ? 0f : JoltMost * joltFrom * Mathf.Sin(Mathf.PI * Mathf.Sqrt(u));
            }
        }
    }
}
