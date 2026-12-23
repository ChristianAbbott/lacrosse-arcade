using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Scores when the ball crosses the goal-line plane inside the 6x6 mouth (or is found inside the net wedge).
    /// Plane-crossing is used instead of a trigger volume because the net is a wedge, not a box.
    /// </summary>
    public class Goal : MonoBehaviour
    {
        public int defendingTeam;
        public LacrosseMatch match;
        public int side;        // +1 / -1: which way is "into the net" along Z
        public float halfW;
        public float backHalfW;
        public float height;
        public float depth;

        Vector3 prevLocal;
        bool hasPrev;

        void FixedUpdate()
        {
            if (match == null || match.ball == null) return;
            var b = match.ball;
            if (match.phase != LacrosseMatch.Phase.Playing || b.holder != null)
            {
                hasPrev = false;
                return;
            }

            Vector3 p = b.transform.position - transform.position;
            float behind = p.z * side; // > 0 means past the goal line, inside the net

            if (hasPrev)
            {
                float prevBehind = prevLocal.z * side;
                if (prevBehind <= 0f && behind > 0f)
                {
                    float t = -prevBehind / (behind - prevBehind);
                    Vector3 at = Vector3.Lerp(prevLocal, p, t);
                    if (Mathf.Abs(at.x) < halfW && at.y > 0f && at.y < height)
                    {
                        match.OnGoal(defendingTeam);
                        return;
                    }
                    if (b.lastKind == Ball.ThrowKind.Shot && b.lastThrower != null && b.lastThrower.team != defendingTeam && Mathf.Abs(at.x) < 8f)
                        SimStats.ShotPassedGoal(); // crossed the goal line beside or over the mouth
                }
            }

            // fallback: ball found inside the wedge (covers tunnelling / odd bounces)
            if (behind > 0.05f && behind < depth && p.y > 0f &&
                Mathf.Abs(p.x) < Mathf.Lerp(halfW, backHalfW, behind / depth) &&
                p.y < height * (1f - behind / depth))
            {
                match.OnGoal(defendingTeam);
                return;
            }

            prevLocal = p;
            hasPrev = true;
        }
    }
}
