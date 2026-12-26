using UnityEngine;

namespace Crosse
{
    /// <summary>Builds the pitch, boards, creases and both goals out of primitives.</summary>
    public static class FieldBuilder
    {
        // Real goal: 6 ft x 6 ft (1.83 m) mouth. Wedge-shaped: tall at the front, sloping down to a narrow base at the back.
        // Real crease: 9 ft (2.74 m) radius circle around the goal.
        public const float GoalHalfW = 1.2f;       // 2.4 m wide ...
        // (keep GoalHeight equal to 2 x GoalHalfW so the mouth stays a true square)      // front mouth half-width
        public const float GoalHeight = 2.4f;     // ... and 2.4 m tall: square
        const float GoalDepth = 2.3f;        // ground base length, front to back
        const float GoalBackHalfW = 0.45f;    // the back "pinches" in to this half-width

        public static void Build(Transform root, LacrosseMatch match)
        {
            float hl = LacrosseMatch.HalfLen;
            float hw = LacrosseMatch.HalfWid;

            // ground (top surface at y = 0)
            Mats.Prim(PrimitiveType.Cube, root, "Ground", new Vector3(0f, -0.5f, 0f),
                new Vector3(hw * 2f + 12f, 1f, hl * 2f + 12f), Mats.Grass, true);

            // mowing stripes
            int stripes = 16;
            float sl = hl * 2f / stripes;
            for (int i = 0; i < stripes; i++)
            {
                if (i % 2 == 0) continue;
                Mats.Prim(PrimitiveType.Cube, root, "Stripe", new Vector3(0f, 0.01f, -hl + sl * 0.5f + sl * i),
                    new Vector3(hw * 2f, 0.02f, sl), Mats.GrassLight, false);
            }

            // sky + haze so the field doesn't end at a hard edge
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.78f, 0.95f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 260f;

            // dark apron just outside the lines, so the playing surface stands out
            Mats.Prim(PrimitiveType.Cube, root, "ApronL", new Vector3(-hw - 2.2f, 0.005f, 0f), new Vector3(4.4f, 0.01f, hl * 2f + 8.8f), new Color(0.17f, 0.45f, 0.21f), false);
            Mats.Prim(PrimitiveType.Cube, root, "ApronR", new Vector3(hw + 2.2f, 0.005f, 0f), new Vector3(4.4f, 0.01f, hl * 2f + 8.8f), new Color(0.17f, 0.45f, 0.21f), false);
            Mats.Prim(PrimitiveType.Cube, root, "ApronN", new Vector3(0f, 0.005f, hl + 2.2f), new Vector3(hw * 2f, 0.01f, 4.4f), new Color(0.17f, 0.45f, 0.21f), false);
            Mats.Prim(PrimitiveType.Cube, root, "ApronS", new Vector3(0f, 0.005f, -hl - 2.2f), new Vector3(hw * 2f, 0.01f, 4.4f), new Color(0.17f, 0.45f, 0.21f), false);

            // stands along both sidelines: stepped risers with a coloured crowd, plus low ad boards behind the end lines
            var rng = new System.Random(7);
            Color riser = new Color(0.24f, 0.25f, 0.28f);
            Color[] crowd = {
                new Color(0.9f, 0.3f, 0.25f), new Color(0.25f, 0.5f, 0.95f), new Color(0.95f, 0.85f, 0.3f),
                new Color(0.95f, 0.95f, 0.95f), new Color(0.3f, 0.75f, 0.45f), new Color(0.9f, 0.5f, 0.15f), new Color(0.5f, 0.35f, 0.8f) };
            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = 0; row < 4; row++)
                {
                    float x = side * (hw + 7f + row * 1.6f);
                    float top = 0.9f + row * 0.9f;
                    Mats.Prim(PrimitiveType.Cube, root, "Riser", new Vector3(x, top * 0.5f, 0f), new Vector3(1.6f, top, hl * 2f + 10f), riser, false);
                    float len = hl * 2f + 10f;
                    int bands = Mathf.RoundToInt(len / 2.2f);
                    for (int bnd = 0; bnd < bands; bnd++)
                    {
                        float z = -len * 0.5f + (bnd + 0.5f) * (len / bands);
                        Color cc = crowd[rng.Next(crowd.Length)];
                        Mats.Prim(PrimitiveType.Cube, root, "Fans", new Vector3(x, top + 0.38f, z), new Vector3(0.7f, 0.76f, len / bands * 0.85f), cc, false);
                        Mats.Prim(PrimitiveType.Sphere, root, "FanHeads", new Vector3(x, top + 0.95f, z), new Vector3(0.5f, 0.45f, len / bands * 0.7f), Mats.Skin, false);
                    }
                }
            }
            for (int e = -1; e <= 1; e += 2)
            {
                Mats.Prim(PrimitiveType.Cube, root, "AdBoard", new Vector3(0f, 0.5f, e * (hl + 6f)), new Vector3(hw * 2f + 6f, 1f, 0.3f), new Color(0.1f, 0.18f, 0.35f), false);
                Mats.Prim(PrimitiveType.Cube, root, "AdStripe", new Vector3(0f, 0.55f, e * (hl + 5.83f)), new Vector3(hw * 2f + 6f, 0.25f, 0.05f), new Color(1f, 0.85f, 0.2f), false);
            }

