using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The crease line. On his own feet a field player cannot cross it. A hit, or a defender driving into him from outside,
    /// can put him over it, and a carrier who goes over loses the ball. Near a crease a defender who drives into the carrier
    /// shoves him along, so he can be walked over the line from a few metres out.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning
        const float CreaseOpenSecs = 0.55f;               // after a hit the line does not hold him for this long
        const float PushZone = 6.5f;                      // from the middle of the goal: inside this the carrier can be shoved
        const float LeanReach = 1.45f, LeanSpeed = 0.8f;  // a defender this close, driving at him this fast, is pushing him
        const float LeanAfter = 0.1f;                     // how long he can stand up to it
        const float PushShare = 0.6f;                     // how much of the defender's drive moves him
        const float PushLeast = 1.8f, PushMost = 3.5f;    // and the slowest and fastest he is moved, m/s
        const float WalkOut = 4.5f;                       // how fast he gets back out
        const float DeepestIn = 1.9f;                     // no nearer than this to the middle of the goal (the net is there)

        float creaseOpenUntil, leanedOn;
        bool overLine;

        void HoldCrease(Vector3 goal, Vector3 upfield, float dt)
        {
            Vector3 d = Pos - goal;
            d.y = 0f;
            float m = d.magnitude, line = LacrosseMatch.CreaseR + 0.35f;
            if (m > PushZone) return;
            Vector3 n = m > 0.001f ? d / m : upfield;

            Vector3 push = Vector3.zero;
            if (HasBall && LeanedOn(n, out push))
            {
                leanedOn += dt;
                if (leanedOn > LeanAfter)
                {
                    if (!Reeling) Reel(push.normalized, 12f);
                    creaseOpenUntil = Time.time + 0.15f;
                    foreach (var o in match.athletes) // the keeper is not a wall he can be held up on
                        if (o.isGoalie && o.team != team && o.cc.enabled && cc.enabled) Physics.IgnoreCollision(cc, o.cc, true);
                    cc.Move(push * dt);
                    d = Pos - goal;
                    d.y = 0f;
                    m = d.magnitude;
                    if (m > 0.001f) n = d / m;
                }
            }
            else leanedOn = 0f;

            if (m >= line) { overLine = false; return; }
            if (Time.time < creaseOpenUntil)
            {
                if (!overLine && HasBall && LacrosseMatch.Practice) match.Flash("IN THE CREASE", 1.2f); // no turnover to give in practice
                overLine = true;
                if (HasBall && m < line - 0.1f) match.PushedIntoCrease(this, goal, n);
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

        /// <summary>An opponent on the outside of him is driving him at the goal. 'push' = how that moves him, m/s.</summary>
        bool LeanedOn(Vector3 outward, out Vector3 push)
        {
            push = Vector3.zero;
            // a dodge slips the shove; nobody is shoved on a dead ball
            if (Time.time < protectedUntil || match.Recouping || Spinning || (Dashing && dashIsDodge)) return false;
            float drive = 0f;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out || o.Stunned) continue;
                Vector3 to = o.Pos - Pos;
                to.y = 0f;
                float far = to.magnitude;
                if (far > LeanReach || far < 0.01f || Vector3.Dot(to / far, outward) < 0.25f) continue;
                float into = Vector3.Dot(o.velocity, -to / far);
                if (into <= LeanSpeed || into <= drive) continue;
                drive = into;
                push = -to / far * Mathf.Clamp(into * PushShare, PushLeast, PushMost);
            }
            return drive > 0f;
        }
    }
}
