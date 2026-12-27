using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// A pass on its way to somebody. It is thrown at the head of his stick, and bends a little if he changes direction while it
    /// is in the air, so the ball goes to the stick. Nothing pulls it in at the end: he has to get the stick to it (AthleteCatch.cs).
    /// </summary>
    public partial class Ball
    {
        const float BendMost = 7f;       // m/s per second it can be bent, in any direction
        const float BendUntil = 0.06f;   // s before it gets there: from then on it flies free

        bool bends;                      // until it hits something or somebody else gets a stick on it
        Vector3 missBy;                  // how far off the mark it was thrown

        /// <summary>It has just been thrown to him, this far off the mark.</summary>
        internal void SendTo(Athlete mate, Vector3 off)
        {
            intended = mate;
            missBy = off;
            bends = true;
        }

        void BendToStick()
        {
            if (!bends) return;
            if (lastKind != ThrowKind.Pass || intended == null || grounded || intended.Out || intended.Stunned || !intended.hasStick) { bends = false; return; }
            Vector3 v = rb.linearVelocity, at = rb.position;
            float pace = new Vector2(v.x, v.z).magnitude;
            if (pace < 2f) return;
            Vector3 to = Vector3.zero;
            float left = new Vector2(intended.Pos.x - at.x, intended.Pos.z - at.z).magnitude / pace;
            for (int i = 0; i < 2; i++)
            {
                to = intended.CatchSpotIn(left) + missBy - at;
                left = new Vector2(to.x, to.z).magnitude / pace;
            }
            if (left < BendUntil || to.x * v.x + to.z * v.z <= 0f) { bends = false; return; }
            Vector3 need = new Vector3(to.x / left, to.y / left + 0.5f * 9.81f * gravityScale * left, to.z / left) - v;
            rb.AddForce(Vector3.ClampMagnitude(need / Mathf.Max(0.5f * left, 0.04f), BendMost), ForceMode.Acceleration);
        }

        /// <summary>Where it will be this many seconds from now if nothing gets in the way.</summary>
        internal Vector3 FlightAt(float secs)
        {
            float k = rb.linearDamping, run = k > 0.001f ? (1f - Mathf.Exp(-k * secs)) / k : secs;
            Vector3 v = Velocity;
            return transform.position + v * run + Vector3.down * (0.5f * 9.81f * gravityScale * secs * secs);
        }
    }
}
