#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Crosse
{
    // TEST ONLY, never on main. Unity.exe -batchmode -projectPath P -executeMethod Crosse.V41Check.Practice|Match -logFile L
    [DefaultExecutionOrder(3000)]
    public class V41Check : MonoBehaviour
    {
        static readonly float[] Torso = { 0.124f,0.124f,0.124f,0.124f,0.123f,0.129f,0.129f,0.129f,0.128f,0.128f,0.128f,0.128f,0.127f,0.127f,0.127f,0.127f,0.126f,0.126f,0.126f,0.126f,0.125f,0.125f,0.125f,0.125f,0.106f,0.113f,0.102f,0.132f,0.177f,0.208f,0.205f,0.115f,0.125f,0.117f,0.111f,0.169f,0.107f,0.113f,0.119f,0.118f,0.215f,0.216f,0.204f,0.174f,0.143f,0.119f,0.109f,0.099f,0.119f,0.124f,0.139f,0.171f,0.197f,0.223f,0.233f,0.232f,0.208f,0.186f,0.183f,0.191f,0.191f,0.195f,0.212f,0.229f,0.238f,0.232f,0.219f,0.195f,0.164f,0.147f,0.129f,0.114f,0.125f,0.129f,0.143f,0.170f,0.195f,0.207f,0.225f,0.229f,0.216f,0.197f,0.191f,0.190f,0.192f,0.197f,0.213f,0.226f,0.229f,0.217f,0.204f,0.188f,0.161f,0.145f,0.130f,0.120f,0.130f,0.133f,0.147f,0.165f,0.178f,0.191f,0.196f,0.212f,0.216f,0.207f,0.194f,0.188f,0.193f,0.200f,0.211f,0.216f,0.215f,0.198f,0.192f,0.181f,0.166f,0.146f,0.136f,0.127f,0.122f,0.125f,0.146f,0.159f,0.172f,0.186f,0.192f,0.205f,0.214f,0.213f,0.204f,0.203f,0.205f,0.212f,0.219f,0.215f,0.209f,0.194f,0.183f,0.179f,0.160f,0.138f,0.128f,0.119f,0.110f,0.114f,0.125f,0.150f,0.165f,0.176f,0.187f,0.204f,0.215f,0.216f,0.220f,0.202f,0.204f,0.224f,0.221f,0.218f,0.206f,0.189f,0.177f,0.158f,0.137f,0.125f,0.113f,0.106f,0.104f,0.107f,0.119f,0.131f,0.150f,0.167f,0.177f,0.197f,0.216f,0.225f,0.225f,0.221f,0.221f,0.226f,0.225f,0.217f,0.197f,0.177f,0.167f,0.150f,0.131f,0.119f,0.107f,0.100f,0.097f,0.104f,0.115f,0.127f,0.146f,0.161f,0.170f,0.183f,0.211f,0.222f,0.223f,0.220f,0.220f,0.223f,0.222f,0.211f,0.183f,0.172f,0.161f,0.146f,0.127f,0.115f,0.104f,0.100f,0.095f,0.101f,0.112f,0.122f,0.130f,0.134f,0.146f,0.172f,0.201f,0.216f,0.219f,0.216f,0.216f,0.219f,0.216f,0.203f,0.184f,0.174f,0.145f,0.133f,0.122f,0.112f,0.101f,0.098f,0.093f,0.100f,0.110f,0.120f,0.126f,0.131f,0.145f,0.163f,0.194f,0.209f,0.213f,0.210f,0.209f,0.213f,0.209f,0.197f,0.186f,0.171f,0.149f,0.131f,0.120f,0.110f,0.100f,0.097f,0.092f,0.099f,0.110f,0.123f,0.141f,0.152f,0.165f,0.176f,0.197f,0.205f,0.205f,0.201f,0.200f,0.205f,0.205f,0.192f,0.174f,0.168f,0.158f,0.145f,0.123f,0.110f,0.099f,0.096f };
        static readonly string[] Prefs = { "LacrossePractice", "LacrosseShowMenu", "LacrosseSim", "LacrosseDrill", "LacrosseTeamSize", "LacrosseCamMode" };

        public static void Practice() { Go("practice"); }
        public static void Match() { Go("match"); }
        static void Go(string mode)
        {
            foreach (var p in Prefs) SessionState.SetInt("v41." + p, PlayerPrefs.HasKey(p) ? PlayerPrefs.GetInt(p) : -999);
            SessionState.SetString("v41", mode);
            PlayerPrefs.SetInt("LacrossePractice", mode == "practice" ? 1 : 0);
            PlayerPrefs.SetInt("LacrosseShowMenu", 0);
            PlayerPrefs.SetInt("LacrosseSim", 0);
            PlayerPrefs.SetInt("LacrosseDrill", 0);
            PlayerPrefs.SetInt("LacrosseCamMode", 0);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Lacrosse.unity");
            EditorApplication.isPlaying = true;
        }
        static void Restore()
        {
            foreach (var p in Prefs) { int v = SessionState.GetInt("v41." + p, -999); if (v == -999) PlayerPrefs.DeleteKey(p); else PlayerPrefs.SetInt(p, v); }
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            string mode = SessionState.GetString("v41", "");
            if (mode == "") return;
            SessionState.SetString("v41", "");
            var g = new GameObject("V41Check"); DontDestroyOnLoad(g);
            var c = g.AddComponent<V41Check>(); c.mode = mode;
            Application.logMessageReceived += c.OnLog;
        }

        string mode, label = "start";
        int errors, warnings;
        readonly HashSet<string> seen = new HashSet<string>();
        void OnLog(string t, string s, LogType k)
        {
            if (k == LogType.Log) return;
            if (k == LogType.Warning) warnings++; else errors++;
            if (seen.Add(t) && seen.Count < 25) Debug.Log("[V41] CONSOLE " + k + ": " + t + "\n" + s);
        }

        Gamepad pad; GamepadState st; LacrosseMatch m;
        Vector2 ls, rs; bool south, l1, l2, r1, r2, r3, west;
        string outDir;

        void Start()
        {
            Time.captureFramerate = 60;
            outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../v41-out")); Directory.CreateDirectory(outDir);
            pad = InputSystem.AddDevice<Gamepad>("V41Pad");
            Random.InitState(41);
            StartCoroutine(mode == "practice" ? RunPractice() : RunMatch());
        }

        void Send()
        {
            st = new GamepadState { leftStick = ls, rightStick = rs, leftTrigger = l2 ? 1f : 0f, rightTrigger = r2 ? 1f : 0f };
            st = st.WithButton(GamepadButton.South, south).WithButton(GamepadButton.LeftShoulder, l1).WithButton(GamepadButton.RightShoulder, r1)
                   .WithButton(GamepadButton.RightStick, r3).WithButton(GamepadButton.West, west);
            pad.MakeCurrent();
            InputSystem.QueueStateEvent(pad, st);
        }

        void Update() { AudioListener.volume = 0f; Send(); }

        // ------------------------------------------------------------ measuring
        class Stat { public int n; public float grip, ball, clip = -9f, clipFrame, slide, foot, jump, jumpAt, turn; public string jumpWhat = "", clipWhat = ""; public int onN, clipN; public float clipLong; }
        readonly SortedDictionary<string, Stat> stats = new SortedDictionary<string, Stat>();
        class Track { public Dictionary<string, Transform> t = new Dictionary<string, Transform>(); public Vector3 l, r, pocket, root; public Quaternion chest; public bool ok; public bool wasOn, wasShot; public int hand, onFor, clipRun; public bool rR; }
        readonly Dictionary<Athlete, Track> tracks = new Dictionary<Athlete, Track>();
        int lastThrow, shots, synced; float prevShotFrame;
        readonly StringBuilder shotLog = new StringBuilder();

        Track T(Athlete a)
        {
            if (tracks.TryGetValue(a, out var k) && k.t.Count > 0 && k.t["Spine"] != null) return k;
            k = new Track();
            var vis = a.facingRoot.Find("LaxPlayer_v3_Visual");
            if (vis == null) return null;
            foreach (var x in vis.GetComponentsInChildren<Transform>(true)) k.t[x.name] = x;
            return tracks[a] = k;
        }

        int side; // 1 = the rig's R bones are on his right, -1 = on his left; the same model for everybody
        bool RightIsR(Athlete a, Track k, bool shooting)
        {
            if (side == 0 && !shooting) side = a.facingRoot.InverseTransformPoint(k.t["UpperArm_R"].position).x > a.facingRoot.InverseTransformPoint(k.t["UpperArm_L"].position).x ? 1 : -1;
            return side >= 0;
        }

        static float Pen(Vector3 p, Vector3 o, Vector3 r, Vector3 u, Vector3 f)
        {
            p -= o; float x = Vector3.Dot(p, r), y = Vector3.Dot(p, u), z = Vector3.Dot(p, f);
            int h = Mathf.FloorToInt((y + .30f) / .70f * 12f); if (h < 0 || h >= 12) return -1f;
            int a = Mathf.FloorToInt((Mathf.Atan2(x, z) + Mathf.PI) / (2f * Mathf.PI) * 24f) % 24;
            return Torso[h * 24 + a] - Mathf.Sqrt(x * x + z * z);
        }

        void Measure(Athlete a, string lab)
        {
            var k = T(a); if (k == null || a.isGoalie || !a.hasStick || a.Stunned || a.Out) { if (k != null) k.ok = false; return; }
            if (!stats.TryGetValue(lab, out var s)) stats[lab] = s = new Stat();
            a.ProbeV41(out var mix, out bool on, out bool shooting);
            s.n++;
            var fit = a.stickRig.Find("Approved stick V4");
            Vector3 up = fit != null ? fit.up : Vector3.up;
            foreach (var n in new[] { "Closed left", "Closed right" })
                if (on && fit != null && k.t[n].gameObject.activeInHierarchy)
                {
                    Vector3 d = k.t[n].position - fit.TransformPoint(0f, 0f, .015f);
                    s.grip = Mathf.Max(s.grip, Vector3.ProjectOnPlane(d, up).magnitude);
                }
            if (on && a.HasBall) s.ball = Mathf.Max(s.ball, Vector3.Distance(m.ball.transform.position, a.pocket.position));
            // forearms against the torso
            Vector3 o = k.t["Spine"].position, tu = (k.t["Neck"].position - o).normalized;
            bool rR = RightIsR(a, k, shooting);
            k.onFor = on ? (k.wasOn ? k.onFor + 1 : 0) : 0;
            float worst = -9f;
            string R = rR ? "R" : "L", L = rR ? "L" : "R";
            Vector3 tr = Vector3.ProjectOnPlane(k.t["UpperArm_" + R].position - k.t["UpperArm_" + L].position, tu).normalized, tf = Vector3.Cross(tr, tu);
            if (on || a.HasBall)
                foreach (var side in new[] { "L", "R" })
                {
                    Vector3 e = k.t["Forearm_" + side].position, w = k.t["Hand_" + side].position, g = k.t["Grip_" + side].position;
                    float c = Mathf.Max(Pen(Vector3.Lerp(e, w, .3f), o, tr, tu, tf), Pen(Vector3.Lerp(e, w, .6f), o, tr, tu, tf), Pen(w, o, tr, tu, tf), Pen(Vector3.Lerp(w, g, .5f), o, tr, tu, tf), Pen(g, o, tr, tu, tf));
                    worst = Mathf.Max(worst, c);
                    if (c > s.clip) { s.clip = c; s.clipFrame = mix.shotFrame; s.clipWhat = side + (rR == (side == "R") == a.rightHanded ? " top" : " bottom") + " on for " + k.onFor + " hand " + mix.hand.ToString("F1") + " shot " + mix.shot.ToString("F1") + " i" + mix.idle.ToString("F1") + " r" + mix.run.ToString("F1") + " h" + mix.high.ToString("F1") + " s" + mix.sprint.ToString("F1"); }
                }
            if (on || a.HasBall) { s.onN++; k.clipRun = worst > .02f ? k.clipRun + 1 : 0; if (worst > .02f) s.clipN++; s.clipLong = Mathf.Max(s.clipLong, k.clipRun); }
            Vector3 fl = k.t["Foot_L"].position, fr = k.t["Foot_R"].position, root = a.transform.position, pk = a.facingRoot.InverseTransformPoint(a.pocket.position);
            Quaternion chest = Quaternion.LookRotation(tf, tu);
            int hand = a.rightHanded ? 1 : -1;
            if (k.ok && (root - k.root).magnitude < .5f)
            {
                // the lower foot is the planted one: how far does it travel over the grass, as a share of how far he does
                Vector3 df = fl.y < fr.y ? fl - k.l : fr - k.r; df.y = 0f;
                float go = Vector3.ProjectOnPlane(root - k.root, Vector3.up).magnitude;
                s.slide += df.magnitude; s.foot += go;
                bool whip = shooting && mix.shotFrame > 46f && mix.shotFrame < 63f;
                float jump = Vector3.Distance(pk, k.pocket);
                if (!whip && hand == k.hand && jump > s.jump) { s.jump = jump; s.jumpAt = mix.shotFrame; s.jumpWhat = (k.wasOn ? "v41" : "old") + ">" + (on ? "v41" : "old") + (shooting ? " shot" : "") + " carry i" + mix.idle.ToString("F1") + " r" + mix.run.ToString("F1") + " h" + mix.high.ToString("F1") + " s" + mix.sprint.ToString("F1") + " hand " + mix.hand.ToString("F1") + " on for " + k.onFor; }
                if (!whip) s.turn = Mathf.Max(s.turn, Quaternion.Angle(chest, k.chest));
            }
            k.l = fl; k.r = fr; k.root = root; k.pocket = pk; k.chest = chest; k.wasOn = on; k.hand = hand; k.ok = true;
        }

        void LateUpdate()
        {
            if (m == null || m.Loading || m.ball == null) return;
            foreach (var a in m.athletes)
                if (mode == "practice") { if (a == m.controlled) Measure(a, label); }
                else
                {
                    a.ProbeV41(out var x, out bool on, out bool sh);
                    Measure(a, (a == m.controlled ? "you " : "bots ") + (sh ? "shot" : on ? "carry" : a.HasBall ? "old poses with ball" : "other"));
                }
            var b = m.ball;
            if (b.throwId != lastThrow)
            {
                lastThrow = b.throwId;
                if (b.lastKind == Ball.ThrowKind.Shot && b.lastThrower != null)
                {
                    var p = b.lastThrower; p.ProbeV41(out var mx, out bool on, out bool sh);
                    shots++;
                    Vector3 v = p.velocity; v.y = 0f;
                    float off = Vector3.Distance(b.transform.position, p.pocket.position);
                    if (sh && Mathf.Abs(mx.shotFrame - 52f) < .01f) synced++;
                    if (shots < 60) shotLog.AppendLine("[V41] SHOT " + label + " " + p.name + (p.rightHanded ? " R" : " L") + " v41=" + sh + " frame=" + mx.shotFrame.ToString("F1") + " before=" + prevShotFrame.ToString("F1") + " ball-pocket=" + off.ToString("F2") + " speed=" + v.magnitude.ToString("F1") + " plant=" + mx.plant.ToString("F2") + " ballY=" + b.transform.position.y.ToString("F2"));
                }
            }
            if (m.ball.holder != null) { m.ball.holder.ProbeV41(out var y, out _, out _); prevShotFrame = y.shotFrame; }
            Tiles();
        }

        // ------------------------------------------------------------ pictures
        Camera eye; RenderTexture rt; Texture2D sheet; int tile; string sheetName; float[] marks; int nextMark; bool byShot; int frameNo;
        const int W = 300, Cols = 8;
        void Sheet(string name, bool shot, params float[] at)
        {
            Flush(); sheetName = name; marks = at; nextMark = 0; byShot = shot; tile = 0; frameNo = 0;
            sheet = new Texture2D(W * Mathf.Min(Cols, at.Length), W * 2, TextureFormat.RGB24, false);
        }
        void Flush()
        {
            if (sheet == null) return;
            sheet.Apply(); File.WriteAllBytes(Path.Combine(outDir, sheetName + ".png"), sheet.EncodeToPNG()); Destroy(sheet); sheet = null;
        }
        void Tiles()
        {
            if (sheet == null || m.controlled == null || nextMark >= marks.Length) return;
            m.controlled.ProbeV41(out var mix, out _, out bool sh);
            frameNo++;
            float now = byShot ? (sh ? mix.shotFrame : -1f) : frameNo;
            if (now < marks[nextMark]) return;
            nextMark++;
            if (eye == null)
            {
                eye = new GameObject("eye").AddComponent<Camera>(); eye.enabled = false; eye.fieldOfView = 40f; eye.nearClipPlane = .1f;
                eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = new Color(.6f, .75f, .9f);
                rt = new RenderTexture(W, W, 24); eye.targetTexture = rt;
            }
            var p = m.controlled; Vector3 f = p.facingRoot.forward; f.y = 0f; f.Normalize(); Vector3 r = Vector3.Cross(Vector3.up, f) * (p.rightHanded ? 1f : -1f);
            for (int v = 0; v < 2; v++)
            {
                eye.transform.position = p.Pos + (v == 0 ? f * 3.4f - r * 1.6f + Vector3.up * 1.7f : r * 4f + f * .3f + Vector3.up * 1.4f);
                eye.transform.LookAt(p.Pos + Vector3.up * 1.05f);
                eye.Render();
                RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, W), tile * W, (1 - v) * W); RenderTexture.active = null;
            }
            tile++;
            if (nextMark >= marks.Length) Flush();
        }

        // ------------------------------------------------------------ practice
        IEnumerator Wait(float s) { float t = Time.time + s; while (Time.time < t) yield return null; }
        void Neutral() { ls = rs = Vector2.zero; south = l1 = l2 = r1 = r2 = r3 = west = false; }

        IEnumerator Ready(Vector3 at, bool right, string lab)
        {
            Neutral(); label = "reset";
            yield return Wait(.3f);
            float limit = Time.time + 6f;
            while (m.phase != LacrosseMatch.Phase.Playing && Time.time < limit) yield return null;
            var p = m.controlled; p.CancelShot(false); p.rightHanded = right;
            p.Teleport(at, Vector3.forward);
            m.ball.ResetTo(at + Vector3.up); m.ball.Pickup(p);
            tracks.Clear();
            yield return Wait(.7f);
            label = lab;
        }

        IEnumerator RunPractice()
        {
            while (m == null || m.Loading) { m = FindAnyObjectByType<LacrosseMatch>(); yield return null; }
            yield return Wait(.5f);
            foreach (bool right in new[] { true, false })
            {
                string h = right ? "R " : "L ";
                yield return Ready(new Vector3(0, 0, -20), right, h + "1 stand"); if (right) Sheet("carry_stand", false, 5, 18, 31, 44); yield return Wait(1.2f);
                label = h + "2 slow"; ls = new Vector2(0, .27f); yield return Wait(1.5f);
                label = h + "3 medium"; ls = new Vector2(0, .6f); if (right) Sheet("carry_medium", false, 40, 48, 56, 64); yield return Wait(1.5f); Carry("medium");
                label = h + "4 full"; ls = new Vector2(0, 1f); if (right) Sheet("carry_full", false, 40, 46, 52, 58); yield return Wait(1.4f); Carry("full");
                yield return Ready(new Vector3(0, 0, -22), right, h + "5 sprint"); ls = new Vector2(0, 1f); south = true; yield return Wait(.6f); Sheet("carry_sprint" + (right ? "" : "_L"), false, 30, 35, 40, 45, 50, 55, 60, 65); yield return Wait(1.4f); Carry("sprint");
                label = h + "6 sprint off"; south = false; yield return Wait(.6f); Carry("sprint let go");
                label = h + "7 stop"; ls = Vector2.zero; yield return Wait(.6f);

                yield return Ready(new Vector3(-3, 0, 8), right, h + "planted full"); Sheet("shot_planted" + (right ? "" : "_L"), true, 10, 36, 46, 49, 51, 52, 55, 62); yield return Shoot(1.0f, Vector2.zero, Vector2.zero);
                yield return Ready(new Vector3(-8, 0, 6), right, h + "run across full"); ls = new Vector2(1, 0); yield return Wait(.4f); Sheet("shot_across" + (right ? "" : "_L"), true, 10, 36, 46, 49, 51, 52, 55, 62); yield return Shoot(.9f, ls, ls);
                yield return Ready(new Vector3(8, 0, 6), right, h + "run across other"); ls = new Vector2(-1, 0); yield return Wait(.4f); yield return Shoot(.9f, ls, ls);
                yield return Ready(new Vector3(2, 0, -8), right, h + "run forward full"); ls = new Vector2(0, 1); yield return Wait(.4f); Sheet("shot_forward" + (right ? "" : "_L"), true, 10, 36, 46, 49, 51, 52, 55, 62); yield return Shoot(.9f, ls, ls);
                yield return Ready(new Vector3(0, 0, 12), right, h + "run away half"); ls = new Vector2(.5f, -.85f); yield return Wait(.4f); yield return Shoot(.45f, ls, ls);
                yield return Ready(new Vector3(-6, 0, 6), right, h + "run then stop"); ls = new Vector2(1, 0); yield return Wait(.4f); yield return Shoot(.8f, ls, Vector2.zero);
                yield return Ready(new Vector3(-6, 0, 6), right, h + "run aim other way"); ls = new Vector2(1, 0); yield return Wait(.4f); yield return Shoot(.8f, ls, new Vector2(-.7f, .7f));
                yield return Ready(new Vector3(0, 0, 8), right, h + "quick stand"); Sheet("shot_quick" + (right ? "" : "_L"), true, 40, 42, 44, 46, 49, 52, 56, 65); yield return Flick();
                yield return Ready(new Vector3(-5, 0, 6), right, h + "quick run"); ls = new Vector2(.8f, .6f); yield return Wait(.4f); yield return Flick();
                yield return Ready(new Vector3(0, 0, -4), right, h + "sprint shot"); ls = new Vector2(0, 1); south = true; yield return Wait(1.2f); south = false; yield return Shoot(.7f, ls, ls);
                yield return Ready(new Vector3(3, 0, 6), right, h + "bounce"); l1 = false; yield return Shoot(.8f, Vector2.zero, Vector2.zero, true);
                yield return Ready(new Vector3(0, 0, 8), right, h + "jump"); Sheet("shot_jump" + (right ? "" : "_L"), true, 5, 20, 40, 49, 52, 55, 60, 65); rs = new Vector2(0, -1); yield return Wait(.5f); south = true; yield return Wait(.15f); south = false; rs = new Vector2(0, 1); yield return Wait(1f);
                yield return Ready(new Vector3(0, 0, 8), right, h + "sidearm"); rs = new Vector2(right ? .75f : -.75f, -.75f); yield return Wait(.6f); rs = new Vector2(0, 1); yield return Wait(1f);
                yield return Ready(new Vector3(0, 0, 8), right, h + "fake"); rs = new Vector2(0, -1); yield return Wait(.6f); st = default; yield return Fake(); 
                yield return Ready(new Vector3(0, 0, -5), right, h + "dodges"); ls = new Vector2(0, 1); yield return Wait(.5f); l1 = true; rs = new Vector2(0, 1); yield return Wait(.1f); rs = Vector2.zero; yield return Wait(1.9f); rs = new Vector2(0, -1); yield return Wait(.1f); rs = Vector2.zero; l1 = false; yield return Wait(1f);
                yield return Ready(new Vector3(0, 0, 0), right, h + "protect"); l2 = true; ls = new Vector2(1, 0); yield return Wait(1f); l2 = false; yield return Wait(.5f);
                yield return Ready(new Vector3(0, 0, -10), right, h + "swap hands"); ls = new Vector2(0, 1); yield return Wait(.5f); r3 = true; yield return Wait(.05f); r3 = false; yield return Wait(.8f);
            }
            Report();
        }

        IEnumerator Fake() { rs = new Vector2(0, -1); InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = rs }.WithButton(GamepadButton.East)); yield return null; rs = Vector2.zero; yield return Wait(.8f); }

        void Carry(string w)
        {
            m.controlled.ProbeV41(out var x, out bool on, out _); Vector3 v = m.controlled.velocity; v.y = 0f;
            Debug.Log("[V41] CARRY " + label + " " + w + ": on=" + on + " speed=" + v.magnitude.ToString("F1") + " idle=" + x.idle.ToString("F2") + " run=" + x.run.ToString("F2") + " high=" + x.high.ToString("F2") + " sprint=" + x.sprint.ToString("F2"));
        }

        IEnumerator Shoot(float wind, Vector2 move, Vector2 aim, bool bounce = false)
        {
            ls = move; rs = new Vector2(0, -1); yield return Wait(wind);
            float v0 = m.controlled.velocity.magnitude;
            rs = new Vector2(0, 1); l1 = bounce; yield return null; yield return null; yield return null;
            ls = aim; rs = Vector2.zero;
            int id = m.ball.throwId; float limit = Time.time + 1f, least = 99f;
            while (m.ball.throwId == id && Time.time < limit) { least = Mathf.Min(least, m.controlled.velocity.magnitude); yield return null; }
            Debug.Log("[V41] MOVE " + label + ": speed winding " + v0.ToString("F1") + ", slowest while aiming " + least.ToString("F1") + ", at release " + m.controlled.velocity.magnitude.ToString("F1") + (Time.time >= limit ? "  NO SHOT" : ""));
            l1 = false; yield return Wait(.9f);
        }
        IEnumerator Flick() { rs = Vector2.zero; yield return Wait(.1f); rs = new Vector2(0, 1); yield return Wait(.1f); rs = Vector2.zero; yield return Wait(1f); }

        // ------------------------------------------------------------ a whole game, playing you on the pad
        IEnumerator RunMatch()
        {
            while (m == null || m.Loading) { m = FindAnyObjectByType<LacrosseMatch>(); yield return null; }
            label = "match";
            float limit = Time.time + 900f, plan = 0f, started = 0f; int kind = 0; bool shooting = false;
            while (m.phase != LacrosseMatch.Phase.GameOver && Time.time < limit)
            {
                Neutral();
                var p = m.controlled;
                if (m.phase == LacrosseMatch.Phase.Countdown) { west = south = Time.frameCount % 20 < 3; r2 = false; }
                else if (p != null && m.phase == LacrosseMatch.Phase.Playing)
                {
                    Vector3 to; 
                    if (p.HasBall)
                    {
                        to = m.GoalPos(1 - p.team) - p.Pos; to.y = 0f; float d = to.magnitude;
                        if (!shooting && d < 11.5f && d > 4f && Time.time > plan) { shooting = true; started = Time.time; kind = Random.Range(0, 5); }
                        if (shooting)
                        {
                            float t = Time.time - started;
                            if (kind == 0) { if (t > .2f && t < .28f) rs = new Vector2(0, 1); if (t > 1f) { shooting = false; plan = Time.time + 1f; } }
                            else { rs = t < .7f ? new Vector2(0, -1) : t < .8f ? new Vector2(0, 1) : Vector2.zero; if (t > 1.6f) { shooting = false; plan = Time.time + 1f; } }
                            if (kind == 1) to = Vector3.zero; else to = Vector3.Cross(Vector3.up, to.normalized) * (kind % 2 == 0 ? 1f : -1f) + to.normalized * .5f;
                        }
                        else { south = d > 15f; if (Time.frameCount % 240 == 0 && d > 14f) r2 = true; if (d < 5f) to = -to; }
                    }
                    else
                    {
                        shooting = false;
                        Athlete h = m.ball.holder;
                        to = m.ball.transform.position - p.Pos; to.y = 0f;
                        if (h != null && h.team == p.team) { to = m.GoalPos(1 - p.team) + new Vector3(6f, 0f, p.team == 0 ? -9f : 9f) - p.Pos; to.y = 0f; west = Time.frameCount % 90 < 3; }
                        else if (h != null && to.magnitude < 2f) r1 = Time.frameCount % 60 < 3;
                        else south = to.magnitude > 7f;
                    }
                    if (to.sqrMagnitude > .3f) { Vector3 c = Quaternion.Euler(0, -m.cam.Yaw, 0) * to.normalized; ls = new Vector2(c.x, c.z); }
                }
                yield return null;
            }
            Debug.Log("[V41] MATCH over=" + (m.phase == LacrosseMatch.Phase.GameOver) + " score " + m.score[0] + "-" + m.score[1] + " size " + LacrosseMatch.TeamSize + " game seconds " + Time.time.ToString("F0"));
            Report();
        }

        void Report()
        {
            Flush(); StopAllCoroutines();
            foreach (var kv in stats)
            {
                var s = kv.Value; if (kv.Key == "reset") continue;
                Debug.Log("[V41] STAT " + kv.Key + ": n=" + s.n + " gripDrift=" + s.grip.ToString("F3") + " ballOff=" + s.ball.ToString("F3") + " armInTorso=" + s.clip.ToString("F3") + "@" + s.clipFrame.ToString("F0") + " (" + s.clipWhat + "; over 2cm " + s.clipN + "/" + s.onN + " frames, longest " + s.clipLong + ")" + " slide=" + (s.foot > .3f ? (s.slide / s.foot).ToString("F2") : "still " + s.slide.ToString("F2") + "m") + " stickJump=" + s.jump.ToString("F2") + "@" + s.jumpAt.ToString("F0") + " (" + s.jumpWhat + ") chestTurn=" + s.turn.ToString("F0"));
            }
            Debug.Log(shotLog.ToString());
            Debug.Log("[V41] DONE " + mode + " shots=" + shots + " onFrame52=" + synced + " errors=" + errors + " warnings=" + warnings);
            Restore();
            EditorApplication.Exit(0);
        }
    }

    public partial class Athlete
    {
        public void ProbeV41(out CarryShootV41.Mix m, out bool on, out bool shooting) { m = mix; on = v41On; shooting = v41Shooting; }
    }
}
#endif