            // corner pylons
            for (int cx = -1; cx <= 1; cx += 2)
                for (int cz = -1; cz <= 1; cz += 2)
                    Mats.Prim(PrimitiveType.Cylinder, root, "Pylon", new Vector3(cx * hw, 0.45f, cz * hl), new Vector3(0.18f, 0.45f, 0.18f), new Color(1f, 0.5f, 0.1f), false);

            // midfield line + center dot
            Mats.Prim(PrimitiveType.Cube, root, "MidLine", new Vector3(0f, 0.03f, 0f), new Vector3(hw * 2f, 0.02f, 0.2f), Mats.Line, false);
            Mats.Prim(PrimitiveType.Cylinder, root, "CenterDot", new Vector3(0f, 0.03f, 0f), new Vector3(1f, 0.005f, 1f), Mats.Line, false);

            // creases: full circle around each goal (outline disc + slightly smaller shaded disc on top)
            float r = LacrosseMatch.CreaseR;
            for (int s = -1; s <= 1; s += 2)
            {
                float gz = s * LacrosseMatch.GoalZ;
                Mats.Prim(PrimitiveType.Cylinder, root, "CreaseLine", new Vector3(0f, 0.035f, gz), new Vector3(r * 2f, 0.005f, r * 2f), Mats.Line, false);
                Mats.Prim(PrimitiveType.Cylinder, root, "CreaseFill", new Vector3(0f, 0.04f, gz), new Vector3(r * 2f - 0.28f, 0.005f, r * 2f - 0.28f), Mats.Crease, false);
            }

            // PLL-style white lines, no boards: sidelines, end lines, restraining lines, wing lines, goal lines
            float lw = 0.22f;
            Line(root, -hw, -hl, hw, -hl, lw);
            Line(root, -hw, hl, hw, hl, lw);
            Line(root, -hw, -hl, -hw, hl, lw);
            Line(root, hw, -hl, hw, hl, lw);
            // two-point arch: a semicircle around each goal, with lines running back to the end line (PLL Championship Series)
            float R = LacrosseMatch.ArchR;
            for (int e = -1; e <= 1; e += 2)
            {
                float gz = e * LacrosseMatch.GoalZ;
                Line(root, -R, gz, -R, e * hl, lw);
                Line(root, R, gz, R, e * hl, lw);
                int seg = 28;
                Vector2 prev = Vector2.zero;
                for (int i = 0; i <= seg; i++)
                {
                    float th = Mathf.Lerp(-90f, 90f, i / (float)seg) * Mathf.Deg2Rad;
                    Vector2 q = new Vector2(R * Mathf.Sin(th), gz - e * R * Mathf.Cos(th));
                    if (i > 0) Line(root, prev.x, prev.y, q.x, q.y, lw);
                    prev = q;
                }
            }
            // midfield circle
            {
                int seg = 24;
                float mr = 3f;
                Vector2 prev = Vector2.zero;
                for (int i = 0; i <= seg; i++)
                {
                    float th = i / (float)seg * Mathf.PI * 2f;
                    Vector2 q = new Vector2(mr * Mathf.Cos(th), mr * Mathf.Sin(th));
                    if (i > 0) Line(root, prev.x, prev.y, q.x, q.y, lw * 0.8f);
                    prev = q;
                }
            }
            // center X
            Line(root, -0.6f, -0.6f, 0.6f, 0.6f, lw);
            Line(root, -0.6f, 0.6f, 0.6f, -0.6f, lw);

            // Flat ground has nothing to throw a shadow on but itself. When it did, the grass was half shaded, more or less so
            // depending on how fine the shadows are there, and that changes at a set distance from the camera: a huge faint
            // circle that followed your player.
            foreach (Transform child in root)
            {
                var flat = child.GetComponent<Renderer>();
                if (flat != null && flat.bounds.max.y < 0.1f) flat.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // goals: team 0 defends the -Z goal, team 1 defends the +Z goal
            BuildGoal(root, match, 0, -1);
            BuildGoal(root, match, 1, 1);
        }

        static void Line(Transform root, float x0, float z0, float x1, float z1, float width)
        {
            Vector3 a = new Vector3(x0, 0.03f, z0);
            Vector3 b = new Vector3(x1, 0.03f, z1);
            Vector3 d = b - a;
            var go = Mats.Prim(PrimitiveType.Cube, root, "Line", (a + b) * 0.5f, new Vector3(width, 0.02f, d.magnitude + width), Mats.Line, false);
            go.transform.localRotation = Quaternion.LookRotation(d.normalized);
        }

