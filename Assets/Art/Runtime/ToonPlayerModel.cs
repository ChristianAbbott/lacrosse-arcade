using System;
using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The cartoon player and helmet (LaxPlayer_v3 / LaxHelmet_v3). Blender keeps them as many small editable
    /// parts; this builds shared body and head meshes plus optional field gloves. The bare head
    /// shows face and ears. The helmeted head nudges the face between the cage bars. Art only, no
    /// colliders, gameplay or animation. If anything is missing Load returns null and the older model is used.
    /// </summary>
    internal sealed class ToonPlayerModel
    {
        internal const string PlayerPath = "Art/LaxPlayer_v3", HelmetPath = "Art/LaxHelmet_v3", GoaliePath = "Art/LaxGoalie_v1";
        const string ShaderPath = "Art/LaxToon", PalettePath = "Art/LaxPlayerPalette";
        /// <summary>PlayerPrefs: 3 = this model (default), 1 = the earlier Base Player v1.1. Read when Play starts.</summary>
        internal const string Preference = "LacrossePlayerModel";

        [Serializable] sealed class PaletteFile { public Row[] rows; }
        [Serializable] sealed class Row { public string name, shade, mid, color, light; }

        /// <summary>One player's renderers.</summary>
        internal sealed class Look
        {
            internal GameObject bare, helmeted;
            internal GameObject openL, openR;
            internal Transform closedL, closedR;

            internal void SetHands(bool leftClosed, bool rightClosed)
            {
                if (closedL == null || closedR == null) return;
                if (openL.activeSelf == leftClosed) openL.SetActive(!leftClosed);
                if (openR.activeSelf == rightClosed) openR.SetActive(!rightClosed);
                if (closedL.gameObject.activeSelf != leftClosed) closedL.gameObject.SetActive(leftClosed);
                if (closedR.gameObject.activeSelf != rightClosed) closedR.gameObject.SetActive(rightClosed);
            }
            internal void ShowHelmet(bool show)
            {
                if (bare != null && bare.activeSelf == show) bare.SetActive(!show);
                if (helmeted != null && helmeted.activeSelf != show) helmeted.SetActive(show);
            }
        }

        internal GameObject Prefab { get; private set; }
        Shader shader;
        Mesh body, bareHead, helmetHead, goalieBody, goalieBare; // goalieBody = body plus the chest protector; goalieBare = the same without mitts
        Mesh fieldBody, openSourceL, openSourceR, closedGrip;
        internal bool HasGoalie => goalieBody != null;
        readonly List<string> boneNames = new List<string>();
        readonly Dictionary<string, int> boneIndex = new Dictionary<string, int>();
        readonly List<Matrix4x4> bindposes = new List<Matrix4x4>();
        readonly List<string> rowNames = new List<string>();
        readonly List<Color[]> rows = new List<Color[]>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        /// <summary>What one player wears.</summary>
        internal struct Kit
        {
            internal Color team, skin;
            internal bool yours;                    // your team: the colours from GEAR COLORS are painted on
            internal string front, back, number;    // jersey lettering

            internal static Kit For(int team, int index, bool goalie)
            {
                Color c = team == 0 ? TeamSetup.Home : TeamSetup.Away;
                return new Kit {
                    team = goalie ? Color.Lerp(c, Color.black, TeamSetup.Light(c) > .85f ? .08f : .28f) : c,   // a white team's goalie stays white
                    yours = team == 0, skin = Roster.Skin(team, index, goalie),
                    front = TeamSetup.Name(team), back = Roster.LastName(team, index, goalie), number = Roster.Number(team, index, goalie).ToString() };
            }

            internal string Id
            {
                get
                {
                    string id = ColorUtility.ToHtmlStringRGB(team) + ColorUtility.ToHtmlStringRGB(skin) + "," + front + "," + back + "," + number;
                    if (yours) foreach (var group in TeamSetup.Groups) foreach (var g in group) id += "," + (TeamSetup.Of(g).Picked is Color c ? ColorUtility.ToHtmlStringRGB(c) : "");
                    return id;
                }
            }
        }

        /// <summary>pickable = also keep the triangles, so the colour picker can tell what is under the pointer.</summary>
        internal static ToonPlayerModel Load(bool pickable = false)
        {
            var player = Resources.Load<GameObject>(PlayerPath);
            var helmet = Resources.Load<GameObject>(HelmetPath);
            var toon = Resources.Load<Shader>(ShaderPath);
            var palette = Resources.Load<TextAsset>(PalettePath);
            if (player == null || helmet == null || toon == null || !toon.isSupported || palette == null) return null;
            try
            {
                var m = new ToonPlayerModel { Prefab = player, shader = toon, pickable = pickable };
                m.ReadPalette(palette.text);
                return m.Build(player, helmet) ? m : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Toon player model could not be built; using the earlier player model. " + e.Message);
                return null;
            }
        }

        // ------------------------------------------------------------------ palette

        static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out var c) ? c : Color.magenta;

        void ReadPalette(string json)
        {
            foreach (var r in JsonUtility.FromJson<PaletteFile>(json).rows)
            {
                rowNames.Add(r.name);
                rows.Add(new[] { Hex(r.shade), Hex(r.mid), Hex(r.color), Hex(r.light) });
            }
        }

        /// <summary>A material added in Blender that the palette does not know yet uses its own Blender colour.</summary>
        int RowFor(Material mat)
        {
            string name = mat != null ? mat.name : "";
            int i = rowNames.IndexOf(name);
            if (i >= 0) return i;
            Color c = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                : mat != null && mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.gray;
            rowNames.Add(name);
            rows.Add(new[] { c * .74f, c * .9f, c, Color.Lerp(c, Color.white, .12f) });
            return rows.Count - 1;
        }

        static Color[] Tones(Color c) => new[] { c * .80f, c, c, Color.Lerp(c, Color.white, .15f) };

        static readonly Color Ink = new Color(.07f, .07f, .09f), Paper = new Color(.96f, .96f, .97f);

        /// <summary>Which gear setting colours a palette row.</summary>
        static bool GearFor(string row, out TeamSetup.Gear gear)
        {
            switch (row)
            {
                case "HelmetShell": gear = TeamSetup.Gear.Helmet; return true;
                case "HelmetFacet": gear = TeamSetup.Gear.HelmetPanel; return true;
                case "HelmetEdge": case "HelmetHardware": gear = TeamSetup.Gear.HelmetTrim; return true;
                case "HelmetCage": case "HelmetCageDark": gear = TeamSetup.Gear.Cage; return true;
                case "B_ShirtTrim": gear = TeamSetup.Gear.JerseyShoulder; return true;
                case "B_ShirtEdge": gear = TeamSetup.Gear.JerseyTrim; return true;
                case "B_Shorts": gear = TeamSetup.Gear.Shorts; return true;
                case "B_Sock": gear = TeamSetup.Gear.Socks; return true;
                case "B_GloveMid": gear = TeamSetup.Gear.Gloves; return true;
                case "B_GloveDark": gear = TeamSetup.Gear.GloveBack; return true;
                case "B_GloveLight": gear = TeamSetup.Gear.GloveCuff; return true;
                case "B_Pad": case "G_Plate": case "G_PlateLight": gear = TeamSetup.Gear.Pads; return true;
                case "B_PadLight": case "G_Trim": gear = TeamSetup.Gear.PadTrim; return true;
                case "B_CleatUpper": gear = TeamSetup.Gear.Cleats; return true;
                case "B_CleatPanel": gear = TeamSetup.Gear.CleatStripe; return true;
                case "B_CleatSole": case "B_CleatStud": gear = TeamSetup.Gear.CleatSole; return true;
                default: gear = default; return false;
            }
        }

        /// <summary>The row that is exactly the picked colour; the others of the same piece keep their distance from it.</summary>
        static string MainRow(TeamSetup.Gear gear, string row)
        {
            switch (gear)
            {
                case TeamSetup.Gear.Helmet: return "HelmetShell";
                case TeamSetup.Gear.Cage: return "HelmetCage";
                case TeamSetup.Gear.Gloves: return "B_GloveMid";
                case TeamSetup.Gear.Pads: return row.StartsWith("G_", StringComparison.Ordinal) ? "G_Plate" : "B_Pad";
                case TeamSetup.Gear.Cleats: return "B_CleatUpper";
                case TeamSetup.Gear.CleatSole: return "B_CleatSole";
                case TeamSetup.Gear.HelmetTrim: return "HelmetHardware";
                default: return row;
            }
        }

        /// <summary>The chosen colour, keeping the light and shade steps the row had.</summary>
        Color[] Repaint(Color[] original, string main, Color chosen)
        {
            int m = rowNames.IndexOf(main);
            float reference = Mathf.Max(.05f, TeamSetup.Light((m >= 0 ? rows[m] : original)[2]));
            var t = new Color[4];
            for (int i = 0; i < 4; i++)
            {
                float k = TeamSetup.Light(original[i]) / reference;
                t[i] = k <= 1f ? chosen * k : Color.Lerp(chosen, Color.white, Mathf.Clamp01((k - 1f) * .5f));
            }
            return t;
        }

        /// <summary>The four tones of one palette row on this player.</summary>
        Color[] RowOn(int y, in Kit kit)
        {
            string row = rowNames[y];
            if (kit.yours && GearFor(row, out var gear))
            {
                if (TeamSetup.Of(gear).Picked is Color own)
                    return row == "B_ShirtTrim" || row == "B_ShirtEdge" ? Tones(own) : Repaint(rows[y], MainRow(gear, row), own);
                var leader = TeamSetup.Leader(gear);
                // the soles never went along with the uppers, and the goalie's white trim stays white
                if (leader != gear && row != "G_Trim" && TeamSetup.Of(leader).Picked is Color led) return Repaint(rows[y], MainRow(leader, row), led);
            }
            switch (row)
            {
                case "B_Shirt": return Tones(kit.team);
                case "B_ShirtTrim": return Tones(Color.Lerp(kit.team, Color.white, .78f));
                case "B_ShirtEdge": return Tones(Color.Lerp(kit.team, Color.white, .35f));
                case "B_Shorts": return Tones(Color.Lerp(kit.team, new Color(.10f, .09f, .13f), .72f));
                case "B_Skin": case "B_SkinShade": case "B_SkinLine": return Skin(rows[y], kit.skin);
                default: return rows[y];
            }
        }

        /// <summary>The art's own skin steps, moved to another tone channel by channel, so shade stays warm.</summary>
        Color[] Skin(Color[] original, Color tone)
        {
            int m = rowNames.IndexOf("B_Skin");
            if (m < 0) return original;
            Color from = rows[m][2];
            return Array.ConvertAll(original, c => new Color(tone.r * c.r / from.r, tone.g * c.g / from.g, tone.b * c.b / from.b));
        }

        /// <summary>Lettering colours: the picked ones, or whichever of white and black shows up on the shirt.</summary>
        static void Lettering(in Kit kit, out Color ink, out Color outline)
        {
            Color? number = kit.yours ? TeamSetup.GearColor(TeamSetup.Gear.JerseyNumber) : null, edge = kit.yours ? TeamSetup.GearColor(TeamSetup.Gear.JerseyOutline) : null;
            ink = number ?? (TeamSetup.Light(kit.team) > .62f ? Ink : Paper);
            outline = edge ?? (TeamSetup.Light(ink) > .45f ? Color.Lerp(kit.team, Ink, .72f) : Paper);
        }

        /// <summary>The colour a piece has on this player right now, for the swatches in the menu. The stick's are in StickFitPreview.</summary>
        internal Color Shown(TeamSetup.Gear gear, in Kit kit)
        {
            Lettering(kit, out Color ink, out Color outline);
            if (gear == TeamSetup.Gear.JerseyNumber) return ink;
            if (gear == TeamSetup.Gear.JerseyOutline) return outline;
            for (int y = 0; y < rows.Count; y++)
                if (GearFor(rowNames[y], out var g) && g == gear && MainRow(g, rowNames[y]) == rowNames[y]) return RowOn(y, kit)[2];
            return Color.gray;
        }

        Material MaterialFor(in Kit kit)
        {
            string id = kit.Id;
            if (materials.TryGetValue(id, out var m) && m != null) return m;
            return materials[id] = MakeMaterial(kit);
        }

        /// <summary>A material of its own, for the menu: Repaint changes it in place while a colour is being mixed.</summary>
        internal Material MakeMaterial(in Kit kit)
        {
            var tex = new Texture2D(4, rows.Count, TextureFormat.RGBA32, false)
                { name = "Player palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var m = new Material(shader) { name = "Toon player" };
            m.SetTexture("_Palette", tex);
            m.SetFloat("_Rows", rows.Count);
            Repaint(m, kit);
            return m;
        }

        internal void Repaint(Material m, in Kit kit)
        {
            var tex = (Texture2D)m.GetTexture("_Palette");
            for (int y = 0; y < rows.Count; y++)
            {
                Color[] t = RowOn(y, kit);
                for (int x = 0; x < 4; x++) { Color c = t[x]; c.a = 1f; tex.SetPixel(x, y, c); }
            }
            tex.Apply(false, false);
            Lettering(kit, out Color ink, out Color outline);
            bool print = !string.IsNullOrEmpty(kit.number);
            m.SetFloat("_HasPrint", print ? 1f : 0f);
            if (!print) return;
            var old = m.GetTexture("_Print");
            if (old == null || old.name != JerseyPrint.Name(kit.front, kit.back, kit.number))
            {
                m.SetTexture("_Print", JerseyPrint.Make(kit.front, kit.back, kit.number));
                if (old is Texture2D && m.GetFloat("_OwnsPrint") > .5f) UnityEngine.Object.Destroy(old);
                m.SetFloat("_OwnsPrint", 1f);
            }
            m.SetColor("_PrintInk", ink);
            m.SetColor("_PrintOutline", outline);
        }

        // ------------------------------------------------------------------ what is under the pointer

        bool pickable;
        readonly List<Merge> solid = new List<Merge>(); // body and helmet, in the space of the prefab's root

        /// <summary>What a ray hits on a player standing as the art was made: the colour of that piece and what it is called.
        /// Origin and direction in the space of the dressed copy. at = how many lengths of the direction away.</summary>
        internal bool Pick(Vector3 origin, Vector3 direction, in Kit kit, out Color color, out string what, out float at)
        {
            color = Color.white; what = ""; at = float.MaxValue;
            int hit = -1;
            foreach (var m in solid) m.Hit(origin, direction, ref at, ref hit);
            if (hit < 0) return false;
            string row = rowNames[hit];
            color = RowOn(hit, kit)[2];
            what = row == "B_Shirt" ? "JERSEY" : row.StartsWith("B_Skin", StringComparison.Ordinal) ? "SKIN" : GearFor(row, out var gear) ? TeamSetup.Of(gear).Label : "";
            return true;
        }

        // ------------------------------------------------------------------ merging the Blender parts

        static bool IsFace(string n) => n.StartsWith("Eye") || n.StartsWith("Smile") || n.StartsWith("Nose");
        static bool IsEar(string n) => n.StartsWith("Ear");

        /// <summary>x = outline width, y = how far the outline is pushed back in depth (both relative).</summary>
        static Vector2 Outline(string n, bool helmet)
        {
            if (helmet)
            {
                if (n.StartsWith("Clip") || n.StartsWith("Bolt")) return new Vector2(.35f, .3f);
                if (n.StartsWith("Cage")) return new Vector2(.7f, .12f);
                if (n.Contains("Pad") || n.StartsWith("Liner")) return new Vector2(.6f, 1.05f);
                return new Vector2(.75f, 1.05f);
            }
            if (n.StartsWith("Goalie"))
                return n.Contains("chevron") ? Vector2.zero : n.Contains("trim") ? new Vector2(.4f, .2f)
                    : n.Contains("strap") ? new Vector2(.6f, .3f) : new Vector2(.7f, .3f);
            if (IsFace(n) || n.Contains(" line") || n.StartsWith("Ear inner") || n.StartsWith("Jersey collar") ||
                n.StartsWith("Cleat lace")) return Vector2.zero;
            if (n.StartsWith("ElbowCap")) return new Vector2(.5f, .4f);
            if (n.StartsWith("Elbow")) return new Vector2(1f, .4f);
            if (n.StartsWith("Glove pad")) return new Vector2(.55f, .25f);
            if (n.StartsWith("Glove finger")) return new Vector2(.7f, .3f);
            if (n.StartsWith("Glove thumb")) return new Vector2(.7f, .2f);
            if (n.StartsWith("Glove cuff")) return new Vector2(1f, .4f);
            if (n.StartsWith("Cleat stud")) return new Vector2(.5f, .3f);
            if (n.StartsWith("Cleat tongue")) return new Vector2(.6f, .3f);
            if (n.StartsWith("Cleat outsole")) return new Vector2(.8f, .3f);
            if (n.StartsWith("Cleat") || n.StartsWith("Head") || n.StartsWith("Ear") || n.StartsWith("Shorts"))
                return new Vector2(1f, .3f);
            if (n.StartsWith("Sleeve") || n.StartsWith("Jersey")) return new Vector2(1f, .4f);
            if (n.StartsWith("Sock")) return new Vector2(1f, .35f);
            return Vector2.one;
        }

        sealed class Merge
        {
            readonly List<Vector3> pos = new List<Vector3>(), nor = new List<Vector3>();
            readonly List<Vector4> hull = new List<Vector4>(), info = new List<Vector4>();
            readonly List<BoneWeight> skin = new List<BoneWeight>();
            readonly List<int> tris = new List<int>();
            readonly List<Vector3> print = new List<Vector3>(); // where on the jersey's lettering: across, up, and 1 = front, -1 = back, 0 = none
            readonly float weld;

            public Merge(float height) { weld = 1f / (height * 4e-5f); }

            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * weld);

            public void Add(ToonPlayerModel owner, Mesh mesh, Material[] mats, Matrix4x4 toRoot, Vector2 outline,
                BoneWeight[] weights, bool bodyTones, Vector3[] offset, Func<Vector3, Vector3> lettering = null)
            {
                Vector3[] v = mesh.vertices, n = mesh.normals;
                if (v.Length == 0) return;
                if (n.Length != v.Length) throw new InvalidOperationException(mesh.name + " has no normals");
                for (int i = 0; i < v.Length; i++) v[i] = toRoot.MultiplyPoint3x4(offset != null ? v[i] + offset[i] : v[i]);
                Matrix4x4 nm = toRoot.inverse.transpose;

                // The outline needs one shared direction per corner, or the hull splits open at hard edges.
                var sum = new Dictionary<Vector3Int, Vector3>();
                int[] all = mesh.triangles;
                for (int i = 0; i < all.Length; i += 3)
                {
                    Vector3 a = v[all[i]], b = v[all[i + 1]], c = v[all[i + 2]];
                    Vector3 f = Vector3.Cross((b - a) * weld, (c - a) * weld);
                    if (f.sqrMagnitude < 1e-12f) continue;
                    f.Normalize();
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = v[all[i + k]], q = v[all[i + (k + 1) % 3]], r = v[all[i + (k + 2) % 3]];
                        var key = Key(p);
                        sum.TryGetValue(key, out var s);
                        sum[key] = s + f * Vector3.Angle(q - p, r - p);
                    }
                }
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    float row = owner.RowFor(mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null);
                    var map = new Dictionary<int, int>();
                    foreach (int i in mesh.GetTriangles(s))
                    {
                        if (!map.TryGetValue(i, out int j))
                        {
                            map[i] = j = pos.Count;
                            pos.Add(v[i]);
                            nor.Add(nm.MultiplyVector(n[i]).normalized);
                            sum.TryGetValue(Key(v[i]), out var h);
                            h.Normalize();
                            hull.Add(new Vector4(h.x, h.y, h.z, 1f));
                            info.Add(new Vector4(row, outline.x, outline.y, bodyTones ? 1f : 0f));
                            skin.Add(weights[i]);
                            print.Add(lettering != null ? lettering(v[i]) : Vector3.zero);
                        }
                        tris.Add(j);
                    }
                }
            }

            /// <summary>The nearest triangle a ray meets (Moller and Trumbore), and its palette row.</summary>
            public void Hit(Vector3 from, Vector3 way, ref float nearest, ref int row)
            {
                for (int i = 0; i < tris.Count; i += 3)
                {
                    Vector3 a = pos[tris[i]], u = pos[tris[i + 1]] - a, v = pos[tris[i + 2]] - a, p = Vector3.Cross(way, v);
                    float det = Vector3.Dot(u, p);
                    if (det > -1e-20f && det < 1e-20f) continue;
                    Vector3 s = from - a, q = Vector3.Cross(s, u);
                    float x = Vector3.Dot(s, p) / det, y = Vector3.Dot(way, q) / det, t = Vector3.Dot(v, q) / det;
                    if (x < 0f || y < 0f || x + y > 1f || t <= 0f || t >= nearest) continue;
                    nearest = t;
                    row = Mathf.RoundToInt(info[tris[i]].x);
                }
            }

            public Mesh ToMesh(string name, Matrix4x4[] bind)
            {
                var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(pos);
                m.SetNormals(nor);
                m.SetTangents(hull);
                m.SetUVs(0, info);
                m.SetUVs(1, print);
                m.boneWeights = skin.ToArray();
                m.bindposes = bind;
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                return m;
            }
        }

        static Transform Find(GameObject go, string name)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static bool Frame(Vector3 head, Vector3 crown, Vector3 front, out Matrix4x4 frame)
        {
            frame = Matrix4x4.identity;
            Vector3 up = crown - head, forward = Vector3.ProjectOnPlane(front - head, up);
            if (up.sqrMagnitude < 1e-10f || forward.sqrMagnitude < 1e-10f) return false;
            frame = Matrix4x4.TRS(head, Quaternion.LookRotation(forward, up), Vector3.one * up.magnitude);
            return true;
        }

        // Tuck the hidden top of the shorts inside the jersey so the waistband
        // does not protrude through the back during a deeply bent faceoff.
        // Only this garment is adjusted; the rig, visible leg openings and colliders are untouched.
        static Vector3[] TuckedWaist(Mesh mesh, Matrix4x4 toRoot, Vector3 origin,
            Vector3 up, Vector3 forward, float height)
        {
            Vector3 right = Vector3.Cross(up, forward).normalized;
            float unit = height / 1.794f; // Blender source metres per imported root unit
            var inverse = toRoot.inverse;
            var vertices = mesh.vertices;
            var offset = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = toRoot.MultiplyPoint3x4(vertices[i]) - origin;
                float t = Mathf.Clamp01((Vector3.Dot(p, up) / unit - .66f) / (.7823f - .66f));
                t = t * t * (3f - 2f * t);
                Vector3 delta = right * (-.34f * t * Vector3.Dot(p, right))
                    + forward * (-.50f * t * (Vector3.Dot(p, forward) - .04f * unit))
                    - up * (.042f * unit * t);
                offset[i] = inverse.MultiplyVector(delta);
            }
            return offset;
        }

        // ---- a back that can round. The art has one stiff joint from waist to neck; these sit along it, ride with it, and
        // only turn against it when FieldPlayerLocomotion rounds the back, so every other pose looks as it did.
        internal const int BackJoints = 3;
        internal const float BackTop = .75f; // the highest one, just under the arms: from there up the chest stays one piece
        internal const string Shoulders = "Back_Shoulders"; // arms and sleeves hang from this one, which does not curl: they fit the art's own chest
        internal static string BackName(int i) => "Back_" + i;
        readonly List<Vector3> backAt = new List<Vector3>(); // where they sit, in the space of Spine

        // Pose-dependent sagittal S-curve: the lumbar back follows the pelvis, the thoracic
        // back rounds toward the shoulders. Only intermediate skinning joints move.
        internal sealed class BackShape
        {
            readonly Transform pelvis, spine, neck, shoulders;
            readonly Transform[] joints;
            readonly Vector3[] rest;
            readonly Vector3 localRight, pelvisUp;

            BackShape(Transform pelvis, Transform spine, Transform neck, Transform shoulders, Transform[] joints, Transform facing)
            {
                this.pelvis = pelvis; this.spine = spine; this.neck = neck; this.shoulders = shoulders; this.joints = joints;
                rest = Array.ConvertAll(joints, t => t.localPosition);
                localRight = shoulders.InverseTransformDirection(facing.right);
                pelvisUp = pelvis.InverseTransformDirection(facing.up);
            }

            internal static BackShape Bind(Dictionary<string, Transform> nodes, Transform facing)
            {
                if (!nodes.TryGetValue("Pelvis", out var pelvis) || !nodes.TryGetValue("Spine", out var spine) ||
                    !nodes.TryGetValue("Neck", out var neck) ||
                    !nodes.TryGetValue(Shoulders, out var shoulders)) return null;
                var joints = new Transform[BackJoints];
                for (int i = 0; i < joints.Length; i++)
                    if (!nodes.TryGetValue(BackName(i + 1), out joints[i])) return null;
                return new BackShape(pelvis, spine, neck, shoulders, joints, facing);
            }

            internal void Reset()
            {
                for (int i = 0; i < joints.Length; i++)
                { joints[i].localPosition = rest[i]; joints[i].localRotation = Quaternion.identity; }
            }

            internal void Apply(float scoopCurl, bool goalie)
            {
                Vector3 line = neck.position - spine.position;
                float span = line.magnitude * BackTop;
                if (span < .001f) return;
                Vector3 axis = Vector3.ProjectOnPlane(shoulders.TransformDirection(localRight), line).normalized;
                if (axis.sqrMagnitude < .5f) return;
                Vector3 dorsal = -Vector3.Cross(axis, line.normalized);
                // Work in the chest's sagittal plane: a lateral shuffle or a hip twist
                // is not itself a forward bend. Measure both the global lean and the
                // flexion between the moving pelvis and chest, as the stride changes.
                Vector3 up = Vector3.ProjectOnPlane(Vector3.up, axis);
                Vector3 hipUp = Vector3.ProjectOnPlane(pelvis.TransformDirection(pelvisUp), axis);
                float lean = Vector3.SignedAngle(up, line, axis);
                float hinge = Vector3.SignedAngle(hipUp, line, axis);
                float flex = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 45f,
                    Mathf.Max(lean, hinge * .8f)));

                // The lower back is slightly concave in a ready stance and straightens
                // with hip flexion. The upper back has a much more visible outward arc.
                // Both endpoints stay anchored, so this does not change grip or reach.
                float lumbar = Mathf.Lerp(-.033f, -.008f, flex);
                float thoracic = Mathf.Lerp(.095f, .185f, flex);
                float blend = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 25f, scoopCurl))) *
                    (goalie ? .65f : 1f);
                // Quartic envelope times a linear bias; solves the desired offsets
                // at t=1/3 (lumbar) and t=2/3 (thoracic). Zero offset and tangent
                // at waist and upper chest regardless of the current pose.
                const float AtThird = 64f / 81f;
                float a = (lumbar + thoracic) / (2f * AtThird);
                float b = 3f * (thoracic - lumbar) / (2f * AtThird);
                for (int i = 0; i < joints.Length - 1; i++)
                {
                    float t = (i + 1f) / joints.Length;
                    float profile = 16f * t * t * (1f - t) * (1f - t);
                    float slope = 32f * t * (1f - t) * (1f - 2f * t);
                    float bias = a + b * (2f * t - 1f);
                    float offset = profile * bias * blend;
                    float tangent = (slope * bias + 2f * b * profile) * blend;
                    float turn = Mathf.Clamp(-Mathf.Atan(tangent) * Mathf.Rad2Deg, -15f, 15f);
                    joints[i].SetPositionAndRotation(joints[i].position + dorsal * (span * offset),
                        Quaternion.AngleAxis(turn, axis) * joints[i].rotation);
                }
            }
        }

        /// <summary>Shares what hangs on the one back joint out over the joints along it, by height.</summary>
        static BoneWeight[] AlongBack(Vector3[] vertices, BoneWeight[] from, Matrix4x4 toRoot, int spine, int first, Vector3 start, Vector3 line)
        {
            var result = (BoneWeight[])from.Clone();
            var bone = new int[5];
            var weight = new float[5];
            for (int v = 0; v < result.Length; v++)
            {
                BoneWeight w = from[v];
                bone[0] = w.boneIndex0; bone[1] = w.boneIndex1; bone[2] = w.boneIndex2; bone[3] = w.boneIndex3;
                weight[0] = w.weight0; weight[1] = w.weight1; weight[2] = w.weight2; weight[3] = w.weight3;
                float share = 0f;
                for (int i = 0; i < 4; i++) if (bone[i] == spine) { share += weight[i]; weight[i] = 0f; }
                if (share <= 0f) continue;
                float at = Mathf.Clamp01(Vector3.Dot(toRoot.MultiplyPoint3x4(vertices[v]) - start, line) / (line.sqrMagnitude * BackTop)) * BackJoints;
                int low = Mathf.Min(BackJoints - 1, Mathf.FloorToInt(at));
                int least = 0;
                for (int i = 1; i < 4; i++) if (weight[i] < weight[least]) least = i;
                bone[least] = low == 0 ? spine : first + low - 1;
                weight[4] = share * (at - low);
                bone[4] = first + low;
                weight[least] = share * (1f - (at - low)); // at most three others share a point with the back
                Array.Sort(weight, bone);
                float sum = weight[1] + weight[2] + weight[3] + weight[4];
                w.boneIndex0 = bone[4]; w.weight0 = weight[4] / sum;
                w.boneIndex1 = bone[3]; w.weight1 = weight[3] / sum;
                w.boneIndex2 = bone[2]; w.weight2 = weight[2] / sum;
                w.boneIndex3 = bone[1]; w.weight3 = weight[1] / sum;
                result[v] = w;
            }
            return result;
        }

        /// <summary>Draws the top of the arm, hidden in the sleeve, in toward its own middle, so no skin shows through the jersey when he bends over.</summary>
        static Vector3[] SlimShoulder(Mesh mesh, BoneWeight[] weights, int spine)
        {
            var vertices = mesh.vertices;
            var share = new float[vertices.Length];
            Vector3 middle = Vector3.zero;
            float sum = 0f;
            for (int v = 0; v < share.Length; v++)
            {
                BoneWeight w = weights[v];
                share[v] = (w.boneIndex0 == spine ? w.weight0 : 0f) + (w.boneIndex1 == spine ? w.weight1 : 0f)
                    + (w.boneIndex2 == spine ? w.weight2 : 0f) + (w.boneIndex3 == spine ? w.weight3 : 0f);
                middle += vertices[v] * share[v];
                sum += share[v];
            }
            var offset = new Vector3[vertices.Length];
            if (sum <= 0f) return offset;
            middle /= sum;
            for (int v = 0; v < share.Length; v++) offset[v] = (middle - vertices[v]) * (.6f * Mathf.SmoothStep(0f, 1f, share[v] / .35f));
            return offset;
        }

        static BoneWeight[] OnShoulders(BoneWeight[] from, int spine, int shoulders)
        {
            var result = (BoneWeight[])from.Clone();
            for (int v = 0; v < result.Length; v++)
            {
                if (result[v].boneIndex0 == spine) result[v].boneIndex0 = shoulders;
                if (result[v].boneIndex1 == spine) result[v].boneIndex1 = shoulders;
                if (result[v].boneIndex2 == spine) result[v].boneIndex2 = shoulders;
                if (result[v].boneIndex3 == spine) result[v].boneIndex3 = shoulders;
            }
            return result;
        }

        bool Build(GameObject player, GameObject helmet)
        {
            Matrix4x4 rootInverse = player.transform.worldToLocalMatrix;
            Transform head = Find(player, "Head"), crown = Find(player, "CrownMarker"), front = Find(player, "FrontMarker"),
                feet = Find(player, "Root");
            Transform hHead = Find(helmet, "HelmetBindHead"), hCrown = Find(helmet, "HelmetBindCrown"), hFront = Find(helmet, "HelmetBindFront");
            if (head == null || crown == null || front == null || feet == null || hHead == null || hCrown == null || hFront == null)
                return Fail("a marker is missing");
            Vector3 waistOrigin = rootInverse.MultiplyPoint3x4(feet.position);
            Vector3 heightAxis = rootInverse.MultiplyVector(crown.position - feet.position);
            float height = heightAxis.magnitude;
            if (height < 1e-5f) return Fail("markers have no height");
            Vector3 waistUp = heightAxis.normalized;
            Vector3 waistForward = Vector3.ProjectOnPlane(
                rootInverse.MultiplyVector(front.position - head.position), waistUp).normalized;

            var parts = player.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in parts)
                foreach (var b in r.bones)
                {
                    if (b == null || boneIndex.ContainsKey(b.name)) continue;
                    boneIndex[b.name] = boneNames.Count;
                    boneNames.Add(b.name);
                    bindposes.Add(b.worldToLocalMatrix * player.transform.localToWorldMatrix);
                }
            if (!boneIndex.TryGetValue("Head", out int headBone)) return Fail("no head bone");
            Transform spine = Find(player, "Spine"), neck = Find(player, "Neck");
            Vector3 backFrom = Vector3.zero, backLine = Vector3.zero; // root space, waist to neck
            if (spine != null && neck != null && boneIndex.TryGetValue("Spine", out int spineBone))
            {
                backFrom = rootInverse.MultiplyPoint3x4(spine.position);
                backLine = rootInverse.MultiplyPoint3x4(neck.position) - backFrom;
                for (int i = 1; i <= BackJoints; i++)
                {
                    Vector3 at = spine.InverseTransformPoint(Vector3.Lerp(spine.position, neck.position, i * BackTop / BackJoints));
                    backAt.Add(at);
                    boneNames.Add(BackName(i));
                    bindposes.Add((spine.localToWorldMatrix * Matrix4x4.Translate(at)).inverse * player.transform.localToWorldMatrix);
                }
                boneNames.Add(Shoulders);
                bindposes.Add(bindposes[spineBone]);
            }
            else spineBone = -1;

            Merge goalieMerge = new Merge(height), goalieHands = new Merge(height);
            // Preserve the original full body for the menu and optional asset fallback.
            Merge field = new Merge(height), left = new Merge(height), right = new Merge(height);
            bool hasL = false, hasR = false;
            Vector3 waistRight = Vector3.Cross(waistUp, waistForward).normalized;
            Vector3 OnJersey(Vector3 p)
            {
                p = (p - waistOrigin) * (1.794f / height); // Blender metres
                bool front = Vector3.Dot(p, waistForward) > JerseyPrint.PanelDepth;
                float across = Vector3.Dot(p, waistRight) / JerseyPrint.PanelWidth;
                return new Vector3(.5f + (front ? -across : across), // read from in front, his right is on the left
                    (Vector3.Dot(p, waistUp) - JerseyPrint.PanelLow) / (JerseyPrint.PanelHigh - JerseyPrint.PanelLow), front ? 1f : -1f);
            }
            Merge bodyMerge = new Merge(height), bareMerge = new Merge(height), helmetMerge = new Merge(height);
            foreach (var r in parts)
            {
                Mesh mesh = r.sharedMesh;
                if (mesh == null || r.bones.Length == 0) continue;
                if (!mesh.isReadable) return Fail(mesh.name + " needs Read/Write enabled in its import settings");
                var bones = r.bones;
                var bw = mesh.boneWeights;
                if (bw.Length != mesh.vertexCount) return Fail(r.name + " has vertices without bone weights");
                for (int i = 0; i < bw.Length; i++)
                {
                    bw[i].boneIndex0 = boneIndex[bones[bw[i].boneIndex0].name];
                    bw[i].boneIndex1 = boneIndex[bones[bw[i].boneIndex1].name];
                    bw[i].boneIndex2 = boneIndex[bones[bw[i].boneIndex2].name];
                    bw[i].boneIndex3 = boneIndex[bones[bw[i].boneIndex3].name];
                }
                // Where the bones put this part at rest; independent of the part's own import transform.
                Matrix4x4 toRoot = rootInverse * bones[0].localToWorldMatrix * mesh.bindposes[0];
                Vector2 line = Outline(r.name, false);
                if (IsFace(r.name))
                {
                    bareMerge.Add(this, mesh, r.sharedMaterials, toRoot, line, bw, true, null);
                    Vector3[] raise = null;
                    if (mesh.blendShapeCount > 0) // "HelmetOn"
                    {
                        raise = new Vector3[mesh.vertexCount];
                        mesh.GetBlendShapeFrameVertices(0, mesh.GetBlendShapeFrameCount(0) - 1, raise, null, null);
                    }
                    helmetMerge.Add(this, mesh, r.sharedMaterials, toRoot, line, bw, true, raise);
                }
                else if (IsEar(r.name)) bareMerge.Add(this, mesh, r.sharedMaterials, toRoot, line, bw, true, null);
                else
                {
                    bool glove = r.name.StartsWith("Glove", StringComparison.Ordinal);
                    bool sourceL = glove && r.name.EndsWith("L", StringComparison.Ordinal);
                    bool sourceR = glove && r.name.EndsWith("R", StringComparison.Ordinal);
                    hasL |= sourceL;
                    hasR |= sourceR;
                    var fieldPart = sourceL ? left : sourceR ? right : field;
                    // The import retains the Blender object name "Shorts"; its two separate leg pieces stay intact.
                    Vector3[] tuck = r.name == "Shorts" && waistForward.sqrMagnitude > .99f
                        ? TuckedWaist(mesh, toRoot, waistOrigin, waistUp, waistForward, height)
                        : spineBone >= 0 && r.name.StartsWith("Arm", StringComparison.Ordinal) ? SlimShoulder(mesh, bw, spineBone) : null;
                    var curved = spineBone < 0 ? bw : r.name.StartsWith("Arm", StringComparison.Ordinal) || r.name.StartsWith("Sleeve", StringComparison.Ordinal)
                        ? OnShoulders(bw, spineBone, boneNames.Count - 1) : AlongBack(mesh.vertices, bw, toRoot, spineBone, boneNames.Count - 1 - BackJoints, backFrom, backLine);
                    Func<Vector3, Vector3> letters = r.name == "Jersey" ? OnJersey : (Func<Vector3, Vector3>)null;
                    fieldPart.Add(this, mesh, r.sharedMaterials, toRoot, line, curved, true, tuck, letters);
                    bodyMerge.Add(this, mesh, r.sharedMaterials, toRoot, line, curved, true, tuck, letters);
                    goalieMerge.Add(this, mesh, r.sharedMaterials, toRoot, line, r.name.StartsWith("Jersey", StringComparison.Ordinal) ? curved : bw, true, tuck, letters);
                    if (!sourceL && !sourceR) goalieHands.Add(this, mesh, r.sharedMaterials, toRoot, line, r.name.StartsWith("Jersey", StringComparison.Ordinal) ? curved : bw, true, tuck, letters);
                }
            }

            // Seat the helmet by the three shared markers, so its import scale or axes do not matter.
            Matrix4x4 hInverse = helmet.transform.worldToLocalMatrix;
            if (!Frame(hInverse.MultiplyPoint3x4(hHead.position), hInverse.MultiplyPoint3x4(hCrown.position), hInverse.MultiplyPoint3x4(hFront.position), out var from) ||
                !Frame(rootInverse.MultiplyPoint3x4(head.position), rootInverse.MultiplyPoint3x4(crown.position), rootInverse.MultiplyPoint3x4(front.position), out var to))
                return Fail("helmet markers do not form a frame");
            Matrix4x4 seat = to * from.inverse;
            int shells = 0;
            foreach (var f in helmet.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = f.GetComponent<MeshRenderer>();
                if (f.sharedMesh == null || mr == null) continue;
                if (!f.sharedMesh.isReadable) return Fail(f.name + " needs Read/Write enabled in its import settings");
                var rigid = new BoneWeight[f.sharedMesh.vertexCount];
                for (int i = 0; i < rigid.Length; i++) { rigid[i].boneIndex0 = headBone; rigid[i].weight0 = 1f; }
                helmetMerge.Add(this, f.sharedMesh, mr.sharedMaterials, seat * hInverse * f.transform.localToWorldMatrix,
                    Outline(f.name, true), rigid, false, null);
                shells++;
            }
            if (shells == 0) return Fail("the helmet has no meshes");

            bool goalie = AddProtector(goalieMerge);
            AddProtector(goalieHands);
            var bind = bindposes.ToArray();
            if (pickable) { solid.Add(bodyMerge); solid.Add(helmetMerge); }
            if (goalie) goalieBody = goalieMerge.ToMesh("Toon goalie body", bind);
            if (hasL && hasR) closedGrip = MakeGrip();
            if (closedGrip != null)
            {
                fieldBody = field.ToMesh("Field body without mitts", bind);
                if (goalie) goalieBare = goalieHands.ToMesh("Goalie body without mitts", bind);
                openSourceL = left.ToMesh("Open glove L", bind);
                openSourceR = right.ToMesh("Open glove R", bind);
            }
            body = bodyMerge.ToMesh("Toon player body", bind);
            bareHead = bareMerge.ToMesh("Toon player bare head", bind);
            helmetHead = helmetMerge.ToMesh("Toon player helmet", bind);
            return true;
        }

        /// <summary>The goalie's chest protector, on the same skeleton. Optional: without it goalies keep the plain model.</summary>
        bool AddProtector(Merge merge)
        {
            var prefab = Resources.Load<GameObject>(GoaliePath);
            if (prefab == null) return false;
            Matrix4x4 rootInverse = prefab.transform.worldToLocalMatrix;
            int added = 0;
            foreach (var r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = r.sharedMesh;
                var bones = r.bones;
                if (mesh == null || bones.Length == 0 || !mesh.isReadable) continue;
                var bw = mesh.boneWeights;
                if (bw.Length != mesh.vertexCount) continue;
                bool known = true;
                foreach (var b in bones) known &= b != null && boneIndex.ContainsKey(b.name);
                if (!known) continue;
                for (int i = 0; i < bw.Length; i++)
                {
                    bw[i].boneIndex0 = boneIndex[bones[bw[i].boneIndex0].name];
                    bw[i].boneIndex1 = boneIndex[bones[bw[i].boneIndex1].name];
                    bw[i].boneIndex2 = boneIndex[bones[bw[i].boneIndex2].name];
                    bw[i].boneIndex3 = boneIndex[bones[bw[i].boneIndex3].name];
                }
                merge.Add(this, mesh, r.sharedMaterials, rootInverse * bones[0].localToWorldMatrix * mesh.bindposes[0],
                    Outline(r.name, false), bw, true, null);
                added++;
            }
            return added > 0;
        }

        Mesh MakeGrip()
        {
            int[] palette = { rowNames.IndexOf("B_GloveDark"), rowNames.IndexOf("B_GloveMid"),
                              rowNames.IndexOf("B_GloveLight") };
            if (Array.IndexOf(palette, -1) >= 0) return null;
            var mesh = ApprovedArtMesh.Load("ClosedGripV3");
            if (mesh == null) return null;
            var normals = mesh.normals;
            var indices = mesh.colors32;
            var hull = new Vector4[normals.Length];
            var uv = new List<Vector4>(normals.Length);
            for (int i = 0; i < normals.Length; i++)
            {
                Vector3 n = normals[i];
                hull[i] = new Vector4(n.x, n.y, n.z, 1f);
                uv.Add(new Vector4(palette[Mathf.Min((int)indices[i].r, 2)], .55f, .25f, 1f));
            }
            mesh.tangents = hull;
            mesh.SetUVs(0, uv);
            mesh.UploadMeshData(true);
            return mesh;
        }

        static bool Fail(string why)
        {
            Debug.LogWarning("Toon player model: " + why + "; using the earlier player model.");
            return false;
        }

        /// <summary>Frees the meshes and materials; only for a copy nothing else is using.</summary>
        internal void Release()
        {
            foreach (var m in materials.Values) Free(m);
            materials.Clear();
            UnityEngine.Object.Destroy(fieldBody);
            UnityEngine.Object.Destroy(openSourceL);
            UnityEngine.Object.Destroy(openSourceR);
            UnityEngine.Object.Destroy(closedGrip);
            UnityEngine.Object.Destroy(body);
            UnityEngine.Object.Destroy(goalieBody);
            UnityEngine.Object.Destroy(goalieBare);
            UnityEngine.Object.Destroy(bareHead);
            UnityEngine.Object.Destroy(helmetHead);
        }

        internal static void Free(Material m)
        {
            if (m == null) return;
            UnityEngine.Object.Destroy(m.GetTexture("_Palette"));
            if (m.GetFloat("_OwnsPrint") > .5f) UnityEngine.Object.Destroy(m.GetTexture("_Print"));
            UnityEngine.Object.Destroy(m);
        }

        // ------------------------------------------------------------------ dressing one player

        /// <summary>Replaces the imported parts on one spawned copy of the prefab with the merged meshes.</summary>
        internal Look Dress(GameObject instance, Dictionary<string, Transform> nodes, in Kit kit, bool goalie = false, bool fieldMatch = false, bool sourceRIsRight = true, Material own = null)
        {
            if (backAt.Count > 0 && nodes.TryGetValue("Spine", out var spine))
            {
                for (int i = 1; i <= backAt.Count; i++) Joint(BackName(i), backAt[i - 1]);
                Joint(Shoulders, Vector3.zero);
            }
            void Joint(string name, Vector3 at)
            {
                var joint = new GameObject(name).transform;
                joint.SetParent(spine, false);
                joint.localPosition = at;
                nodes[name] = joint;
            }
            var bones = new Transform[boneNames.Count];
            for (int i = 0; i < bones.Length; i++)
                if (!nodes.TryGetValue(boneNames[i], out bones[i]) || bones[i] == null) return null;
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = false;
                UnityEngine.Object.Destroy(r.gameObject);
            }
            Material mat = own != null ? own : MaterialFor(kit);
            bool hands = fieldMatch && closedGrip != null && (!goalie || goalieBare != null);
            Make("Body", hands ? (goalie ? goalieBare : fieldBody) : goalie && goalieBody != null ? goalieBody : body);
            var look = new Look { bare = Make("Bare head", bareHead), helmeted = Make("Helmet", helmetHead) };
            if (hands)
            {
                look.openL = Make("Left glove", sourceRIsRight ? openSourceL : openSourceR);
                look.openR = Make("Right glove", sourceRIsRight ? openSourceR : openSourceL);
                look.closedL = ApprovedArtMesh.Place("Closed left", instance.transform, closedGrip, mat).transform;
                look.closedR = ApprovedArtMesh.Place("Closed right", instance.transform, closedGrip, mat).transform;
                // Geometry is baked in game metres. The FBX root carries the import scale.
                float size = 1f / Mathf.Max(.000001f, Mathf.Abs(instance.transform.lossyScale.x));
                look.closedL.localScale = new Vector3(size, -size, size);
                look.closedR.localScale = Vector3.one * size;
                look.SetHands(false, false);
            }
            look.ShowHelmet(true);
            return look;

            GameObject Make(string name, Mesh mesh)
            {
                var go = new GameObject(name);
                go.transform.SetParent(instance.transform, false);
                var s = go.AddComponent<SkinnedMeshRenderer>();
                s.sharedMesh = mesh;
                s.bones = bones;
                s.sharedMaterial = mat;
                s.updateWhenOffscreen = true; // arms stretch to the stick, beyond the rest bounds.
                return go;
            }
        }
    }
}
