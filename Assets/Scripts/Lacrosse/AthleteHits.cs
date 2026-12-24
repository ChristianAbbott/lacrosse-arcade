using UnityEngine;

namespace Crosse
{
    /// <summary>How the body takes a hit: thrown loose by a big one (Tumble), rocked but on its feet by a smaller one.</summary>
    public partial class Athlete
    {
        // ---- tuning
        const float SoftestKnockdown = 9.5f, HardestHit = 19f; // impact, m/s (see GetChecked): a sprinting check is 10, head-on 16 or more
        const float SoftKnockChance = 0.12f, HardKnockChance = 0.8f; // how often those two put a man down
        const float LooseBallRange = 5f;                       // a man without the ball can be hit this close to a loose ball, metres
        const float ShortSlide = 9.5f, LongSlide = 12.5f;      // how fast a flattened player slides off: about 2.3 to 3.9 m
        const float ReelSecs = 0.75f;                          // how long a stumble takes to straighten out

        Tumble tumble;
        float stickLandsAt; // a stick still in the air cannot be picked up
        Vector3 reelDir = Vector3.forward;
        float reelFrom = -9f, reelDegrees;

        /// <summary>A big hit: he leaves his feet the way he was hit. The harder the hit, the farther he goes.</summary>
        void Flatten(Vector3 away, float impact, bool keepsStick)
        {
            float hard = Mathf.InverseLerp(SoftestKnockdown, HardestHit, impact);
            float slide = Mathf.Lerp(ShortSlide, LongSlide, hard);
            fallDir = away;
            reelFrom = -9f;
            if (tumble.Throw(away, slide, hard, velocity, keepsStick)) tumble.UpBy(knockdownUntil);
            velocity = away * slide;
        }

        static float KnockdownChance(float impact)
        {
            return impact < SoftestKnockdown ? 0f : Mathf.Lerp(SoftKnockChance, HardKnockChance, Mathf.InverseLerp(SoftestKnockdown, HardestHit, impact));
        }

        /// <summary>A body check that does not free the ball: he is knocked about, and the checker comes off it worse.</summary>
        void BounceOff(Athlete by, Vector3 away, float push, float degrees)
        {
            by.stunUntil = Time.time + 0.45f;
            by.dashUntil = 0f;
            by.velocity = -away * 1.5f;
            by.Reel(-away, 14f);
            Shove(away, push, degrees);
            Sfx.Play(Sfx.Hit, 0.6f);
        }

        void Shove(Vector3 away, float push, float degrees)
        {
            velocity += away * push;
            Reel(away, degrees);
            if (isControlled) match.cam.Shake(0.15f);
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
        }
    }
}
