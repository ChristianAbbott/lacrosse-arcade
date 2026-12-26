using UnityEngine;

namespace Crosse
{
    /// <summary>Finding things on screen: a marker over your player, and arrows at the edge when you or the ball are off screen.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class HudMarkers
    {
        static Texture2D tri;

        public static void Draw(Camera cam, Athlete me, Ball ball, GUIStyle label)
        {
            if (cam == null || me == null || ball == null) return;
            float size = Mathf.Max(14f, Screen.height / 40f);
            Color yours = new Color(1f, 0.92f, 0.2f);
            Mark(cam, me.Pos + Vector3.up * 2.75f, PlayerRings.ColorFor(me), size, "YOU", label, true);
            if (me.stamina < 0.999f) Stamina(cam, me, size);
            // your stick is on the ground and out of view: an arrow to go and get it
            if (!me.hasStick && me.DroppedStickPos.HasValue) Mark(cam, me.DroppedStickPos.Value, yours, size, "STICK", label, false);
            if (ball.holder != me) Mark(cam, ball.transform.position, Color.white, size, "BALL", label, false);
        }

        /// <summary>A shaking "!" over anybody who just bobbled a ground ball.</summary>
        public static void Bobbles(Camera cam, System.Collections.Generic.IEnumerable<Athlete> players, GUIStyle label)
        {
            if (cam == null) return;
            float size = Mathf.Max(18f, Screen.height / 28f);
            foreach (var a in players)
            {
                float t = Time.time - a.bobbledAt;
                if (t < 0f || t > 0.9f) continue;
                Vector3 sp = cam.WorldToScreenPoint(a.Pos + Vector3.up * 3.2f);
                if (sp.z <= 0f) continue;
                float shake = Mathf.Sin(t * 55f) * size * 0.18f * (1f - t / 0.9f);
                int had = label.fontSize;
                FontStyle style = label.fontStyle;
                label.fontSize = Mathf.RoundToInt(size * 1.4f);
                label.fontStyle = FontStyle.Bold;
                var box = new Rect(sp.x - 40f + shake, Screen.height - sp.y - size, 80f, size * 2f);
                GUI.color = Color.black;
                GUI.Label(new Rect(box.x + 2f, box.y + 2f, box.width, box.height), "!", label);
                GUI.color = new Color(1f, 0.45f, 0.2f);
                GUI.Label(box, "!", label);
                GUI.color = Color.white;
                label.fontSize = had;
                label.fontStyle = style;
            }
        }

        // your tank, under your feet; it goes away when full
        static void Stamina(Camera cam, Athlete me, float size)
        {
            Vector3 sp = cam.WorldToScreenPoint(me.Pos + Vector3.down * 0.25f);
            if (sp.z <= 0f) return;
            float w = size * 3.5f, hgt = size * 0.35f;
            var back = new Rect(sp.x - w * 0.5f, Screen.height - sp.y, w, hgt);
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(back, Texture2D.whiteTexture);
            GUI.color = me.Gassed || me.stamina < 0.3f ? new Color(0.75f, 0.25f, 1f) : new Color(0.55f, 1f, 0.35f);
            GUI.DrawTexture(new Rect(back.x + 1f, back.y + 1f, (w - 2f) * me.stamina, hgt - 2f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Mark(Camera cam, Vector3 world, Color color, float size, string name, GUIStyle label, bool showOnScreen)
        {
            float w = Screen.width, h = Screen.height;
            Vector3 sp = cam.WorldToScreenPoint(world);
            float margin = size * 2f;
            bool onScreen = sp.z > 0f && sp.x > 0f && sp.x < w && sp.y > 0f && sp.y < h;
            if (onScreen)
            {
                if (showOnScreen) Triangle(new Vector2(sp.x, h - sp.y - size * 0.5f), 0f, size, color);
                return;
            }

            // off screen: point from the middle of the view toward it (anything behind the camera points down and to its side)
            Vector3 local = cam.transform.InverseTransformPoint(world);
            Vector2 dir = new Vector2(local.x, -local.y);
            if (local.z < 0f) dir.y = Mathf.Abs(dir.y) + Mathf.Abs(local.z);
            if (dir.sqrMagnitude < 0.0001f) dir = new Vector2(0f, 1f);
            dir.Normalize();
            Vector2 centre = new Vector2(w * 0.5f, h * 0.5f);
            float kx = Mathf.Abs(dir.x) > 0.001f ? (w * 0.5f - margin) / Mathf.Abs(dir.x) : 1e9f;
            float ky = Mathf.Abs(dir.y) > 0.001f ? (h * 0.5f - margin * 2f) / Mathf.Abs(dir.y) : 1e9f;
            Vector2 at = centre + dir * Mathf.Min(kx, ky);
            Triangle(at, Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg, size * 1.4f, color);
            Vector2 text = at - dir * size * 1.8f;
            GUI.color = color;
            GUI.Label(new Rect(text.x - 60f, text.y - 12f, 120f, 24f), name, label);
            GUI.color = Color.white;
        }

        // a triangle that points down, turned clockwise by 'angle' about its middle
        static void Triangle(Vector2 at, float angle, float size, Color color)
        {
            if (tri == null)
            {
                const int n = 32;
                tri = new Texture2D(n, n, TextureFormat.RGBA32, false);
                tri.hideFlags = HideFlags.HideAndDontSave;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        // texture row 0 is the bottom: the point of the triangle
                        float half = (y + 0.5f) / n * 0.5f;
                        bool inside = Mathf.Abs((x + 0.5f) / n - 0.5f) <= half;
                        tri.SetPixel(x, y, inside ? Color.white : Color.clear);
                    }
                tri.Apply();
            }
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, at);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(at.x - size * 0.6f, at.y - size * 0.55f, size * 1.2f, size * 1.2f), tri);
            GUI.color = color;
            GUI.DrawTexture(new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size), tri);
            GUI.color = Color.white;
            GUI.matrix = old;
        }
    }
}
