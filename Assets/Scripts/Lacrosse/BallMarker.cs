using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Ground markers that show where a ball in the air is:
    ///  - a dark blob shadow directly under any loose ball (small and strong when low, smaller and fainter when high),
    ///  - a bright height ring while the ball is above stick height: the higher the ball, the bigger the ring (capped),
    ///    shrinking as the ball comes down, and fading out as it drops to stick height where it can be caught.
    /// </summary>
    public class BallMarker : MonoBehaviour
    {
        const float StickH = 2.2f;      // at or below this height the ring is gone (a player can reach the ball)
        const float FadeBand = 0.7f;    // the ring fades in over this much height above StickH
        const float RingMin = 0.55f, RingMax = 1.6f, RingFullH = 8f;
        const float GroundY = 0.06f;

        LacrosseMatch match;
        SpriteRenderer blob, ring;

        public static BallMarker Create(LacrosseMatch m)
        {
            var go = new GameObject("BallMarker");
            var b = go.AddComponent<BallMarker>();
            b.match = m;
            b.Build();
            return b;
        }

        void Build()
        {
            blob = MakeSprite("BallShadow", MakeBlobSprite(), -1);
            ring = MakeSprite("BallHeightRing", MakeRingSprite(), 0);
            blob.enabled = false;
            ring.enabled = false;
        }

        SpriteRenderer MakeSprite(string name, Sprite s, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lies flat on the ground
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            return sr;
        }

        // soft dark disc (1 world unit wide)
        static Sprite MakeBlobSprite()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(1f - r);
                    a = Mathf.Sqrt(a) * Mathf.Clamp01((1f - r) * 4f); // fairly solid in the middle, soft edge
                    px[y * n + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        // ring whose radius is about 0.46 of the sprite width, with a faint fill so it reads on any grass
        internal static Sprite MakeRingSprite()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float edge = Mathf.Clamp01(Mathf.Min(r - 52f, 62f - r) + 0.5f); // ring about 10 px thick
                    float fill = r < 52f ? 0.16f : 0f;
                    float a = Mathf.Max(edge, fill);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        void LateUpdate()
        {
            var b = match != null ? match.ball : null;
            if (b == null || b.holder != null || b.rb == null || b.rb.isKinematic)
            {
                blob.enabled = false;
                ring.enabled = false;
                return;
            }

            Vector3 p = b.transform.position;
            float h = p.y;
            Vector3 ground = new Vector3(p.x, GroundY, p.z);

            // shadow under the ball: strong and tight when low, fainter and a bit smaller when high
            float k = Mathf.Clamp01(h / 8f);
            float sr = Mathf.Lerp(0.34f, 0.24f, k);
            blob.enabled = true;
            blob.transform.position = ground;
            blob.transform.localScale = Vector3.one * (sr * 2f);
            blob.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.6f, 0.3f, k));

            // height ring
            float above = h - StickH;
            if (above <= 0f) { ring.enabled = false; return; }
            float R = Mathf.Lerp(RingMin, RingMax, Mathf.Clamp01(above / (RingFullH - StickH)));
            float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(above / FadeBand));
            ring.enabled = true;
            ring.transform.position = ground + Vector3.up * 0.01f;
            ring.transform.localScale = Vector3.one * (R / 0.46f);
            ring.color = new Color(1f, 0.92f, 0.3f, 0.9f * alpha);
        }
    }
}
