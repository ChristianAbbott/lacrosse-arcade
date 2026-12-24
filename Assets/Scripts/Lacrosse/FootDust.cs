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
        const int Puffs = 24;

        static readonly FootDust[] pool = new FootDust[Puffs];
        static int next;
        float born;
        Vector3 from, drift;

        public static void Puff(Vector3 at)
        {
            for (int i = 0; i < 4; i++)
            {
                FootDust d = pool[next];
                if (d == null) d = pool[next] = Make();
                next = (next + 1) % Puffs;
                d.born = Time.time;
                d.drift = new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f));
                d.from = new Vector3(at.x, 0.06f, at.z) + d.drift * 0.4f;
                d.transform.position = d.from;
                d.transform.localScale = new Vector3(Start, Start * Flat, Start);
                d.gameObject.SetActive(true);
            }
        }

        static FootDust Make()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "FootDust";
            Destroy(go.GetComponent<Collider>());
            if (soft == null) soft = new Material(Mats.Overlay()) { color = Tint };
            go.GetComponent<Renderer>().sharedMaterial = soft;
            return go.AddComponent<FootDust>();
        }

        void Update()
        {
            float t = (Time.time - born) / Secs;
            if (t >= 1f) { gameObject.SetActive(false); return; }
            transform.position = from + drift * t + Vector3.up * (Rise * t);
            // swells, then thins away to nothing
            float size = Mathf.Lerp(Start, End, t) * Mathf.Clamp01((1f - t) * 2.5f);
            transform.localScale = new Vector3(size, size * Flat, size);
        }
    }
}
