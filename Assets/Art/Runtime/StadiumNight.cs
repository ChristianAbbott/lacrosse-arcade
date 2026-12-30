using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Crosse
{
    /// <summary>
    /// The night game on the Woodland field: four light towers, their light on everything, a night sky, a lit snack bar and the
    /// soft shadows three of the towers throw behind each player (the fourth throws the real one). Looks only: no colliders, no
    /// match state. WoodlandFieldPreview owns it. A day game never builds it, and the shaders skip it while _StadiumNight is 0.
    /// The light itself is in StadiumNight.hlsl.
    /// </summary>
    internal sealed class StadiumNight
    {
        // ---- tuning (see TUNING.md)
        const float Tall = 13f, Outside = 8.2f, Along = 1f; // m: lamp height, how far outside the sideline, share of the half length
        const float Clearing = 6.5f;                           // m: no tree this close to a tower at night
        const float Falloff = 900f;                            // m2: bigger = more even light
        const float Brightness = 0.88f;                        // average light on the pitch; 1 is about a day game
        const float RealShadow = 0.42f, SoftShadow = 0.95f;    // how dark: the real shadow, and the other towers' soft ones
        const float LongestShadow = 4.2f, Figure = 2.1f;       // m: longest soft shadow, how tall a player counts as
        const float ShadowY = 0.075f;                          // just over the grass
        static readonly Color Fog = new Color(0.022f, 0.036f, 0.075f);
        static readonly Color Ambient = new Color(0.44f, 0.48f, 0.60f);
        static readonly Color Key = new Color(1f, 0.985f, 0.94f);
        const float KeyLight = 1.15f;

        const int Towers = 4, KeyTower = 0; // tower 0 is on the scorer's side by the goal you defend: its shadow is the real one
        static readonly int NightId = Shader.PropertyToID("_StadiumNight"), LampId = Shader.PropertyToID("_StadiumLamp"),
                            AimId = Shader.PropertyToID("_StadiumAim"), WarmId = Shader.PropertyToID("_StadiumWarm");
        static readonly Color32 Pole = new Color32(116, 126, 134, 255), Dark = new Color32(40, 46, 54, 255), Foot = new Color32(123, 128, 117, 255);

        readonly GameObject root;
        readonly GameObject hutGlow;
        readonly Vector4[] lamps = new Vector4[Towers], aims = new Vector4[Towers];
        readonly Vector4 warm;
        readonly Mesh shadows;
        readonly List<Vector3> at = new();
        readonly List<Color> tint = new();
        readonly List<Vector2> uv = new();
        readonly List<Vector3> shape = new();
        readonly List<int> tri = new();
        readonly Light sun;
        readonly Material sky;
        readonly List<MeshRenderer> trees;

        // what the day looked like, to put it back
        readonly Quaternion sunTurn;
        readonly Color sunColor, fog, ambient;
        readonly float sunLight, fogStart, fogEnd;

        /// <summary>The player asked for a night game (menu).</summary>
        internal static bool Wanted { get { return GameSettings.NightGame; } }

        /// <summary>Everything drawn from here on is a day game again. Also for the menus, which show a player without a field.</summary>
        internal static void Daylight() { Shader.SetGlobalVector(NightId, Vector4.zero); }

        /// <summary>Null when the glow shader is missing: the field then stays a day field.</summary>
        internal static StadiumNight Create(Transform parent, LacrosseMatch match, float hw, float hl, Material solid, Material sky,
            Transform hut, List<MeshRenderer> trees, List<Mesh> meshes, List<Material> materials)
        {
            var shader = Resources.Load<Shader>("Art/StadiumGlow");
            var sun = match.GetComponentInChildren<Light>();
            if (shader == null || !shader.isSupported || sun == null || sky == null) return null;
            var glow = new Material(shader) { name = "Stadium glow" };
            materials.Add(glow);
            return new StadiumNight(parent, sun, hw, hl, solid, glow, sky, hut, trees, meshes);
        }

        StadiumNight(Transform parent, Light sun, float hw, float hl, Material solid, Material glow, Material sky, Transform hut,
            List<MeshRenderer> trees, List<Mesh> meshes)
        {
            this.sun = sun; this.sky = sky; this.trees = trees;
            sunTurn = sun.transform.rotation; sunColor = sun.color; sunLight = sun.intensity;
            fog = RenderSettings.fogColor; fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance;
            ambient = RenderSettings.ambientLight;

            root = new GameObject("Stadium lights (visual only)");
            root.transform.SetParent(parent, false);
            var steel = new WoodlandCommunityProps.Builder();
            for (int i = 0; i < Towers; i++)
            {
                float x = i < 2 ? -1f : 1f, z = i % 2 == 0 ? -1f : 1f;
                var foot = new Vector3(x * (hw + Outside), 0f, z * hl * Along);
                var head = foot + Vector3.up * Tall;
                var target = new Vector3(x * -hw * 0.05f, 0f, z * hl * 0.30f);
                Vector3 aim = (target - head).normalized;
                lamps[i] = new Vector4(head.x, head.y, head.z, 1f);
                aims[i] = new Vector4(aim.x, aim.y, aim.z, Falloff);
                Tower(steel, foot, head, aim);
                Beam(head, target, aim);
            }
            Even(hw, hl);
            Place(root.transform, "Light towers", Bake("Light towers", steel, meshes), solid);
            Place(root.transform, "Lamp glow", Finish("Lamp glow", meshes), glow);

            if (hut != null)
            {
                Snacks();
                hutGlow = Place(hut, "Snack bar lamps", Finish("Snack bar lamps", meshes), glow);
                Vector3 lamp = hut.TransformPoint(new Vector3(0f, 2.0f, 2.1f));
                warm = new Vector4(lamp.x, lamp.y, lamp.z, 8.5f);
            }

            shadows = new Mesh { name = "Tower shadows" };
            shadows.MarkDynamic();
            meshes.Add(shadows);
            Place(root.transform, "Tower shadows", shadows, glow);

            // lamps and aims are measured from the field's own middle
            Vector3 origin = parent.position;
            for (int i = 0; i < Towers; i++) lamps[i] += new Vector4(origin.x, origin.y, origin.z, 0f);
            sky.SetFloat("_Night", 1f);
            foreach (var tree in trees)
            {
                tree.shadowCastingMode = ShadowCastingMode.Off; // they stand behind the lights
                Vector3 t = tree.transform.position;
                for (int i = 0; i < Towers; i++)
                    if (new Vector2(t.x - lamps[i].x, t.z - lamps[i].z).magnitude < Clearing) tree.enabled = false;
            }
        }

        // Shadow and light settings are set every frame, so nothing else that touches them (a menu preview, a second match) can leave them wrong.
        internal void Tick(LacrosseMatch match)
        {
            Shader.SetGlobalVector(NightId, new Vector4(1f, RealShadow, 0f, 0f));
            Shader.SetGlobalVectorArray(LampId, lamps);
            Shader.SetGlobalVectorArray(AimId, aims);
            Shader.SetGlobalVector(WarmId, warm);
            Vector3 from = aims[KeyTower];
            sun.transform.rotation = Quaternion.Euler(38f, Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg, 0f);
            sun.color = Key;
            sun.intensity = KeyLight;
            RenderSettings.fogColor = Fog;
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 170f;
            RenderSettings.ambientLight = Ambient;
            Shadows(match);
        }

        /// <summary>Back to day, on the spot.</summary>
        internal void Remove()
        {
            Daylight();
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientLight = ambient;
            if (sun != null) { sun.transform.rotation = sunTurn; sun.color = sunColor; sun.intensity = sunLight; }
            if (sky != null) sky.SetFloat("_Night", 0f);
            foreach (var tree in trees) if (tree != null) { tree.shadowCastingMode = ShadowCastingMode.On; tree.enabled = true; }
            if (hutGlow != null) Object.Destroy(hutGlow);
            if (root != null) Object.Destroy(root);
        }

        // ---------------------------------------------------------------- light

        // One tower's light on flat ground. The same sum as StadiumLevel in StadiumNight.hlsl.
        float Level(int i, Vector3 p)
        {
            Vector3 to = (Vector3)lamps[i] - p;
            float d2 = to.sqrMagnitude;
            Vector3 dir = to / Mathf.Sqrt(Mathf.Max(d2, 0.01f));
            float t = Mathf.Clamp01((-Vector3.Dot(dir, (Vector3)aims[i]) - 0.45f) / 0.48f);
            return t * t * (3f - 2f * t) * lamps[i].w / (d2 + aims[i].w) * Mathf.Clamp01(dir.y);
        }

        // Every field size gets the same average light.
        void Even(float hw, float hl)
        {
            float sum = 0f;
            int n = 0;
            for (float x = -hw; x <= hw; x += hw * 0.25f)
                for (float z = -hl; z <= hl; z += hl * 0.25f, n++)
                    for (int i = 0; i < Towers; i++) sum += Level(i, new Vector3(x, 0f, z));
            for (int i = 0; i < Towers; i++) lamps[i].w = Brightness * n / Mathf.Max(sum, 1e-6f);
        }

        void Shadows(LacrosseMatch match)
        {
            Clear();
            Vector3 origin = root.transform.position;
            foreach (var a in match.athletes)
            {
                if (a == null || a.Out || a.facingRoot == null || !a.gameObject.activeInHierarchy) continue;
                Vector3 feet = a.facingRoot.position;
                feet.y = origin.y;
                float all = 0f;
                for (int i = 0; i < Towers; i++) all += Level(i, feet);
                if (all < 0.05f) continue;
                for (int i = 0; i < Towers; i++)
                {
                    if (i == KeyTower) continue;
                    Vector3 away = feet - (Vector3)lamps[i];
                    float drop = -away.y;
                    away.y = 0f;
                    float length = Mathf.Min(LongestShadow, Figure * away.magnitude / (drop - Figure));
                    away.Normalize();
                    var side = new Vector3(away.z, 0f, -away.x) * 0.62f;
                    Vector3 p = feet - origin + Vector3.up * ShadowY - away * 0.12f, q = p + away * length;
                    Quad(p - side, p + side, q + side * 1.1f, q - side * 1.1f, Vector3.up, new Color(0f, 0f, 0f, SoftShadow * Level(i, feet) / all), 3f);
                }
            }
            shadows.Clear();
            Fill(shadows);
        }

        // ---------------------------------------------------------------- towers

        void Tower(WoodlandCommunityProps.Builder b, Vector3 foot, Vector3 head, Vector3 aim)
        {
            var ahead = new Vector3(aim.x, 0f, aim.z).normalized;
            var turn = Quaternion.LookRotation(ahead);
            var tilt = Quaternion.LookRotation(aim);
            // an eight-sided pole in three lengths, thinner toward the top
            b.RotatedBox(foot + Vector3.up * 0.35f, new Vector3(1.5f, 0.9f, 1.5f), turn, Foot);
            float[] ends = { 0.7f, 6.2f, 11.6f, head.y + 1.1f }, thick = { 0.50f, 0.40f, 0.30f };
            for (int s = 0; s < 3; s++)
            {
                var mid = foot + Vector3.up * (ends[s] + ends[s + 1]) * 0.5f;
                var size = new Vector3(thick[s], ends[s + 1] - ends[s], thick[s] * 0.42f);
                for (int k = 0; k < 4; k++) b.RotatedBox(mid, size, turn * Quaternion.Euler(0f, 45f * k, 0f), Pole);
            }
            for (float y = 7f; y < head.y - 2f; y += 0.55f) b.RotatedBox(foot + Vector3.up * y - ahead * 0.26f, new Vector3(0.42f, 0.05f, 0.05f), turn, Dark); // rungs
            // the rack: three rows of five lamps
            Vector3 rack = head + ahead * 0.45f;
            foreach (float x in new[] { -1.55f, 1.55f }) b.RotatedBox(rack + turn * new Vector3(x, 0f, -0.12f), new Vector3(0.12f, 2.9f, 0.12f), turn, Pole);
            var glare = new Color(1f, 0.97f, 0.88f);
            for (int row = -1; row <= 1; row++)
            {
                b.RotatedBox(rack + Vector3.up * row * 1.02f + turn * new Vector3(0f, 0f, -0.05f), new Vector3(4.7f, 0.13f, 0.13f), turn, Pole);
                b.RotatedBox(rack + Vector3.up * row * 1.02f - ahead * 0.24f, new Vector3(0.24f, 0.16f, 0.42f), turn, Pole);
                for (int col = -2; col <= 2; col++)
                {
                    Vector3 lamp = rack + turn * new Vector3(col * 0.95f, row * 1.02f, 0.28f);
                    b.RotatedBox(lamp, new Vector3(0.78f, 0.74f, 0.40f), tilt, Dark);
                    b.RotatedBox(lamp + tilt * new Vector3(0f, 0.40f, 0.30f), new Vector3(0.82f, 0.05f, 0.42f), tilt, Dark); // visor
                    Face(lamp + aim * 0.215f, tilt, 0.32f, glare * 1.35f);
                    Halo(lamp + aim * 0.25f, aim, 1.15f, glare * 0.42f);
                }
            }
            Halo(rack + aim * 0.4f, aim, 9.5f, new Color(0.62f, 0.72f, 0.88f) * 0.42f);
        }

        // The faint shaft of lit air in front of a rack: an open cone.
        void Beam(Vector3 head, Vector3 target, Vector3 aim)
        {
            const int sides = 20;
            var q = Quaternion.LookRotation(aim);
            float length = Mathf.Min((target - head).magnitude * 0.92f, 34f);
            Color c = new Color(0.55f, 0.66f, 0.85f) * 0.085f;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Spoke(i, sides), b = Spoke(i + 1, sides);
                int k = at.Count;
                foreach (Vector3 e in new[] { a, b })
                {
                    Vertex(head + q * new Vector3(e.x * 2.1f, e.y * 1.3f, 0f), q * e, c, new Vector2(0f, 0f), new Vector3(0f, 0f, 2f));
                    Vertex(head + aim * length + q * (e * 9f), q * e, c, new Vector2(0f, 1f), new Vector3(0f, 0f, 2f));
                }
                tri.Add(k); tri.Add(k + 1); tri.Add(k + 3); tri.Add(k); tri.Add(k + 3); tri.Add(k + 2);
            }
        }

        static Vector3 Spoke(int i, int of)
        {
            float a = i * Mathf.PI * 2f / of;
            return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
        }

        // ---------------------------------------------------------------- snack bar (in the hut's own space: +Z is the counter)

        void Snacks()
        {
            var warmth = new Color(1f, 0.66f, 0.28f);
            // the room behind the counter
            Quad(new Vector3(-1.0f, 1.03f, 0.83f), new Vector3(1.0f, 1.03f, 0.83f), new Vector3(1.0f, 1.80f, 0.83f), new Vector3(-1.0f, 1.80f, 0.83f), Vector3.forward, warmth * 0.62f, 0f);
            Halo(new Vector3(0f, 1.45f, 1.35f), Vector3.forward, 2.6f, warmth * 0.24f);
            // bulbs along the front of the roof
            for (int i = 0; i <= 8; i++)
            {
                float x = -2.2f + i * 0.55f;
                var bulb = new Vector3(x, 2.10f - 0.07f * Mathf.Sin(i * Mathf.PI * 0.5f) * Mathf.Sin(i * Mathf.PI * 0.5f), 1.50f);
                Face(bulb, Quaternion.identity, 0.055f, new Color(1f, 0.86f, 0.55f) * 1.3f);
                Halo(bulb, Vector3.forward, 0.42f, warmth * 0.55f);
            }
        }

        // ---------------------------------------------------------------- meshes

        void Face(Vector3 p, Quaternion q, float r, Color c)
        {
            int k = at.Count;
            for (int i = 0; i < 8; i++) Vertex(p + q * (Spoke(i, 8) * r), q * Vector3.forward, c, Vector2.zero, Vector3.zero);
            for (int i = 1; i < 7; i++) { tri.Add(k); tri.Add(k + i); tri.Add(k + i + 1); }
        }

        void Halo(Vector3 p, Vector3 toward, float r, Color c)
        {
            int k = at.Count;
            foreach (var o in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) })
                Vertex(p, toward, c, o, new Vector3(o.x * r, o.y * r, 1f));
            Two(k);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color, float kind)
        {
            int k = at.Count;
            var s = new Vector3(0f, 0f, kind);
            Vertex(a, normal, color, new Vector2(-1f, 0f), s); Vertex(b, normal, color, new Vector2(1f, 0f), s);
            Vertex(c, normal, color, new Vector2(1f, 1f), s); Vertex(d, normal, color, new Vector2(-1f, 1f), s);
            Two(k);
        }

        void Two(int k) { tri.Add(k); tri.Add(k + 1); tri.Add(k + 2); tri.Add(k); tri.Add(k + 2); tri.Add(k + 3); }

        readonly List<Vector3> facing = new();
        void Vertex(Vector3 p, Vector3 n, Color c, Vector2 t, Vector3 s) { at.Add(p); facing.Add(n); tint.Add(c); uv.Add(t); shape.Add(s); }
        void Clear() { at.Clear(); facing.Clear(); tint.Clear(); uv.Clear(); shape.Clear(); tri.Clear(); }

        void Fill(Mesh m)
        {
            m.SetVertices(at); m.SetNormals(facing); m.SetColors(tint); m.SetUVs(0, uv); m.SetUVs(1, shape);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            var b = m.bounds;
            b.Expand(20f); // halos grow in the shader
            m.bounds = b;
        }

        Mesh Finish(string name, List<Mesh> meshes)
        {
            var m = new Mesh { name = name };
            meshes.Add(m);
            Fill(m);
            Clear();
            return m;
        }

        static Mesh Bake(string name, WoodlandCommunityProps.Builder b, List<Mesh> meshes)
        {
            var m = new Mesh { name = name };
            meshes.Add(m);
            m.SetVertices(b.vertices); m.SetColors(b.colors); m.SetTriangles(b.indices, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static GameObject Place(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = ApprovedArtMesh.Place(name, parent, mesh, material);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
    }
}
