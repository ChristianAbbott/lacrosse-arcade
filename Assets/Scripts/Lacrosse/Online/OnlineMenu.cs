using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>The ONLINE tab of the main menu's PLAY page: your name, host or join, and the room where everybody picks a side.</summary>
    public sealed class OnlineMenu
    {
        enum Page { Start, Join }
        Page page;
        int sel;
        bool closed;                // back to the main menu
        enum Typing { None, Name, Address }
        Typing typing;
        string text = "", note = "";
        float eraseAt;
        Keyboard heard;

        NetGame Room { get { return NetGame.Now; } }
        bool InRoom { get { return Room != null && Room.Inside; } }
        bool Knocking { get { return Room != null && !Room.Inside; } }

        /// <summary>On the first screen, where the other tabs of PLAY are in reach.</summary>
        internal bool Front { get { return Room == null && page == Page.Start && typing == Typing.None; } }

        string Address { get { return PlayerPrefs.GetString(NetGame.AddressPref, ""); } set { PlayerPrefs.SetString(NetGame.AddressPref, value); PlayerPrefs.Save(); } }

        string[] Rows
        {
            get
            {
                if (Knocking) return new[] { "CANCEL" };
                if (InRoom)
                {
                    string side = "MY TEAM:  < " + (Room.Me != null ? TeamSetup.Name(Room.Me.team) : "") + " >";
                    return Room.Hosting ? new[] { "START GAME", side, "PLAYERS PER SIDE:  < " + NetGame.Size + " >", "COPY HOME NETWORK ADDRESS", "CLOSE ROOM" }
                                        : new[] { side, "LEAVE ROOM" };
                }
                if (page == Page.Join)
                    return new[] { "ADDRESS:  " + (typing == Typing.Address ? text + "_" : Address.Length > 0 ? Address : "(type it here)"), "PASTE ADDRESS", "JOIN" };
                return new[] { "MY NAME:  " + (typing == Typing.Name ? text + "_" : NetGame.SavedName), "HOST A GAME", "JOIN A FRIEND" };
            }
        }

        /// <summary>Once a frame. False = back to the main menu.</summary>
        internal bool Tick(MenuUi ui)
        {
            closed = false;
            if (typing != Typing.None) { Type(); return true; }
            ui.Read();
            int n = Rows.Length;
            sel = Mathf.Clamp(sel, 0, n - 1);
            if (ui.move != 0) sel = (sel + ui.move + n) % n;
            if (ui.side != 0) Change(sel, ui.side);
            if (ui.confirm) Activate(sel);
            else if (ui.back) { if (!InRoom) Back(); } // Circle never closes a room by accident
            return !closed;
        }

        void Change(int i, int d)
        {
            if (!InRoom) return;
            string row = Rows[i];
            if (row.StartsWith("MY TEAM")) { note = Room.SwitchSide() ? "" : "That side is full."; }
            else if (row.StartsWith("PLAYERS")) note = Room.Resize(NetGame.Size + d) ? "" : "Too many people on one side for that.";
        }

        void Back()
        {
            note = "";
            if (Knocking) { NetGame.Leave(); sel = 0; }
            else if (page == Page.Join) { page = Page.Start; sel = 2; }
            else closed = true;
        }

        void Activate(int i)
        {
            string row = Rows[i];
            note = "";
            if (!InRoom && !Knocking) NetGame.Notice = "";
            if (row == "CANCEL" || row == "CLOSE ROOM" || row == "LEAVE ROOM") { NetGame.Leave(); sel = 0; }
            else if (row == "START GAME") Room.StartGame();
            else if (row.StartsWith("COPY")) { GUIUtility.systemCopyBuffer = NetGame.HomeAddress; note = "Copied " + NetGame.HomeAddress + ". It works for people on your own network."; }
            else if (InRoom) Change(i, 1);
            else if (row.StartsWith("MY NAME")) Begin(Typing.Name, NetGame.SavedName == "PLAYER" ? "" : NetGame.SavedName);
            else if (row == "HOST A GAME") { NetGame.Host(); sel = 0; }
            else if (row == "JOIN A FRIEND") { page = Page.Join; sel = Address.Length > 0 ? 2 : 0; }
            else if (row.StartsWith("ADDRESS")) Begin(Typing.Address, Address);
            else if (row == "PASTE ADDRESS")
            {
                string s = (GUIUtility.systemCopyBuffer ?? "").Trim();
                if (NetGame.Split(s, out _, out _) && s.Length < 100) { Address = s; sel = 2; } else note = "What you copied is not an address.";
            }
            else if (row == "JOIN") { NetGame.Join(Address); sel = 0; }
        }

        // ---------------------------------------------------------------- typing

        void Begin(Typing what, string from)
        {
            typing = what;
            text = from;
            heard = Keyboard.current;
            if (heard != null) heard.onTextInput += Letter;
        }

        void Letter(char c)
        {
            if (char.IsControl(c) || text.Length >= (typing == Typing.Name ? NetGame.NameLength : 99)) return;
            text += typing == Typing.Name ? char.ToUpperInvariant(c) : c;
        }

        void Type()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            bool done = g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame);
            if (k != null)
            {
                if (k.backspaceKey.wasPressedThisFrame) { Erase(); eraseAt = Time.unscaledTime + 0.4f; }
                else if (k.backspaceKey.isPressed && Time.unscaledTime > eraseAt) { Erase(); eraseAt = Time.unscaledTime + 0.04f; }
                if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) foreach (char c in (GUIUtility.systemCopyBuffer ?? "").Trim()) Letter(c);
                done |= k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame;
            }
            if (done) Finish();
        }

        void Erase() { if (text.Length > 0) text = text.Substring(0, text.Length - 1); }

        internal void Finish()
        {
            if (heard != null) heard.onTextInput -= Letter;
            heard = null;
            if (typing == Typing.Name) NetGame.SavedName = text;
            else if (typing == Typing.Address) { Address = text.Trim(); sel = 2; }
            typing = Typing.None;
        }

        // ---------------------------------------------------------------- drawing

        internal void Draw(MenuUi ui)
        {
            float h = Screen.height;
            ui.centre = 0.5f;
            ui.Head(InRoom ? "ONLINE ROOM" : page == Page.Join && !Knocking ? "JOIN A FRIEND" : "PLAY", InRoom ? (Room.Hosting ? "your room is open" : "you are in the room") : Knocking ? "connecting..." : "");

            float y0 = MenuUi.Top, area = h * 0.4f;
            if (InRoom)
            {
                y0 = h * 0.50f;
                area = h * 0.29f;
                ui.Line(h * 0.23f, TeamSetup.HomeName + ":   " + Side(0), 1f);
                ui.Line(h * 0.275f, TeamSetup.AwayName + ":   " + Side(1), 1f);
                ui.Line(h * 0.32f, "Bots fill the empty places.", 0.65f);
                if (Room.Hosting)
                {
                    ui.Line(h * 0.38f, "Friends on your own network join with  " + NetGame.HomeAddress);
                    ui.Line(h * 0.42f, "Friends elsewhere join with your playit.gg address");
                }
                else ui.Line(h * 0.40f, "Waiting for the host to start the game.");
            }
            int before = sel;
            int clicked = ui.List(Rows, ref sel, y0, area);
            if (typing != Typing.None) sel = before;

            string say = typing != Typing.None ? "Type, then press Enter.  Ctrl+V pastes." : note.Length > 0 ? note : NetGame.Notice;
            ui.Note(Rows.Length, say, y0);
            ui.Buttons(Front, !InRoom);
            if (!InRoom && ui.BackButton()) { if (typing != Typing.None) Finish(); Back(); return; }
            if (clicked < 0) return;
            if (typing != Typing.None) Finish();
            sel = clicked;
            Activate(clicked);
        }

        string Side(int team)
        {
            string s = "";
            foreach (var p in Room.people) if (p.team == team) s += (s.Length > 0 ? ",  " : "") + p.name + (p.id == Room.MyId ? " (you)" : "");
            return s.Length > 0 ? s : "-";
        }

        /// <summary>Clicking BACK with the mouse happens while drawing: the main menu asks here afterwards.</summary>
        internal bool Closed { get { bool c = closed; closed = false; return c; } }
    }
}
