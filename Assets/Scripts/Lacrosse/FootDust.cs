using UnityEngine;

namespace Crosse
{
    /// <summary>A little puff of dust where a foot plants. Visual only; a small ring of reused balls.</summary>
    public sealed class FootDust : MonoBehaviour
    {
        const float Secs = 0.35f, Start = 0.12f, End = 0.34f, Rise = 0.18f;
        const int Puffs = 24;

        static readonly FootDust[] pool = new FootDust[Puffs];
        static int next;
        float born;
        Vector3 from, drift;

        public static void Puff(Vector3 at)
        {
            for (int i = 0; i < 3; i++)
            {
                FootDust d = pool[next];
                if (d == null) d = pool[next] = Make();
                next = (next + 1) % Puffs;
                d.born = Time.time;
                d.drift = new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f));
                d.from = new Vector3(at.x, 0.06f, at.z) + d.drift * 0.4f;
                d.transform.position = d.from;
                d.transform.localScale = Vector3.one * Start;
                d.gameObject.SetActive(true);
            }
        }

        static FootDust Make()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "FootDust";
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = Mats.Get(new Color(0.76f, 0.69f, 0.55f), 0.05f);
            return go.AddComponent<FootDust>();
        }

        void Update()
        {
            float t = (Time.time - born) / Secs;
            if (t >= 1f) { gameObject.SetActive(false); return; }
            transform.position = from + drift * t + Vector3.up * (Rise * t);
            // swells, then shrinks away to nothing
            transform.localScale = Vector3.one * (Mathf.Lerp(Start, End, t) * Mathf.Clamp01((1f - t) * 2.5f));
        }
    }
}
