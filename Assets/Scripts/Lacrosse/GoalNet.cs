using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The goal you see: round pipes, a flat base that runs back to a point, and a net that hangs from them and gives when the
    /// ball goes into it. Looks only: the ball bounces off flat, invisible panels (FieldBuilder) and is scored by Goal.
    /// The net follows the ball that is drawn, so it moves the same way in a replay and on a guest's screen in an online game.
    /// </summary>
    [DefaultExecutionOrder(10050)] // after the ball you see is drawn, and after a replay has put it where it was
    public sealed class GoalNet : MonoBehaviour
    {
        // ---- tuning (see TUNING.md)
        const float DeepMost = 0.5f, DeepOutside = 0.22f; // m a shot pushes the net back, and a ball that hits it from outside
        const float DeepPerSpeed = 0.02f;                 // m deeper for each m/s, until that
        const float Sway = 95f, Settle = 2.6f;            // how strongly it hangs back into shape, and how fast the swinging dies down
        const float Hole = 0.062f, Cord = 0.17f;          // m from cord to cord, and how much of that is cord
        const float Curve = 1.4f, Belly = 0.07f;          // how it sags: 1 = a straight line down to the point; m in the middle of the back
        // ---- fixed
        const float BallSize = 0.12f, Reach = 0.34f;      // the ball you see, and how far from it the net is pushed along
        const float Slack = 1.05f, Fastest = 14f, StepSecs = 1f / 120f;
        const int Rows = 18, MostSteps = 8;
        const float Behind = 0.05f, BaseY = 0.05f, Pipe = 0.048f;

        /// <summary>How fast the ball sinks in and comes back out (Ball.cs draws it).</summary>
        internal const float GiveRate = 18f;

        LacrosseMatch match;
        int side;
        float w, h, d;

        Vector3[] rest, at, was;
        bool[] tied;                       // laced to a pipe or to the base
        int[] ends; float[] longest;       // the cords between them: two ends each
        readonly int[][] panels = new int[3][]; // back, left, right: which points hang there
        readonly Vector3[] outward = new Vector3[3], onPanel = new Vector3[3];

        int[] pointOf; Vector3[] verts;
        Mesh net, seams;
        int[][] seamPoints; Vector3[] seamVerts, seamNormals;

        Vector3 ball;                      // where it was last frame
        bool ballKnown, inNet, replaying;
        bool moving;

        public static GoalNet Attach(GameObject goal, LacrosseMatch match, int side, float halfWidth, float height, float depth)
        {
            var g = goal.AddComponent<GoalNet>();
            g.match = match; g.side = side; g.w = halfWidth; g.h = height; g.d = depth;
            g.Frame();
            g.Weave();
            g.Ropes();
            return g;
        }

        // ---------------------------------------------------------------- for the ball

        /// <summary>Is this spot inside the goal, behind the line?</summary>
        internal bool Holds(Vector3 world)
        {
            Vector3 p = world - transform.position;
            return InWedge(p) && p.z * side > 0f;
        }

        bool InWedge(Vector3 p)
        {
            float u = p.z * side / d;
            return u >= 0f && u < 1f && p.y > 0f && Mathf.Abs(p.x) < w * (1f - u) && p.y < h * (1f - u);
        }

        /// <summary>How deep a ball this fast sinks into the net here. Close to the pipes it is laced tight and gives less.</summary>
        internal float Give(Vector3 world, float speed, bool fromInside)
        {
            Vector3 p = world - transform.position;
            float loose = Mathf.Clamp01(Mathf.Min(p.y, p.z * side) / 0.6f);
            return Mathf.Min(speed * DeepPerSpeed, fromInside ? DeepMost : DeepOutside) * Mathf.Lerp(0.3f, 1f, loose);
        }

        // ---------------------------------------------------------------- the net as cloth

        Vector3 P(float x, float y, float z) { return new Vector3(x, y, z * side); }

        void Weave()
        {
            Vector3 tl = P(-w, h, Behind), tr = P(w, h, Behind), bl = P(-w, BaseY, Behind), br = P(w, BaseY, Behind), tip = P(0f, BaseY, d);
            var corners = new[] { new[] { tl, tr }, new[] { tl, bl }, new[] { tr, br } };
            var points = new List<Vector3>();
            var fast = new List<bool>();
            var grid = new int[3][,];
            var map = new List<int>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            var cords = new List<int>();

            for (int q = 0; q < 3; q++)
            {
                Vector3 a = corners[q][0], b = corners[q][1];
                Vector3 n = Vector3.Cross(b - a, tip - a).normalized;
                Vector3 middle = P(0f, BaseY, d * 0.3f);
                if (Vector3.Dot(n, a - middle) < 0f) n = -n;
                outward[q] = n;
                onPanel[q] = a;
                grid[q] = new int[Rows + 1, Rows + 1];
                var here = new List<int>();
                int first = map.Count;
                for (int k = 0; k <= Rows; k++)          // from the pipe back to the point
                    for (int j = 0; j <= Rows - k; j++)  // and across
                    {
                        float c = k / (float)Rows, along = j / (float)Rows, left = 1f - c - along;
                        Vector3 flat = a * left + b * along + tip * c;
                        bool seam = q > 0 && j == 0;     // shared with the back
                        int id;
                        if (seam) id = grid[0][k, q == 1 ? 0 : Rows - k];
                        else
                        {
                            id = points.Count;
                            Vector3 p = flat;
                            p.y = BaseY + (p.y - BaseY) * Mathf.Pow(1f - c, Curve - 1f);
                            p -= n * ((q == 0 ? Belly : Belly * 0.35f) * 27f * left * along * c);
                            points.Add(p);
                            fast.Add(k == 0 || k == Rows || (q > 0 && j == Rows - k));
                        }
                        grid[q][k, j] = id;
                        map.Add(id);
                        here.Add(id);
                        // the holes keep their size, and draw together a little toward the point
                        float narrow = Mathf.Pow(Mathf.Max(1f - c, 0.02f), 0.3f);
                        uv.Add(q == 0 ? new Vector2(flat.x / narrow, c * (tip - (a + b) * 0.5f).magnitude) / Hole
                                      : new Vector2(flat.z * side, flat.y / narrow) / Hole);
                        if (k == Rows) continue;
                        int v = map.Count - 1, width = Rows - k + 1; // the next row back starts 'width' further on, and is one shorter
                        if (j == Rows - k) continue;
                        tris.Add(v); tris.Add(v + 1); tris.Add(v + width);
                        if (j < Rows - k - 1) { tris.Add(v + 1); tris.Add(v + width + 1); tris.Add(v + width); }
                    }
                panels[q] = here.ToArray();
                for (int k = 0; k < Rows; k++)
                    for (int j = 0; j < Rows - k; j++)
                    {
                        int x = grid[q][k, j], y = grid[q][k, j + 1], z = grid[q][k + 1, j];
                        cords.Add(x); cords.Add(y);
                        cords.Add(x); cords.Add(z);
                        cords.Add(y); cords.Add(z);
                    }
            }

            rest = points.ToArray();
            at = points.ToArray();
            was = points.ToArray();
            tied = fast.ToArray();
            ends = cords.ToArray();
            longest = new float[ends.Length / 2];
            for (int i = 0; i < longest.Length; i++) longest[i] = (rest[ends[2 * i]] - rest[ends[2 * i + 1]]).magnitude * Slack;

            pointOf = map.ToArray();
            verts = new Vector3[pointOf.Length];
            net = new Mesh { name = "Goal net" };
            net.MarkDynamic();
            for (int i = 0; i < verts.Length; i++) verts[i] = rest[pointOf[i]];
            net.vertices = verts;
            net.uv = uv.ToArray();
            net.triangles = tris.ToArray();
            net.RecalculateNormals();
            net.bounds = Room();
            Show("NetCloth", net, NetLook(), false);

            seamPoints = new[] { new int[Rows + 1], new int[Rows + 1] };
            for (int k = 0; k <= Rows; k++) { seamPoints[0][k] = grid[0][k, 0]; seamPoints[1][k] = grid[0][k, Rows - k]; }
        }

        Bounds Room() { return new Bounds(P(0f, h * 0.5f, d * 0.5f), new Vector3(2f * w + 2f, h + 2f, d + 2f)); }

        static Material netLook;
        static Material NetLook()
        {
            if (netLook != null) return netLook;
            var sh = Resources.Load<Shader>("Art/GoalNet");
            if (sh == null || !sh.isSupported) return Mats.NetMat();
            netLook = new Material(sh);
            netLook.SetColor("_Tint", Color.white);
            netLook.SetFloat("_Cord", Cord);
            return netLook;
        }

        void LateUpdate()
        {
            if (match == null || match.ball == null || match.ball.Skin == null) return;
            bool replay = match.Replaying;
            if (replay != replaying) { replaying = replay; Hang(); } // another moment: it starts from hanging still
            float dt = replay ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) * match.Replayer.ClipRate : Time.deltaTime;
            if (dt <= 0f) return;
            // a ball in a stick does not touch the net (the keeper stands close to it)
            Tick(match.ball.Skin.position - transform.position, replay || match.ball.holder == null, dt);
        }

        /// <summary>Hanging still, with nothing in it.</summary>
        void Hang()
        {
            ballKnown = inNet = false;
            if (!moving) return;
            moving = false;
            for (int i = 0; i < at.Length; i++) at[i] = was[i] = rest[i];
            Redraw();
        }

        /// <summary>One frame. 'now' is the ball, seen from the middle of the goal line.</summary>
        internal void Tick(Vector3 now, bool loose, float dt)
        {
            Vector3 from = ballKnown ? ball : now;
            ball = now;
            bool jumped = !ballKnown || (now - from).sqrMagnitude > 9f; // put there by a whistle
            ballKnown = loose;
            if (jumped) { from = now; inNet = InWedge(now); }
            else if (now.z * side <= 0f) inNet = false;
            else if (from.z * side <= 0f)
            {
                Vector3 cross = Vector3.Lerp(from, now, from.z / (from.z - now.z));
                inNet = Mathf.Abs(cross.x) < w && cross.y > 0f && cross.y < h;
            }

            bool near = loose && now.z * side > -0.1f && now.z * side < d + 0.6f && Mathf.Abs(now.x) < w + 0.6f && now.y < h + 0.6f;
            if (!near && !moving) return;

            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / StepSecs), 1, MostSteps);
            float s = Mathf.Min(dt / steps, StepSecs * 1.5f);
            bool pushed = false;
            float busiest = 0f;
            for (int i = 1; i <= steps; i++)
            {
                busiest = Swing(s);
                if (near) pushed |= Push(Vector3.Lerp(from, now, i / (float)steps));
                Tighten();
            }
            if (!pushed && !moving) { for (int i = 0; i < at.Length; i++) at[i] = was[i] = rest[i]; return; } // it never touched it
            moving = true;
            Redraw();
            if (!pushed && busiest < 0.004f) Hang();
        }

        // Every point keeps going the way it went, and is drawn back to where it hangs. Returns how far off the worst one is.
        float Swing(float s)
        {
            float keep = Mathf.Exp(-Settle * s), pull = Sway * s * s, most = Fastest * s, worst = 0f;
            for (int i = 0; i < at.Length; i++)
            {
                if (tied[i]) continue;
                Vector3 p = at[i], step = (p - was[i]) * keep, off = rest[i] - p;
                float m = step.sqrMagnitude;
                if (m > most * most) step *= most / Mathf.Sqrt(m);
                worst = Mathf.Max(worst, off.sqrMagnitude + m / (s * s) * 0.01f);
                was[i] = p;
                at[i] = p + step + off * pull;
            }
            return Mathf.Sqrt(worst);
        }

        // The net round the ball is moved to the far side of it.
        bool Push(Vector3 c)
        {
            bool any = false;
            for (int q = 0; q < 3; q++)
            {
                float beyond = Vector3.Dot(c - onPanel[q], outward[q]);
                if (!inNet && beyond < -0.3f) continue; // it is on another side of the goal
                Vector3 way = inNet ? outward[q] : -outward[q];
                foreach (int i in panels[q])
                {
                    if (tied[i]) continue;
                    Vector3 off = at[i] - c;
                    float ahead = Vector3.Dot(off, way), across = off.sqrMagnitude - ahead * ahead;
                    if (across > Reach * Reach) continue;
                    float want = BallSize - across * 1.9f; // round: the net falls away from the ball to its sides
                    if (ahead >= want) continue;
                    at[i] += way * (want - ahead);
                    any = true;
                }
            }
            return any;
        }

        // A cord does not stretch: what is pushed pulls the rest along, and that is what makes the ripple.
        void Tighten()
        {
            for (int round = 0; round < 2; round++)
                for (int i = 0; i < longest.Length; i++)
                {
                    int a = ends[2 * i], b = ends[2 * i + 1];
                    Vector3 v = at[b] - at[a];
                    float m = v.sqrMagnitude, l = longest[i];
                    if (m <= l * l) continue;
                    m = Mathf.Sqrt(m);
                    v *= (m - l) / m * 0.45f;
                    if (tied[a] && tied[b]) continue;
                    if (tied[a]) at[b] -= v * 2f;
                    else if (tied[b]) at[a] += v * 2f;
                    else { at[a] += v; at[b] -= v; }
                }
        }

        void Redraw()
        {
            for (int i = 0; i < verts.Length; i++) verts[i] = at[pointOf[i]];
            net.vertices = verts;
            net.RecalculateNormals();
            net.bounds = Room();
            DrawSeams();
        }

        // ---------------------------------------------------------------- frame and ropes

        static readonly Color Rope = new Color(0.93f, 0.93f, 0.9f), Base = new Color(0.17f, 0.18f, 0.2f);

        GameObject Show(string name, Mesh mesh, Material mat, bool shadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        void Frame()
        {
            // one bent pipe with mitred corners: up one post, across, and down the other
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            Tube(new[] { P(-w, 0f, 0f), P(-w, h, 0f), P(w, h, 0f), P(w, 0f, 0f) }, Pipe, 16, v, n, t);
            Show("GoalFrame", Solid("Goal frame", v, n, t), Mats.Get(Mats.GoalPipe, 0.45f), true);

            // the base: two flat bars on the grass that meet in the point
            v.Clear(); n.Clear(); t.Clear();
            for (int s = -1; s <= 1; s += 2) Bar(P(s * w, 0f, 0f), P(0f, 0f, d + 0.04f), 0.085f, 0.05f, v, n, t);
            Bar(P(0f, 0f, d - 0.1f), P(0f, 0f, d + 0.09f), 0.13f, 0.052f, v, n, t);
            Show("GoalBase", Solid("Goal base", v, n, t), Mats.Get(Base, 0.3f), true);
        }

        void Ropes()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            // the net is laced to the back of the pipes and along the base
            Vector3 tl = P(-w, h, Behind), tr = P(w, h, Behind), bl = P(-w, BaseY, Behind), br = P(w, BaseY, Behind), tip = P(0f, BaseY, d);
            foreach (var e in new[] { new[] { tl, tr }, new[] { tl, bl }, new[] { tr, br }, new[] { bl, tip }, new[] { br, tip } }) Tube(e, 0.02f, 6, v, n, t);
            Lacing(tl, tr, v, n, t); Lacing(tl, bl, v, n, t); Lacing(tr, br, v, n, t);
            Show("NetLacing", Solid("Net lacing", v, n, t), Mats.Get(Rope, 0f), false);

            // the two seams from the top corners down to the point move with the net
            v.Clear(); n.Clear(); t.Clear();
            foreach (var seam in seamPoints) Tube(Line(seam), SeamThick, SeamSides, v, n, t);
            seams = Solid("Net seams", v, n, t);
            seams.MarkDynamic();
            seams.bounds = Room();
            seamVerts = v.ToArray();
            seamNormals = n.ToArray();
            Show("NetSeams", seams, Mats.Get(Rope, 0f), false);
        }

        const float SeamThick = 0.017f;
        const int SeamSides = 6;
        readonly List<Vector3> seamV = new List<Vector3>(), seamN = new List<Vector3>();
        readonly List<int> seamT = new List<int>();
        readonly Vector3[] seamLine = new Vector3[Rows + 1];

        Vector3[] Line(int[] seam)
        {
            for (int k = 0; k <= Rows; k++) seamLine[k] = at[seam[k]];
            return seamLine;
        }

        void DrawSeams()
        {
            seamV.Clear(); seamN.Clear(); seamT.Clear();
            foreach (var seam in seamPoints) Tube(Line(seam), SeamThick, SeamSides, seamV, seamN, seamT);
            seamV.CopyTo(seamVerts);
            seamN.CopyTo(seamNormals);
            seams.vertices = seamVerts;
            seams.normals = seamNormals;
        }

        // short loops of cord round the back half of a pipe
        void Lacing(Vector3 a, Vector3 b, List<Vector3> v, List<Vector3> n, List<int> t)
        {
            Vector3 back = P(0f, 0f, 1f), along = (b - a).normalized, across = Vector3.Cross(along, back);
            a -= back * Behind; b -= back * Behind;
            int loops = Mathf.RoundToInt((b - a).magnitude / 0.16f);
            var loop = new Vector3[7];
            for (int i = 1; i < loops; i++)
            {
                Vector3 mid = Vector3.Lerp(a, b, i / (float)loops);
                for (int k = 0; k < loop.Length; k++)
                {
                    float turn = Mathf.Lerp(-70f, 70f, k / (loop.Length - 1f)) * Mathf.Deg2Rad;
                    loop[k] = mid + (back * Mathf.Cos(turn) + across * Mathf.Sin(turn)) * (Pipe + 0.006f) + along * (0.03f * (k / (loop.Length - 1f) - 0.5f));
                }
                Tube(loop, 0.007f, 5, v, n, t);
            }
        }

        static Mesh Solid(string name, List<Vector3> v, List<Vector3> n, List<int> t)
        {
            var m = new Mesh { name = name };
            m.vertices = v.ToArray();
            m.normals = n.ToArray();
            m.triangles = t.ToArray();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A round pipe or rope along a line. Corners are mitred, so its thickness stays the same round them.</summary>
        static void Tube(Vector3[] line, float radius, int sides, List<Vector3> v, List<Vector3> n, List<int> t)
        {
            int last = line.Length - 1;
            Vector3 dir = (line[1] - line[0]).normalized;
            Vector3 x = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, y = Vector3.Cross(x, dir);
            Vector3 cut = dir; // the plane two pieces meet in
            for (int i = 0; i < last; i++)
            {
                Vector3 next = i + 1 < last ? (line[i + 2] - line[i + 1]).normalized : dir;
                Vector3 cutNext = (dir + next).normalized;
                int a = v.Count;
                for (int end = 0; end < 2; end++)
                {
                    Vector3 across = end == 0 ? cut : cutNext;
                    for (int k = 0; k < sides; k++)
                    {
                        float turn = k * 2f * Mathf.PI / sides;
                        Vector3 o = x * Mathf.Cos(turn) + y * Mathf.Sin(turn);
                        // slide along the piece until it is in that plane
                        float slide = -Vector3.Dot(o, across) / Mathf.Max(0.2f, Vector3.Dot(dir, across));
                        v.Add(line[i + end] + (o + dir * slide) * radius);
                        n.Add(o);
                    }
                }
                for (int k = 0; k < sides; k++)
                {
                    int k2 = (k + 1) % sides;
                    t.Add(a + k); t.Add(a + k + sides); t.Add(a + k2);
                    t.Add(a + k2); t.Add(a + k + sides); t.Add(a + k2 + sides);
                }
                // the next piece: turn the round the way the line turns
                Quaternion bend = Quaternion.FromToRotation(dir, next);
                x = bend * x;
                y = bend * y;
                dir = next;
                cut = cutNext;
            }
        }

        /// <summary>A flat bar lying on the ground from a to b.</summary>
        static void Bar(Vector3 a, Vector3 b, float wide, float high, List<Vector3> v, List<Vector3> n, List<int> t)
        {
            Vector3 along = (b - a).normalized, x = Vector3.Cross(Vector3.up, along) * (wide * 0.5f), up = Vector3.up * high;
            Face(a - x + up, b - x + up, b + x + up, a + x + up, v, n, t);
            Face(a + x + up, b + x + up, b + x, a + x, v, n, t);
            Face(a - x, b - x, b - x + up, a - x + up, v, n, t);
            Face(b - x, b + x, b + x + up, b - x + up, v, n, t);
            Face(a + x, a - x, a - x + up, a + x + up, v, n, t);
        }

        static void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 e, List<Vector3> v, List<Vector3> n, List<int> t)
        {
            int i = v.Count;
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            v.Add(a); v.Add(b); v.Add(c); v.Add(e);
            for (int k = 0; k < 4; k++) n.Add(normal);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        void OnDestroy()
        {
            if (net != null) Destroy(net);
            if (seams != null) Destroy(seams);
        }
    }
}
