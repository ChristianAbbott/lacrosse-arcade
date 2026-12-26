using UnityEngine;

namespace Crosse
{
    /// <summary>Flat rings on the grass: a small one in his own colour under each person's player, and a wider yellow one
    /// round whoever has the ball.</summary>
    public sealed class PlayerRings : MonoBehaviour
    {
        // ---- tuning (see TUNING.md)
        const float YourSize = 1.15f, CarrierSize = 1.75f, ScreenSize = 1.45f; // metres across
        const float GroundY = 0.05f;
        static readonly Color CarrierColor = new Color(1f, 0.9f, 0.1f, 0.95f);
        // one per player on the field online, by team and number; yellow is kept for the ball
        static readonly Color[] People =
        {
            new Color(0.2f, 0.85f, 1f), new Color(0.35f, 1f, 0.35f), Color.white, new Color(0.45f, 0.5f, 1f),
            new Color(0.2f, 1f, 0.8f), new Color(0.75f, 0.45f, 1f),
            new Color(1f, 0.35f, 0.75f), new Color(1f, 0.55f, 0.15f), new Color(1f, 0.25f, 0.25f), new Color(0.8f, 0.6f, 0.4f),
            new Color(1f, 0.7f, 0.75f), new Color(0.55f, 0.6f, 0.65f)
        };

        LacrosseMatch match;
        Sprite sprite;
        SpriteRenderer[] yours;
        SpriteRenderer carrier;

        public static Color ColorFor(Athlete a) { return LacrosseMatch.Online ? People[(a.team * 6 + a.index % 6) % People.Length] : People[0]; }

        public static void Create(LacrosseMatch m)
        {
            var go = new GameObject("PlayerRings");
            go.transform.SetParent(m.transform, false);
            go.AddComponent<PlayerRings>().match = m;
        }

        void LateUpdate()
        {
            if (yours == null)
            {
                if (match.athletes.Count == 0) return;
                sprite = MakeRing();
                yours = new SpriteRenderer[match.athletes.Count];
                for (int i = 0; i < yours.Length; i++) yours[i] = Make("PersonRing", YourSize);
                carrier = Make("CarrierRing", CarrierSize);
                carrier.color = CarrierColor;
            }
            if (match.Replaying) return; // the replay hides what is on the grass
            bool show = !LacrosseMatch.Sim && !match.Loading;
            for (int i = 0; i < yours.Length && i < match.athletes.Count; i++)
            {
                var a = match.athletes[i];
                bool on = show && !a.Out && match.IsPerson(a);
                Place(yours[i], a, on);
                if (on) yours[i].color = ColorFor(a);
            }
            var h = match.ball.holder;
            Place(carrier, h, show && h != null);
        }

        static void Place(SpriteRenderer r, Athlete a, bool on)
        {
            r.enabled = on;
            if (!on) return;
            Vector3 p = a.Pos;
            r.transform.position = new Vector3(p.x, GroundY, p.z);
        }

        /// <summary>The mark under a player who is setting a screen: a thin white ring, switched on and off by him.</summary>
        public static GameObject ScreenRing(Transform parent)
        {
            var go = new GameObject("ScreenRing");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * ScreenSize;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = MakeRing();
            r.color = new Color(1f, 1f, 1f, 0.7f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        SpriteRenderer Make(string name, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lies flat on the ground
            go.transform.localScale = Vector3.one * size;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        // a clean band one unit across, nothing inside it
        static Sprite MakeRing()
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
                    float a = Mathf.Clamp01(Mathf.Min(r - 54f, 63f - r) + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
    }
}
