using UnityEngine;

namespace Crosse
{
    /// <summary>How the body takes a hit: thrown loose by a big one (Tumble), rocked but on its feet by a smaller one.</summary>
    public partial class Athlete
    {
        // ---- tuning
        const float SoftestKnockdown = 8.5f, HardestHit = 14f; // impact, m/s (see GetChecked): a running check is 7.8, a sprinting one 10, head-on 14 or more
        const float SoftKnockChance = 0.25f, HardKnockChance = 1f; // how often those two put a man down
        const float ShieldedKnock = 0.7f;                      // share of that chance into his shielded side
        // Winding up for a shot he is open: the price of being able to pull out of it.
        const float LoadingStrip = 0.15f;                     // added to the chance a check knocks it loose
        const float LoadingCover = -0.7f;                     // only a check from well round his far side is shielded (-0.3 normally)
        const float LoadingImpact = 1f, LoadingKnock = 1.3f;  // a hit counts this much harder (m/s) and puts him down more often
        const float LooseBallRange = 5f;                       // a man without the ball can be hit this close to a loose ball, metres
        const float ShortSlide = 9.5f, LongSlide = 12.5f;      // how fast a flattened player slides off: about 2.3 to 3.9 m
        const float ReelSecs = 0.75f;                          // how long a stumble takes to straighten out
        const float SoftShove = 3.5f, HardShove = 6.5f;        // how fast a hit that leaves him standing knocks him back, m/s
        const float SoftFold = 22f, HardFold = 42f;            // and how far he folds with it, degrees
        const float ShoveSecs = 0.28f, ShoveGrip = 9f;         // his feet do not drive for this long; how fast he slows meanwhile
        const float BodyReach = 1.5f, BodyFrom = 6.5f;         // R1 is a body check this close, thrown at this speed or more

        Tumble tumble;
        float stickLandsAt; // a stick still in the air cannot be picked up
        Vector3 reelDir = Vector3.forward;
        float reelFrom = -9f, reelDegrees;
        float shovedUntil;
        const float GruntFrom = 0.25f;                          // a shove this hard (0 to 1) gets a grunt out of him
        bool checkDrives; // the R1 check being thrown has his weight behind it

        /// <summary>A big hit: he leaves his feet the way he was hit. The harder the hit, the farther he goes.</summary>
        void Flatten(Vector3 away, float impact, bool keepsStick)
        {
            float hard = Mathf.InverseLerp(SoftestKnockdown, HardestHit, impact);
            float slide = Mathf.Lerp(ShortSlide, LongSlide, hard);
            fallDir = away;
            reelFrom = -9f;
            creaseOpenUntil = Time.time + CreaseOpenSecs;
            CheckFx.Body(this, hard);
            SimStats.Knockdown(team);
            if (tumble.Throw(away, slide, hard, velocity, keepsStick)) tumble.UpBy(knockdownUntil);
            velocity = away * slide;
        }

        static float KnockdownChance(float impact)
        {
            return impact < SoftestKnockdown ? 0f : Mathf.Lerp(SoftKnockChance, HardKnockChance, Mathf.InverseLerp(SoftestKnockdown, HardestHit, impact));
        }

        /// <summary>How fast 'by' is closing on this player, plus how fast he is running into it.</summary>
        float ImpactOf(Athlete by, Vector3 away)
        {
            return Vector3.Dot(by.velocity, away) + Mathf.Max(0f, Vector3.Dot(velocity, -away));
        }

        /// <summary>
        /// R1 thrown on the run is a body check: he puts his shoulder through the man instead of reaching for the stick.
        /// True = this swing is spoken for (it landed, or he is still closing the last step).
        /// </summary>
        bool DriveThrough(Athlete h, Vector3 to, float d, float swing)
        {
            if (!checkDrives) return false;
            if (Vector3.Dot(-to / d, h.heading) < -0.75f) return false; // never into his back: that stays a stick check
            if (d > BodyReach) return swing < 0.24f;                    // out of reach at the end of it: the stick may still get there
            checkResolved = true;
            checkHit = true;
            h.GetChecked(this, 0.18f, false);
            return true;
        }

        /// <summary>A body check that does not free the ball: he is knocked back and folds with it, and the checker is stopped.</summary>
        void BounceOff(Athlete by, Vector3 away, float impact, float share = 1f)
        {
            float hard = Mathf.InverseLerp(4f, HardestHit, impact);
            float push = Mathf.Lerp(SoftShove, HardShove, hard) * share, degrees = Mathf.Lerp(SoftFold, HardFold, hard) * share;
            CheckFx.Body(this, hard * 0.5f);
            SimStats.Hit(team);
            if (by.isControlled) match.Shake(0.15f, by);
            by.stunUntil = Time.time + 0.35f;
            by.dashUntil = 0f;
            by.velocity = -away * 1.5f;
            by.Reel(-away, 14f);
            Shove(away, push, degrees);
            Sfx.Play(Sfx.Hit, 0.6f + 0.4f * hard);
            if (hard > GruntFrom) Sfx.Play(Sfx.Grunt, isControlled || by.isControlled ? 1f : 0.7f);
        }

        void Shove(Vector3 away, float push, float degrees)
        {
            KnockBack(away, push, ShoveSecs);
            Reel(away, degrees);
            if (isControlled) match.Shake(0.15f, this);
        }

        /// <summary>Stops him if he was coming in, and sends him back. His feet need a moment to drive again.</summary>
        void KnockBack(Vector3 away, float push, float secs)
        {
            velocity += away * (push + Mathf.Max(0f, Vector3.Dot(velocity, -away)) * 0.8f);
            shovedUntil = Time.time + secs;
            creaseOpenUntil = Time.time + CreaseOpenSecs;
        }

        /// <summary>Knocked off balance but not down.</summary>
        void Reel(Vector3 away, float degrees)
        {
            tumble.Ready();
            reelDir = away;
            reelFrom = Time.time;
            reelDegrees = degrees;
        }

        /// <summary>Quick tip over with the hit, then back up past straight a touch and settled. 'late' = seconds behind, for the head.</summary>
        internal Quaternion ReelTurn(float share, float late = 0f)
        {
            float t = (Time.time - late - reelFrom) / ReelSecs;
            if (t < 0f || t >= 1f) return Quaternion.identity;
            float tilt = t < 0.14f ? Mathf.SmoothStep(0f, 1f, t / 0.14f) : Mathf.Cos((t - 0.14f) / 0.86f * 1.5f * Mathf.PI) * (1f - t) / 0.86f;
            return Quaternion.AngleAxis(reelDegrees * tilt * share, Vector3.Cross(Vector3.up, reelDir));
        }

        internal bool Reeling { get { return Time.time - reelFrom < ReelSecs + 0.1f; } }

        // the whole body tips a little; the rest of it is a bend at the waist (Tumble), if there is a model to bend
        Quaternion ReelTilt() { return ReelTurn(tumble.HasModel ? 0.35f : 1f); }

        void CancelHit()
        {
            tumble.Cancel();
            reelFrom = -9f;
            shovedUntil = creaseOpenUntil = leanedOn = 0f;
            checkDrives = false;
        }
    }
}
