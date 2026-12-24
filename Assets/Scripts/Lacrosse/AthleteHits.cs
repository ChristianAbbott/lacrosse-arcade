using UnityEngine;

namespace Crosse
{
    /// <summary>How the body takes a hit: thrown loose by a big one (Tumble), rocked but on its feet by a smaller one.</summary>
    public partial class Athlete
    {
        // ---- tuning
        const float SoftestKnockdown = 16f, HardestHit = 25f;  // impact, m/s (see GetChecked)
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

        /// <summary>Knocked off balance but not down.</summary>
        void Reel(Vector3 away, float degrees)
        {
            reelDir = away;
            reelFrom = Time.time;
            reelDegrees = degrees;
        }

        /// <summary>Quick tip over with the hit, then back up past straight a touch and settled.</summary>
        Quaternion ReelTilt()
        {
            float t = (Time.time - reelFrom) / ReelSecs;
            if (t < 0f || t >= 1f) return Quaternion.identity;
            float tilt = t < 0.18f ? Mathf.SmoothStep(0f, 1f, t / 0.18f) : Mathf.Cos((t - 0.18f) / 0.82f * 1.5f * Mathf.PI) * (1f - t) / 0.82f;
            return Quaternion.AngleAxis(reelDegrees * tilt, Vector3.Cross(Vector3.up, reelDir));
        }

        void CancelHit()
        {
            tumble.Cancel();
            reelFrom = -9f;
        }
    }
}
