using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// What a stick check looks and sounds like when it connects: a small white tick when it only touches, and a comic star
    /// with a ringing clack, in the checker's colour, when the ball comes loose.
    /// </summary>
    public class CheckFx : MonoBehaviour
    {
        const int Rate = 44100;
        static AudioClip ding, tap;

        float born, life, size;
        Transform[] rays;
        Camera cam;

        /// <summary>The check knocked the ball out.</summary>
        public static void Strip(Athlete victim, Athlete by)
        {
            if (ding == null) ding = Tone("GoodCheck", 0.35f, 1320f, 1980f, 11f, 0.45f);
            Sfx.Play(ding);
            Spawn(victim, by.team == 0 ? TeamSetup.Home : TeamSetup.Away, 1.5f, 0.55f, 8);
            if (by.isControlled) by.match.Flash("GREAT CHECK!", 1.2f);
            else if (victim.isControlled) victim.match.Flash("STRIPPED!", 1.2f);
        }

        /// <summary>Stick on stick, but he keeps the ball.</summary>
        public static void Tap(Athlete victim)
        {
            if (tap == null) tap = Tone("CheckTap", 0.08f, 520f, 780f, 50f, 0.35f);
            Sfx.Play(tap);
            Spawn(victim, Color.white, 0.55f, 0.22f, 4);
        }

        /// <summary>Body on body. 0 = a bump, 1 = as hard as it gets.</summary>
        public static void Body(Athlete victim, float hard)
        {
            Spawn(victim, new Color(1f, 0.75f, 0.2f), Mathf.Lerp(0.6f, 1.2f, hard), Mathf.Lerp(0.25f, 0.5f, hard), 6);
        }

        static AudioClip Tone(string name, float secs, float low, float high, float decay, float gain)
        {
            int n = (int)(secs * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * low * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * high * t)) * Mathf.Exp(-t * decay) * gain;
            }
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static void Spawn(Athlete at, Color color, float size, float life, int count)
        {
            var go = new GameObject("CheckFx");
            go.transform.position = at.Pos + Vector3.up * 1.9f + at.StickSide * 0.4f;
            var fx = go.AddComponent<CheckFx>();
            fx.born = Time.time;
            fx.life = life;
            fx.size = size;
            fx.cam = Camera.main;
            fx.rays = new Transform[count];
            for (int i = 0; i < count; i++)
                fx.rays[i] = Mats.Prim(PrimitiveType.Cube, go.transform, "Ray", Vector3.zero, Vector3.zero,
                                       i % 2 == 0 ? color : Color.white, false).transform;
            fx.Draw(0f);
        }

        void Update()
        {
            float k = (Time.time - born) / life;
            if (k >= 1f) { Destroy(gameObject); return; }
            Draw(k);
        }

        // rays fly out from the hit and thin away, always facing the camera
        void Draw(float k)
        {
            if (cam != null) transform.rotation = cam.transform.rotation;
            float ease = 1f - (1f - k) * (1f - k);
            for (int i = 0; i < rays.Length; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 0f, i * 360f / rays.Length);
                float len = size * (i % 2 == 0 ? 0.55f : 0.35f);
                rays[i].localRotation = turn;
                rays[i].localPosition = turn * Vector3.up * (size * (0.25f + 0.75f * ease));
                float thin = 0.16f * size * (1f - k);
                rays[i].localScale = new Vector3(thin, len * (1f - 0.6f * k), thin);
            }
        }
    }
}
