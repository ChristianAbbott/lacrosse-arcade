using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Double teams. A carrier with two opponents on him is stripped more easily by a check, and running into the pair of them
    /// can knock the ball out on its own. One man on him does nothing here.
    /// </summary>
    public partial class Athlete
    {
        const float DoubleReach = 2.4f;         // two opponents this close: a check is more likely to get the ball
        const float DoubleStripBonus = 0.2f;    // added to the chance of a check knocking it loose
        const float SqueezeReach = 2.0f;        // two this close: he can lose it without a check
        const float SqueezeAfter = 0.25f;       // seconds squeezed before it can happen
        const float SqueezeInto = 0.7f, SqueezeStill = 0.2f; // chance a second: driving into them, or standing
        const float SqueezeShield = 0.5f;       // protecting the stick halves it

        float squeezed;

        public bool DoubleTeamed { get { return DefendersNear(Pos, DoubleReach) >= 2; } }

        /// <summary>Opponents of this player who can play the ball within 'reach' of a spot.</summary>
        int DefendersNear(Vector3 at, float reach)
        {
            int n = 0;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out || !o.hasStick || o.Stunned) continue;
                Vector3 d = o.Pos - at;
                d.y = 0f;
                if (d.magnitude < reach) n++;
            }
            return n;
        }

        /// <summary>The way out from between the opponents within 'reach'.</summary>
        Vector3 AwayFromCrowd(float reach)
        {
            Vector3 push = Vector3.zero;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out) continue;
                Vector3 d = Pos - o.Pos;
                d.y = 0f;
                float m = d.magnitude;
                if (m < reach && m > 0.01f) push += d / m;
            }
            // squarely between two the pushes cancel: leave toward our own end
            return push.sqrMagnitude > 0.09f ? push.normalized : -AttackDir;
        }

        void TickCrowd(float dt)
        {
            bool safe = !HasBall || isGoalie || Airborne || Spinning || pendingThrow || (Dashing && dashIsDodge)
                        || match.Recouping || Time.time < protectedUntil;
            if (safe || DefendersNear(Pos, SqueezeReach) < 2) { squeezed = 0f; return; }
            squeezed += dt;
            if (squeezed < SqueezeAfter) return;

            bool into = false;
            Athlete taker = null;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out || !o.hasStick || o.Stunned) continue;
                Vector3 to = o.Pos - Pos;
                to.y = 0f;
                if (to.magnitude >= SqueezeReach) continue;
                taker = o;
                if (Vector3.Dot(velocity, to.normalized) > 2f) into = true;
            }
            float rate = (into ? SqueezeInto : SqueezeStill) * (Protecting ? SqueezeShield : 1f);
            if (taker == null || Random.value >= rate * dt) return;

            squeezed = 0f;
            Vector3 away = Pos - taker.Pos;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -facing;
            cantPickupUntil = Time.time + LostBall;
            stunUntil = Time.time + 0.4f;
            charge = 0f;
            charging = false;
            Sfx.Play(Sfx.Crack);
            CheckFx.Strip(this, taker);
            match.ball.Release(away * 4f + Vector3.up * 3.5f);
        }
    }
}
