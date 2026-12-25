using UnityEngine;

namespace Crosse
{
    /// <summary>A little puff of dust where a foot plants. Visual only; a small ring of reused balls.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class FootDust : MonoBehaviour
    {
        const float Secs = 0.4f, Start = 0.18f, End = 0.55f, Rise = 0.12f;
        const float Flat = 0.45f;                        // squashed, so it hugs the grass like a cloud
        static readonly Color Tint = new Color(0.82f, 0.76f, 0.62f, 0.28f); // mostly see-through
        static Material soft;
        const int Puffs = 120;
        // a sprinting step: a bigger cloud, thrown back and up off the cleat
        const float KickSecs = 0.62f, KickSize = 1.0f, KickBack = 1.7f, KickRise = 0.42f;
        static readonly Color KickTint = new Color(0.93f, 0.89f, 0.78f, 0.5f);
        static Material cloud;

        static readonly FootDust[] pool = new FootDust[Puffs];
        static int next;
        float born, secs, size, rise;
        Vector3 from, drift;

        public static void Puff(Vector3 at)
        {
            if (soft == null) soft = new Material(Mats.Overlay()) { color = Tint };
            for (int i = 0; i < 4; i++)
            {
                Vector3 drift = new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f));
                Next().Go(new Vector3(at.x, 0.06f, at.z) + drift * 0.4f, drift, Secs, End, Rise, soft);
            }
        }

        /// <summary>A sprinting foot pushes off here: a little cloud left behind him.</summary>
        /// <param name="ahead">The way he runs, flat, length 1.</param>
        /// <param name="strength">0 to 1.</param>
        public static void Kick(Vector3 at, Vector3 ahead, float strength)
        {
            if (cloud == null) cloud = new Material(Mats.Overlay()) { color = KickTint };
            for (int i = 0; i < 4; i++)
            {
                float share = 1f - i * 0.2f; // one big puff and three smaller ones trailing off it
                Vector3 drift = -ahead * (KickBack * Random.Range(0.35f, 1f)) + new Vector3(Random.Range(-0.35f, 0.35f), 0f, Random.Range(-0.35f, 0.35f));
                Next().Go(new Vector3(at.x, 0.07f, at.z) - ahead * (0.2f * i), drift * KickSecs, KickSecs * Random.Range(0.8f, 1.1f),
                    KickSize * share * Mathf.Lerp(0.6f, 1f, strength), KickRise * Random.Range(0.6f, 1f), cloud);
            }
        }

        static FootDust Next()
        {
            FootDust d = pool[next];
            if (d == null) d = pool[next] = Make();
            next = (next + 1) % Puffs;
            return d;
        }

        void Go(Vector3 at, Vector3 way, float lasts, float grows, float rises, Material look)
        {
            born = Time.time; from = at; drift = way; secs = lasts; size = grows; rise = rises;
            GetComponent<Renderer>().sharedMaterial = look;
            transform.position = from;
            transform.localScale = new Vector3(Start, Start * Flat, Start);
            gameObject.SetActive(true);
        }

        static FootDust Make()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "FootDust";
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.AddComponent<FootDust>();
        }

        void Update()
        {
            float t = (Time.time - born) / secs;
            if (t >= 1f) { gameObject.SetActive(false); return; }
            transform.position = from + drift * t + Vector3.up * (rise * t);
            // swells, then thins away to nothing
            float wide = Mathf.Lerp(Start, size, Mathf.Sqrt(t)) * Mathf.Clamp01((1f - t) * 2.5f);
            transform.localScale = new Vector3(wide, wide * Flat, wide);
        }
    }
}
