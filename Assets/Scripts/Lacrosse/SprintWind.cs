using UnityEngine;

namespace Crosse
{
    /// <summary>Thin streaks of wind that slide past a sprinting player. They hang in the air where they appear, so he runs
    /// through them. Looks only. The dust under his feet is in FootDust.</summary>
    [DefaultExecutionOrder(2450)]
    public sealed class SprintWind : MonoBehaviour
    {
        // ---- tuning (see TUNING.md)
        const int Streaks = 4;
        const float Every = 0.11f, Secs = 0.22f;             // a new streak this often, each lasting this long
        const float Shortest = 0.6f, Longest = 1.0f;        // metres
        const float Width = 0.05f, Alpha = 0.85f;
        const float WidthFar = 0.0042f;                     // and at least this much per metre from the camera, so the wide view shows them

        struct Streak { public LineRenderer line; public Vector3 from, along, bow; public float born, strength; }

        Athlete player;
        Streak[] streaks;
        int next, showing;
        float nextAt;

        public static void Attach(Athlete a) { a.gameObject.AddComponent<SprintWind>().player = a; }

        void LateUpdate()
        {
            Vector3 v = player.velocity;
            v.y = 0f;
            float speed = v.magnitude;
            if (player.Sprinting && !player.Out && !player.Stunned && speed > 5f && Time.time >= nextAt)
            {
                nextAt = Time.time + Every * Random.Range(0.8f, 1.3f);
                Blow(v / speed, Mathf.InverseLerp(5f, 9f, speed));
            }
            if (showing > 0) Fade();
        }

        void Blow(Vector3 ahead, float strength)
        {
            if (streaks == null) Build();
            Vector3 side = Vector3.Cross(Vector3.up, ahead);
            float wide = Random.Range(0.4f, 0.75f) * (next % 2 == 0 ? 1f : -1f), length = Random.Range(Shortest, Longest);
            ref Streak s = ref streaks[next];
            next = (next + 1) % Streaks;
            s.from = player.Ground + ahead * 0.55f + side * wide + Vector3.up * Random.Range(0.35f, 1.9f);
            s.along = -ahead * length;
            s.bow = Vector3.zero; // straight, like a comic's speed line
            s.born = Time.time;
            s.strength = strength;
            s.line.enabled = true;
            showing = Streaks;
        }

        void Fade()
        {
            showing = 0;
            var cam = Camera.main;
            float wide = cam == null ? Width : Mathf.Max(Width, WidthFar * Vector3.Distance(cam.transform.position, player.Pos));
            for (int i = 0; i < Streaks; i++)
            {
                ref Streak s = ref streaks[i];
                if (!s.line.enabled) continue;
                float t = (Time.time - s.born) / Secs;
                if (t >= 1f) { s.line.enabled = false; continue; }
                showing++;
                float grown = Mathf.Clamp01(t * 3f); // draws itself backwards, then thins out
                for (int k = 0; k < 4; k++)
                {
                    float u = k / 3f * grown;
                    s.line.SetPosition(k, s.from + s.along * u + s.bow * Mathf.Sin(u * Mathf.PI));
                }
                s.line.widthMultiplier = wide * (1f - t * 0.6f);
                float a = Alpha * s.strength * (1f - t);
                s.line.startColor = new Color(1f, 1f, 1f, a);
                s.line.endColor = new Color(1f, 1f, 1f, a * 0.3f);
            }
        }

        void Build()
        {
            streaks = new Streak[Streaks];
            for (int i = 0; i < Streaks; i++)
            {
                var go = new GameObject("SprintWind");
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<LineRenderer>();
                l.sharedMaterial = Mats.Overlay();
                l.useWorldSpace = true;
                l.positionCount = 4;
                l.widthCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f));
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.receiveShadows = false;
                l.enabled = false;
                streaks[i].line = l;
            }
        }
    }
}
