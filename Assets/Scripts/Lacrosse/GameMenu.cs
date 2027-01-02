using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Crosse
{
    /// <summary>
    /// The in-game menus: pause (resume, restart, settings and controls, quit) and the end-of-game results.
    /// The match calls Tick() first thing every frame and Draw() at the end of its HUD.
    /// </summary>
    public class GameMenu
    {
        enum Page { Closed, Pause, Settings, Results }
        Page page = Page.Closed;
        readonly LacrosseMatch match;
        readonly MenuUi ui = new MenuUi();
        int sel, settingsTab;
        int closedFrame = -1;
        float speedBefore = 1f;
        float overAt = -1f;

        public GameMenu(LacrosseMatch m) { match = m; }

        /// <summary>True while a menu is up, and on the frame it closes (so the button that closed it does nothing in play).</summary>
        public bool Blocking { get { return page != Page.Closed || Time.frameCount <= closedFrame; } }

        bool SeasonGame { get { return Season.InGame; } }

        string[] Rows
        {
            get
            {
                if (page == Page.Settings) return MenuUi.SettingsRows(settingsTab);
                if (LacrosseMatch.Online)
                {
                    bool host = NetGame.Now != null && NetGame.Now.Hosting;
                    if (page == Page.Results) return host ? new[] { "REMATCH", "BACK TO THE ROOM" } : new[] { "WAIT FOR THE HOST", "LEAVE" };
                    return host ? new[] { "RESUME", "SWITCH TEAM", "SETTINGS & CONTROLS", "BACK TO THE ROOM (ENDS THE GAME)", "CLOSE THE ROOM" }
                                : new[] { "RESUME", "SWITCH TEAM", "SETTINGS & CONTROLS", "LEAVE" };
                }
                if (page == Page.Results) return SeasonGame ? new[] { "CONTINUE" } : new[] { "REMATCH", "MAIN MENU" };
                return SeasonGame ? new[] { "RESUME", "SETTINGS & CONTROLS", "QUIT (GAME WON'T COUNT)" }
                                  : new[] { "RESUME", "RESTART", "SETTINGS & CONTROLS", "QUIT TO MENU" };
            }
        }

        bool PauseRequested()
        {
            if (Controls.PracticeTogglePressed()) return true; // Share, Esc, P
            var g = Gamepad.current;
            // Options pauses a match. In practice it resets the ball, and after a finished sim it starts another run.
            return g != null && g.startButton.wasPressedThisFrame && !LacrosseMatch.Practice && !match.SimFinished;
        }

        /// <summary>Returns true when the match should not update this frame.</summary>
        public bool Tick()
        {
            if (page == Page.Closed)
            {
                if (match.phase == LacrosseMatch.Phase.GameOver && !LacrosseMatch.Sim)
                {
                    if (overAt < 0f) overAt = Time.unscaledTime;
                    else if (Time.unscaledTime - overAt > 1.5f) Open(Page.Results);
                }
                else
                {
                    overAt = -1f;
                    Received = null;
                    if (PauseRequested()) { Open(Page.Pause); return true; }
                }
                return Blocking;
            }

            // online: somebody else may have started the next game
            if (page == Page.Results && match.phase != LacrosseMatch.Phase.GameOver) { Close(); overAt = -1f; return true; }

            ui.Read();
            var pad = Gamepad.current;
            var key = Keyboard.current;
            bool resume = page == Page.Pause && ((pad != null && (pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame))
                                                 || (key != null && key.pKey.wasPressedThisFrame));
            int n = Rows.Length;
            if (page == Page.Settings && ui.tab != 0) { settingsTab = MenuUi.Turn(settingsTab, ui.tab, MenuUi.SettingTabNames.Length); sel = 0; return true; }
            if (ui.move != 0 && n > 0) sel = (sel + ui.move + n) % n;
            if (page == Page.Settings && ui.side != 0) ChangeSetting(sel, ui.side);
            if (ui.confirm) Activate(sel);
            else if (ui.back && page == Page.Settings) LeaveSettings();
            else if ((ui.back && page == Page.Pause) || resume) Close();
            return true;
        }

        void Open(Page p)
        {
            speedBefore = Time.timeScale;
            if (!LacrosseMatch.Online) Time.timeScale = 0f;
            Go(p);
        }

        void Go(Page p) { page = p; sel = 0; }

        void LeaveSettings() { Go(Page.Pause); sel = System.Array.IndexOf(Rows, "SETTINGS & CONTROLS"); }

        void Close()
        {
            page = Page.Closed;
            closedFrame = Time.frameCount;
            Time.timeScale = speedBefore;
        }

        void ChangeSetting(int i, int d)
        {
            MenuUi.ChangeSetting(settingsTab, i, d);
            match.ApplySettings();
            if (LacrosseMatch.Online && NetGame.Now != null) NetGame.Now.TellSettings();
        }

        void Activate(int i)
        {
            if (page == Page.Settings) { ChangeSetting(i, 1); return; }
            string row = Rows[i];
            if (row == "RESUME") Close();
            else if (row == "RESTART" || row == "REMATCH") { Close(); overAt = -1f; LoadingScreen.Restart(match); }
            else if (row == "SETTINGS & CONTROLS") Go(Page.Settings);
            else if (row == "WAIT FOR THE HOST") { }
            else if (row == "SWITCH TEAM") { if (NetGame.Now != null && !NetGame.Now.SwitchSide()) match.ShowFlash("THAT SIDE IS FULL", 1.2f); Close(); }
            else if (row.StartsWith("BACK TO THE ROOM")) { if (NetGame.Now != null) NetGame.Now.EndGame(); }
            else if (LacrosseMatch.Online) NetGame.Leave();
            else
            {
                PlayerPrefs.SetInt(Bootstrap.MenuPref, 1);
                if (SeasonGame) PlayerPrefs.SetInt(MainMenu.OpenSeasonPref, 1);
                Season.InGame = false;
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        public void Draw()
        {
            if (page == Page.Closed) return;
            float w = Screen.width, h = Screen.height;
            GUI.color = new Color(0f, 0f, 0f, 0.82f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float y0 = h * 0.225f, area = h * 0.5f;
            int tab = -1;
            if (page == Page.Results)
            {
                ui.Title(h * 0.04f, h * 0.11f, TeamSetup.Name(match.score[0] > match.score[1] ? 0 : 1) + " WINS");
                DrawStats(h * 0.18f);
                y0 = h * 0.72f;
                area = h * 0.2f;
            }
            else if (page == Page.Settings)
            {
                ui.Head("SETTINGS", "changes are saved");
                tab = ui.Tabs(MenuUi.SettingTabNames, settingsTab);
                y0 = MenuUi.Top;
                if (settingsTab == MenuUi.ControlsTab) ui.DrawControls();
            }
            else ui.Head("PAUSED");

            var rows = Rows;
            int clicked = ui.List(rows, ref sel, y0, area);
            if (page == Page.Settings) ui.Note(rows.Length, MenuUi.SettingNote(settingsTab, sel, true), y0);
            ui.Buttons(page == Page.Settings, page != Page.Results);
            if (page == Page.Settings && ui.BackButton()) LeaveSettings();
            else if (tab >= 0) { settingsTab = tab; sel = 0; }
            else if (clicked >= 0) { sel = clicked; Activate(clicked); }
        }

        void DrawStats(float y)
        {
            float h = Screen.height, step = h * 0.045f;
            ui.Line(y, TeamSetup.HomeName + "      vs      " + TeamSetup.AwayName, 1f);
            string[] rows = LacrosseMatch.Puppet ? Received ?? new string[0] : ResultLines();
            for (int i = 0; i < rows.Length; i++) ui.Line(y + (i + 1) * step + (i == rows.Length - 1 ? 0.6f * step : 0f), rows[i], i == rows.Length - 1 ? 1f : 0.85f);
            if (SeasonGame) ui.Line(y + (rows.Length + 1.6f) * step, "Season: " + Season.Status);
        }

        /// <summary>A guest has these from the host: only his computer counts the shots.</summary>
        internal string[] Received;

        internal string[] ResultLines()
        {
            var a = SimStats.t[0];
            var b = SimStats.t[1];
            return new[] {
                Stat(match.score[0], "score", match.score[1]),
                Stat(a.shots, "shots", b.shots),
                Stat(a.saves, "saves", b.saves),
                Stat(a.turnovers, "turnovers", b.turnovers),
                Stat(match.GroundBalls(0), "ground balls", match.GroundBalls(1)),
                Stat(a.passes, "passes", b.passes),
                Stat(a.shotClockViolations, "shot clock violations", b.shotClockViolations),
                "PLAYER OF THE GAME:  " + match.PlayerOfTheGame() };
        }

        static string Stat(int a, string name, int b) { return a.ToString().PadLeft(4) + "      " + name + "      " + b.ToString().PadRight(4); }
    }
}
