using System;

namespace Crosse
{
    // Visual-only, bounded world-space footprint field. RG = weighted bend direction,
    // B = compression; one RGBA32 texture lookup replaces the loop over every foot.
    // Pure data/math so the pressure and recovery can be tested without Unity.
    internal sealed class WoodlandPressureMap
    {
        internal const int Size = 256;
        internal readonly int Resolution;
        internal readonly byte[] Pixels;
        readonly float[] pressure, bendX, bendZ;
        readonly bool v4;
        readonly int[] activeCells;
        int activeCount;
        readonly float minX, minZ, stepX, stepZ;
        internal WoodlandPressureMap(float x, float z, float width, float length, bool detailed = false)
        {
            v4=detailed; Resolution=v4?384:Size;
            int count=Resolution*Resolution;
            Pixels=new byte[count*4];pressure=new float[count];bendX=new float[count];bendZ=new float[count];
            activeCells=new int[count];
            minX = x; minZ = z; stepX = width / Resolution; stepZ = length / Resolution;
            for(int i=0;i<count;i++) Neutral(i);
        }
        internal void Recover(float dt)
        {
            // Roughly 90% recovery in 0.43 s (V3) or 0.56 s (V4). No accumulated trails or allocations.
            float decay = (float)Math.Exp(-(v4?4.1:5.4) * Math.Max(0, dt));
            // Only recently touched texels need recovery or encoding, not the full field.
            for(int j=activeCount-1;j>=0;j--)
            {
                int i=activeCells[j];
                pressure[i] *= decay;
                bendX[i] *= decay; bendZ[i] *= decay;
                if (pressure[i] < .004f)
                {
                    pressure[i] = bendX[i] = bendZ[i] = 0;
                    Neutral(i);
                    activeCells[j]=activeCells[--activeCount];
                }
            }
        }
        internal void Stamp(float x, float z, float strength, float dx, float dz)
        {
            float radius = v4?.34f:.46f;
            strength = Math.Max(0, Math.Min(1, strength));
            if (strength <= .001f || x < minX - radius || z < minZ - radius ||
                x > minX + stepX * Resolution + radius || z > minZ + stepZ * Resolution + radius) return;
            int x0 = Math.Max(0, (int)Math.Floor((x - radius - minX) / stepX));
            int z0 = Math.Max(0, (int)Math.Floor((z - radius - minZ) / stepZ));
            int x1 = Math.Min(Resolution - 1, (int)Math.Floor((x + radius - minX) / stepX));
            int z1 = Math.Min(Resolution - 1, (int)Math.Floor((z + radius - minZ) / stepZ));
            float move = (float)Math.Sqrt(dx * dx + dz * dz);
            if (move > .0001f) { dx /= move; dz /= move; }
            else { dx = dz = 0; }
            for (int row = z0; row <= z1; row++) for (int col = x0; col <= x1; col++)
            {
                float rx = minX + (col + .5f) * stepX - x;
                float rz = minZ + (row + .5f) * stepZ - z;
                float distance = (float)Math.Sqrt(rx * rx + rz * rz);
                if (distance >= radius) continue;
                float t = 1f - distance / radius;
                float w = strength * t * t * (3 - 2 * t);
                // Broad planted core, tapered edges, never stack compression across feet.
                if(v4) w=Math.Min(strength,w*1.18f);
                int i = row * Resolution + col;
                // Prefer the strongest nearby contact; overlapping feet don't double the depth.
                if (w < pressure[i] || w <= 0) continue;
                if(pressure[i]==0) activeCells[activeCount++]=i;
                float inv = distance > .001f ? 1f / distance : 0f;
                pressure[i] = w;
                bendX[i] = w * ((v4?.50f:.65f) * rx * inv + (v4?.50f:.35f) * dx);
                bendZ[i] = w * ((v4?.50f:.65f) * rz * inv + (v4?.50f:.35f) * dz);
            }
        }
        internal void StampContact(float x,float z,float height,float dx,float dz)
        {
            // Posed sole probes, not physics or root contacts.
            if(height>.13f || height<-.22f) return;
            Stamp(x,z,1-Math.Max(0,Math.Min(1,(height-.025f)/.105f)),dx,dz);
        }
        internal void SweepContact(float oldX,float oldZ,float oldHeight,float x,float z,float height,float rootDx,float rootDz)
        {
            float dx=x-oldX,dz=z-oldZ;
            float d2=dx*dx+dz*dz;
            if(v4 && oldHeight<.09f && oldHeight>-.22f && height<.09f &&
                height>-.22f && d2>.005f && d2<.36f)
            {
                int steps=Math.Min(4,(int)Math.Ceiling(Math.Sqrt(d2)/.11f));
                for(int j=1;j<=steps;j++)
                {
                    float t=j/(float)steps;
                    StampContact(oldX+dx*t,oldZ+dz*t,oldHeight+(height-oldHeight)*t,dx,dz);
                }
            }
            else StampContact(x,z,height,rootDx,rootDz);
        }
        void Neutral(int i)
        {
            int p=i*4; Pixels[p]=128; Pixels[p+1]=128; Pixels[p+2]=0; Pixels[p+3]=255;
        }
        static byte EncodeDirection(float value) =>
            (byte)Math.Max(1, Math.Min(255, (int)Math.Round(128 + 127 * value)));
        internal void Encode()
        {
            for (int j = 0; j < activeCount; j++)
            {
                int i=activeCells[j],p=i*4;
                Pixels[p] = EncodeDirection(bendX[i]);
                Pixels[p + 1] = EncodeDirection(bendZ[i]);
                Pixels[p + 2] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(255 * pressure[i])));
                Pixels[p + 3] = 255;
            }
        }
    }
}
