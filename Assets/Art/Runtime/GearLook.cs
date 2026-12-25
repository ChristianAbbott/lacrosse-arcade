using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>The small cel shade on the stick and the ball: stepped light, a hard glint and a dark outline. Looks only.
    /// If a shader is missing the caller keeps its earlier material.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class GearLook
    {
        // ---- tuning (see TUNING.md)
        const float StickOutline = 0.009f, BallOutline = 0.013f; // metres

        static Material[] stick, ball;

        static Shader Find(string name)
        {
            var s = Resources.Load<Shader>("Art/" + name);
            return s != null && s.isSupported ? s : null;
        }

        static Material[] Make(float width, bool fromMesh)
        {
            Shader toon = Find("GearToon"), line = Find("GearOutline");
            if (toon == null || line == null) return null;
            var a = new Material(toon) { name = "Gear toon" };
            var b = new Material(line) { name = "Gear outline" };
            a.SetFloat("_UseMeshColor", fromMesh ? 1f : 0f);
            b.SetFloat("_Width", width);
            b.SetFloat("_FromUV", fromMesh ? 1f : 0f);
            return new[] { a, b };
        }

        /// <summary>For a stick mesh that went through Outlined: the stick, then its outline. Null = not available.</summary>
        internal static Material[] Stick()
        {
            if (stick == null || stick[0] == null) stick = Make(StickOutline, true);
            return stick;
        }

        /// <summary>For the ball: the ball, then its outline (the same mesh drawn twice). Null = not available.</summary>
        internal static Material[] Ball(Color color)
        {
            if (ball == null || ball[0] == null) ball = Make(BallOutline, false);
            if (ball != null) { ball[0].SetColor("_Tint", color); ball[0].SetFloat("_Glint", 0.75f); ball[0].SetFloat("_GlintSize", 0.06f); }
            return ball;
        }

        /// <summary>Adds the outline to a stick mesh as a second part: the head's plastic, the shaft and the tape. The strings
        /// are too thin for one. Call before the gear colours are painted on.</summary>
        internal static void Outlined(Mesh mesh)
        {
            if (mesh == null || mesh.subMeshCount != 1) return;
            Vector3[] v = mesh.vertices, n = mesh.normals;
            Color32[] c = mesh.colors32;
            if (n.Length != v.Length || c.Length != v.Length) return;

            // the approved stick files are stored inside out, so the light fell on the wrong side of them
            int[] all = mesh.triangles;
            if (InsideOut(v, all))
            {
                for (int i = 0; i < all.Length; i += 3) (all[i], all[i + 1]) = (all[i + 1], all[i]);
                for (int i = 0; i < n.Length; i++) n[i] = -n[i];
                mesh.normals = n;
            }

            // one shared direction per corner, or the outline splits open at hard edges
            var sum = new Dictionary<Vector3Int, Vector3>();
            for (int i = 0; i < v.Length; i++)
            {
                if (!Solid(c[i], v[i])) continue;
                var key = Vector3Int.RoundToInt(v[i] * 1000f);
                sum.TryGetValue(key, out var s);
                sum[key] = s + n[i];
            }
            var hull = new List<Vector3>(v.Length);
            for (int i = 0; i < v.Length; i++)
                hull.Add(sum.TryGetValue(Vector3Int.RoundToInt(v[i] * 1000f), out var s) && s.sqrMagnitude > 1e-6f ? s.normalized : n[i]);
            var line = new List<int>();
            for (int i = 0; i < all.Length; i += 3)
            {
                int x = all[i], y = all[i + 1], z = all[i + 2];
                if (Solid(c[x], v[x]) && Solid(c[y], v[y]) && Solid(c[z], v[z])) { line.Add(x); line.Add(y); line.Add(z); }
            }
            if (line.Count == 0) return;
            mesh.SetUVs(1, hull);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(all, 0);
            mesh.SetTriangles(line, 1);
        }

        static bool InsideOut(Vector3[] v, int[] t)
        {
            double volume = 0;
            for (int i = 0; i < t.Length; i += 3) volume += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]]));
            return volume < 0;
        }

        static bool Solid(Color32 c, Vector3 at) { return c.r > 180 || at.y < -.2f; }
    }
}
