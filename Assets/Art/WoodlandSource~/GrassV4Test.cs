using System;
using System.Diagnostics;
using System.IO;
using Crosse;

// Standalone: compile this + WoodlandGrassV4.cs + WoodlandPressureMap.cs.
// Optional output directory exports the exact layout records and actual RGBA pressure
// frames for the offline review renderer (4v4). No Unity runtime needed.
static class GrassV4Test
{
    static void Require(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static int Peak(WoodlandPressureMap g){int max=0;for(int i=2;i<g.Pixels.Length;i+=4)max=Math.Max(max,g.Pixels[i]);return max;}
    static int Sample(WoodlandPressureMap g,float x,float z,float hw,float hl,int channel=2)
    {
        int col=Math.Clamp((int)((x+hw+.5f)/(2*hw+1)*g.Resolution),0,g.Resolution-1);
        int row=Math.Clamp((int)((z+hl+.5f)/(2*hl+1)*g.Resolution),0,g.Resolution-1);
        return g.Pixels[(row*g.Resolution+col)*4+channel];
    }
    static void Main(string[] args)
    {
        for(int n=3;n<=6;n++)
        {
            float hw=19+(n-3)*2.5f,hl=32+(n-3)*2;
            int nx=WoodlandGrassV4.Tiles(hw),nz=WoodlandGrassV4.Tiles(hl);
            float w=2*hw/nx,l=2*hl/nz;
            int baseCount=0,detailCount=0,detailTiles=0;
            for(int pattern=0;pattern<WoodlandGrassV4.Patterns;pattern++) for(int layer=0;layer<2;layer++)
            {
                bool detail=layer==1;
                int tx=WoodlandGrassV4.Tiles(hw,detail),tz=WoodlandGrassV4.Tiles(hl,detail);
                float tw=2*hw/tx,tl=2*hl/tz;
                var a=WoodlandGrassV4.Build(tw,tl,pattern,detail);
                var b=WoodlandGrassV4.Build(tw,tl,pattern,detail);
                var profile=WoodlandGrassV4.Profile(detail);
                Require(a.Length*profile.Length<65535,"16-bit mesh");
                Require(WoodlandGrassV4.Triangles(detail).Length==(profile.Length-2)*3,"triangle count");
                foreach(int index in WoodlandGrassV4.Triangles(detail))Require(index>=0&&index<profile.Length,"triangle index");
                Require(profile[profile.Length-1].Lean==1 && profile[profile.Length-1].Tip==1,"swept tip");
                if(detail)detailTiles=tx*tz;
                for(int i=0;i<a.Length;i++)
                {
                    Require(a[i].Equals(b[i]),"determinism");
                    Require(a[i].X>0&&a[i].X<tw&&a[i].Z>0&&a[i].Z<tl&&a[i].Height>=.040f&&a[i].Height<=.097f,"bounds");
                }
                if(layer==0)baseCount=a.Length;else detailCount=a.Length;
            }
            Require(WoodlandGrassV4.Painted(hw-.1f,10,hw,hl,hl-7,13.5f,2.74f),"sideline");
            Require(WoodlandGrassV4.Painted(0,hl-7-13.5f,hw,hl,hl-7,13.5f,2.74f),"arch");
            Require(WoodlandGrassV4.Painted(2.74f,hl-7,hw,hl,hl-7,13.5f,2.74f),"crease");
            Require(!WoodlandGrassV4.Painted(5,9,hw,hl,hl-7,13.5f,2.74f),"open field");
            Require(WoodlandGrassV4.Fade(0,true)==1&&WoodlandGrassV4.Fade(WoodlandGrassV4.DetailFadeEnd,true)==0&&WoodlandGrassV4.Fade(WoodlandGrassV4.BaseFadeEnd,false)==0,"LOD");
            var g=new WoodlandPressureMap(-hw-.5f,-hl-.5f,2*hw+1,2*hl+1,true);
            Require(g.Resolution==384&&Peak(g)==0,"initial");
            g.StampContact(5,9,.20f,1,0);g.Encode();Require(Peak(g)==0,"airborne");
            g.StampContact(5,9,.01f,1,0);g.Encode();int peak=Peak(g);Require(peak>=215,"strong contact");
            g.StampContact(5,9,.01f,1,0);g.Encode();Require(Peak(g)==peak,"overlap not additive");
            g.SweepContact(5,9,.01f,5.48f,9,.01f,1,0);g.Encode();
            Require(Sample(g,5.24f,9,hw,hl)>130,"sweep between grounded contacts");
            g.Recover(.56f);g.Encode();Require(Peak(g)<peak*.12,"recovery");
            g.Recover(2);g.Encode();Require(Peak(g)==0,"fully recovered");
            g.SweepContact(2,5,.01f,8,5,.01f,1,0);g.Encode();
            Require(Sample(g,5,5,hw,hl)==0,"teleport not swept");
            g.StampContact(hw+5,hl+5,.01f,1,0);g.Encode();Require(g.Pixels[2]==0,"off field");
            var clock=Stopwatch.StartNew();
            for(int frame=0;frame<240;frame++)
            {
                g.Recover(1f/24);
                for(int i=0;i<2*(n+1)*4;i++)
                {
                    float x=(float)Math.Sin((frame+i*7)*.047)*hw*.9f,z=(float)Math.Cos((frame+i*13)*.03)*hl*.9f;
                    g.SweepContact(x-.17f,z,.015f,x,z,.015f,1,-1);
                }
                g.Encode();
            }
            Console.WriteLine($"{n}v{n}: {nx*nz}+{detailTiles} tiles, {baseCount}+{detailCount} blades/pattern; {4*(baseCount*5+detailCount*7):N0} shared vertices, {clock.Elapsed.TotalMilliseconds/240:F2} ms/pressure tick (CPU only)");
        }
        Console.WriteLine("PASS: deterministic geometry, pitch mask, LOD endpoints, actual pressure/grounded sweep/recovery/teleport, all four pitches.");
        if(args.Length>0)Export(args[0]);
    }
    static void Export(string dir)
    {
        Directory.CreateDirectory(dir);
        const float hw=21.5f,hl=34;
        float w=2*hw/WoodlandGrassV4.Tiles(hw),l=2*hl/WoodlandGrassV4.Tiles(hl);
        using(var writer=new BinaryWriter(File.Create(Path.Combine(dir,"patterns.bin"))))
        {
            for(int pattern=0;pattern<4;pattern++) for(int layer=0;layer<2;layer++)
            {
                bool detail=layer==1;
                var blades=WoodlandGrassV4.Build(2*hw/WoodlandGrassV4.Tiles(hw,detail),2*hl/WoodlandGrassV4.Tiles(hl,detail),pattern,detail);
                writer.Write(blades.Length);
                foreach(var b in blades){writer.Write(b.X);writer.Write(b.Z);writer.Write(b.Angle);writer.Write(b.Width);writer.Write(b.Height);writer.Write(b.Lean);writer.Write(b.Tone);}
            }
        }
        using(var writer=new BinaryWriter(File.Create(Path.Combine(dir,"profiles.bin"))))
        {
            for(int layer=0;layer<2;layer++)
            {
                bool detail=layer==1;var profile=WoodlandGrassV4.Profile(detail);var tri=WoodlandGrassV4.Triangles(detail);
                writer.Write(profile.Length);
                foreach(var q in profile){writer.Write(q.Side);writer.Write(q.Height);writer.Write(q.Lean);writer.Write(q.Tip);}
                writer.Write(tri.Length);foreach(int index in tri)writer.Write(index);
            }
        }
        // A controlled contact fixture, not a replay: airborne approach, grounded plant,
        // short cutting/slide motion, toe lift, and recovery. Coordinates also drive the visual cleat.
        var g=new WoodlandPressureMap(-hw-.5f,-hl-.5f,2*hw+1,2*hl+1,true);
        using(var writer=new BinaryWriter(File.Create(Path.Combine(dir,"contact.bin"))))
        {
            float lastX=0,lastZ=0,lastH=.4f;
            for(int frame=0;frame<72;frame++)
            {
                float t=frame/24f,x=7,z=10,h=.36f;
                if(t<.5f){x=6.35f+t*1.3f;h=.36f*(1-t/.5f);}
                else if(t<.92f){x=7;h=.006f;}
                else if(t<1.32f){x=7+(t-.92f)*1.4f;z=10+(t-.92f)*.70f;h=.006f;}
                else if(t<1.64f){x=7.56f+(t-1.32f)*2.0f;z=10.28f;h=.006f+(t-1.32f)*1.2f;}
                else{x=8.2f+(t-1.64f)*1.1f;z=10.28f;h=.39f+Math.Min(.4f,(t-1.64f)*.6f);}
                g.Recover(1f/24);
                foreach(float offset in new[]{-.10f,.16f})
                    g.SweepContact(lastX,lastZ+offset,lastH,x,z+offset,h,x-lastX,z-lastZ);
                g.Encode();writer.Write(x);writer.Write(z);writer.Write(h);writer.Write(g.Pixels);
                lastX=x;lastZ=z;lastH=h;
            }
        }
    }
}
