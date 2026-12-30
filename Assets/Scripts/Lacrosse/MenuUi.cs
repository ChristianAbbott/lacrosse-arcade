using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>Input, drawing and shared text for the main menu and the in-game menu. Plain IMGUI: a styled UI can replace it later.</summary>
    public class MenuUi
    {
        public int move, side;
        public bool confirm, back;
        public float centre = 0.5f; // where the rows and small text sit, as a share of the screen width
        float nextNav, nextNavX;
        GUIStyle title, item, sub;

        public void Read()
        {
            move = 0; side = 0; confirm = false; back = false;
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
                if (g.buttonSouth.wasPressedThisFrame) confirm = true;
                if (g.buttonEast.wasPressedThisFrame) back = true;
            }
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) move = -1;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) move = 1;
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) side = -1;
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) side = 1;
                if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) confirm = true;
                if (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) back = true;
            }
            if (confirm) Sfx.Local(Sfx.MenuPick);
            else if (back || move != 0 || side != 0) Sfx.Local(Sfx.MenuMove);
        }

        void Styles()
        {
            if (title != null) return;
            title = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            item = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sub = new GUIStyle { alignment = TextAnchor.MiddleCenter };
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
            title.fontSize = Mathf.RoundToInt(Mathf.Min(height * 0.6f, Width / Mathf.Max(1, text.Length) * 1.5f));
            Text(new Rect(Screen.width * centre - Width * 0.5f, y, Width, height), text, title, Color.white);
        }

        /// <summary>A centred line of small text.</summary>
        public void Line(float y, string text, float alpha = 0.85f)
        {
            Styles();
            sub.fontSize = Mathf.RoundToInt(Screen.height / 40f);
            Text(new Rect(Screen.width * (centre - 0.5f), y, Screen.width, Screen.height / 28f), text, sub, new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>Row width: narrower when the rows are moved aside for the player preview.</summary>
        public float Width { get { return Mathf.Min(Screen.width * (centre < 0.5f ? 0.46f : 0.7f), Screen.height * 0.85f); } }

        /// <summary>Where row i of a list goes. The same sum as List.</summary>
        public Rect Row(int i, int count, float y0, float area)
        {
            float step = Mathf.Min(Screen.height * 0.085f, area / count);
            return new Rect(Screen.width * centre - Width * 0.5f, y0 + i * step, Width, step * 0.84f);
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

        /// <summary>Draws the rows between y0 and y0 + area. Returns the row clicked with the mouse, or -1.</summary>
        public int List(string[] rows, ref int sel, float y0, float area)
        {
            Styles();
            float w = Screen.width, h = Screen.height;
            float step = Mathf.Min(h * 0.085f, area / rows.Length);
            float bh = step * 0.84f, bw = Width;
            item.fontSize = Mathf.RoundToInt(bh * 0.5f);
            int clicked = -1;
            for (int i = 0; i < rows.Length; i++)
            {
                var r = new Rect(w * centre - bw * 0.5f, y0 + i * step, bw, bh);
                if (Event.current.type == EventType.MouseMove && r.Contains(Event.current.mousePosition)) sel = i;
                bool on = i == sel;
                GUI.color = on ? new Color(1f, 0.85f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.12f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = Color.white;
                Text(r, rows[i], item, on ? new Color(0.1f, 0.1f, 0.1f) : Color.white);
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

        public static string[] SettingsRows()
        {
            return new[] {
                "DIFFICULTY:  < " + GameSettings.DifficultyNames[GameSettings.Difficulty] + " >",
                "HALF LENGTH:  < " + GameSettings.LengthNames[GameSettings.Length] + " >",
                LacrosseMatch.SoloNow ? "CAMERA:  SOLO (CLOSE BEHIND)" : "CAMERA:  < " + CameraRig.ModeNames[CameraRig.SavedMode] + " >",
                "CAMERA TURN:  < " + GameSettings.TurnNames[GameSettings.TurnSpeed] + " >",
                "INVERT CAMERA:  < " + OnOff(GameSettings.InvertCamera) + " >",
                "CAMERA FOLLOWS THE PLAY:  < " + OnOff(GameSettings.FollowCamera) + " >",
                "SCREEN SHAKE:  < " + OnOff(GameSettings.ScreenShake) + " >",
                "VOLUME:  < " + GameSettings.VolumeNames[GameSettings.Volume] + " >",
                LacrosseMatch.SoloNow ? "AFTER YOU PASS:  STAY OFF BALL (SOLO)" : "AFTER YOU PASS:  < " + (GameSettings.StayOffBall ? "STAY OFF BALL" : "FOLLOW THE BALL") + " >",
                "PENALTIES:  < " + OnOff(GameSettings.Penalties) + " >",
                "SLOW-MO REPLAYS:  < " + OnOff(GameSettings.Replays) + " >",
                FieldRow,
                "BACK" };
        }

        public static void ChangeSetting(int i, int d)
        {
            if (LacrosseMatch.SoloNow && (i == 2 || i == 8)) return; // fixed in a solo game
            if (i == 0) GameSettings.Difficulty += d;
            else if (i == 1) GameSettings.Length += d;
            else if (i == 2)
            {
                int n = CameraRig.ModeNames.Length;
                PlayerPrefs.SetInt(CameraRig.ModePref, (CameraRig.SavedMode + d + n) % n);
                PlayerPrefs.Save();
            }
            else if (i == 3) GameSettings.TurnSpeed += d;
            else if (i == 4) GameSettings.InvertCamera = !GameSettings.InvertCamera;
            else if (i == 5) GameSettings.FollowCamera = !GameSettings.FollowCamera;
            else if (i == 6) GameSettings.ScreenShake = !GameSettings.ScreenShake;
            else if (i == 7) GameSettings.Volume += d;
            else if (i == 8) GameSettings.StayOffBall = !GameSettings.StayOffBall;
            else if (i == 9) GameSettings.Penalties = !GameSettings.Penalties;
            else if (i == 10) GameSettings.Replays = !GameSettings.Replays;
            else if (i == 11) GameSettings.NightGame = !GameSettings.NightGame;
        }

        static readonly string[] PadControls = {
            "Move / aim passes: left stick",
            "Shoot: right stick back, then forward. Left stick places the shot",
            "Shot types: pull back to the stick side = sidearm, R1 (or Cross) in the wind-up = jump shot, L1 in the wind-up = bounce",
            "Stick moves: hold L1, right stick forward = face, side = split, back corner = roll, back = toe drag, R3 = between the legs",
            "Pass: R2 or Square (hold L1 to lob)        Switch player (no ball): Circle        Call for the ball: Square or R2",
            "L2: protect the stick with the ball, shuffle / stance without it        Sticks up / screen: L1",
            "Checks: R1 or Triangle = bump. Hold L1, right stick up = poke, down = lift, left / right = slap",
            "Sprint: click L3 (in the stance on defense: side run)        Dash: Cross (with the ball: push sideways = split dodge, back = roll dodge)",
            "Face-off: after the whistle, Cross to stop the marker (mash if close), left stick to aim        Fake: Circle (or R3 in the wind-up)        Switch hands: R3",
            "Turn camera: right stick left / right        Pause: Options or Share" };
        static readonly string[] KeyControls = {
            "Move: W A S D        Aim passes: mouse",
            "Shoot: point at the cage, hold left click and let go (tap for a quick stick)",
            "Shot types: Z in the wind-up = sidearm, Space in the wind-up = jump shot, Shift in the wind-up = bounce",
            "Stick moves: hold Shift and tap: W = face, A / D = split, S + A / D = roll, S = toe drag, E = between the legs",
            "Pass: right click (hold Shift to lob)        Switch player: Q or Tab        Call for the ball: X or right click",
            "Ctrl: protect the stick with the ball, shuffle / stance without it        Sticks up / screen: Shift",
            "Checks: F = bump. Hold Shift and tap: W = poke, S = lift, A / D = slap",
            "Dash: Space (with the ball: push sideways = split dodge, back = roll dodge)",
            "Face-off: after the whistle, Space to stop the marker (mash if close), W A S D to aim        Fake: F        Switch hands: E",
            "Turn camera: Z / C        Pause: Esc or P" };

        public static string[] ControlLines { get { return Gamepad.current != null ? PadControls : KeyControls; } }
    }
}
