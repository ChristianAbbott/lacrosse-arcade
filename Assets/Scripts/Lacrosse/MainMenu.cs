using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// Main menu: PLAY NOW, TEAM &amp; PLAYER, PRACTICE (free shoot or skills course), TUTORIAL, SETTINGS, QUIT.
    /// Controller (D-pad / left stick, Cross, Circle; left/right changes a value), keyboard (arrows/WASD, Enter, Esc) or mouse.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        enum Screen { Main, Play, Team, Practice, Settings }
        Screen screen = Screen.Main;
        int sel;
        float nextNav, nextNavX;
        bool watchBots;
        GUIStyle title, item, sub, hint;
        Texture2D white;

        void Awake()
        {
            var cam = new GameObject("MenuCamera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.16f, 0.12f);
            cam.tag = "MainCamera";
            white = Texture2D.whiteTexture;
            GameSettings.ApplyVolume();
        }

        void OnDestroy()
        {
            var c = GameObject.Find("MenuCamera");
            if (c != null) Destroy(c);
        }

        static string OnOff(bool b) { return b ? "ON" : "OFF"; }

        string[] Items
        {
            get
            {
                switch (screen)
                {
                    case Screen.Play:
                        return new[] { "3 v 3", "4 v 4", "5 v 5", "6 v 6", "WATCH BOTS: " + OnOff(watchBots), "BACK" };
                    case Screen.Team:
                        return new[] {
                            "TEAM NAME:  < " + TeamSetup.HomeName + " >",
                            "TEAM COLOR:  < " + TeamSetup.ColorNames[TeamSetup.TeamColor] + " >",
                            "RIVAL COLOR:  < " + TeamSetup.ColorNames[TeamSetup.RivalColor] + " >",
                            "PLAYER NAME:  < " + TeamSetup.PlayerNames[TeamSetup.PlayerName] + " >",
                            "NUMBER:  < " + TeamSetup.Number + " >",
                            "STICK HAND:  < " + (TeamSetup.LeftHanded ? "LEFT" : "RIGHT") + " >",
                            "BACK" };
                    case Screen.Practice:
                        return new[] { "FREE SHOOT", "SKILLS COURSE", "BACK" };
                    case Screen.Settings:
                        return new[] {
                            "DIFFICULTY:  < " + GameSettings.DifficultyNames[GameSettings.Difficulty] + " >",
                            "GAME LENGTH:  < " + GameSettings.LengthNames[GameSettings.Length] + " >",
                            "CAMERA:  < " + CameraRig.ModeNames[CameraRig.SavedMode] + " >",
                            "CAMERA TURN:  < " + GameSettings.TurnNames[GameSettings.TurnSpeed] + " >",
                            "INVERT CAMERA:  < " + OnOff(GameSettings.InvertCamera) + " >",
                            "SCREEN SHAKE:  < " + OnOff(GameSettings.ScreenShake) + " >",
                            "VOLUME:  < " + GameSettings.VolumeNames[GameSettings.Volume] + " >",
                            "BACK" };
                    default:
                        return new[] { "PLAY NOW", "TEAM & PLAYER", "PRACTICE", "TUTORIAL", "SETTINGS", "QUIT" };
                }
            }
        }

        string Subtitle
        {
            get
            {
                switch (screen)
                {
                    case Screen.Play: return watchBots ? "choose the team size to watch" : "choose your game";
                    case Screen.Team: return TeamSetup.HomeName + "   " + TeamSetup.PlayerTag;
                    case Screen.Practice: return "sharpen up";
                    case Screen.Settings: return "settings are saved";
                    default: return "easy to pick up, hard to master";
                }
            }
        }

        void Update()
        {
            int move = 0, side = 0;
            bool confirm = false, back = false;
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
                if (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame) confirm = true;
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
            int n = Items.Length;
            if (move != 0) sel = (sel + move + n) % n;
            if (side != 0) Change(sel, side);
            if (confirm) Activate(sel);
            else if (back && screen != Screen.Main) Go(Screen.Main);
        }

        // left / right on a value row
        void Change(int i, int d)
        {
            if (screen == Screen.Team)
            {
                if (i == 0) TeamSetup.TeamName += d;
                else if (i == 1) TeamSetup.TeamColor += d;
                else if (i == 2) TeamSetup.RivalColor += d;
                else if (i == 3) TeamSetup.PlayerName += d;
                else if (i == 4) TeamSetup.Number += d;
                else if (i == 5) TeamSetup.LeftHanded = !TeamSetup.LeftHanded;
            }
            else if (screen == Screen.Settings)
            {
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
                else if (i == 5) GameSettings.ScreenShake = !GameSettings.ScreenShake;
                else if (i == 6) GameSettings.Volume += d;
            }
            else if (screen == Screen.Play && i == 4) watchBots = !watchBots;
        }

        void Go(Screen s)
        {
            screen = s;
            sel = s == Screen.Play ? LacrosseMatch.TeamSize - 3 : 0;
            if (s == Screen.Main) watchBots = false;
        }

        void Activate(int i)
        {
            bool last = i == Items.Length - 1;
            switch (screen)
            {
                case Screen.Main:
                    if (i == 0) Go(Screen.Play);
                    else if (i == 1) Go(Screen.Team);
                    else if (i == 2) Go(Screen.Practice);
                    else if (i == 3) Begin(true, Drill.Tutorial, LacrosseMatch.TeamSize);
                    else if (i == 4) Go(Screen.Settings);
                    else
                    {
#if UNITY_EDITOR
                        UnityEditor.EditorApplication.isPlaying = false;
#else
                        Application.Quit();
#endif
                    }
                    break;
                case Screen.Play:
                    if (last) Go(Screen.Main);
                    else if (i == 4) watchBots = !watchBots;
                    else Begin(false, Drill.Free, 3 + i);
                    break;
                case Screen.Practice:
                    if (last) Go(Screen.Main);
                    else Begin(true, i == 0 ? Drill.Free : Drill.Course, LacrosseMatch.TeamSize);
                    break;
                default:
                    if (last) Go(Screen.Main); else Change(i, 1);
                    break;
            }
        }

        void Begin(bool practice, int drill, int size)
        {
            PlayerPrefs.SetInt(LacrosseMatch.PracticePref, practice ? 1 : 0);
            PlayerPrefs.SetInt(Drill.Pref, drill);
            PlayerPrefs.SetInt(LacrosseMatch.SimPref, !practice && watchBots ? 1 : 0);
            PlayerPrefs.SetInt(LacrosseMatch.SizePref, size);
            PlayerPrefs.SetInt(Bootstrap.MenuPref, 0);
            new GameObject("LacrosseMatch").AddComponent<LacrosseMatch>();
            Destroy(gameObject);
        }

        string Note
        {
            get
            {
                if (screen == Screen.Main)
                    return new[] { "Jump into a match.", "Name your team, pick colors, set up your player.", "Free shooting or a timed skills course.",
                                   "Learn the controls one at a time. Play it whenever you like.", "Difficulty, game length, camera and sound.", "" }[Mathf.Min(sel, 5)];
                if (screen == Screen.Play)
                    return sel == 4 ? "Bots play each other for 10 games and log stats. + / - changes speed." : "";
                if (screen == Screen.Practice)
                    return sel == 0 ? "You and a goalie. No clock." : sel == 1 ? "Run the gates, then score from three spots. Beat your best time." : "";
                return "";
            }
        }

        void Styles()
        {
            if (title != null) return;
            title = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            item = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sub = new GUIStyle { alignment = TextAnchor.MiddleCenter };
            hint = new GUIStyle { alignment = TextAnchor.MiddleCenter };
        }

        void OnGUI()
        {
            Styles();
            float w = UnityEngine.Screen.width, h = UnityEngine.Screen.height;
            string[] it = Items;
            // rows shrink so the longest screen still fits
            float area = h * 0.54f;
            float step = Mathf.Min(h * 0.092f, area / it.Length);
            float bh = step * 0.82f;
            title.fontSize = Mathf.RoundToInt(h / 8f);
            item.fontSize = Mathf.RoundToInt(bh * 0.52f);
            sub.fontSize = Mathf.RoundToInt(h / 38f);
            hint.fontSize = Mathf.RoundToInt(h / 45f);

            DrawText(new Rect(0f, h * 0.07f, w, h * 0.17f), "LACROSSE", title, Color.white);
            DrawText(new Rect(0f, h * 0.24f, w, h * 0.05f), Subtitle, sub, new Color(1f, 1f, 1f, 0.75f));

            float bw = Mathf.Min(w * 0.7f, h * 0.85f);
            float y0 = h * 0.31f;
            for (int i = 0; i < it.Length; i++)
            {
                var r = new Rect(w * 0.5f - bw * 0.5f, y0 + i * step, bw, bh);
                if (Event.current.type == EventType.MouseMove && r.Contains(Event.current.mousePosition)) sel = i;
                bool on = i == sel;
                GUI.color = on ? new Color(1f, 0.85f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.12f);
                GUI.DrawTexture(r, white);
                GUI.color = Color.white;
                DrawText(r, it[i], item, on ? new Color(0.1f, 0.1f, 0.1f) : Color.white);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { sel = i; Activate(i); break; }
            }

            // team colour swatches
            if (screen == Screen.Team)
            {
                GUI.color = TeamSetup.Home;
                GUI.DrawTexture(new Rect(w * 0.5f - bw * 0.5f - bh * 1.4f, y0 + step, bh, bh), white);
                GUI.color = TeamSetup.Away;
                GUI.DrawTexture(new Rect(w * 0.5f - bw * 0.5f - bh * 1.4f, y0 + step * 2f, bh, bh), white);
                GUI.color = Color.white;
            }

            DrawText(new Rect(0f, h * 0.86f, w, h * 0.05f), Note, sub, new Color(1f, 1f, 1f, 0.85f));

            bool pad = Gamepad.current != null;
            DrawText(new Rect(0f, h * 0.93f, w, h * 0.05f),
                pad ? "D-pad / Left stick: choose and change      Cross: select      Circle: back"
                    : "Arrows / WASD: choose and change      Enter: select      Esc: back      or click",
                hint, new Color(1f, 1f, 1f, 0.7f));
        }

        static void DrawText(Rect r, string text, GUIStyle s, Color c)
        {
            s.normal.textColor = new Color(0f, 0f, 0f, 0.6f * c.a);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, s);
            s.normal.textColor = c;
            GUI.Label(r, text, s);
        }
    }
}
