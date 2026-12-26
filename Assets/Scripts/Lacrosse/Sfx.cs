using UnityEngine;

namespace Crosse
{
    /// <summary>All sounds are generated in code (no audio files): whistle, stick crack, body hit, goal horn, throw.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Sfx
    {
        const int Rate = 44100;
        static AudioSource src;
        public static AudioClip Whistle, Hit, Crack, Horn, Whoosh, Oops;

        public static void Init(GameObject host)
        {
            if (Whistle == null) Build();
            src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
        }

        /// <summary>Told about every sound the game makes (an online host passes them on).</summary>
        internal static System.Action<AudioClip, float> Heard;

        public static void Play(AudioClip c, float volume = 1f)
        {
            if (c != null && Heard != null) Heard(c, volume);
            if (src == null || c == null) return;
            src.PlayOneShot(c, volume);
        }

        static AudioClip Make(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static void Build()
        {
            var rng = new System.Random(7);
            System.Func<float> noise = () => (float)(rng.NextDouble() * 2.0 - 1.0);

            // referee whistle: a ~2.9 kHz tone with a fast "pea" flutter
            {
                int n = (int)(0.55f * Rate);
                var d = new float[n];
                float ph = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.55f - t) / 0.1f);
                    float f = 2900f + 90f * Mathf.Sin(2f * Mathf.PI * 7f * t);
                    ph += 2f * Mathf.PI * f / Rate;
                    float flutter = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 34f * t);
                    d[i] = Mathf.Sin(ph) * env * flutter * 0.45f;
                }
                Whistle = Make("Whistle", d);
            }

            // body hit: low thump + a burst of dull noise
            {
                int n = (int)(0.25f * Rate);
                var d = new float[n];
                float y = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    y += 0.18f * (noise() - y);
                    d[i] = (y * 2.2f * Mathf.Exp(-t * 18f) + Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 14f)) * 0.8f;
                }
                Hit = Make("Hit", d);
            }

            // stick on stick: short, bright crack
            {
                int n = (int)(0.1f * Rate);
                var d = new float[n];
                float prev = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float x = noise();
                    d[i] = (x - prev) * 0.5f * Mathf.Exp(-t * 45f) * 1.1f + Mathf.Sin(2f * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 60f) * 0.3f;
                    prev = x;
                }
                Crack = Make("Crack", d);
            }

            // goal horn: stacked low tones
            {
                int n = (int)(0.9f * Rate);
                var d = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((0.9f - t) / 0.2f);
                    float s = Mathf.Sin(2f * Mathf.PI * 150f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 300f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 450f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 600f * t);
                    d[i] = s * env * 0.28f;
                }
                Horn = Make("Horn", d);
            }

            // throw: short whoosh (noise whose brightness rises)
            {
                int n = (int)(0.28f * Rate);
                var d = new float[n];
                float y = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float k = Mathf.Lerp(0.03f, 0.3f, t / 0.28f);
                    y += k * (noise() - y);
                    d[i] = y * 2f * Mathf.Sin(Mathf.PI * t / 0.28f) * 0.5f;
                }
                Whoosh = Make("Whoosh", d);
            }

            // a bobbled ball: a quick two-step "uh-oh", falling in pitch
            {
                int n = (int)(0.22f * Rate);
                var d = new float[n];
                float ph = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float f = t < 0.09f ? 620f : 390f;
                    float env = t < 0.09f ? Mathf.Clamp01(t / 0.008f) * Mathf.Clamp01((0.09f - t) / 0.02f)
                                          : Mathf.Clamp01((t - 0.11f) / 0.008f) * Mathf.Clamp01((0.22f - t) / 0.05f);
                    ph += 2f * Mathf.PI * f / Rate;
                    d[i] = Mathf.Sin(ph) * env * 0.35f;
                }
                Oops = Make("Oops", d);
            }
        }
    }
}
