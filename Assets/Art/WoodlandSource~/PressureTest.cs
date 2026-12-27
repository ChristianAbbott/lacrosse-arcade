using System;
using System.Diagnostics;
using Crosse;
static class Test {
 static void Require(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static int Peak(WoodlandPressureMap g){int max=0;for(int i=2;i<g.Pixels.Length;i+=4)max=Math.Max(max,g.Pixels[i]);return max;}
 static void Main(){
  var clock=Stopwatch.StartNew();
  for(int n=3;n<=6;n++){
   float hw=19+(n-3)*2.5f,hl=32+(n-3)*2f;
   var g=new WoodlandPressureMap(-hw-.5f,-hl-.5f,2*hw+1,2*hl+1);
   Require(Peak(g)==0,"initial");
   g.Stamp(0,0,1,1,0);g.Encode();int peak=Peak(g);
   Require(peak>150,"center pressure "+peak);
   int row=WoodlandPressureMap.Size/2, col=WoodlandPressureMap.Size/2;
   int center=(row*WoodlandPressureMap.Size+col)*4;
   Require(g.Pixels[center]>128,"directional bend");
   Require(g.Pixels[0]==128&&g.Pixels[1]==128&&g.Pixels[2]==0,"outside pixels neutral");
   g.Stamp(0,0,1,1,0);g.Encode();Require(Peak(g)==peak,"double contact");
   g.Recover(.43f);g.Encode();Require(Peak(g)<peak*.12,"recovery");
   g.Recover(1);g.Encode();Require(Peak(g)==0,"fully restored");
   g.Stamp(hw+50,0,1,1,0);g.Encode();Require(Peak(g)==0,"outside");
   g.Stamp(-hw,-hl,1,-1,0);g.Encode();Require(Peak(g)>120,"corner");
   int frames=240;var t=Stopwatch.StartNew();
   for(int frame=0;frame<frames;frame++){
    g.Recover(1f/24);
    for(int i=0;i<2*(n+1)*4;i++){
     float x=(float)Math.Sin((frame+i*7)*.047)*hw*.9f,z=(float)Math.Cos((frame+i*13)*.03)*hl*.9f;
     g.Stamp(x,z,1,1,-1);
    }
    g.Encode();
   }
   Console.WriteLine($"{n}v{n}: peak {peak}/255; {2*(n+1)*4} sole points; mean pressure math {t.Elapsed.TotalMilliseconds/frames:F3} ms/update");
  }
  Console.WriteLine("PASS: all 4 pitch sizes, overlap, decay, boundaries; elapsed "+clock.Elapsed);
 }
}
