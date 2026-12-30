using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    // Small woodland venue dressing. Never creates a collider or writes match state.
    internal sealed class WoodlandCommunityProps
    {
        static readonly Color32 Aluminum = new Color32(168,181,187,255);
        static readonly Color32 Steel = new Color32(65,78,81,255);
        static readonly Color32 Stone = new Color32(123,128,117,255);
        static readonly Color32 Ivory = new Color32(224,216,190,255);
        static readonly Color32 Ink = new Color32(30,42,51,255);
        static readonly Color32 White = new Color32(250,248,235,255);
        static readonly Color32 Blue = new Color32(39,100,192,255);
        static readonly Color32 Orange = new Color32(209,102,40,255);
        static readonly Color32 Cedar = new Color32(150,98,59,255);
        static readonly Color32 Trim = new Color32(90,58,38,255);
        static readonly Color32 Roof = new Color32(49,89,69,255);
        // The toon player's crown is 2.12 m, but the knee joint is only ~0.43 m
        // above ground. Scale width/depth more than seat height for a believable fit.
        static readonly Vector3 BleacherScale = new Vector3(1.40f,1.15f,1.40f);
        static readonly Vector3 TableScale = new Vector3(1.40f,1.20f,1.40f);
        static readonly Vector3 HutScale = new Vector3(1.35f,1.35f,1.35f);
        const float BleacherSpacing = 8.8f;
        readonly Material material;
        readonly List<Mesh> owned;
        readonly List<Site> sites = new();
        readonly Digit[] digits = new Digit[4];
        readonly Mesh[,] cards = new Mesh[2,10];
        internal Transform SnackBar { get; } // StadiumNight lights it

        sealed class Site
        {
            public GameObject root;
            public Bounds bounds;
            public float clearAt;
        }

        sealed class Digit
        {
            public MeshFilter face, leaf;
            public int value = -1;
            public float age = 1;
        }

        internal WoodlandCommunityProps(Transform parent, float hw, float hl, Material material, List<Mesh> meshes)
        {
            this.material=material; owned=meshes;
            // Equal gaps centered on the midfield line, all on a single sideline.
            for(int i=-1;i<=1;i++)
            {
                var site=MakeSite(parent,"Aluminum bleachers",new Vector3(hw+4.9f,0,i*BleacherSpacing),-90,BleacherScale);
                BuildBleacher(site.root.transform);
                site.bounds=WorldBounds(site.root);
            }
            var table=MakeSite(parent,"Midfield scorer's table",new Vector3(-hw-5.1f,0,0),90,TableScale);
            BuildTable(table.root.transform);
            table.bounds=WorldBounds(table.root);
            table.bounds.Expand(.5f); // Include the moving flip cards.
            var hut=MakeSite(parent,"Woodland snack bar",new Vector3(hw*.62f,.04f,hl+6.8f),180,HutScale);
            BuildSnackBar(hut.root.transform);
            SnackBar=hut.root.transform;
            hut.bounds=WorldBounds(hut.root);
        }

        internal static void ClearTree(ref float x,ref float z,float hw,float hl)
        {
            if(x>hw && x<hw+15 && Mathf.Abs(z)<15.7f)
                x=hw+15+.25f*(Mathf.Abs(z)%4);
            if(x< -hw && x> -hw-14 && Mathf.Abs(z)<6.2f)
                x=-hw-14-.25f*(Mathf.Abs(z)%4);
            if(z>hl && z<hl+15.5f && Mathf.Abs(x-hw*.62f)<7.3f)
                z=hl+15.5f+.25f*(Mathf.Abs(x)%4);
        }

        Site MakeSite(Transform parent,string name,Vector3 pos,float yaw,Vector3 scale)
        {
            var root=new GameObject(name+" (visual only)");
            root.transform.SetParent(parent,false);
            root.transform.localPosition=pos;
            root.transform.localRotation=Quaternion.Euler(0,yaw,0);
            root.transform.localScale=scale;
            var site=new Site{root=root}; sites.Add(site); return site;
        }

        static Bounds WorldBounds(GameObject root)
        {
            var renderers=root.GetComponentsInChildren<MeshRenderer>();
            var b=renderers[0].bounds;
            foreach(var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        Mesh Bake(string name, Builder b)
        {
            var mesh=new Mesh{name=name};
            owned.Add(mesh);
            mesh.SetVertices(b.vertices);mesh.SetColors(b.colors);mesh.SetTriangles(b.indices,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }

        GameObject Place(Transform parent,string name,Builder b)
            =>ApprovedArtMesh.Place(name,parent,Bake(name,b),material);

        void BuildBleacher(Transform parent)
        {
            var b=new Builder();
            for(int i=0;i<3;i++)
            {
                float z=-i*.74f,y=.43f+i*.38f;
                b.Box(0,y,z,4.8f,.09f,.39f,Aluminum);
                b.Box(0,y-.35f,z+.40f,4.8f,.075f,.39f,Stone);
                foreach(float x in new[]{-1.87f,0,1.87f})
                {
                    b.Beam(new Vector3(x,.03f,z),new Vector3(x,y-.05f,z),.09f,Steel);
                    b.Beam(new Vector3(x,y-.39f,z+.40f),new Vector3(x,y-.39f,z),.07f,Steel);
                    b.Box(x,.035f,z,.22f,.07f,.32f,Stone);
                    if(i<2)b.Beam(new Vector3(x,.08f,z),new Vector3(x,y+.30f,z-.74f),.075f,Steel);
                }
                foreach(float x in new[]{-2.4f,2.4f})b.Box(x,y,z,.055f,.095f,.40f,Steel);
            }
            foreach(float x in new[]{-2.28f,0,2.28f})
                b.Beam(new Vector3(x,.18f,-1.82f),new Vector3(x,1.76f,-1.82f),.074f,Aluminum);
            foreach(float y in new[]{1.41f,1.76f})
                b.Beam(new Vector3(-2.28f,y,-1.82f),new Vector3(2.28f,y,-1.82f),.07f,Aluminum);
            foreach(float x in new[]{-2.28f,2.28f})
                b.Beam(new Vector3(x,.91f,-.15f),new Vector3(x,1.76f,-1.82f),.066f,Aluminum);
            Place(parent,"Three-row aluminum seats",b);
        }

        void BuildTable(Transform parent)
        {
            var b=new Builder();
            b.Box(0,.79f,0,2.15f,.11f,.77f,Ivory);
            foreach(float x in new[]{-.85f,.85f})
            {
                foreach(float z in new[]{-.27f,.27f})
                    b.Beam(new Vector3(x,.03f,z),new Vector3(x*.78f,.745f,z*.75f),.065f,Steel);
                b.Beam(new Vector3(x,.30f,-.27f),new Vector3(x,.64f,.27f),.043f,Steel);
            }
            b.Beam(new Vector3(-.85f,.48f,-.22f),new Vector3(.85f,.48f,-.22f),.048f,Steel);
            b.Box(0,.88f,.04f,1.18f,.07f,.45f,Ink);
            b.Box(0,1.18f,-.04f,1.15f,.59f,.065f,Ink);
            b.Beam(new Vector3(-.56f,.89f,-.23f),new Vector3(-.56f,1.46f,-.04f),.07f,Ink);
            b.Beam(new Vector3(.56f,.89f,-.23f),new Vector3(.56f,1.46f,-.04f),.07f,Ink);
            b.Word("HOME",.285f,1.427f,.003f,.014f,White);
            b.Word("GUEST",-.285f,1.427f,.003f,.014f,White);
            // One folding chair behind the table, facing the field.
            b.Box(0,.37f,-.92f,.43f,.075f,.40f,Steel);
            b.Box(0,.77f,-1.16f,.45f,.28f,.065f,Steel);
            foreach(float x in new[]{-.18f,.18f})
            {
                b.Beam(new Vector3(x,.02f,-.73f),new Vector3(x,.37f,-1.12f),.046f,Aluminum);
                b.Beam(new Vector3(x,.02f,-1.13f),new Vector3(x,.37f,-.75f),.046f,Aluminum);
                b.Beam(new Vector3(x,.37f,-1.12f),new Vector3(x,.91f,-1.16f),.044f,Aluminum);
            }
            for(int team=0;team<2;team++)
            {
                for(int n=0;n<10;n++)
                {
                    var card=new Builder();
                    card.Box(0,-.215f,0,.252f,.43f,.018f,team==0?Blue:Orange);
                    card.Word(n.ToString(),0,-.215f,.010f,.043f,White);
                    cards[team,n]=Bake("Score card "+team+"-"+n,card);
                }
                for(int i=0;i<2;i++)
                {
                    float x=(team==0?.285f:-.285f)+(i==0?.132f:-.132f);
                    var face=ApprovedArtMesh.Place("Score digit",parent,cards[team,0],material);
                    face.transform.localPosition=new Vector3(x,1.385f,.025f);
                    var leaf=ApprovedArtMesh.Place("Turning score card",parent,cards[team,0],material);
                    leaf.transform.localPosition=new Vector3(x,1.385f,.047f);
                    leaf.SetActive(false);
                    digits[team*2+i]=new Digit{face=face.GetComponent<MeshFilter>(),leaf=leaf.GetComponent<MeshFilter>()};
                    b.Beam(new Vector3(x,1.395f,-.07f),new Vector3(x,1.395f,.065f),.042f,Aluminum);
                }
            }
            Place(parent,"Table, chair and scorekeeper frame",b);
        }

        void BuildSnackBar(Transform parent)
        {
            var b=new Builder();
            b.Box(0,-.045f,0,4.49f,.18f,2.58f,Stone);
            b.Box(0,1.08f,-1.2f,4.3f,2.16f,.13f,Cedar);
            b.Box(0,.48f,1.2f,4.3f,.96f,.13f,Cedar);
            b.Box(0,2,1.2f,4.3f,.34f,.13f,Cedar);
            foreach(float side in new[]{-1f,1f})
            {
                b.Box(side*1.57f,1.39f,1.2f,1.16f,.90f,.13f,Cedar);
                b.Box(side*2.15f,1.08f,0,.13f,2.16f,2.4f,Cedar);
                foreach(float z in new[]{-1.2f,1.2f})b.Box(side*2.1f,1.08f,z,.14f,2.16f,.17f,Trim);
                for(int i=1;i<9;i++)
                {
                    float y=i*.24f;
                    b.Box(side*2.22f,y,0,.022f,.018f,2.4f,Trim);
                    b.Box(side*1.57f,y,1.274f,1.16f,.018f,.018f,Trim);
                }
                b.Box(side*1.05f,1.39f,1.25f,.12f,.96f,.22f,Trim);
                b.Beam(new Vector3(side*.86f,.69f,1.25f),new Vector3(side*.86f,.91f,1.58f),.066f,Steel);
            }
            b.Box(0,1.39f,.78f,2.06f,.9f,.08f,Ink);
            foreach(float y in new[]{.95f,1.83f})b.Box(0,y,1.25f,2.25f,.12f,.22f,Trim);
            b.Box(0,.97f,1.41f,2.57f,.13f,.54f,Trim);
            b.Box(0,1.16f,.99f,1.85f,.06f,.27f,Cedar);
            for(int i=0;i<4;i++)b.Box(-.65f+i*.13f,1.29f,1.07f,.075f,.20f,.075f,i==1?Orange:Ivory);
            // Low gabled green roof, ridge and solid gable ends.
            foreach(float side in new[]{-1f,1f})
            {
                b.Beam(new Vector3(-2.37f,2.17f,side*1.44f),new Vector3(-2.37f,2.63f,0),.10f,Roof);
                b.RotatedBox(new Vector3(0,2.40f,side*.72f),new Vector3(4.74f,.105f,1.512f),Quaternion.Euler(side*17.7f,0,0),Roof);
            }
            foreach(float x in new[]{-2.15f,2.15f})
                b.Triangle(new Vector3(x,2.15f,-1.2f),new Vector3(x,2.15f,1.2f),new Vector3(x,2.58f,0),Cedar,x>0);
            b.Box(0,2.65f,0,4.77f,.11f,.13f,Roof);
            b.Box(0,2.02f,1.31f,2.30f,.29f,.07f,Roof);
            b.Word("SNACK BAR",0,2.02f,1.35f,.034f,White);
            b.Box(-1.62f,1.43f,1.30f,.75f,.70f,.07f,Ink);
            b.Word("SNACKS",-1.62f,1.65f,1.34f,.014f,Ivory);
            b.Word("WATER",-1.62f,1.47f,1.34f,.014f,White);
            b.Word("SODA",-1.62f,1.34f,1.34f,.014f,White);
            b.Word("CHIPS",-1.62f,1.21f,1.34f,.014f,White);
            Place(parent,"Cedar concession hut",b);
        }

        internal void Tick(LacrosseMatch match,Camera camera)
        {
            if(match==null)return;
            for(int team=0;team<2;team++)
            {
                int score=Mathf.Clamp(match.score[team],0,99);
                for(int i=0;i<2;i++)
                {
                    int next=i==0?score/10:score%10;
                    var d=digits[team*2+i];
                    if(next!=d.value)
                    {
                        // A reset snaps; a goal flips only the digit(s) that changed.
                        bool flip=d.value>=0 && score>previousScore[team];
                        if(flip)
                        {
                            d.leaf.sharedMesh=cards[team,d.value];d.age=0;
                            d.leaf.transform.localRotation=Quaternion.identity;
                            d.leaf.gameObject.SetActive(true);
                        }
                        else {d.age=1;d.leaf.gameObject.SetActive(false);}
                        d.face.sharedMesh=cards[team,next];d.value=next;
                    }
                    if(d.age<1)
                    {
                        d.age=Mathf.Min(1,d.age+Time.unscaledDeltaTime/.24f);
                        d.leaf.transform.localRotation=Quaternion.Euler(-165*Mathf.SmoothStep(0,1,d.age),0,0);
                        if(d.age>=1)d.leaf.gameObject.SetActive(false);
                    }
                }
                previousScore[team]=score;
            }
            if(camera==null)return;
            var origin=camera.transform.position;
            foreach(var site in sites)
            {
                bool blocked=site.bounds.SqrDistance(origin)<.25f;
                if(!blocked && match.ball!=null)blocked=Blocks(site.bounds,origin,match.ball.transform.position);
                if(!blocked)foreach(var a in match.athletes)
                {
                    if(a==null||a.Out)continue;
                    if(Blocks(site.bounds,origin,a.Pos+Vector3.up*.85f)||Blocks(site.bounds,origin,a.Pos+Vector3.up*.15f))
                    {blocked=true;break;}
                }
                if(blocked)site.clearAt=Time.unscaledTime+.18f;
                bool visible=!blocked&&Time.unscaledTime>=site.clearAt;
                if(site.root.activeSelf!=visible)site.root.SetActive(visible);
            }
        }
        readonly int[] previousScore={-1,-1};

        static bool Blocks(Bounds bounds,Vector3 origin,Vector3 target)
        {
            var delta=target-origin;float len=delta.magnitude;
            return len>.001f&&bounds.IntersectRay(new Ray(origin,delta/len),out float enter)&&enter<len;
        }

        // Compact static, vertex-coloured geometry. Each site has one static draw mesh.
        internal sealed class Builder
        {
            public readonly List<Vector3> vertices=new();
            public readonly List<Color32> colors=new();
            public readonly List<int> indices=new();
            void Vertex(Vector3 v,Color32 color){vertices.Add(v);colors.Add(color);}
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
            {
                int i=vertices.Count;Vertex(a,color);Vertex(b,color);Vertex(c,color);Vertex(d,color);
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }
            public void Triangle(Vector3 a,Vector3 b,Vector3 c,Color32 color,bool reverse)
            {
                int i=vertices.Count;Vertex(a,color);Vertex(b,color);Vertex(c,color);
                indices.Add(i);indices.Add(i+(reverse?2:1));indices.Add(i+(reverse?1:2));
            }
            public void Box(float x,float y,float z,float w,float h,float d,Color32 color)
                =>RotatedBox(new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.identity,color);
            public void RotatedBox(Vector3 p,Vector3 size,Quaternion q,Color32 color)
            {
                Vector3 x=q*Vector3.right*(size.x*.5f),y=q*Vector3.up*(size.y*.5f),z=q*Vector3.forward*(size.z*.5f);
                Vector3 a=p-x-y-z,b=p+x-y-z,c=p+x+y-z,d=p-x+y-z;
                Vector3 e=p-x-y+z,f=p+x-y+z,g=p+x+y+z,h=p-x+y+z;
                Quad(e,f,g,h,color);Quad(b,a,d,c,color);Quad(a,e,h,d,color);Quad(f,b,c,g,color);
                Quad(h,g,c,d,color);Quad(a,b,f,e,color);
            }
            public void Beam(Vector3 start,Vector3 end,float width,Color32 color)
            {
                Vector3 v=end-start;
                RotatedBox((start+end)*.5f,new Vector3(width,v.magnitude,width),Quaternion.FromToRotation(Vector3.up,v.normalized),color);
            }
            public void Word(string word,float x,float y,float z,float unit,Color32 color)
            {
                // Seen from +Z: screen right is local -X. Glyphs read left-to-right.
                float width=(word.Length*6-1)*unit;
                for(int i=0;i<word.Length;i++)
                {
                    if(!font.TryGetValue(word[i],out string glyph))continue;
                    for(int r=0;r<7;r++)for(int col=0;col<5;col++)
                    {
                        if(glyph[r*5+col]!='1')continue;
                        float cx=x+width*.5f-(i*6+col+.5f)*unit,cy=y+(3-r)*unit;
                        float h=unit*.505f;
                        Quad(new Vector3(cx-h,cy-h,z),new Vector3(cx+h,cy-h,z),
                             new Vector3(cx+h,cy+h,z),new Vector3(cx-h,cy+h,z),color);
                    }
                }
            }
            static readonly Dictionary<char,string> font=new()
            {
                ['0']="01110100011001110101110011000101110",
                ['1']="00100011000010000100001000010001110",
                ['2']="01110100010000100110010001000011111",
                ['3']="11110000010000101110000010000111110",
                ['4']="00010001100101010010111110001000010",
                ['5']="11111100001000011110000010000111110",
                ['6']="01110100001000011110100011000101110",
                ['7']="11111000010001000100010000100001000",
                ['8']="01110100011000101110100011000101110",
                ['9']="01110100011000101111000010000101110",
                ['A']="01110100011000111111100011000110001",
                ['B']="11110100011000111110100011000111110",
                ['C']="01111100001000010000100001000001111",
                ['D']="11110100011000110001100011000111110",
                ['E']="11111100001000011110100001000011111",
                ['G']="01111100001000010111100011000101111",
                ['H']="10001100011000111111100011000110001",
                ['I']="01110001000010000100001000010001110",
                ['K']="10001100101010011000101001001010001",
                ['M']="10001110111010110101100011000110001",
                ['N']="10001110011010110011100011000110001",
                ['O']="01110100011000110001100011000101110",
                ['P']="11110100011000111110100001000010000",
                ['R']="11110100011000111110101001001010001",
                ['S']="01111100001000001110000010000111110",
                ['T']="11111001000010000100001000010000100",
                ['U']="10001100011000110001100011000101110",
                ['W']="10001100011000110101101011101110001",
            };
        }
    }
}
