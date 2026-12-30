using System.Collections.Generic;
using UnityEngine;
using Gear = Crosse.TeamSetup.Gear;

namespace Crosse
{
    /// <summary>
    /// Which piece every point of a stick mesh belongs to, and painting those pieces. The approved stick files are one baked
    /// mesh, so the pieces are told apart by the colour they were baked in; the red cords are sorted further by their shape,
    /// into the three shooting strings and the string that ties the mesh to the head.
    /// </summary>
    internal static class StickPaint
    {
        /// <summary>The piece for a baked colour, and that piece's own standard colour.</summary>
        static bool PieceFor(Color32 c, out Gear gear, out Color32 standard)
        {
            switch (c.r << 16 | c.g << 8 | c.b)
            {
                case 0xEEEFF0: case 0xC7CBD2: gear = Gear.StickHead; standard = new Color32(238, 239, 240, 255); return true;
                case 0xC7CDD4: case 0xA9B0BA: gear = Gear.StickShaft; standard = new Color32(199, 205, 212, 255); return true;
                case 0xAF0929: gear = Gear.StickLace; standard = c; return true;                                        // field stick: all the red cord
                case 0x3E4148: case 0x555B63: gear = Gear.StickString; standard = new Color32(85, 91, 99, 255); return true; // goalie stick: two dark strings
                case 0xEEEDE7: gear = Gear.StickLace; standard = c; return true;                                        // goalie stick
                case 0x17212D: gear = Gear.StickMesh; standard = c; return true;                                        // field stick
                case 0xDDDCD6: gear = Gear.StickMesh; standard = c; return true;                                        // goalie stick
                case 0xA9A8A4: case 0xC9C6BF: gear = Gear.StickTape; standard = new Color32(201, 198, 191, 255); return true;
                case 0x454951: case 0x474B54: gear = Gear.StickEnd; standard = new Color32(71, 75, 84, 255); return true;
                default: gear = default; standard = c; return false;
            }
        }

        /// <summary>The colour a piece of the field stick has on screen, for the menu. The baked colours go to the shader as
        /// they are, so in linear colour space they come out lighter than their numbers.</summary>
        internal static Color Shown(Gear g)
        {
            if (TeamSetup.GearColor(g) is Color picked) return picked;
            Color c = Standard(g);
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? c.gamma : c;
        }

        static Color Standard(Gear g)
        {
            switch (g)
            {
                case Gear.StickHead: return new Color32(238, 239, 240, 255);
                case Gear.StickShaft: return new Color32(199, 205, 212, 255);
                case Gear.StickMesh: return new Color32(23, 33, 45, 255);
                case Gear.StickTape: return new Color32(201, 198, 191, 255);
                case Gear.StickEnd: return new Color32(71, 75, 84, 255);
                default: return new Color32(175, 9, 41, 255);
            }
        }

        /// <summary>One entry a point: the piece it is on, or -1. Works on the mesh as it was loaded, before any painting.</summary>
        internal static int[] Parts(Mesh source)
        {
            var c = source.colors32;
            var v = source.vertices;
            var parts = new int[c.Length];
            for (int i = 0; i < c.Length; i++) parts[i] = PieceFor(c[i], out var g, out _) ? (int)g : -1;

            // follow each red cord from triangle to triangle, then sort them by the room they take
            var next = new int[c.Length];
            for (int i = 0; i < next.Length; i++) next[i] = i;
            int Top(int i) { while (next[i] != i) i = next[i] = next[next[i]]; return i; }
            bool Red(int i) { return c[i].r == 175 && c[i].g == 9; }
            var t = source.GetTriangles(0);
            for (int i = 0; i < t.Length; i += 3)
                if (Red(t[i])) { next[Top(t[i])] = Top(t[i + 1]); next[Top(t[i])] = Top(t[i + 2]); }
            var room = new Dictionary<int, Bounds>();
            for (int i = 0; i < c.Length; i++)
            {
                if (!Red(i)) continue;
                int k = Top(i);
                if (room.TryGetValue(k, out var b)) { b.Encapsulate(v[i]); room[k] = b; }
                else room[k] = new Bounds(v[i], Vector3.zero);
            }
            for (int i = 0; i < c.Length; i++)
                if (Red(i)) parts[i] = (int)Cord(room[Top(i)]);
            return parts;
        }

        /// <summary>Metres from the pocket. A shooting string runs across the whole head; its loose end hangs outside the rail.</summary>
        static Gear Cord(Bounds b)
        {
            bool across = b.size.x > .3f && b.min.y > .2f;
            bool end = Mathf.Abs(b.center.x) > .2f && b.size.y > .034f && b.size.x > .03f && b.min.y > .23f && b.max.y < .37f;
            if (across) return b.max.y > .43f ? Gear.StickString : b.max.y > .39f ? Gear.StickString2 : Gear.StickString3;
            if (end) return b.max.y > .335f ? Gear.StickString : b.max.y > .3f ? Gear.StickString2 : Gear.StickString3;
            return Gear.StickLace;
        }

        /// <summary>Paints a copy: picked colours where there are any, the baked ones elsewhere.</summary>
        internal static void Put(Mesh mesh, int[] parts, Color32[] baked)
        {
            var c = (Color32[])baked.Clone();
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear; // the stick shader reads vertex colours as they are
            var picked = new Color?[System.Enum.GetValues(typeof(Gear)).Length];
            foreach (var g in TeamSetup.Groups[TeamSetup.Groups.Length - 1]) picked[(int)g] = TeamSetup.GearColor(g);
            for (int i = 0; i < c.Length; i++)
            {
                if (parts[i] < 0 || picked[parts[i]] == null) continue;
                PieceFor(c[i], out _, out Color32 standard);
                Color n = picked[parts[i]].Value * Mathf.Min(1f, c[i].r / (float)standard.r);
                n.a = 1f;
                c[i] = linear ? n.linear : n;
            }
            mesh.colors32 = c;
        }

        /// <summary>The nearest piece a ray meets, in the space of the mesh.</summary>
        internal static bool Pick(Vector3[] v, int[] t, int[] parts, Vector3 from, Vector3 way, ref float nearest, out Gear gear)
        {
            int hit = -1;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], x = v[t[i + 1]] - a, y = v[t[i + 2]] - a, p = Vector3.Cross(way, y);
                float det = Vector3.Dot(x, p);
                if (det > -1e-20f && det < 1e-20f) continue;
                Vector3 s = from - a, q = Vector3.Cross(s, x);
                float b = Vector3.Dot(s, p) / det, c = Vector3.Dot(way, q) / det, at = Vector3.Dot(y, q) / det;
                if (b < 0f || c < 0f || b + c > 1f || at <= 0f || at >= nearest || parts[t[i]] < 0) continue;
                nearest = at;
                hit = parts[t[i]];
            }
            gear = hit < 0 ? default : (Gear)hit;
            return hit >= 0;
        }
    }
}
