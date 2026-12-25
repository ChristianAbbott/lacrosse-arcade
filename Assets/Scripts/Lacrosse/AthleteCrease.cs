using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The crease line. On his own feet a field player cannot cross it. A hit, or a defender leaning on him from outside, can
    /// put him over it, and a carrier who goes over loses the ball.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning
        const float CreaseOpenSecs = 0.55f;               // after a hit the line does not hold him for this long
        const float LeanReach = 1.35f, LeanSpeed = 1.5f;  // a defender this close, driving at him this fast, is leaning on him
        const float LeanAfter = 0.3f, LeanPush = 2.6f;    // how long he can stand up to it, then how fast he is walked in, m/s
        const float WalkOut = 4.5f;                       // how fast he gets back out
        const float DeepestIn = 1.9f;                     // no nearer than this to the middle of the goal (the net is there)

        float creaseOpenUntil, leanedOn;
        bool overLine;

        void HoldCrease(Vector3 goal, Vector3 upfield, float dt)
        {
            Vector3 d = Pos - goal;
            d.y = 0f;
            float m = d.magnitude, line = LacrosseMatch.CreaseR + 0.35f;
            if (m > line + 1f) return;
            Vector3 n = m > 0.001f ? d / m : upfield;

            if (HasBall && m < line + 0.2f && LeanedOn(n))
            {
                leanedOn += dt;
                if (leanedOn > LeanAfter)
                {
                    if (!Reeling) Reel(-n, 16f);
                    creaseOpenUntil = Time.time + 0.1f;
                    cc.Move(-n * LeanPush * dt);
                    d = Pos - goal;
                    d.y = 0f;
                    m = d.magnitude;
                }
            }
            else if (m < line + 0.2f) leanedOn = 0f;

            if (m >= line) { overLine = false; return; }
            if (Time.time < creaseOpenUntil)
            {
                overLine = true;
                if (HasBall && m < LacrosseMatch.CreaseR) match.PushedIntoCrease(this, goal, n);
                if (m < DeepestIn) cc.Move(n * (DeepestIn - m));
                return;
            }
            if (overLine)
            {
                // back out on his own feet, whatever way he is trying to go
                float inward = Mathf.Max(0f, Vector3.Dot(velocity, -n));
                velocity += n * inward;
                cc.Move(n * Mathf.Min(line - m, (WalkOut + inward) * dt));
                return;
            }
            cc.Move(n * (line - m));
        }

        /// <summary>An opponent on the outside of him is driving him at the goal.</summary>
        bool LeanedOn(Vector3 outward)
        {
            if (Time.time < protectedUntil || match.Recouping) return false;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out || o.Stunned) continue;
                Vector3 to = o.Pos - Pos;
                to.y = 0f;
                float far = to.magnitude;
                if (far > LeanReach || far < 0.01f || Vector3.Dot(to / far, outward) < 0.4f) continue;
                if (Vector3.Dot(o.velocity, -to / far) > LeanSpeed) return true;
            }
            return false;
        }
    }
}
