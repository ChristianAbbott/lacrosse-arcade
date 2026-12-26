using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// Main menu: PLAY NOW, PLAY ONLINE, SEASON, TEAM &amp; PLAYER, PRACTICE, TUTORIAL, CONTROLS, SETTINGS, QUIT.
    /// Controller (D-pad / left stick, Cross, Circle; left/right changes a value), keyboard (arrows/WASD, Enter, Esc) or mouse.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public const string OpenSeasonPref = "LacrosseOpenSeason"; // come back to the season screen after a season game
        enum Page { Main, Online, Play, Season, Team, Practice, Controls, Settings, Gear }
        Page page = Page.Main;
        int sel;
        bool watchBots, confirmNew;
        readonly MenuUi ui = new MenuUi();
        PlayerPreview preview; // the turning player on the TEAM & PLAYER screens
        bool ShowsPlayer { get { return page == Page.Team || page == Page.Gear; } }
        const int GearRow = 7;
        readonly OnlineMenu online = new OnlineMenu();

        void Awake()
        {
            var cam = new GameObject("MenuCamera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.16f, 0.12f);
            cam.tag = "MainCamera";
            cam.gameObject.AddComponent<AudioListener>();
            Season.InGame = false;
            Time.timeScale = 1f;
            GameSettings.ApplyVolume();
            if (NetGame.CameBack) { NetGame.CameBack = false; page = Page.Online; }
            if (NetGame.Now != null && NetGame.Now.GoStraightOn) { enabled = false; Destroy(gameObject); LoadingScreen.StartMatch(); return; }
            Sfx.Init();
            Sfx.Loop(gameObject, Sfx.Music);
            if (PlayerPrefs.GetInt(OpenSeasonPref, 0) == 1) { PlayerPrefs.SetInt(OpenSeasonPref, 0); page = Page.Season; }
        }

        void OnDestroy()
        {
            online.Finish();
            if (preview != null) Destroy(preview.gameObject);
            var c = GameObject.Find("MenuCamera");
            if (c != null) Destroy(c);
        }

        string[] Rows
        {
            get
            {
                switch (page)
                {
                    case Page.Play:
                        return new[] { "3 v 3", "4 v 4", "5 v 5", "6 v 6", MenuUi.PlayAsRow, "WATCH BOTS: " + (watchBots ? "ON" : "OFF"), "BACK" };
                    case Page.Season:
                        string fresh = confirmNew ? "PRESS AGAIN TO ERASE AND START OVER" : "NEW SEASON";
                        if (!global::Crosse.Season.Started || global::Crosse.Season.Over) return new[] { fresh, "BACK" };
                        string next = global::Crosse.Season.TitleGame ? "PLAY THE TITLE GAME" : "PLAY GAME " + (global::Crosse.Season.Played + 1);
                        return new[] { next + "  vs  " + TeamSetup.TeamNames[global::Crosse.Season.OpponentName], MenuUi.PlayAsRow, fresh, "BACK" };
                    case Page.Team:
                        return new[] {
                            "TEAM NAME:  < " + TeamSetup.HomeName + " >",
                            "TEAM COLOR:  < " + TeamSetup.ColorNames[TeamSetup.TeamColor] + " >",
                            "RIVAL COLOR:  < " + TeamSetup.ColorNames[TeamSetup.RivalColor] + " >",
                            "PLAYER NAME:  < " + TeamSetup.PlayerNames[TeamSetup.PlayerName] + " >",
                            "NUMBER:  < " + TeamSetup.Number + " >",
                            "STICK HAND:  < " + (TeamSetup.LeftHanded ? "LEFT" : "RIGHT") + " >",
                            "BUILD:  < " + TeamSetup.BuildNames[TeamSetup.Build] + " >",
                            "GEAR COLORS",
                            "BACK" };
                    case Page.Gear:
                        var rows = new string[TeamSetup.GearNames.Length + 3];
                        rows[0] = "JERSEY:  < " + TeamSetup.ColorNames[TeamSetup.TeamColor] + " >";
                        for (int g = 0; g < TeamSetup.GearNames.Length; g++)
                            rows[g + 1] = TeamSetup.GearNames[g] + ":  < " + TeamSetup.GearColorNames[TeamSetup.GearChoice((TeamSetup.Gear)g)] + " >";
                        rows[rows.Length - 2] = "ALL STANDARD";
                        rows[rows.Length - 1] = "BACK";
                        return rows;
                    case Page.Practice:
                        return new[] { "FREE SHOOT", "SKILLS COURSE", "BACK" };
                    case Page.Controls:
                        return new[] { "BACK" };
                    case Page.Settings:
                        return MenuUi.SettingsRows();
                    default:
                        return new[] { "PLAY NOW", "PLAY ONLINE", "SEASON", "TEAM & PLAYER", "PRACTICE", "TUTORIAL", "CONTROLS", "SETTINGS", "QUIT" };
                }
            }
        }

        string Subtitle
        {
            get
            {
                switch (page)
                {
                    case Page.Play: return watchBots ? "choose the team size to watch" : "choose your game";
                    case Page.Season: return global::Crosse.Season.Status;
                    case Page.Team: return TeamSetup.HomeName + "   " + TeamSetup.PlayerTag;
                    case Page.Gear: return "your team's gear";
                    case Page.Practice: return "sharpen up";
                    case Page.Controls: return "controls";
                    case Page.Settings: return "settings are saved";
                    default: return "easy to pick up, hard to master";
                }
            }
        }

        void Update()
        {
            if (page == Page.Online)
            {
                if (online.Closed || !online.Tick(ui)) { Go(Page.Main); sel = 1; }
                return;
            }
            ui.Read();
            var g = Gamepad.current;
            if (g != null && g.startButton.wasPressedThisFrame) ui.confirm = true;
            int n = Rows.Length;
            if (ui.move != 0) { sel = (sel + ui.move + n) % n; confirmNew = false; }
            if (ui.side != 0) Change(sel, ui.side);
            if (ui.confirm) Activate(sel);
            else if (ui.back && page != Page.Main) Go(page == Page.Gear ? Page.Team : Page.Main);
            UpdatePreview();
        }

        void UpdatePreview()
        {
            if (!enabled) return;
            if (ShowsPlayer && preview == null) preview = PlayerPreview.Create();
            if (preview != null) preview.Show(ShowsPlayer);
        }

        bool IsPlayAs(int i) { return page == Page.Play ? i == 4 : page == Page.Season && i == 1 && Rows.Length == 4; }

        // left / right on a value row
        void Change(int i, int d)
        {
            if (page == Page.Team)
            {
                if (i == 0) TeamSetup.TeamName += d;
                else if (i == 1) TeamSetup.TeamColor += d;
                else if (i == 2) TeamSetup.RivalColor += d;
                else if (i == 3) TeamSetup.PlayerName += d;
                else if (i == 4) TeamSetup.Number += d;
                else if (i == 5) TeamSetup.LeftHanded = !TeamSetup.LeftHanded;
                else if (i == 6) TeamSetup.Build += d;
            }
            else if (page == Page.Gear)
            {
                if (i == 0) TeamSetup.TeamColor += d;
                else if (i <= TeamSetup.GearNames.Length)
                {
                    var g = (TeamSetup.Gear)(i - 1);
                    TeamSetup.SetGearChoice(g, TeamSetup.GearChoice(g) + d);
                }
            }
            else if (page == Page.Settings) MenuUi.ChangeSetting(i, d);
            else if (page == Page.Play && i == 5) watchBots = !watchBots;
            else if (IsPlayAs(i)) GameSettings.Solo = !GameSettings.Solo;
        }

        void Go(Page p)
        {
            bool fromGear = page == Page.Gear;
            page = p;
            sel = p == Page.Play ? LacrosseMatch.TeamSize - 3 : p == Page.Team && fromGear ? GearRow : 0;
            confirmNew = false;
            if (p == Page.Main) watchBots = false;
        }

        void Activate(int i)
        {
            int count = Rows.Length;
            if (i >= count) return;
            bool last = i == count - 1;
            switch (page)
            {
                case Page.Main:
                    if (i == 0) Go(Page.Play);
                    else if (i == 1) Go(Page.Online);
                    else if (i == 2) Go(Page.Season);
                    else if (i == 3) Go(Page.Team);
                    else if (i == 4) Go(Page.Practice);
                    else if (i == 5) Begin(true, Drill.Tutorial, LacrosseMatch.TeamSize);
                    else if (i == 6) Go(Page.Controls);
                    else if (i == 7) Go(Page.Settings);
                    else
                    {
#if UNITY_EDITOR
                        UnityEditor.EditorApplication.isPlaying = false;
#else
                        Application.Quit();
#endif
                    }
                    break;
                case Page.Play:
                    if (last) Go(Page.Main);
                    else if (i >= 4) Change(i, 1);
                    else Begin(false, Drill.Free, 3 + i);
                    break;
                case Page.Season:
                    if (last) { Go(Page.Main); break; }
                    if (IsPlayAs(i)) { Change(i, 1); break; }
                    bool newRow = i == count - 2;
                    if (!newRow) { global::Crosse.Season.StartGame(); watchBots = false; Begin(false, Drill.Free, global::Crosse.Season.Size); }
                    else if (confirmNew || !global::Crosse.Season.Started || global::Crosse.Season.Over)
                    {
                        global::Crosse.Season.New(LacrosseMatch.TeamSize);
                        confirmNew = false;
                        sel = 0;
                    }
                    else confirmNew = true;
                    break;
                case Page.Practice:
                    if (last) Go(Page.Main);
                    else Begin(true, i == 0 ? Drill.Free : Drill.Course, LacrosseMatch.TeamSize);
                    break;
                case Page.Team:
                    if (last) Go(Page.Main); else if (i == GearRow) Go(Page.Gear); else Change(i, 1);
                    break;
                case Page.Gear:
                    if (last) Go(Page.Team); else if (i == count - 2) TeamSetup.ResetGear(); else Change(i, 1);
                    break;
                default:
                    if (last) Go(Page.Main); else Change(i, 1);
                    break;
            }
        }

        void Begin(bool practice, int drill, int size)
        {
            PlayerPrefs.SetInt(LacrosseMatch.PracticePref, practice ? 1 : 0);
            PlayerPrefs.SetInt(Drill.Pref, drill);
            PlayerPrefs.SetInt(LacrosseMatch.SimPref, !practice && watchBots ? 1 : 0);
            PlayerPrefs.SetInt(LacrosseMatch.SizePref, size);
            LoadingScreen.StartMatch();
            enabled = false;
            Destroy(gameObject);
        }

        string Note
        {
            get
            {
                if (page == Page.Main)
                    return new[] { "Jump into a match.", "Host a game for your friends, or join one.", "Five games, then the title game.", "Name your team, pick colors, set up your player.", "Free shooting or a timed skills course.",
                                   "Learn the controls one at a time.", "See every button.", "Difficulty, game length, camera and sound.", "" }[Mathf.Clamp(sel, 0, 8)];
                if (IsPlayAs(sel)) return MenuUi.PlayAsNote;
                if (page == Page.Play)
                    return sel == 5 ? "Bots play each other for 10 games and log stats. + / - changes speed." : "";
                if (page == Page.Team)
                    return sel == 6 ? TeamSetup.BuildNotes[TeamSetup.Build] : "";
                if (page == Page.Gear)
                    return "Right stick (or Q / E, or drag) turns the player.";
                if (page == Page.Practice)
                    return sel == 0 ? "You and a goalie. No clock." : sel == 1 ? "Run the gates, then score from three rings. Beat your best time." : "";
                return "";
            }
        }

        void OnGUI()
        {
            if (!enabled) return;
            if (page == Page.Online) { online.Draw(ui); return; }
            float w = Screen.width, h = Screen.height;
            ui.centre = ShowsPlayer && preview != null ? 0.28f : 0.5f;
            ui.Title(h * 0.06f, h * 0.17f, "LACROSSE");
            ui.Line(h * 0.245f, Subtitle);

            float y0 = h * 0.31f, area = h * 0.55f;
            if (page == Page.Controls)
            {
                var lines = MenuUi.ControlLines;
                for (int i = 0; i < lines.Length; i++) ui.Line(h * 0.32f + i * h * 0.045f, lines[i]);
                y0 = h * 0.8f;
                area = h * 0.1f;
            }
            int clicked = ui.List(Rows, ref sel, y0, area);

            // team colour swatches beside the colour rows
            if (page == Page.Team)
            {
                float step = Mathf.Min(h * 0.085f, area / Rows.Length), box = step * 0.84f;
                float x = w * ui.centre - ui.Width * 0.5f - box * 1.4f;
                GUI.color = TeamSetup.Home;
                GUI.DrawTexture(new Rect(x, y0 + step, box, box), Texture2D.whiteTexture);
                GUI.color = TeamSetup.Away;
                GUI.DrawTexture(new Rect(x, y0 + step * 2f, box, box), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            ui.Line(h * 0.88f, Note);
            ui.Line(h * 0.94f, Gamepad.current != null ? "D-pad / Left stick: choose and change      Cross: select      Circle: back"
                                                       : "Arrows / WASD: choose and change      Enter: select      Esc: back      or click", 0.65f);

            if (clicked >= 0) { sel = clicked; Activate(clicked); }
        }
    }
}
