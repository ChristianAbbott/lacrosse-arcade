using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    // Field-player mesh is anchored at the existing gameplay pocket; no collider or throw code changes.
    [DefaultExecutionOrder(2050)]
    public sealed class StickFitPreview : MonoBehaviour
    {
        readonly Dictionary<Athlete, GameObject> models = new();
        readonly Dictionary<Renderer, bool> hidden = new();
        Mesh stick, teamStick, goalieStick, teamGoalieStick; // team... = your gear colours
        Material material;
        Material[] looks; // stick and its outline; null = only the plain material
        GameObject ballVisual;
        GameObject ballOwner;
        Renderer originalBall;
        float scan;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<StickFitPreview>() != null) return;
            var g = new GameObject("Stick and ball art preview"); DontDestroyOnLoad(g); g.AddComponent<StickFitPreview>();
        }
        void Awake()
        {
            var shader = Resources.Load<Shader>("Art/WoodlandSurface");
            if (shader != null && shader.isSupported) { material = new Material(shader); stick = ApprovedArtMesh.Load("StickFitV4"); goalieStick = ApprovedArtMesh.Load("GoalieStickV2"); }
            looks = GearLook.Stick();
            if (looks != null) { GearLook.Outlined(stick); GearLook.Outlined(goalieStick); }
        }
        void LateUpdate()
        {
            if (stick == null || material == null) return;
            if (PlayerPrefs.GetInt("LacrosseStickPreview", 1) == 0) { Restore(); return; }
            if (Time.unscaledTime < scan) return;
            scan = Time.unscaledTime + .3f;
            var match = FindAnyObjectByType<LacrosseMatch>();
            if (match == null) { Restore(); return; }
            if (ballOwner != (match.ball == null ? null : match.ball.gameObject))
            {
                Restore();
                if (match.ball != null)
                {
                    ballOwner = match.ball.gameObject; originalBall = ballOwner.GetComponent<Renderer>();
                    var filter = ballOwner.GetComponent<MeshFilter>();
                    if (originalBall != null && filter != null && filter.sharedMesh != null)
                    {
                        ballVisual = ApprovedArtMesh.Place("Half-size ball visual", ballOwner.transform, filter.sharedMesh, originalBall.sharedMaterial);
                        ballVisual.transform.localScale = Vector3.one * .5f;
                        Hide(originalBall);
                    }
                }
            }
            foreach (var a in match.athletes)
            {
                if (a == null || (a.isGoalie && (goalieStick == null || PlayerPrefs.GetInt("LacrosseGoaliePreview", 1) == 0)) || a.stickRig == null || a.pocket == null || models.ContainsKey(a)) continue;
                var shaft = a.stickRig.Find("StickShaft"); var head = a.stickRig.Find("Head");
                if (shaft == null || head == null) continue;
                var r = shaft.GetComponent<Renderer>();
                if (r == null) continue;
                if (a.team == 0 && teamStick == null) teamStick = Painted(stick);
                if (a.team == 0 && a.isGoalie && teamGoalieStick == null) teamGoalieStick = Painted(goalieStick);
                Mesh mesh = a.isGoalie ? (a.team == 0 ? teamGoalieStick : goalieStick) : (a.team == 0 ? teamStick : stick);
                var obj = ApprovedArtMesh.Place(a.isGoalie ? "Goalie stick V2" : "Approved stick V4", a.stickRig, mesh, material);
                if (looks != null) obj.GetComponent<MeshRenderer>().sharedMaterials = looks;
                obj.transform.localPosition = a.pocket.localPosition;
                obj.transform.localRotation = head.localRotation;
                models.Add(a,obj);
                Hide(r);
                foreach (var h in head.GetComponentsInChildren<Renderer>(true)) Hide(h);
            }
        }
        /// <summary>A match was just built: dress it this frame instead of at the next 0.3 s scan.</summary>
        internal void ScanNow() { scan = 0f; }

        /// <summary>Loading progress: sticks fitted, plus the ball. Sticks that keep the original look count as done.</summary>
        internal void CountReady(LacrosseMatch match, ref int done, ref int total)
        {
            bool off = stick == null || material == null || PlayerPrefs.GetInt("LacrosseStickPreview", 1) == 0;
            total++;
            if (off || match.ball == null || ballOwner == match.ball.gameObject) done++;
            foreach (var a in match.athletes)
            {
                total++;
                if (off || models.ContainsKey(a) || !CanFit(a)) done++;
            }
        }
        bool CanFit(Athlete a)
        {
            if (a == null || a.stickRig == null || a.pocket == null) return false;
            if (a.isGoalie && (goalieStick == null || PlayerPrefs.GetInt("LacrosseGoaliePreview", 1) == 0)) return false;
            var shaft = a.stickRig.Find("StickShaft");
            return shaft != null && shaft.GetComponent<Renderer>() != null && a.stickRig.Find("Head") != null;
        }

        /// <summary>The stick with the STICK HEAD and STICK SHAFT colours painted on (the mesh itself if both are standard).</summary>
        internal static Mesh Painted(Mesh source)
        {
            Color? head = TeamSetup.GearColor(TeamSetup.Gear.StickHead), shaft = TeamSetup.GearColor(TeamSetup.Gear.StickShaft);
            if (source == null || (head == null && shaft == null)) return source;
            var mesh = Instantiate(source);
            var v = mesh.vertices;
            var c = mesh.colors32;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear; // the stick shader reads vertex colours as they are
            for (int i = 0; i < c.Length; i++)
            {
                Color32 k = c[i];
                bool metal = (k.r == 199 && k.g == 205 && k.b == 212) || (k.r == 169 && k.g == 176 && k.b == 186); // shaft
                bool plastic = !metal && k.r > 180 && v[i].y > -.35f; // head, strings and throat
                Color? paint = metal ? shaft : plastic ? head : null;
                if (paint == null) continue;
                float shade = Mathf.Min(1f, k.r / (metal ? 199f : 238f));
                Color n = paint.Value * shade;
                n.a = 1f;
                c[i] = linear ? n.linear : n;
            }
            mesh.colors32 = c;
            return mesh;
        }

        void Hide(Renderer r) { if (r == null || hidden.ContainsKey(r)) return; hidden.Add(r,r.enabled); r.enabled=false; }
        void Restore()
        {
            foreach (var r in hidden) if(r.Key != null) r.Key.enabled=r.Value;
            hidden.Clear();
            foreach (var obj in models.Values) if(obj != null) Destroy(obj);
            models.Clear();
            if (ballVisual != null) Destroy(ballVisual);
            ballOwner=null; ballVisual=null; originalBall=null;
            if (teamStick != null && teamStick != stick) Destroy(teamStick);
            teamStick = null;
            if (teamGoalieStick != null && teamGoalieStick != goalieStick) Destroy(teamGoalieStick);
            teamGoalieStick = null;
        }
        void OnDestroy(){ Restore(); if(stick!=null) Destroy(stick); if(goalieStick!=null) Destroy(goalieStick); if(material!=null) Destroy(material); }
    }
}
