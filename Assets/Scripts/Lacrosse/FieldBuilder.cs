using UnityEngine;

namespace Crosse
{
    /// <summary>Builds the pitch, boards, creases and both goals out of primitives.</summary>
    public static class FieldBuilder
    {
        // Real goal: 6 ft x 6 ft (1.83 m) mouth. Wedge-shaped: tall at the front, coming down to a point on the ground at the back.
        // Real crease: 9 ft (2.74 m) radius circle around the goal.
        public const float GoalHalfW = 1.2f;       // 2.4 m wide ...
        // (keep GoalHeight equal to 2 x GoalHalfW so the mouth stays a true square)      // front mouth half-width
        public const float GoalHeight = 2.4f;     // ... and 2.4 m tall: square
        const float GoalDepth = 2.3f;        // from the goal line back to the point

        public static void Build(Transform root, LacrosseMatch match)
        {
            float hl = LacrosseMatch.HalfLen;
            float hw = LacrosseMatch.HalfWid;
            root.gameObject.AddComponent<Surroundings>(); // the bleachers, trees and so on are solid to the ball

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

        /// <summary>What the ball hits: a post or the crossbar. GoalNet draws the pipe.</summary>
        static void Pipe(Transform parent, Vector3 a, Vector3 b, float thick)
        {
            Vector3 d = b - a;
            var go = new GameObject("Pipe"); // Ball.cs knows it by this name
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (a + b) * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, d.normalized);
            go.transform.localScale = new Vector3(thick, thick, d.magnitude);
            go.AddComponent<BoxCollider>();
        }

        /// <summary>What the ball hits: one flat side of the net, solid from both sides. GoalNet draws the net itself.</summary>
        static void NetPanel(Transform parent, string name, Vector3 a, Vector3 b, Vector3 c)
        {
            var mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = new[] { a, b, c, a, b, c };
            mesh.triangles = new[] { 0, 1, 2, 3, 5, 4 };
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static void BuildGoal(Transform root, LacrosseMatch match, int defendingTeam, int side)
        {
            var g = new GameObject("Goal_Team" + defendingTeam).transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(0f, 0f, side * LacrosseMatch.GoalZ);

            float w = GoalHalfW;
            float h = GoalHeight;
            float t = 0.09f;
            float by = 0.04f;           // the pipes start just above the grass

            Vector3 topL = new Vector3(-w, h, 0f);
            Vector3 topR = new Vector3(w, h, 0f);
            Vector3 point = new Vector3(0f, 0f, GoalDepth * side); // everything comes together here

            // solid: two posts, the crossbar, and three triangles of net
            Pipe(g, new Vector3(-w, by, 0f), topL, t);
            Pipe(g, new Vector3(w, by, 0f), topR, t);
            Pipe(g, topL, topR, t);
            NetPanel(g, "NetLeft", new Vector3(-w, 0f, 0f), topL, point);
            NetPanel(g, "NetRight", new Vector3(w, 0f, 0f), topR, point);
            NetPanel(g, "NetBack", topL, topR, point);

            // what you see
            GoalNet.Attach(g.gameObject, match, side, w, h, GoalDepth);

            // --- scoring ---------------------------------------------------------------------------------------
            var goal = g.gameObject.AddComponent<Goal>();
            goal.match = match;
            goal.defendingTeam = defendingTeam;
            goal.side = side;
            goal.halfW = w;
            goal.backHalfW = 0f; // a point
            goal.height = h;
            goal.depth = GoalDepth;
        }
    }
}
