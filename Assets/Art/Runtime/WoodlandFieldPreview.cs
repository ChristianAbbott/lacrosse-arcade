using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Crosse
{
    // Visual-only Woodland Field V3 preview. FieldBuilder remains responsible for physics,
    // pitch dimensions, markings, goal positions and scoring. The old stadium can be restored.
    [DefaultExecutionOrder(11000)] // final visual feet and replay camera have been posed
    public sealed class WoodlandFieldPreview : MonoBehaviour
    {
        readonly List<Mesh> ownedMeshes = new();
        readonly List<Material> ownedMaterials = new();
        readonly Dictionary<Renderer, Material> replaced = new();
        readonly Dictionary<Renderer, bool> hidden = new();
        readonly Vector4[] feet = new Vector4[28];
        readonly List<Transform> cleats = new(); // V2 fallback
        readonly List<MeshRenderer> grassTiles = new();
        readonly Dictionary<Athlete, Vector3> previousRoots = new();
        WoodlandPressureMap pressure;
        Texture2D pressureTexture, skyTexture;
        BasePlayerFieldPreview players;
        float nextPressure, pressureElapsed;
        bool v3;
        Mesh[] trees;
        WoodlandCommunityProps community;
        StadiumNight night;       // null in a day game
        readonly List<MeshRenderer> treeRenderers = new();
        Material skyMaterial, propMaterial;
        bool nightFailed;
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
            skyTexture=Resources.Load<Texture2D>("Art/Woodland_Sky_V3");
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
            if(visuals==null)
            {
                if(night!=null){night=null;StadiumNight.Daylight();} // the match and its field are gone: the menus are lit as before
                return;
            }
            TickNight();
            Camera view=Camera.main;
            community?.Tick(active,view);
            if(v3)
            {
                TickPressure();
                // Skip submitting distant chunks altogether, beyond the shader's soft fade.
                // No change to camera state; uses the final camera pose even during replays.
                foreach(var tile in grassTiles)
                {
                    bool visible=view==null || tile.bounds.SqrDistance(view.transform.position)<29f*29f;
                    if(tile.enabled!=visible) tile.enabled=visible;
                }
                return;
            }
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
        // Day or night can change at any time, also from the pause menu.
        void TickNight()
        {
            bool want=StadiumNight.Wanted && v3 && !nightFailed;
            if(want && night==null)
            {
                night=StadiumNight.Create(visuals.transform,active,LacrosseMatch.HalfWid,LacrosseMatch.HalfLen,propMaterial,skyMaterial,community.SnackBar,treeRenderers,ownedMeshes,ownedMaterials);
                nightFailed=night==null; // no shader for it: stay in daylight
            }
            else if(!want && night!=null){night.Remove();night=null;}
            night?.Tick(active);
        }
        void TickPressure()
        {
            if(pressure==null || pressureTexture==null) return;
            // Freeze while paused and in replay. Position history is cleared so a restart
            // or teleport cannot paint a streak over the pitch.
            if(Time.deltaTime<=0 || active.Loading)
            {
                previousRoots.Clear(); pressureElapsed=0;
                return;
            }
            pressureElapsed+=Time.deltaTime;
            if(Time.unscaledTime<nextPressure) return;
            nextPressure=Time.unscaledTime+1f/24f;
            pressure.Recover(Mathf.Min(.15f,pressureElapsed)); pressureElapsed=0;
            if(players==null) players=FindAnyObjectByType<BasePlayerFieldPreview>();
            float ground=visuals.transform.position.y;
            foreach(var a in active.athletes)
            {
                if(a==null || a.Out || a.facingRoot==null || !a.gameObject.activeInHierarchy) continue;
                Vector3 at=a.Pos;
                Vector3 move=previousRoots.TryGetValue(a,out var last)?at-last:Vector3.zero;
                previousRoots[a]=at;
                if(move.sqrMagnitude>1.44f) move=Vector3.zero;
                if(players!=null && players.TrySolePoints(a,out var lh,out var lt,out var rh,out var rt))
                {
                    Stamp(lh,ground,move); Stamp(lt,ground,move);
                    Stamp(rh,ground,move); Stamp(rt,ground,move);
                }
                else // primitive or dress still loading: use the actual legacy sole, never the athlete root
                {
                    foreach(string side in SolePaths)
                    {
                        var f=a.facingRoot.Find(side);
                        if(f!=null)
                        {
                            Stamp(f.TransformPoint(new Vector3(0,-.5f,-.25f)),ground,move);
                            Stamp(f.TransformPoint(new Vector3(0,-.5f,.35f)),ground,move);
                        }
                    }
                }
            }
            pressure.Encode(); pressureTexture.LoadRawTextureData(pressure.Pixels);pressureTexture.Apply(false,false);
        }
        static readonly string[] SolePaths={"LegL/Cleat","LegR/Cleat"};
        void Stamp(Vector3 point,float ground,Vector3 travel)
        {
            float height=point.y-ground;
            // A contact is strongest when actually planted; don't stamp elevated running feet.
            if(height>.13f || height<-.22f) return;
            pressure.Stamp(point.x,point.z,1-Mathf.Clamp01((height-.025f)/.105f),travel.x,travel.z);
        }
        void BuildPressure(float hw,float hl)
        {
            Vector3 at=visuals.transform.position;
            float x=at.x-hw-.5f,z=at.z-hl-.5f,width=2*hw+1,length=2*hl+1;
            pressure=new WoodlandPressureMap(x,z,width,length);
            pressureTexture=new Texture2D(WoodlandPressureMap.Size,WoodlandPressureMap.Size,TextureFormat.RGBA32,false,true)
            {name="Woodland pressure (visual only)",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            pressureTexture.LoadRawTextureData(pressure.Pixels);pressureTexture.Apply(false,false);
            Shader.SetGlobalVector("_WoodlandPressureBounds",new Vector4(x,z,1/width,1/length));
            Shader.SetGlobalTexture("_WoodlandPressure",pressureTexture);
            Shader.SetGlobalFloat("_WoodlandPressureActive",1);
            nextPressure=0;pressureElapsed=0;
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
            m.SetFloat("_V3",v3?1:0);ownedMaterials.Add(m);return m;
        }
        void TryBuild(LacrosseMatch match)
        {
            var world=match.transform.Find("World");
            if(world==null || world.Find("Ground")==null) return;
            active=match;
            try
            {
                v3=PlayerPrefs.GetInt("LacrosseWoodlandStyle",3)>=3 && skyTexture!=null &&
                    SystemInfo.SupportsTextureFormat(TextureFormat.RGBA32);
                visuals=new GameObject(v3?"Woodland V3 visual environment":"Woodland V2 visual environment");
                visuals.transform.SetParent(world,false);
                float hw=LacrosseMatch.HalfWid,hl=LacrosseMatch.HalfLen;
                var turf=Mat(v3?new Color(.43f,.61f,.29f):new Color(.39f,.67f,.22f),1);
                var stripe=Mat(v3?new Color(.46f,.64f,.31f):new Color(.47f,.73f,.26f),1);
                var apron=Mat(v3?new Color(.34f,.49f,.26f):new Color(.32f,.56f,.20f),1);
                var grass=Mat(Color.white,0,1);
                var leaves=Mat(Color.white);
                var foliage=v3?Mat(Color.white):leaves;
                if(v3)
                {
                    foliage.SetFloat("_Foliage",1);
                    BuildPressure(hw,hl);
                }
                var random=new System.Random(813);
                BuildTerrain(hw,hl,apron);
                BuildTrees(hw,hl,random,foliage);
                propMaterial=leaves;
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
                    var m=new Material(sky);ownedMaterials.Add(m);
                    if(v3){m.SetTexture("_CloudSky",skyTexture);m.SetFloat("_BakedSky",1);}
                    skyMaterial=m;
                    RenderSettings.skybox=m;cam.clearFlags=CameraClearFlags.Skybox;
                }
                if(!v3) foreach(var a in match.athletes)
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
                treeRenderers.Add(obj.GetComponent<MeshRenderer>());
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
        static bool Painted(float x,float z,float hw,float hl,bool wider)
        {
            float margin=wider?.26f:.19f;
            if(Mathf.Abs(Mathf.Abs(x)-hw)<margin||Mathf.Abs(Mathf.Abs(z)-hl)<margin||Mathf.Abs(z)<margin-.02f||Mathf.Abs(new Vector2(x,z).magnitude-3)<margin||Mathf.Abs(x)<.8f&&Mathf.Abs(z)<.8f)return true;
            float r=LacrosseMatch.ArchR;
            for(int side=-1;side<=1;side+=2)
            {
                float dz=z-side*LacrosseMatch.GoalZ,rad=new Vector2(x,dz).magnitude;
                if(Mathf.Abs(rad-LacrosseMatch.CreaseR)<margin+.01f||dz*side<0&&Mathf.Abs(rad-r)<margin+.01f||dz*side>=0&&Mathf.Abs(Mathf.Abs(x)-r)<margin+.01f)return true;
            }
            return false;
        }
        void BuildGrass(float hw,float hl,System.Random r,Material mat)
        {
            // Tiled, cullable micro-geometry; budget scales with pitch area, no grass colliders.
            const float tile=8;
            bool gamma=QualitySettings.activeColorSpace==ColorSpace.Gamma;
            var palette=new Color32[]{new(111,162,62,255),new(126,174,68,255),new(93,145,49,255),new(140,183,75,255)};
            for(float x0=-hw;x0<hw;x0+=tile)for(float z0=-hl;z0<hl;z0+=tile)
            {
                float x1=Mathf.Min(x0+tile,hw),z1=Mathf.Min(z0+tile,hl);
                int count=Mathf.RoundToInt((x1-x0)*(z1-z0)*32);
                var v=new List<Vector3>(count*5);var uv=new List<Vector2>(count*5);var roots=v3?new List<Vector2>(count*5):null;var colors=new List<Color32>(count*5);var t=new List<int>(count*9);
                for(int i=0;i<count;i++)
                {
                    float x=Range(r,x0,x1),z=Range(r,z0,z1);
                    if(Painted(x,z,hw,hl,v3))continue;
                    float a=Range(r,0,Mathf.PI*2),w=Range(r,.004f,.011f),h=Range(r,.035f,.075f),lean=Range(r,.007f,.033f);
                    var side=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));var d=new Vector3(-side.z,0,side.x);
                    var p=new Vector3(x,.023f,z);int k=v.Count;Color32 c=palette[r.Next(palette.Length)];
                    v.Add(p-side*w);v.Add(p+side*w);v.Add(p+side*w*.55f+Vector3.up*h*.5f+d*lean*.3f);v.Add(p+Vector3.up*h+d*lean);v.Add(p-side*w*.55f+Vector3.up*h*.5f+d*lean*.3f);
                    uv.Add(new Vector2(0,0));uv.Add(new Vector2(1,0));uv.Add(new Vector2(1,.5f));uv.Add(new Vector2(.5f,1));uv.Add(new Vector2(0,.5f));
                    for(int j=0;j<5;j++)
                    {
                        if(v3)
                        {
                            // Linear vertex colors, graded from shaded roots into sunlit tips.
                            // Gamma projects still use a correctly encoded palette.
                            float tip=j==3?1:j>=2?.50f:0;
                            float value=.87f+(c.g-145)*.007f;
                            var shade=Color.Lerp(new Color(.075f,.18f,.037f),new Color(.16f,.32f,.072f),tip)*value;
                            shade.a=1;
                            if(gamma) shade=shade.gamma;
                            colors.Add(shade);roots.Add(new Vector2(x,z));
                        }
                        else colors.Add(c);
                    }
                    t.Add(k);t.Add(k+1);t.Add(k+2);t.Add(k);t.Add(k+2);t.Add(k+4);t.Add(k+4);t.Add(k+2);t.Add(k+3);
                }
                if(v.Count==0)continue;
                var mesh=new Mesh{name="Turf tile"};ownedMeshes.Add(mesh);mesh.SetVertices(v);mesh.SetUVs(0,uv);if(v3)mesh.SetUVs(1,roots);mesh.SetColors(colors);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
                if(v3){var bounds=mesh.bounds;bounds.Expand(.4f);mesh.bounds=bounds;}
                var obj=ApprovedArtMesh.Place("Reactive turf tile",visuals.transform,mesh,mat);var renderer=obj.GetComponent<MeshRenderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;
                if(v3)grassTiles.Add(renderer);
            }
        }
        void Restore()
        {
            foreach(var p in replaced)if(p.Key!=null)p.Key.sharedMaterial=p.Value;
            foreach(var p in hidden)if(p.Key!=null)p.Key.enabled=p.Value;
            if(night!=null){night.Remove();night=null;}
            treeRenderers.Clear();skyMaterial=propMaterial=null;nightFailed=false;
            replaced.Clear();hidden.Clear();cleats.Clear();community=null;grassTiles.Clear();
            previousRoots.Clear();pressure=null;pressureElapsed=0;players=null;
            Shader.SetGlobalFloat("_WoodlandPressureActive",0);
            Shader.SetGlobalTexture("_WoodlandPressure",Texture2D.blackTexture);
            if(pressureTexture!=null)Destroy(pressureTexture); pressureTexture=null;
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
