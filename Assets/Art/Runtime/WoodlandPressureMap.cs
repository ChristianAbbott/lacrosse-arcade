using System;

namespace Crosse
{
    // Visual-only, bounded world-space footprint field. RG = weighted bend direction,
    // B = compression; one RGBA32 texture lookup replaces the loop over every foot.
    // Pure data/math so the pressure and recovery can be tested without Unity.
    internal sealed class WoodlandPressureMap
    {
        internal const int Size = 256;
        internal readonly byte[] Pixels = new byte[Size * Size * 4];
        readonly float[] pressure = new float[Size * Size];
        readonly float[] bendX = new float[Size * Size], bendZ = new float[Size * Size];
        readonly float minX, minZ, stepX, stepZ;
        internal WoodlandPressureMap(float x, float z, float width, float length)
        {
            minX = x; minZ = z; stepX = width / Size; stepZ = length / Size;
            Encode();
        }
        internal void Recover(float dt)
        {
            // Roughly 90% recovery in 0.43 s. No accumulated trails or allocations.
            float decay = (float)Math.Exp(-5.4 * Math.Max(0, dt));
            for (int i = 0; i < pressure.Length; i++)
            {
                pressure[i] *= decay;
                bendX[i] *= decay; bendZ[i] *= decay;
                if (pressure[i] < .004f) pressure[i] = bendX[i] = bendZ[i] = 0;
            }
        }
        internal void Stamp(float x, float z, float strength, float dx, float dz)
        {
            const float radius = .46f;
            strength = Math.Max(0, Math.Min(1, strength));
            if (strength <= .001f || x < minX - radius || z < minZ - radius ||
                x > minX + stepX * Size + radius || z > minZ + stepZ * Size + radius) return;
            int x0 = Math.Max(0, (int)Math.Floor((x - radius - minX) / stepX));
            int z0 = Math.Max(0, (int)Math.Floor((z - radius - minZ) / stepZ));
            int x1 = Math.Min(Size - 1, (int)Math.Floor((x + radius - minX) / stepX));
            int z1 = Math.Min(Size - 1, (int)Math.Floor((z + radius - minZ) / stepZ));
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
                int i = row * Size + col;
                // Prefer the strongest nearby contact; overlapping feet don't double the depth.
                if (w < pressure[i]) continue;
                float inv = distance > .001f ? 1f / distance : 0f;
                pressure[i] = w;
                bendX[i] = w * (.65f * rx * inv + .35f * dx);
                bendZ[i] = w * (.65f * rz * inv + .35f * dz);
            }
        }
        static byte EncodeDirection(float value) =>
            (byte)Math.Max(1, Math.Min(255, (int)Math.Round(128 + 127 * value)));
        internal void Encode()
        {
            for (int i = 0; i < pressure.Length; i++)
            {
                int p = i * 4;
                Pixels[p] = EncodeDirection(bendX[i]);
                Pixels[p + 1] = EncodeDirection(bendZ[i]);
                Pixels[p + 2] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(255 * pressure[i])));
                Pixels[p + 3] = 255;
            }
        }
    }
}
