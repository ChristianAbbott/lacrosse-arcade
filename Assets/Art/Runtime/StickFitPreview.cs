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
        Mesh stick;
        Material material;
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
            if (shader != null && shader.isSupported) { material = new Material(shader); stick = ApprovedArtMesh.Load("StickFitV4"); }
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
                if (a == null || a.isGoalie || a.stickRig == null || a.pocket == null || models.ContainsKey(a)) continue;
                var shaft = a.stickRig.Find("StickShaft"); var head = a.stickRig.Find("Head");
                if (shaft == null || head == null) continue;
                var r = shaft.GetComponent<Renderer>();
                if (r == null) continue;
                var obj = ApprovedArtMesh.Place("Approved stick V4", a.stickRig, stick, material);
                obj.transform.localPosition = a.pocket.localPosition;
                obj.transform.localRotation = head.localRotation;
                models.Add(a,obj);
                Hide(r);
                foreach (var h in head.GetComponentsInChildren<Renderer>(true)) Hide(h);
            }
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
        }
        void OnDestroy(){ Restore(); if(stick!=null) Destroy(stick); if(material!=null) Destroy(material); }
    }
}
