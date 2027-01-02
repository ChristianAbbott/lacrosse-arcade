using System;

namespace Crosse
{
    // Pure deterministic blade layout, shared by the runtime mesh builder and offline
    // review exporter. A handful of meshes are reused over the whole playing surface.
    internal static class WoodlandGrassV4
    {
        internal const float TileSize = 6f, DetailTileSize = 3f;
        internal const int Patterns = 4;
        internal const float BaseDensity = 96, DetailDensity = 1000;
        internal const float BaseFadeStart = 21, BaseFadeEnd = 34;
        internal const float DetailFadeStart = 5f, DetailFadeEnd = 10;
        internal const float RootY = .023f; // above the existing 2 cm mowing stripes
        internal const float PaintMargin = .36f;
        internal struct Blade
        {
            internal float X, Z, Angle, Width, Height, Lean, Tone;
        }

        internal static int Tiles(float halfSize, bool detail = false) => (int)Math.Ceiling(2 * halfSize / (detail ? DetailTileSize : TileSize));
        // Base has a single shoulder and a swept tip. The close ribbon has two
        // progressively arcing shoulders, wider at the base of the leaf and
        // flatter at the tip. All profiles share the same root and pressure UV.
        internal struct ProfilePoint
        {
            internal float Side, Height, Lean, Tip;
            internal ProfilePoint(float side,float height,float lean,float tip)
            { Side=side;Height=height;Lean=lean;Tip=tip; }
        }
        static readonly ProfilePoint[] baseProfile = {
            new(-.48f,0,0,0),new(.48f,0,0,0),
            new(.88f,.64f,.35f,.60f),new(-.88f,.64f,.35f,.60f),
            new(0,.90f,1,1)
        };
        static readonly ProfilePoint[] detailProfile = {
            new(-.46f,0,0,0),new(.46f,0,0,0),
            new(.91f,.47f,.16f,.44f),new(-.91f,.47f,.16f,.44f),
            new(.57f,.89f,.60f,.78f),new(-.57f,.89f,.60f,.78f),
            new(0,.88f,1,1)
        };
        static readonly int[] baseTriangles={0,1,2,0,2,3,3,2,4};
        static readonly int[] detailTriangles={0,1,2,0,2,3,3,2,4,3,4,5,5,4,6};
        internal static ProfilePoint[] Profile(bool detail) => detail ? detailProfile : baseProfile;
        internal static int[] Triangles(bool detail) => detail ? detailTriangles : baseTriangles;
        internal static int Pattern(int x, int z) => (x * 3 + z + (z / 3) + x / 2) % Patterns;
        internal static float Fade(float distance, bool detail)
        {
            float start = detail ? DetailFadeStart : BaseFadeStart, end = detail ? DetailFadeEnd : BaseFadeEnd;
            float t = Math.Max(0, Math.Min(1, (distance - start) / (end - start)));
            return 1 - t * t * (3 - 2 * t);
        }
        // Same conservative root mask as WoodlandGrassV4.hlsl. Keep every painted line
        // visible even with the longest bent tip. No line geometry is replaced or edited.
        internal static bool Painted(float x, float z, float hw, float hl, float goalZ, float arch, float crease)
        {
            float m = PaintMargin;
            if (Math.Abs(x) >= hw - m || Math.Abs(z) >= hl - m ||
                Math.Abs(z) < m || Math.Abs(Math.Sqrt(x*x+z*z)-3) < m ||
                (Math.Abs(x)<.82f && Math.Abs(z)<.82f)) return true;
            for (int side = -1; side <= 1; side += 2)
            {
                float dz = z - side * goalZ;
                double rad = Math.Sqrt(x*x+dz*dz);
                if (Math.Abs(rad-crease)<m ||
                    (dz*side<0 ? Math.Abs(rad-arch)<m : Math.Abs(Math.Abs(x)-arch)<m)) return true;
            }
            return false;
        }

        internal static Blade[] Build(float width, float length, int pattern, bool detail)
        {
            float density = detail ? DetailDensity : BaseDensity;
            int nx = Math.Max(1, (int)Math.Round(width * Math.Sqrt(density)));
            int nz = Math.Max(1, (int)Math.Round(length * Math.Sqrt(density)));
            var blades = new Blade[nx * nz];
            // Separate streams keep the base layer unchanged when the extra near layer is off.
            var r = new Random(18731 + pattern * 7919 + (detail ? 44563 : 0));
            float Range(float a, float b) => a + (b-a)*(float)r.NextDouble();
            int k = 0;
            for(int j=0;j<nz;j++) for(int i=0;i<nx;i++)
            {
                blades[k++] = new Blade {
                    X = (i + Range(.025f,.975f))*width/nx,
                    Z = (j + Range(.025f,.975f))*length/nz,
                    Angle = Range(0,6.2831853f),
                    Width = detail ? Range(.0048f,.0095f) : Range(.008f,.014f), // half-width
                    Height = detail ? Range(.040f,.087f) : Range(.048f,.093f),
                    Lean = detail ? Range(.033f,.087f) : Range(.034f,.082f),
                    Tone = Range(0,1)
                };
            }
            return blades;
        }
    }
}
