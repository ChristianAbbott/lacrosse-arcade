using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// Main menu: PLAY (tabs: quick game, season, online), TEAM &amp; PLAYER (CustomizeMenu), PRACTICE &amp; TUTORIAL, SETTINGS &amp; CONTROLS, QUIT.
    /// Controller (D-pad / left stick, Cross, Circle; left/right changes a value, L1/R1 the tab), keyboard (arrows/WASD, Enter, Esc) or mouse.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public const string OpenSeasonPref = "LacrosseOpenSeason"; // come back to the season screen after a season game
        enum Page { Main, Play, Season, Online, Team, Practice, Settings } // Play, Season and Online are the tabs of PLAY, in this order
        static readonly string[] PlayTabs = { "QUICK GAME", "SEASON", "ONLINE" };
        Page page = Page.Main;
        int sel, settingsTab;
        bool watchBots, confirmNew;
        readonly MenuUi ui = new MenuUi();
        readonly CustomizeMenu customize = new CustomizeMenu(); // the TEAM & PLAYER screens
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
            customize.Close();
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
                        return new[] { watchBots ? "START WATCHING" : "START GAME", "TEAM SIZE:  < " + LacrosseMatch.TeamSize + " v " + LacrosseMatch.TeamSize + " >", MenuUi.PlayAsRow, MenuUi.FieldRow, "WATCH BOTS:  < " + (watchBots ? "ON" : "OFF") + " >" };
                    case Page.Season:
                        string fresh = confirmNew ? "PRESS AGAIN TO ERASE AND START OVER" : "NEW SEASON";
                        if (!global::Crosse.Season.Started || global::Crosse.Season.Over) return new[] { fresh };
                        string next = global::Crosse.Season.TitleGame ? "PLAY THE TITLE GAME" : "PLAY GAME " + (global::Crosse.Season.Played + 1);
                        return new[] { next + "  vs  " + TeamSetup.TeamNames[global::Crosse.Season.OpponentName], MenuUi.PlayAsRow, fresh };
                    case Page.Practice:
                        return new[] { "FREE SHOOT", "SKILLS COURSE", "TUTORIAL" };
                    case Page.Settings:
                        return MenuUi.SettingsRows(settingsTab);
                    default:
                        return new[] { "PLAY", "TEAM & PLAYER", "PRACTICE & TUTORIAL", "SETTINGS & CONTROLS", "QUIT" };
                }
            }
        }

        string Heading { get { return page == Page.Practice ? "PRACTICE" : page == Page.Settings ? "SETTINGS" : "PLAY"; } }

        string Subtitle { get { return page == Page.Season ? global::Crosse.Season.Status : page == Page.Settings ? "changes are saved" : ""; } }

        bool PlayPage { get { return page == Page.Play || page == Page.Season || (page == Page.Online && online.Front); } }

        void Update()
        {
            if (page == Page.Online)
            {
                if (online.Closed || !online.Tick(ui)) Go(Page.Main);
                else if (ui.tab != 0 && PlayPage) TurnTab(ui.tab);
                ui.tab = 0;
                return;
            }
            if (page == Page.Team)
            {
                if (customize.Closed || !customize.Tick(ui)) { customize.Leave(); Go(Page.Main); }
                return;
            }
            ui.Read();
            var g = Gamepad.current;
            if (g != null && g.startButton.wasPressedThisFrame) ui.confirm = true;
            if (ui.tab != 0) { TurnTab(ui.tab); return; }
            int n = Rows.Length;
            if (ui.move != 0 && n > 0) { sel = (sel + ui.move + n) % n; confirmNew = false; }
            if (ui.side != 0) Change(sel, ui.side);
            if (ui.confirm) Activate(sel);
            else if (ui.back && page != Page.Main) Go(Page.Main);
        }

        void TurnTab(int d)
        {
            if (PlayPage) Go(Page.Play + MenuUi.Turn(page - Page.Play, d, PlayTabs.Length));
            else if (page == Page.Settings) { settingsTab = MenuUi.Turn(settingsTab, d, MenuUi.SettingTabNames.Length); sel = 0; }
        }

        bool IsPlayAs(int i) { return page == Page.Play ? i == 2 : page == Page.Season && i == 1 && Rows.Length == 3; }

        // left / right on a value row
        void Change(int i, int d)
        {
            if (page == Page.Settings) MenuUi.ChangeSetting(settingsTab, i, d);
            else if (page == Page.Play && i == 1) { PlayerPrefs.SetInt(LacrosseMatch.SizePref, 3 + MenuUi.Turn(LacrosseMatch.TeamSize - 3, d, 4)); PlayerPrefs.Save(); }
            else if (page == Page.Play && i == 3) GameSettings.NightGame = !GameSettings.NightGame;
            else if (page == Page.Play && i == 4) watchBots = !watchBots;
            else if (IsPlayAs(i)) GameSettings.Solo = !GameSettings.Solo;
        }

        void Go(Page p)
        {
            sel = p != Page.Main ? 0 : page == Page.Team ? 1 : page == Page.Practice ? 2 : page == Page.Settings ? 3 : 0; // back on the row it came from
            page = p;
            confirmNew = false;
            if (p != Page.Play) watchBots = false;
        }

        void Activate(int i)
        {
            int count = Rows.Length;
            if (i >= count) return;
            switch (page)
            {
                case Page.Main:
                    if (i == 0) Go(Page.Play);
                    else if (i == 1) Go(Page.Team);
                    else if (i == 2) Go(Page.Practice);
                    else if (i == 3) Go(Page.Settings);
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
                    if (i == 0) Begin(false, Drill.Free, LacrosseMatch.TeamSize);
                    else Change(i, 1);
                    break;
                case Page.Season:
                    if (IsPlayAs(i)) { Change(i, 1); break; }
                    bool newRow = i == count - 1;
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
                    Begin(true, i == 0 ? Drill.Free : i == 1 ? Drill.Course : Drill.Tutorial, LacrosseMatch.TeamSize);
                    break;
                default:
                    Change(i, 1);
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
                    return new[] { "A quick game, a season, or online with friends.", "Name your team, color every piece, and save three players.", "Free shooting, a timed skills course, and the controls one at a time.",
                                   "Difficulty, half length, camera, sound, and every button.", "" }[Mathf.Clamp(sel, 0, 4)];
                if (IsPlayAs(sel)) return MenuUi.PlayAsNote;
                if (page == Page.Play)
                    return sel == 4 ? "Bots play each other for 10 games and log stats. + / - changes speed." : sel == 3 ? "Night game: the same field under the lights. You can also change it in the pause menu." : "";
                if (page == Page.Practice)
                    return sel == 0 ? "You and a goalie. No clock." : sel == 1 ? "Run the gates, then score from three rings. Beat your best time." : "Learn the controls one at a time.";
                if (page == Page.Settings) return MenuUi.SettingNote(settingsTab, sel, false);
                if (page == Page.Season) return "Five games, then the title game.";
                return "";
            }
        }

        void OnGUI()
        {
            if (!enabled) return;
            if (page == Page.Team) { customize.Draw(ui); return; }
            float h = Screen.height;
            ui.centre = 0.5f;
            if (page == Page.Main)
            {
                ui.Title(h * 0.11f, h * 0.17f, "LACROSSE");
                ui.Line(h * 0.29f, "easy to pick up, hard to master");
            }
            else if (page != Page.Online) ui.Head(Heading, Subtitle);

            int tab = PlayPage ? ui.Tabs(PlayTabs, page - Page.Play) : page == Page.Settings ? ui.Tabs(MenuUi.SettingTabNames, settingsTab) : -1;
            if (page == Page.Online) online.Draw(ui);
            else
            {
                var rows = Rows;
                float y0 = page == Page.Main ? h * 0.38f : page == Page.Practice ? h * 0.225f : MenuUi.Top;
                if (page == Page.Settings && settingsTab == MenuUi.ControlsTab) ui.DrawControls();
                int clicked = ui.List(rows, ref sel, y0, h * 0.5f);
                ui.Note(rows.Length, Note, y0);
                ui.Buttons(PlayPage || page == Page.Settings, page != Page.Main);
                if (page != Page.Main && ui.BackButton()) { Go(Page.Main); return; }
                if (clicked >= 0) { sel = clicked; Activate(clicked); return; }
            }
            if (tab < 0) return;
            if (page == Page.Settings) { settingsTab = tab; sel = 0; }
            else Go(Page.Play + tab);
        }
    }
}
