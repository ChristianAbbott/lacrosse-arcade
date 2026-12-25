using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The shot target: while you wind up or aim a shot, a transparent ring sits in the goal where the shot will go
    /// (anywhere in the mouth: high or low, either side, the five-hole). Its size shows how inaccurate the shot would be.
    /// </summary>
    public class AimGuide : MonoBehaviour
    {
        LacrosseMatch match;
        SpriteRenderer reticle;
        SpriteRenderer passRing;
        LineRenderer line;

        public static AimGuide Create(LacrosseMatch m)
        {
            var go = new GameObject("AimGuide");
            var g = go.AddComponent<AimGuide>();
            g.match = m;
            g.Build();
            return g;
        }

        void Build()
        {
            Sprite ring = MakeRingSprite();

            reticle = MakeSprite("Reticle", ring);
            passRing = MakeSprite("PassRing", ring);
            passRing.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lies flat on the ground

            var lg = new GameObject("AimLine");
            lg.transform.SetParent(transform, false);
            line = lg.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = 0.12f;
            line.endWidth = 0.04f;
            line.sharedMaterial = Mats.Overlay();
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;

            Hide();
        }

        SpriteRenderer MakeSprite(string name, Sprite s)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            return sr;
        }

        static Sprite MakeRingSprite()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float ring = Mathf.Clamp01(Mathf.Min(r - 50f, 60f - r) + 0.5f);   // thin ring
                    float dot = Mathf.Clamp01(6f - r);                                  // center dot
                    float a = Mathf.Max(ring, dot);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n); // 1 world unit wide
        }

        void Hide()
        {
            if (reticle != null) reticle.enabled = false;
            if (passRing != null) passRing.enabled = false;
            if (line != null) line.enabled = false;
        }

        void LateUpdate()
        {
            var p = match.controlled;
            if (p == null || !p.HasBall || p.shotPhase == Athlete.ShotPhase.None || match.phase != LacrosseMatch.Phase.Playing)
            {
                Hide();
                return;
            }

            Vector3 gp = match.GoalPos(1 - p.team);
            Vector2 t = p.shotTarget;
            Vector3 end = new Vector3(gp.x + t.x * FieldBuilder.GoalHalfW, Mathf.Max(0.12f, t.y * FieldBuilder.GoalHeight), gp.z);

            bool aiming = p.shotPhase == Athlete.ShotPhase.Aiming;
            end += (Vector3)p.AimShake;
            float err = p.ShotErrorMeters(aiming && p.ShotQuick);
            float size = Mathf.Clamp(2f * err, 0.22f, 2.2f);

            reticle.enabled = true;
            reticle.transform.position = end;
            reticle.transform.rotation = match.cam.transform.rotation; // billboard
            reticle.transform.localScale = Vector3.one * size;
            reticle.color = aiming ? new Color(0.3f, 1f, 0.45f, 0.95f) : new Color(1f, 1f, 1f, 0.6f);

            line.enabled = false;
            passRing.enabled = false;
        }
    }
}
