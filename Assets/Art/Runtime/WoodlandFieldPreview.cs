using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Crosse
{
    // Visual-only Woodland Field V2 preview. FieldBuilder remains responsible for physics,
    // pitch dimensions, markings, goal positions and scoring. The old stadium can be restored.
    [DefaultExecutionOrder(2100)]
    public sealed class WoodlandFieldPreview : MonoBehaviour
    {
        readonly List<Mesh> ownedMeshes = new();
        readonly List<Material> ownedMaterials = new();
        readonly Dictionary<Renderer, Material> replaced = new();
        readonly Dictionary<Renderer, bool> hidden = new();
        readonly Vector4[] feet = new Vector4[28];
        readonly List<Transform> cleats = new();
        Mesh[] trees;
        WoodlandCommunityProps community;
        Shader surface, sky;
        Material oldSky;
        Camera cam;
        CameraClearFlags oldClear;
        LacrosseMatch active;
        GameObject visuals;
        float nextScan;
        bool failed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<WoodlandFieldPreview>() != null) return;
            var go = new GameObject("Woodland Field art preview"); DontDestroyOnLoad(go); go.AddComponent<WoodlandFieldPreview>();
        }
        void Awake()
        {
            surface=Resources.Load<Shader>("Art/WoodlandSurface"); sky=Resources.Load<Shader>("Art/WoodlandSky");
            if(surface==null || !surface.isSupported || sky==null || !sky.isSupported) { failed=true; return; }
            trees=new Mesh[5];
            for(int i=0;i<trees.Length;i++) { trees[i]=ApprovedArtMesh.Load("WoodlandTree"+i); if(trees[i]==null) failed=true; }
        }
        void LateUpdate()
        {
            if(failed) return;
            if(PlayerPrefs.GetInt("LacrosseWoodlandPreview",1)==0){ if(visuals!=null) Restore(); return; }
            if(Time.unscaledTime>=nextScan)
            {
                nextScan=Time.unscaledTime+.3f;
                var match=FindAnyObjectByType<LacrosseMatch>();
                if(match!=active || (match!=null && visuals==null))
                {
                    Restore();
                    if(match!=null) TryBuild(match);
                }
            }
            if(visuals==null) return;
            community?.Tick(active,Camera.main);
            int count=0;
            foreach(var foot in cleats)
            {
                if(foot==null || count>=feet.Length) continue;
                Vector3 p=foot.position;
                feet[count++]=new Vector4(p.x,p.y,p.z,Mathf.Clamp01((.32f-p.y)/.24f));
            }
            Shader.SetGlobalVectorArray("_WoodlandFeet",feet);
            Shader.SetGlobalInt("_WoodlandFootCount",count);
        }
        /// <summary>A match was just built: dress it this frame instead of at the next 0.3 s scan.</summary>
        internal void ScanNow() { nextScan=0; }
        /// <summary>Loading progress: the field counts as several players' worth of work.</summary>
        internal void CountReady(LacrosseMatch match, ref int done, ref int total)
        {
            total+=4;
            if(failed || PlayerPrefs.GetInt("LacrosseWoodlandPreview",1)==0 || (visuals!=null && active==match)) done+=4;
        }
        Material Mat(Color c, float turf=0, float grass=0)
        {
            var m=new Material(surface); m.SetColor("_Tint",c);m.SetFloat("_Turf",turf);m.SetFloat("_Grass",grass);
            ownedMaterials.Add(m);return m;
        }
        void TryBuild(LacrosseMatch match)
        {
            var world=match.transform.Find("World");
            if(world==null || world.Find("Ground")==null) return;
            active=match;
            try
            {
                visuals=new GameObject("Woodland V2 visual environment");
                visuals.transform.SetParent(world,false);
                float hw=LacrosseMatch.HalfWid,hl=LacrosseMatch.HalfLen;
                var turf=Mat(new Color(.39f,.67f,.22f),1);
                var stripe=Mat(new Color(.47f,.73f,.26f),1);
                var apron=Mat(new Color(.32f,.56f,.20f),1);
                var grass=Mat(Color.white,0,1);
                var leaves=Mat(Color.white);
                var random=new System.Random(813);
                BuildTerrain(hw,hl,apron);
                BuildTrees(hw,hl,random,leaves);
                community=new WoodlandCommunityProps(visuals.transform,hw,hl,leaves,ownedMeshes);
                BuildGrass(hw,hl,random,grass);
                // Commit visual changes only after resources and meshes have been constructed.
                foreach(Transform child in world)
                {
                    var r=child.GetComponent<Renderer>();
                    if(r==null) continue;
                    string n=child.name;
                    Material replacement=n=="Ground"?turf:n=="Stripe"?stripe:n.StartsWith("Apron",StringComparison.Ordinal)?apron:n=="CreaseFill"?turf:null;
                    if(replacement!=null){replaced.Add(r,r.sharedMaterial);r.sharedMaterial=replacement;}
                    if(n=="Riser"||n=="Fans"||n=="FanHeads"||n=="AdBoard"||n=="AdStripe"){hidden.Add(r,r.enabled);r.enabled=false;}
                }
                cam=Camera.main;
                if(cam!=null)
                {
                    oldSky=RenderSettings.skybox;oldClear=cam.clearFlags;
                    var m=new Material(sky);ownedMaterials.Add(m);RenderSettings.skybox=m;cam.clearFlags=CameraClearFlags.Skybox;
                }
                foreach(var a in match.athletes)
                {
                    if(a==null||a.facingRoot==null) continue;
                    var l=a.facingRoot.Find("LegL/Cleat");var r=a.facingRoot.Find("LegR/Cleat");
                    if(l!=null) cleats.Add(l); if(r!=null) cleats.Add(r);
                }
            }
            catch(Exception ex){Debug.Log("Woodland preview fallback: "+ex.GetType().Name);Restore();failed=true;}
        }
        static float Height(float x,float z,float hw,float hl)
        {
            float d=Mathf.Max(Mathf.Abs(x)-hw,Mathf.Abs(z)-hl);
            return -.035f+Mathf.SmoothStep(0,1,Mathf.Clamp01((d-6)/15))*(.45f+1.2f*Mathf.Sin(x*.062f)*Mathf.Cos(z*.048f)+.65f*Mathf.Sin(z*.12f+x*.025f));
        }
        void BuildTerrain(float hw,float hl,Material mat)
        {
            const int n=100;
            var v=new Vector3[(n+1)*(n+1)];var tri=new List<int>();var colors=new Color32[v.Length];
            for(int j=0;j<=n;j++)for(int i=0;i<=n;i++)
            {
                float x=-125+i*250f/n,z=-125+j*250f/n;int k=j*(n+1)+i;
                v[k]=new Vector3(x,Height(x,z,hw,hl),z);colors[k]=new Color32(255,255,255,255);
                if(i==n||j==n)continue;
                tri.Add(k);tri.Add(k+n+1);tri.Add(k+1);
                tri.Add(k+1);tri.Add(k+n+1);tri.Add(k+n+2);
            }
            var m=new Mesh{name="Rolling meadow"};ownedMeshes.Add(m);m.vertices=v;m.colors32=colors;m.triangles=tri.ToArray();m.RecalculateNormals();m.RecalculateBounds();
            var meadow=ApprovedArtMesh.Place("Rolling meadow (visual only)",visuals.transform,m,mat);
            meadow.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off; // shading itself drew a faint circle round the camera (see FieldBuilder)
        }
        static float Range(System.Random r,float lo,float hi)=>lo+(hi-lo)*(float)r.NextDouble();
        void BuildTrees(float hw,float hl,System.Random r,Material mat)
        {
            void Tree(float x,float z,float scale)
            {
                WoodlandCommunityProps.ClearTree(ref x,ref z,hw,hl);
                var obj=ApprovedArtMesh.Place("Woodland tree",visuals.transform,trees[r.Next(trees.Length)],mat);
                obj.transform.localPosition=new Vector3(x,Height(x,z,hw,hl),z);
                obj.transform.localRotation=Quaternion.Euler(0,Range(r,0,360),0);
                obj.transform.localScale=new Vector3(scale,scale*Range(r,.86f,1.17f),scale);
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(float z=-hl-9;z<=hl+9;z+=6.5f)Tree(side*(hw+Range(r,8,13)),z+Range(r,-1.8f,1.8f),Range(r,.8f,1.25f));
                for(float x=-hw-12;x<=hw+12;x+=6.5f)Tree(x+Range(r,-2,2),side*(hl+Range(r,8,13)),Range(r,.85f,1.3f));
                for(float x=-hw-18;x<=hw+18;x+=9)Tree(x+Range(r,-3,3),side*(hl+Range(r,24,35)),Range(r,1.0f,1.45f));
                for(float z=-hl;z<=hl;z+=10)Tree(side*(hw+Range(r,10,15)),z+Range(r,-2,2),Range(r,.37f,.68f));
            }
            for(int i=0;i<30;i++)
            {
                float x=Range(r,-90,90),z=Range(r,-95,95);
                if(Mathf.Abs(x)<hw+19&&Mathf.Abs(z)<hl+19)continue;
                Tree(x,z,Range(r,.8f,1.5f));
            }
        }
        static bool Painted(float x,float z,float hw,float hl)
        {
            if(Mathf.Abs(Mathf.Abs(x)-hw)<.19f||Mathf.Abs(Mathf.Abs(z)-hl)<.19f||Mathf.Abs(z)<.17f||Mathf.Abs(new Vector2(x,z).magnitude-3)<.19f||Mathf.Abs(x)<.8f&&Mathf.Abs(z)<.8f)return true;
            float r=LacrosseMatch.ArchR;
            for(int side=-1;side<=1;side+=2)
            {
                float dz=z-side*LacrosseMatch.GoalZ,rad=new Vector2(x,dz).magnitude;
                if(Mathf.Abs(rad-LacrosseMatch.CreaseR)<.2f||dz*side<0&&Mathf.Abs(rad-r)<.2f||dz*side>=0&&Mathf.Abs(Mathf.Abs(x)-r)<.2f)return true;
            }
            return false;
        }
        void BuildGrass(float hw,float hl,System.Random r,Material mat)
        {
            // Tiled, cullable micro-geometry; budget scales with pitch area, no grass colliders.
            const float tile=8;
            var palette=new Color32[]{new(111,162,62,255),new(126,174,68,255),new(93,145,49,255),new(140,183,75,255)};
            for(float x0=-hw;x0<hw;x0+=tile)for(float z0=-hl;z0<hl;z0+=tile)
            {
                float x1=Mathf.Min(x0+tile,hw),z1=Mathf.Min(z0+tile,hl);
                int count=Mathf.RoundToInt((x1-x0)*(z1-z0)*32);
                var v=new List<Vector3>(count*5);var uv=new List<Vector2>(count*5);var colors=new List<Color32>(count*5);var t=new List<int>(count*9);
                for(int i=0;i<count;i++)
                {
                    float x=Range(r,x0,x1),z=Range(r,z0,z1);
                    if(Painted(x,z,hw,hl))continue;
                    float a=Range(r,0,Mathf.PI*2),w=Range(r,.004f,.011f),h=Range(r,.035f,.075f),lean=Range(r,.007f,.033f);
                    var side=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));var d=new Vector3(-side.z,0,side.x);
                    var p=new Vector3(x,.023f,z);int k=v.Count;Color32 c=palette[r.Next(palette.Length)];
                    v.Add(p-side*w);v.Add(p+side*w);v.Add(p+side*w*.55f+Vector3.up*h*.5f+d*lean*.3f);v.Add(p+Vector3.up*h+d*lean);v.Add(p-side*w*.55f+Vector3.up*h*.5f+d*lean*.3f);
                    uv.Add(new Vector2(0,0));uv.Add(new Vector2(1,0));uv.Add(new Vector2(1,.5f));uv.Add(new Vector2(.5f,1));uv.Add(new Vector2(0,.5f));
                    for(int j=0;j<5;j++)colors.Add(c);
                    t.Add(k);t.Add(k+1);t.Add(k+2);t.Add(k);t.Add(k+2);t.Add(k+4);t.Add(k+4);t.Add(k+2);t.Add(k+3);
                }
                if(v.Count==0)continue;
                var mesh=new Mesh{name="Turf tile"};ownedMeshes.Add(mesh);mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
                var obj=ApprovedArtMesh.Place("Reactive turf tile",visuals.transform,mesh,mat);obj.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
        }
        void Restore()
        {
            foreach(var p in replaced)if(p.Key!=null)p.Key.sharedMaterial=p.Value;
            foreach(var p in hidden)if(p.Key!=null)p.Key.enabled=p.Value;
            replaced.Clear();hidden.Clear();cleats.Clear();community=null;
            if(cam!=null){cam.clearFlags=oldClear;RenderSettings.skybox=oldSky;}
            cam=null;oldSky=null;
            Shader.SetGlobalInt("_WoodlandFootCount",0);
            if(visuals!=null)Destroy(visuals);visuals=null;
            foreach(var m in ownedMeshes)if(m!=null)Destroy(m);
            foreach(var m in ownedMaterials)if(m!=null)Destroy(m);
            ownedMeshes.Clear();ownedMaterials.Clear();active=null;
        }
        void OnDestroy(){Restore();if(trees!=null)foreach(var m in trees)if(m!=null)Destroy(m);}
    }
}
