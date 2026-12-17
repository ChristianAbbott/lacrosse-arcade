using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// Main menu: PLAY NOW (pick 3v3 / 4v4 / 5v5 / 6v6), PRACTICE, QUIT.
    /// Works with a controller (D-pad / left stick + Cross, Circle to go back), keyboard (arrows/WASD + Enter, Esc) and the mouse.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        enum Screen { Main, Mode }
        Screen screen = Screen.Main;
        int sel;
        float nextNav;
        bool pendingSim;
        GUIStyle title, item, sub, hint;
        Texture2D white;

        static string[] MainItems { get { return new[] { "PLAY NOW", "PRACTICE", "BOT vs BOT SIM", "CAMERA: " + CameraRig.ModeNames[CameraRig.SavedMode], "QUIT" }; } }
        static readonly string[] ModeItems = { "3 v 3", "4 v 4", "5 v 5", "6 v 6", "BACK" };
        static readonly string[] ModeNotes = {
            "Tight and fast. The smallest field.",
            "More passing options, a bigger field.",
            "A real team game. Screens and slides matter.",
            "The full squad. Biggest field.",
            "" };

        void Awake()
        {
            var cam = new GameObject("MenuCamera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.16f, 0.12f);
            cam.tag = "MainCamera";
            white = Texture2D.whiteTexture;
            sel = 0;
        }

        void OnDestroy()
        {
            var c = GameObject.Find("MenuCamera");
            if (c != null) Destroy(c);
        }

        string[] Items { get { return screen == Screen.Main ? MainItems : ModeItems; } }

        void Update()
        {
            int move = 0;
            bool confirm = false, back = false;
            var g = Gamepad.current;
            var k = Keyboard.current;
            if (g != null)
            {
                if (g.dpad.up.wasPressedThisFrame) move = -1;
                if (g.dpad.down.wasPressedThisFrame) move = 1;
                float y = g.leftStick.ReadValue().y;
                if (Time.unscaledTime >= nextNav && Mathf.Abs(y) > 0.7f) { move = y > 0f ? -1 : 1; nextNav = Time.unscaledTime + 0.22f; }
                if (Mathf.Abs(y) < 0.3f) nextNav = 0f;
                if (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame) confirm = true;
                if (g.buttonEast.wasPressedThisFrame) back = true;
            }
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) move = -1;
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) move = 1;
                if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) confirm = true;
                if (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) back = true;
            }
            int n = Items.Length;
            if (move != 0) sel = (sel + move + n) % n;
            if (confirm) Activate(sel);
            if (back && screen == Screen.Mode) { screen = Screen.Main; sel = 0; pendingSim = false; }
        }

        void Activate(int i)
        {
            if (screen == Screen.Main)
            {
                if (i == 0) { pendingSim = false; screen = Screen.Mode; sel = LacrosseMatch.TeamSize - 3; }
                else if (i == 1) Begin(true, LacrosseMatch.TeamSize);
                else if (i == 2) { pendingSim = true; screen = Screen.Mode; sel = LacrosseMatch.TeamSize - 3; }
                else if (i == 3)
                {
                    PlayerPrefs.SetInt(CameraRig.ModePref, (CameraRig.SavedMode + 1) % CameraRig.ModeNames.Length);
                    PlayerPrefs.Save();
                }
                else
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                }
            }
            else
            {
                if (i == 4) { screen = Screen.Main; sel = 0; pendingSim = false; }
                else Begin(false, 3 + i);
            }
        }

        void Begin(bool practice, int size)
        {
            PlayerPrefs.SetInt(LacrosseMatch.PracticePref, practice ? 1 : 0);
            PlayerPrefs.SetInt(LacrosseMatch.SimPref, !practice && pendingSim ? 1 : 0);
            PlayerPrefs.SetInt(LacrosseMatch.SizePref, size);
            PlayerPrefs.SetInt(Bootstrap.MenuPref, 0);
            new GameObject("LacrosseMatch").AddComponent<LacrosseMatch>();
            Destroy(gameObject);
        }

        void Styles()
        {
            if (title != null) return;
            title = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            title.normal.textColor = Color.white;
            item = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sub = new GUIStyle { alignment = TextAnchor.MiddleCenter };
            hint = new GUIStyle { alignment = TextAnchor.MiddleCenter };
        }

        void OnGUI()
        {
            Styles();
            float w = Screen_W, h = Screen_H;
            title.fontSize = Mathf.RoundToInt(h / 7f);
            item.fontSize = Mathf.RoundToInt(h / 17f);
            sub.fontSize = Mathf.RoundToInt(h / 38f);
            hint.fontSize = Mathf.RoundToInt(h / 45f);

            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h * 0.04f), white);
            GUI.color = Color.white;

            DrawText(new Rect(0f, h * 0.10f, w, h * 0.18f), "LACROSSE", title, new Color(1f, 1f, 1f));
            DrawText(new Rect(0f, h * 0.27f, w, h * 0.05f), screen == Screen.Main ? "easy to pick up, hard to master" : (pendingSim ? "choose the team size to simulate" : "choose your game"), sub, new Color(1f, 1f, 1f, 0.75f));

            string[] it = Items;
            float bw = Mathf.Min(w * 0.6f, h * 0.7f), bh = h * 0.075f, gap = h * 0.018f;
            float y0 = h * 0.34f;
            for (int i = 0; i < it.Length; i++)
            {
                var r = new Rect(w * 0.5f - bw * 0.5f, y0 + i * (bh + gap), bw, bh);
                if (Event.current.type == EventType.MouseMove && r.Contains(Event.current.mousePosition)) sel = i;
                bool on = i == sel;
                GUI.color = on ? new Color(1f, 0.85f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.12f);
                GUI.DrawTexture(r, white);
                GUI.color = Color.white;
                DrawText(r, it[i], item, on ? new Color(0.1f, 0.1f, 0.1f) : Color.white);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { sel = i; Activate(i); }
            }
            if (screen == Screen.Main && sel == 2)
                DrawText(new Rect(0f, y0 + it.Length * (bh + gap) + gap, w, h * 0.05f), "Watch two bot teams play 10 games and log stats. + / - changes speed.", sub, new Color(1f, 1f, 1f, 0.85f));
            if (screen == Screen.Main && sel == 3)
                DrawText(new Rect(0f, y0 + it.Length * (bh + gap) + gap, w, h * 0.05f),
                    CameraRig.SavedMode == CameraRig.ModeBehind ? "Low camera behind your player. Stick up = away from the camera." : "High view from behind your team. Stick up = toward their goal.",
                    sub, new Color(1f, 1f, 1f, 0.85f));
            if (screen == Screen.Mode && sel < 4)
                DrawText(new Rect(0f, y0 + it.Length * (bh + gap) + gap, w, h * 0.05f), ModeNotes[sel], sub, new Color(1f, 1f, 1f, 0.85f));

            bool pad = Gamepad.current != null;
            DrawText(new Rect(0f, h * 0.93f, w, h * 0.05f),
                pad ? "D-pad / Left stick: choose      Cross: select      Circle: back"
                    : "Arrow keys / W S: choose      Enter: select      Esc: back      or click",
                hint, new Color(1f, 1f, 1f, 0.7f));
        }

        static float Screen_W { get { return UnityEngine.Screen.width; } }
        static float Screen_H { get { return UnityEngine.Screen.height; } }

        static void DrawText(Rect r, string text, GUIStyle s, Color c)
        {
            s.normal.textColor = new Color(0f, 0f, 0f, 0.6f * c.a);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, s);
            s.normal.textColor = c;
            GUI.Label(r, text, s);
        }
    }
}
