using System;
using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The lettering on a jersey: team name over the number on the front, last name over the number on the back. Drawn from
    /// strokes in code, so no font file. The texture holds distances, not colours: LaxToon cuts the letters and their outline
    /// out of it, so they stay sharp up close and any colour can be put on them.
    /// </summary>
    internal static class JerseyPrint
    {
        // The printed panel on the body, in Blender metres (the body is 1.794 tall): how wide, from where to where, and the
        // depth that parts front from back. ToonPlayerModel lays the jersey out by these.
        internal const float PanelWidth = .30f, PanelLow = .755f, PanelHigh = 1.135f, PanelDepth = .03f;

        internal const int Width = 512, Height = 320; // left half = front, right half = back
        /// <summary>Where in the texture's 0 to 1 the letters and their outline end. The same numbers are in LaxToon.shader.</summary>
        internal const float InkAt = .5f, OutlineAt = .3f;

        // sizes in Blender metres, heights from the feet
        const float NumberHigh = .150f, NumberFront = .800f, NumberBack = .795f, NumberThick = .024f;
        const float NameHigh = .050f, NameFront = .987f, NameBack = .984f, NameThick = .0105f;
        const float NameWide = .204f, NumberWide = .17f, NumberOutline = .009f, NameOutline = .0065f;

        /// <summary>Letters as strokes on a grid 4 wide and 6 high: pairs of x and y, "|" lifts the pen.</summary>
        static readonly Dictionary<char, string> Letters = new Dictionary<char, string>
        {
            ['A'] = "00 05 16 36 45 40|03 43", ['B'] = "33 03 00 30 41 42 33 44 45 36 06 03", ['C'] = "45 36 16 05 01 10 30 41",
            ['D'] = "00 06 36 45 41 30 00", ['E'] = "46 06 00 40|03 33", ['F'] = "00 06 46|03 33", ['G'] = "45 36 16 05 01 10 30 41 43 23",
            ['H'] = "00 06|40 46|03 43", ['I'] = "00 06", ['J'] = "46 41 30 10 01 02", ['K'] = "00 06|46 03 40", ['L'] = "06 00 40",
            ['M'] = "00 06 23 46 40", ['N'] = "00 06 40 46", ['O'] = "10 30 41 45 36 16 05 01 10", ['P'] = "00 06 36 45 43 32 02",
            ['Q'] = "10 30 41 45 36 16 05 01 10|22 40", ['R'] = "00 06 36 45 43 32 02|22 40", ['S'] = "45 36 16 05 04 13 33 42 41 30 10 01",
            ['T'] = "06 46|26 20", ['U'] = "06 01 10 30 41 46", ['V'] = "06 20 46", ['W'] = "06 10 24 30 46", ['X'] = "00 46|06 40",
            ['Y'] = "06 23 46|23 20", ['Z'] = "06 46 00 40",
            ['0'] = "10 30 41 45 36 16 05 01 10", ['1'] = "05 16 10", ['2'] = "05 16 36 45 44 01 00 40", ['3'] = "05 16 36 45 44 33 42 41 30 10 01|13 33",
            ['4'] = "30 36 02 42", ['5'] = "46 06 03 33 42 41 30 10 01", ['6'] = "45 36 16 05 01 10 30 41 42 33 03", ['7'] = "06 46 45 10",
            ['8'] = "13 04 05 16 36 45 44 33 13 02 01 10 30 41 42 33", ['9'] = "01 10 30 41 45 36 16 05 04 13 43",
            ['-'] = "03 23", ['\''] = "06 05", ['.'] = "00 00", ['!'] = "06 02|00 00", ['&'] = "40 04 05 16 25 24 02 01 10 20 42", [' '] = ""
        };
        const float SpaceWide = 2f, Gap = 2.1f; // in grid steps, between the middles of two strokes

        /// <summary>The caller owns the texture. Its name says what is on it.</summary>
        internal static Texture2D Make(string front, string back, string number)
        {
            var t = new Texture2D(Width, Height, TextureFormat.R8, true, true) { name = Name(front, back, number), wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            t.SetPixelData(Draw(front, back, number), 0);
            t.Apply(true, false);
            return t;
        }
        internal static string Name(string front, string back, string number) { return front + "/" + back + "/" + number; }

        internal static byte[] Draw(string front, string back, string number)
        {
            var at = new byte[Width * Height];
            Line(at, 0, front, NameFront, NameHigh, NameThick, NameWide, NameOutline);
            Line(at, 0, number, NumberFront, NumberHigh, NumberThick, NumberWide, NumberOutline);
            Line(at, 1, back, NameBack, NameHigh, NameThick, NameWide, NameOutline);
            Line(at, 1, number, NumberBack, NumberHigh, NumberThick, NumberWide, NumberOutline);
            return at;
        }

        /// <summary>One centred line of text, squeezed when it is too long for the chest.</summary>
        static void Line(byte[] into, int side, string text, float low, float high, float thick, float most, float outline)
        {
            float half = thick * .5f, step = (high - thick) / 6f, wide = 0f;
            foreach (char c in text) wide += Wide(c) + Gap;
            wide = (wide - Gap) * step;
            if (wide <= 0f) return;
            float squeeze = Mathf.Min(1f, (most - thick) / wide), slim = Mathf.Lerp(1f, squeeze, .45f);
            half *= slim;
            float x = -wide * squeeze * .5f, reach = half + outline * InkAt / (InkAt - OutlineAt);
            foreach (char c in text)
            {
                if (Letters.TryGetValue(c, out string strokes) && strokes.Length > 0)
                    foreach (string stroke in strokes.Split('|'))
                    {
                        string[] p = stroke.Split(' ');
                        for (int i = 1; i < p.Length; i++) Stroke(Point(p[i - 1]), Point(p[i]));
                    }
                x += (Wide(c) + Gap) * step * squeeze;
            }

            Vector2 Point(string p) { return new Vector2(x + (p[0] - '0') * step * squeeze, low + thick * .5f + (p[1] - '0') * step); }

            void Stroke(Vector2 a, Vector2 b)
            {
                float perX = PanelWidth / (Width / 2), perY = (PanelHigh - PanelLow) / Height;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach + PanelWidth * .5f) / perX)), x1 = Mathf.Min(Width / 2 - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach + PanelWidth * .5f) / perX));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach - PanelLow) / perY)), y1 = Mathf.Min(Height - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + reach - PanelLow) / perY));
                float dx = b.x - a.x, dy = b.y - a.y, long2 = dx * dx + dy * dy;
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        float qx = (px + .5f) * perX - PanelWidth * .5f - a.x, qy = (py + .5f) * perY + PanelLow - a.y;
                        float t = long2 > 0f ? Mathf.Clamp01((qx * dx + qy * dy) / long2) : 0f;
                        float ex = qx - dx * t, ey = qy - dy * t;
                        float inside = half - Mathf.Sqrt(ex * ex + ey * ey);
                        byte v = (byte)(Mathf.Clamp01(InkAt + inside / outline * (InkAt - OutlineAt)) * 255f);
                        int k = py * Width + side * (Width / 2) + px;
                        if (v > into[k]) into[k] = v;
                    }
            }
        }

        static float Wide(char c)
        {
            if (c == ' ') return SpaceWide;
            int w = 0;
            if (Letters.TryGetValue(c, out string s)) for (int i = 0; i < s.Length; i += 3) w = Math.Max(w, s[i] - '0');
            return w;
        }
    }
}