        /// <summary>A cube stretched between two local points (used for goal pipes).</summary>
        static void Pipe(Transform parent, Vector3 a, Vector3 b, float thick, Color c, bool collider)
        {
            Vector3 d = b - a;
            var go = Mats.Prim(PrimitiveType.Cube, parent, "Pipe", (a + b) * 0.5f,
                new Vector3(thick, thick, d.magnitude), c, collider);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, d.normalized);
        }

        /// <summary>
        /// A flat net panel as a double-sided mesh (visible and solid from both sides). UVs are generated in metres
        /// from the panel's own plane so the net grid has the same hole size on every panel.
        /// </summary>
        static void NetPanel(Transform parent, string name, Vector3[] verts, int[] tris)
        {
            const float cell = 0.1f; // net hole size in metres
            int n = verts.Length;

            Vector3 uAxis = (verts[1] - verts[0]).normalized;
            Vector3 normal = Vector3.Cross(verts[1] - verts[0], verts[2] - verts[0]).normalized;
            Vector3 vAxis = Vector3.Cross(normal, uAxis);

            var v = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            for (int i = 0; i < n; i++)
            {
                Vector3 rel = verts[i] - verts[0];
                Vector2 q = new Vector2(Vector3.Dot(rel, uAxis), Vector3.Dot(rel, vAxis)) / cell;
                v[i] = verts[i];
                v[i + n] = verts[i];
                uv[i] = q;
                uv[i + n] = q;
            }

            var t = new int[tris.Length * 2];
            for (int i = 0; i < tris.Length; i += 3)
            {
                t[i] = tris[i]; t[i + 1] = tris[i + 1]; t[i + 2] = tris[i + 2];
                // reversed copy on the duplicated vertices
                t[tris.Length + i] = tris[i] + n;
                t[tris.Length + i + 1] = tris[i + 2] + n;
                t[tris.Length + i + 2] = tris[i + 1] + n;
            }

            var mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = t;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.NetMat();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static void BuildGoal(Transform root, LacrosseMatch match, int defendingTeam, int side)
        {
            var g = new GameObject("Goal_Team" + defendingTeam).transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(0f, 0f, side * LacrosseMatch.GoalZ);

            float w = GoalHalfW;
            float bw = GoalBackHalfW;
            float h = GoalHeight;
            float d = GoalDepth * side; // signed distance from the goal line to the back of the base
            float t = 0.09f;
            float tb = t * 0.8f;
            float by = 0.04f;           // base pipes sit just above the grass
            Color pc = Mats.GoalPipe;

            // corner points (local to the goal)
            Vector3 frontBL = new Vector3(-w, by, 0f);
            Vector3 frontBR = new Vector3(w, by, 0f);
            Vector3 frontTL = new Vector3(-w, h, 0f);
            Vector3 frontTR = new Vector3(w, h, 0f);
            Vector3 backL = new Vector3(-bw, by, d);   // the back is pinched in
            Vector3 backR = new Vector3(bw, by, d);

            // --- frame -------------------------------------------------------------------------------------
            // front mouth: two posts + crossbar (solid)
            Pipe(g, frontBL, frontTL, t, pc, true);
            Pipe(g, frontBR, frontTR, t, pc, true);
            Pipe(g, frontTL, frontTR, t, pc, true);
            // base: across the front, then tapering back to the narrow rear bar
            Pipe(g, frontBL, frontBR, tb, pc, false);
            Pipe(g, frontBL, backL, tb, pc, false);
            Pipe(g, frontBR, backR, tb, pc, false);
            Pipe(g, backL, backR, tb, pc, false);
            // sloping top rails: crossbar corners down to the rear corners
            Pipe(g, frontTL, backL, tb, pc, false);
            Pipe(g, frontTR, backR, tb, pc, false);

            // --- net: two triangular sides + a sloping, tapering back -------------------------------------------
            NetPanel(g, "NetLeft",
                new[] { new Vector3(-w, 0f, 0f), frontTL, new Vector3(-bw, 0f, d) },
                new[] { 0, 1, 2 });
            NetPanel(g, "NetRight",
                new[] { new Vector3(w, 0f, 0f), frontTR, new Vector3(bw, 0f, d) },
                new[] { 0, 1, 2 });
            // trapezoid: full width along the crossbar, narrowing to the rear bar
            NetPanel(g, "NetBack",
                new[] { frontTL, frontTR, new Vector3(bw, 0f, d), new Vector3(-bw, 0f, d) },
                new[] { 0, 1, 2, 0, 2, 3 });

            // --- scoring ---------------------------------------------------------------------------------------
            var goal = g.gameObject.AddComponent<Goal>();
            goal.match = match;
            goal.defendingTeam = defendingTeam;
            goal.side = side;
            goal.halfW = w;
            goal.backHalfW = bw;
            goal.height = h;
            goal.depth = GoalDepth;
        }
    }
}
