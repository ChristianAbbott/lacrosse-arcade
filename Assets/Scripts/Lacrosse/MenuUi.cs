using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>Input, drawing and shared text for the main menu and the in-game menu. Plain IMGUI: a styled UI can replace it later.</summary>
    public class MenuUi
    {
        public int move, side, tab; // tab: L1 / R1, or the Tab key
        public bool confirm, back;
        public float centre = 0.5f; // where the rows and small text sit, as a share of the screen width
        float nextNav, nextNavX;
        GUIStyle title, item, sub, wrap;

        public void Read()
        {
            move = 0; side = 0; tab = 0; confirm = false; back = false;
            var g = Gamepad.current;
            var k = Keyboard.current;
            if (g != null)
            {
                if (g.dpad.up.wasPressedThisFrame) move = -1;
                if (g.dpad.down.wasPressedThisFrame) move = 1;
                if (g.dpad.left.wasPressedThisFrame) side = -1;
                if (g.dpad.right.wasPressedThisFrame) side = 1;
                Vector2 s = g.leftStick.ReadValue();
                if (Time.unscaledTime >= nextNav && Mathf.Abs(s.y) > 0.7f) { move = s.y > 0f ? -1 : 1; nextNav = Time.unscaledTime + 0.22f; }
                if (Mathf.Abs(s.y) < 0.3f) nextNav = 0f;
                if (Time.unscaledTime >= nextNavX && Mathf.Abs(s.x) > 0.7f) { side = s.x > 0f ? 1 : -1; nextNavX = Time.unscaledTime + 0.18f; }
                if (Mathf.Abs(s.x) < 0.3f) nextNavX = 0f;
                if (g.leftShoulder.wasPressedThisFrame) tab = -1;
                if (g.rightShoulder.wasPressedThisFrame) tab = 1;
                if (g.buttonSouth.wasPressedThisFrame) confirm = true;
                if (g.buttonEast.wasPressedThisFrame) back = true;
            }
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) move = -1;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) move = 1;
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) side = -1;
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) side = 1;
                if (k.tabKey.wasPressedThisFrame) tab = k.shiftKey.isPressed ? -1 : 1;
                if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) confirm = true;
                if (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) back = true;
            }
            if (confirm) Sfx.Local(Sfx.MenuPick);
            else if (back || move != 0 || side != 0 || tab != 0) Sfx.Local(Sfx.MenuMove);
        }

        void Styles()
        {
            if (title != null) return;
            title = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            item = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sub = new GUIStyle { alignment = TextAnchor.MiddleCenter };
            wrap = new GUIStyle { alignment = TextAnchor.UpperLeft, wordWrap = true };
        }

        public void Title(float y, float height, string text)
        {
            Styles();
            title.fontSize = Mathf.RoundToInt(height * 0.7f);
            Text(new Rect(0f, y, Screen.width, height), text, title, Color.white);
        }

        /// <summary>A heading over the rows only, when they are moved aside for the player.</summary>
        public void Side(float y, float height, string text)
        {
            Styles();
            title.fontSize = Mathf.RoundToInt(Mathf.Min(height * 0.7f, Width / Mathf.Max(1, text.Length) * 1.3f));
            Text(new Rect(Screen.width * centre - Width * 0.5f, y, Width, height), text, title, Color.white);
        }

        // ---------------------------------------------------------------- the frame every page shares: heading, tabs, rows, note, buttons

        /// <summary>Where the rows start under a heading and a strip of tabs.</summary>
        public static float Top { get { return Screen.height * 0.30f; } }

        /// <summary>The page's name over its rows, with one small line under it.</summary>
        public void Head(string name, string line = "")
        {
            float h = Screen.height;
            Side(h * 0.055f, h * 0.10f, name);
            if (line.Length > 0) Line(h * 0.165f, line);
        }

        /// <summary>A strip of pages side by side, right above the rows. Returns the one clicked with the mouse, or -1.</summary>
        public int Tabs(string[] names, int at)
        {
            float h = Screen.height, high = h * 0.05f, gap = h * 0.006f, w = (Width + gap) / names.Length, x = Screen.width * centre - Width * 0.5f, y = h * 0.225f;
            int clicked = -1;
            for (int i = 0; i < names.Length; i++)
            {
                var r = new Rect(x + i * w, y, w - gap, high);
                bool on = i == at;
                Fill(r, on ? new Color(1f, 1f, 1f, 0.24f) : new Color(1f, 1f, 1f, 0.07f));
                if (on) Fill(new Rect(r.x, r.yMax - h * 0.005f, r.width, h * 0.005f), Gold);
                Fit(r, names[i], high * 0.44f, TextAnchor.MiddleCenter, on ? Color.white : new Color(1f, 1f, 1f, 0.65f));
                if (GUI.Button(r, GUIContent.none, GUIStyle.none) && !on) { clicked = i; Sfx.Local(Sfx.MenuMove); }
            }
            if (Gamepad.current != null)
            {
                Fit(new Rect(x - h * 0.06f, y, h * 0.05f, high), "L1", high * 0.42f, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.65f));
                Fit(new Rect(x + Width + h * 0.01f, y, h * 0.05f, high), "R1", high * 0.42f, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.65f));
            }
            return clicked;
        }

        /// <summary>BACK in the corner, for the mouse. Circle and Esc do the same. True when clicked.</summary>
        public bool BackButton()
        {
            float h = Screen.height;
            var r = new Rect(h * 0.03f, h * 0.03f, h * 0.13f, h * 0.05f);
            Fill(r, r.Contains(Event.current.mousePosition) ? new Color(1f, 1f, 1f, 0.3f) : new Color(1f, 1f, 1f, 0.12f));
            Fit(r, "<  BACK", h * 0.022f, TextAnchor.MiddleCenter, Color.white);
            if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) return false;
            Sfx.Local(Sfx.MenuMove);
            return true;
        }

        /// <summary>The explanation right under a list of this many rows.</summary>
        public void Note(int count, string text, float y0) { if (text.Length > 0) Line(y0 + count * Step(count, Screen.height) + Screen.height * 0.018f, text); }

        /// <summary>What the buttons do, at the bottom of the screen.</summary>
        public void Buttons(bool tabs, bool canGoBack)
        {
            bool pad = Gamepad.current != null;
            float keep = centre;
            centre = 0.5f; // the whole width, also beside the player
            Line(Screen.height * 0.94f, (pad ? "D-pad / Left stick: choose and change      Cross: select" : "Arrows / WASD: choose and change      Enter: select")
                + (tabs ? pad ? "      L1 / R1: next tab" : "      Tab: next tab" : "") + (canGoBack ? pad ? "      Circle: back" : "      Esc: back" : "") + (pad ? "" : "      or click"), 0.65f);
            centre = keep;
        }

        public static int Turn(int at, int d, int count) { return (at + d + count) % count; }

        static readonly Color Gold = new Color(1f, 0.85f, 0.2f);
        static void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }

        /// <summary>One line of bold text, smaller if it would not fit.</summary>
        public void Fit(Rect r, string text, float size, TextAnchor side, Color c)
        {
            Styles();
            item.fontSize = Mathf.RoundToInt(size);
            float wide = item.CalcSize(new GUIContent(text)).x;
            if (wide > r.width) item.fontSize = Mathf.Max(8, (int)(item.fontSize * r.width / wide));
            item.alignment = side;
            Text(r, text, item, c);
            item.alignment = TextAnchor.MiddleCenter;
        }

        /// <summary>A centred line of small text.</summary>
        public void Line(float y, string text, float alpha = 0.85f)
        {
            Styles();
            sub.fontSize = Mathf.RoundToInt(Screen.height / 40f);
            Text(new Rect(Screen.width * (centre - 0.5f), y, Screen.width, Screen.height / 28f), text, sub, new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>Row width: narrower when the rows are moved aside for the player preview.</summary>
        public float Width { get { return Mathf.Min(Screen.width * (centre < 0.5f ? 0.42f : 0.7f), Screen.height * 0.76f); } }

        static float Step(int count, float area) { return Mathf.Min(Screen.height * 0.06f, area / Mathf.Max(1, count)); }

        /// <summary>Where row i of a list goes. The same sum as List.</summary>
        public Rect Row(int i, int count, float y0, float area)
        {
            float step = Step(count, area);
            return new Rect(Screen.width * centre - Width * 0.5f, y0 + i * step, Width, step * 0.9f);
        }

        /// <summary>A block of one colour with a thin frame.</summary>
        public static void Box(Rect r, Color c, bool lit = false)
        {
            float e = Mathf.Max(1f, Screen.height / 540f) * (lit ? 2f : 1f);
            GUI.color = lit ? new Color(1f, 0.85f, 0.2f) : new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(r.x - e, r.y - e, r.width + e * 2f, r.height + e * 2f), Texture2D.whiteTexture);
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        /// <summary>Text in a box, as big as the box is high.</summary>
        public void Label(Rect r, string text, Color c, float size = 0.5f, bool left = false)
        {
            Styles();
            item.fontSize = Mathf.RoundToInt(r.height * size);
            item.alignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            Text(r, text, item, c);
            item.alignment = TextAnchor.MiddleCenter;
        }

        /// <summary>
        /// Draws the rows between y0 and y0 + area. "NAME:  value" puts the name on the left and the value on the right, with arrows when it is
        /// written "&lt; value &gt;". Lists with values, and lists with left set, line up on the left. Returns the row clicked with the mouse, or -1.
        /// </summary>
        public int List(string[] rows, ref int sel, float y0, float area, bool left = false)
        {
            if (rows.Length == 0) return -1;
            float pad = Screen.height * 0.008f;
            Rect top = Row(0, rows.Length, y0, area), end = Row(rows.Length - 1, rows.Length, y0, area);
            Fill(new Rect(top.x - pad, top.y - pad, top.width + pad * 2f, end.yMax - top.y + pad * 2f), new Color(0f, 0f, 0f, 0.25f));
            foreach (string s in rows) left |= s.Contains(":  ");
            int clicked = -1;
            for (int i = 0; i < rows.Length; i++)
            {
                Rect r = Row(i, rows.Length, y0, area);
                if (Event.current.type == EventType.MouseMove && r.Contains(Event.current.mousePosition)) sel = i;
                bool on = i == sel;
                Fill(r, on ? new Color(1f, 0.85f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.10f));
                Color ink = on ? new Color(0.1f, 0.1f, 0.1f) : Color.white;
                float size = r.height * 0.48f, edge = r.height * 0.4f;
                var inside = new Rect(r.x + edge, r.y, r.width - edge * 2f, r.height);
                int cut = rows[i].IndexOf(":  ", System.StringComparison.Ordinal);
                if (cut < 0) Fit(inside, rows[i], size, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, ink);
                else
                {
                    string value = rows[i].Substring(cut + 3);
                    Fit(new Rect(inside.x, r.y, inside.width * 0.40f, r.height), rows[i].Substring(0, cut), size, TextAnchor.MiddleLeft, ink);
                    var box = new Rect(inside.x + inside.width * 0.46f, r.y, inside.width * 0.54f, r.height);
                    if (value.StartsWith("< ") && value.EndsWith(" >"))
                    {
                        value = value.Substring(2, value.Length - 4);
                        Fit(box, "<", size, TextAnchor.MiddleLeft, ink);
                        Fit(box, ">", size, TextAnchor.MiddleRight, ink);
                        Fit(new Rect(box.x + edge, r.y, box.width - edge * 2f, r.height), value, size, TextAnchor.MiddleCenter, ink);
                    }
                    else Fit(box, value, size, TextAnchor.MiddleRight, ink);
                }
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { clicked = i; Sfx.Local(Sfx.MenuPick); }
            }
            return clicked;
        }

        static void Text(Rect r, string text, GUIStyle s, Color c)
        {
            s.normal.textColor = new Color(0f, 0f, 0f, 0.6f * c.a);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, s);
            s.normal.textColor = c;
            GUI.Label(r, text, s);
        }

        // ---------------------------------------------------------------- shared screens

        static string OnOff(bool b) { return b ? "ON" : "OFF"; }

        public static string PlayAsRow { get { return "PLAY AS:  < " + (GameSettings.Solo ? "ONE PLAYER (SOLO)" : "THE TEAM") + " >"; } }
        public const string PlayAsNote = "Team: switch players as you like. Solo: you are one player all game, with a close camera.";

        public static string FieldRow { get { return "FIELD:  < " + (GameSettings.NightGame ? "NIGHT GAME" : "DAY GAME") + " >"; } }

        // ---------------------------------------------------------------- settings and controls: one page with tabs, in both menus

        enum Setting { Difficulty, Length, Penalties, AfterPass, Replays, Field, Camera, Turn, Invert, Follow, Shake, Volume }
        static readonly Setting[][] SettingTabs = {
            new[] { Setting.Difficulty, Setting.Length, Setting.Penalties, Setting.AfterPass, Setting.Replays, Setting.Field },
            new[] { Setting.Camera, Setting.Turn, Setting.Invert, Setting.Follow, Setting.Shake, Setting.Volume },
            new Setting[0] };
        public static readonly string[] SettingTabNames = { "GAME", "CAMERA & SOUND", "CONTROLS" };
        public const int ControlsTab = 2;

        public static string[] SettingsRows(int tab) { return System.Array.ConvertAll(SettingTabs[tab], SettingRow); }

        static string SettingRow(Setting s)
        {
            switch (s)
            {
                case Setting.Difficulty: return "DIFFICULTY:  < " + GameSettings.DifficultyNames[GameSettings.Difficulty] + " >";
                case Setting.Length: return "HALF LENGTH:  < " + GameSettings.LengthNames[GameSettings.Length] + " >";
                case Setting.Penalties: return "PENALTIES:  < " + OnOff(GameSettings.Penalties) + " >";
                case Setting.AfterPass: return LacrosseMatch.SoloNow ? "AFTER YOU PASS:  STAY OFF BALL (SOLO)" : "AFTER YOU PASS:  < " + (GameSettings.StayOffBall ? "STAY OFF BALL" : "FOLLOW THE BALL") + " >";
                case Setting.Replays: return "SLOW-MO REPLAYS:  < " + OnOff(GameSettings.Replays) + " >";
                case Setting.Field: return FieldRow;
                case Setting.Camera: return LacrosseMatch.SoloNow ? "CAMERA:  SOLO (CLOSE BEHIND)" : "CAMERA:  < " + CameraRig.ModeNames[CameraRig.SavedMode] + " >";
                case Setting.Turn: return "CAMERA TURN:  < " + GameSettings.TurnNames[GameSettings.TurnSpeed] + " >";
                case Setting.Invert: return "INVERT CAMERA:  < " + OnOff(GameSettings.InvertCamera) + " >";
                case Setting.Follow: return "CAMERA FOLLOWS PLAY:  < " + OnOff(GameSettings.FollowCamera) + " >";
                case Setting.Shake: return "SCREEN SHAKE:  < " + OnOff(GameSettings.ScreenShake) + " >";
                default: return "VOLUME:  < " + GameSettings.VolumeNames[GameSettings.Volume] + " >";
            }
        }

        public static void ChangeSetting(int tab, int i, int d)
        {
            if (i < 0 || i >= SettingTabs[tab].Length) return;
            Setting s = SettingTabs[tab][i];
            if (LacrosseMatch.SoloNow && (s == Setting.Camera || s == Setting.AfterPass)) return; // fixed in a solo game
            if (s == Setting.Difficulty) GameSettings.Difficulty += d;
            else if (s == Setting.Length) GameSettings.Length += d;
            else if (s == Setting.Penalties) GameSettings.Penalties = !GameSettings.Penalties;
            else if (s == Setting.AfterPass) GameSettings.StayOffBall = !GameSettings.StayOffBall;
            else if (s == Setting.Replays) GameSettings.Replays = !GameSettings.Replays;
            else if (s == Setting.Field) GameSettings.NightGame = !GameSettings.NightGame;
            else if (s == Setting.Camera)
            {
                int n = CameraRig.ModeNames.Length;
                PlayerPrefs.SetInt(CameraRig.ModePref, (CameraRig.SavedMode + d + n) % n);
                PlayerPrefs.Save();
            }
            else if (s == Setting.Turn) GameSettings.TurnSpeed += d;
            else if (s == Setting.Invert) GameSettings.InvertCamera = !GameSettings.InvertCamera;
            else if (s == Setting.Follow) GameSettings.FollowCamera = !GameSettings.FollowCamera;
            else if (s == Setting.Shake) GameSettings.ScreenShake = !GameSettings.ScreenShake;
            else GameSettings.Volume += d;
        }

        public static string SettingNote(int tab, int i, bool playing)
        {
            if (i < 0 || i >= SettingTabs[tab].Length) return "";
            switch (SettingTabs[tab][i])
            {
                case Setting.Length: return playing ? "A new half length applies from the next game." : "Two halves of this many minutes.";
                case Setting.AfterPass: return "Stay with the player who passed, or follow the ball to the catcher.";
                case Setting.Replays: return "Slow motion after goals and penalties.";
                case Setting.Follow: return "The camera turns toward the ball by itself.";
                default: return "";
            }
        }

        // "- " starts a heading. The first list goes in the left half of the screen, the second in the right half.
        static readonly string[][] PadControls = {
            new[] {
                "- WITH THE BALL",
                "Shoot: Right stick back, then forward. Left stick places the shot",
                "Sidearm: Pull back to the stick side",
                "Jump shot: R1 (or Cross) in the wind-up",
                "Bounce shot: L1 in the wind-up",
                "Fake: Circle (or R3 in the wind-up)",
                "Pass: R2 or Square. Hold L1 to lob",
                "Protect stick: L2",
                "Dodge: Cross with the left stick: sideways = split, back = roll",
                "Stick moves: Hold L1, right stick: forward = face, side = split, back corner = roll, back = toe drag. R3 = between the legs" },
            new[] {
                "- WITHOUT THE BALL",
                "Switch player: Circle",
                "Call for it: Square or R2",
                "Stance: L2, to shuffle with your man",
                "Body check: R1 or Triangle",
                "Stick checks: Hold L1, right stick: up = poke, down = lift, left / right = slap",
                "Sticks up, screen: L1",
                "- ANY TIME",
                "Move, aim: Left stick",
                "Sprint: Click L3 (in the stance on defense: side run)",
                "Dash: Cross",
                "Switch hands: R3",
                "Turn camera: Right stick left / right",
                "Face-off: After the whistle, Cross stops the marker (mash if close). Left stick aims",
                "Pause: Options or Share" } };
        static readonly string[][] KeyControls = {
            new[] {
                "- WITH THE BALL",
                "Shoot: Point at the cage, hold left click and let go (tap for a quick stick)",
                "Sidearm: Z in the wind-up",
                "Jump shot: Space in the wind-up",
                "Bounce shot: Shift in the wind-up",
                "Fake: F",
                "Pass: Right click. Hold Shift to lob",
                "Protect stick: Ctrl",
                "Dodge: Space with a direction: sideways = split, back = roll",
                "Stick moves: Hold Shift and tap: W = face, A / D = split, S + A / D = roll, S = toe drag, E = between the legs" },
            new[] {
                "- WITHOUT THE BALL",
                "Switch player: Q or Tab",
                "Call for it: X or right click",
                "Stance: Ctrl, to shuffle with your man",
                "Body check: F",
                "Stick checks: Hold Shift and tap: W = poke, S = lift, A / D = slap",
                "Sticks up, screen: Shift",
                "- ANY TIME",
                "Move: W A S D",
                "Aim passes: Mouse",
                "Dash: Space. Hold it to sprint",
                "Switch hands: E",
                "Turn camera: Z / C",
                "Face-off: After the whistle, Space stops the marker (mash if close). W A S D aims",
                "Pause: Esc or P" } };

        /// <summary>Every button, in two columns under the tabs.</summary>
        public void DrawControls()
        {
            Styles();
            float w = Screen.width, h = Screen.height, wide = Mathf.Min(w * 0.45f, h * 0.78f), name = wide * 0.27f, gap = h * 0.02f;
            var halves = Gamepad.current != null ? PadControls : KeyControls;
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? w * 0.5f - gap - wide : w * 0.5f + gap, y = Top;
                foreach (string line in halves[side])
                {
                    if (line.StartsWith("- "))
                    {
                        if (y > Top) y += h * 0.012f;
                        Fit(new Rect(x, y, wide, h * 0.032f), line.Substring(2), h * 0.024f, TextAnchor.MiddleLeft, Gold);
                        y += h * 0.036f;
                        continue;
                    }
                    int cut = line.IndexOf(": ", System.StringComparison.Ordinal);
                    wrap.fontSize = Mathf.RoundToInt(h / 47f);
                    string what = line.Substring(cut + 2);
                    float tall = wrap.CalcHeight(new GUIContent(what), wide - name);
                    Text(new Rect(x, y, name, tall), line.Substring(0, cut), wrap, new Color(1f, 1f, 1f, 0.65f));
                    Text(new Rect(x + name, y, wide - name, tall), what, wrap, Color.white);
                    y += tall + h * 0.008f;
                }
            }
        }
    }
}
