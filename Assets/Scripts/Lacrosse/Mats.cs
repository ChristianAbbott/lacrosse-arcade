using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>Cached flat-colour materials and primitive helpers (programmer-art look, one fixed palette).</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Mats
    {
        static Shader shader;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Material Get(Color c, float smoothness = 0.15f)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + smoothness.ToString("F2");
            if (cache.TryGetValue(key, out var existing) && existing != null) return existing;

            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            var m = new Material(shader);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            cache[key] = m;
            return m;
        }

        static Material netMat;
        static Material overlayMat;

        /// <summary>White grid on transparent holes (alpha-clipped, two-sided) so the goal reads as a net.</summary>
        public static Material NetMat()
        {
            if (netMat != null) return netMat;

            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = (x < 3 || y < 3) ? new Color32(235, 238, 242, 255) : new Color32(0, 0, 0, 0);
            tex.SetPixels32(px);
            tex.Apply();

            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_AlphaClip"))
            {
                m.SetFloat("_AlphaClip", 1f);
                m.EnableKeyword("_ALPHATEST_ON");
                if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.5f);
            }
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f); // two-sided
            m.renderQueue = 2450;
            netMat = m;
            return m;
        }

        /// <summary>Unlit see-through material for aim reticles and guide lines.</summary>
        public static Material Overlay()
        {
            if (overlayMat != null) return overlayMat;
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            overlayMat = new Material(sh);
            return overlayMat;
        }

        public static GameObject Prim(PrimitiveType type, Transform parent, string name,
            Vector3 localPos, Vector3 localScale, Color color, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = Get(color);
            if (!collider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }
            return go;
        }

        // Fixed palette
        public static readonly Color Grass = new Color(0.22f, 0.55f, 0.25f);
        public static readonly Color GrassLight = new Color(0.27f, 0.62f, 0.29f);
        public static readonly Color Line = new Color(0.95f, 0.95f, 0.92f);
        public static readonly Color Crease = new Color(0.16f, 0.45f, 0.38f);
        public static readonly Color GoalPipe = new Color(1f, 0.45f, 0.1f);
        public static readonly Color Board =new Color(0.12f, 0.16f, 0.28f);
        public static readonly Color Net = new Color(0.85f, 0.87f, 0.9f);
        public static Color Blue { get { return TeamSetup.Home; } }     // team 0: your colour
        public static Color Orange { get { return TeamSetup.Away; } }   // team 1: the rival colour
        public static readonly Color Skin = new Color(0.95f, 0.78f, 0.62f);
        public static readonly Color Stick = new Color(0.9f, 0.9f, 0.85f);
        public static readonly Color BallColor = new Color(1f, 0.95f, 0.2f);
    }
}
