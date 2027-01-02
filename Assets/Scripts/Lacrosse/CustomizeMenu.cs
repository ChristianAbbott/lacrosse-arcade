using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Paint = Crosse.TeamSetup.Paint;
using Gear = Crosse.TeamSetup.Gear;

namespace Crosse
{
    /// <summary>
    /// The main menu's TEAM &amp; PLAYER screens: profiles, names, number, skin, gear and stick colours, the colour mixer with its
    /// eyedropper, and typing. The turning player beside the rows shows every change at once, and every change is saved at once.
    /// </summary>
    public sealed class CustomizeMenu
    {
        enum Page { Player, Team, Gear, Profiles, Pieces, Mix, Type } // the first four are the tabs, in this order
        static readonly string[] TabNames = { "PLAYER", "TEAM", "GEAR", "PROFILES" };
        bool Tabbed { get { return page <= Page.Profiles; } }
        Page page;
        int sel, group, copyTo = 1;
        bool closed, sure;              // back to the main menu; the row under the cursor needs a second press
        string note = "";
        PlayerPreview preview;
        const float Area = 0.5f; // the most room the rows take, as a share of the screen height

        // ---------------------------------------------------------------- rows

        static readonly string[] PlayerNotes = { "Select to type any name. It goes on the back of the jersey.", "Hold to go faster, or select to type it.", "Select to mix any tone.", "", "" };
        static readonly string[] TeamNotes = { "Select to type any name. Left / right goes through a list.", "Select to mix any color.", "The other team, except in a season." };
        const int LastNameRow = 0, NumberRow = 1, SkinRow = 2, HandRow = 3, BuildRow = 4; // PLAYER
        const int TeamNameRow = 0, TeamColorRow = 1, RivalRow = 2;                         // TEAM

        /// <summary>A colour on the screen now: one of the team's own, or a piece of gear.</summary>
        struct Target
        {
            public Paint paint;
            public Gear? gear;
        }
        static readonly Target TeamTarget = new Target { paint = TeamSetup.Jersey }, RivalTarget = new Target { paint = TeamSetup.Rival }, SkinTarget = new Target { paint = TeamSetup.Skin };
        readonly List<Target> pieces = new List<Target>();

        void OpenGroup(int g)
        {
            group = g;
            pieces.Clear();
            if (g == 0) pieces.Add(TeamTarget);
            foreach (var piece in TeamSetup.MenuGroups[g]) pieces.Add(new Target { paint = TeamSetup.Of(piece), gear = piece });
            Go(Page.Pieces, 0);
        }

        Color Shown(Target t)
        {
            if (t.gear == null) return t.paint.Picked.Value;
            return preview != null ? preview.Shown(t.gear.Value) : TeamSetup.GearColor(t.gear.Value) ?? Color.gray;
        }

        static string NameOf(Target t)
        {
            bool led = t.gear != null && t.paint.IsStandard && TeamSetup.GearColor(t.gear.Value) != null;
            return led ? "MATCHING" : t.paint.Name;
        }

        static string Value(string label, string value) { return label + ":  < " + value + " >"; }

        string[] Rows
        {
            get
            {
                switch (page)
                {
                    case Page.Profiles:
                        var p = new string[TeamSetup.Profiles + 2];
                        for (int i = 0; i < TeamSetup.Profiles; i++) p[i] = "PROFILE " + (i + 1) + (i == TeamSetup.Profile ? " (IN USE)" : "") + ":  " + TeamSetup.ProfileTag(i);
                        p[TeamSetup.Profiles] = sure && sel == TeamSetup.Profiles ? "PRESS AGAIN TO WRITE OVER PROFILE " + (copyTo + 1) : Value("COPY PLAYER TO", "PROFILE " + (copyTo + 1));
                        p[TeamSetup.Profiles + 1] = sure && sel == TeamSetup.Profiles + 1 ? "PRESS AGAIN TO ERASE PROFILE " + (TeamSetup.Profile + 1) : "START PROFILE " + (TeamSetup.Profile + 1) + " OVER";
                        return p;
                    case Page.Gear:
                        var g = new string[TeamSetup.MenuGroupNames.Length + 1];
                        TeamSetup.MenuGroupNames.CopyTo(g, 0);
                        g[g.Length - 1] = sure ? "PRESS AGAIN TO CLEAR ALL GEAR COLORS" : "ALL STANDARD";
                        return g;
                    case Page.Pieces:
                        var c = new string[pieces.Count + 1];
                        for (int i = 0; i < pieces.Count; i++) c[i] = Value(pieces[i].paint.Label, NameOf(pieces[i]));
                        c[c.Length - 1] = sure ? "PRESS AGAIN TO CLEAR THESE COLORS" : TeamSetup.MenuGroupNames[group] + " STANDARD";
                        return c;
                    case Page.Mix:
                        return new[] { "", "", "", "HEX:  " + TeamSetup.Hex(Mixed), "", "", "" };
                    case Page.Type:
                        return new string[0];
                    case Page.Team:
                        return new[] {
                            Value("TEAM NAME", TeamSetup.HomeName),
                            Value("TEAM COLOR", TeamSetup.Jersey.Name),
                            Value("RIVAL COLOR", TeamSetup.Rival.Name) };
                    default:
                        return new[] {
                            Value("LAST NAME", TeamSetup.LastName),
                            Value("NUMBER", TeamSetup.Number.ToString()),
                            Value("SKIN", TeamSetup.Skin.Name),
                            Value("STICK HAND", TeamSetup.LeftHanded ? "LEFT" : "RIGHT"),
                            Value("BUILD", TeamSetup.BuildNames[TeamSetup.Build]) };
                }
            }
        }

        void Go(Page p, int row) { page = p; sel = row; sure = false; note = ""; if (p == Page.Profiles && copyTo == TeamSetup.Profile) copyTo = NextCopy(1); }

        // ---------------------------------------------------------------- once a frame

        /// <summary>False = back to the main menu.</summary>
        internal bool Tick(MenuUi ui)
        {
            closed = false;
            if (preview == null) preview = PlayerPreview.Create();
            if (preview != null) { preview.Still = dropping; preview.Show(true); }
            if (page == Page.Type) { TypeTick(); return true; }
            if (dropping) { DropTick(); return true; }
            ui.Read();
            if (Tabbed && ui.tab != 0) { Go((Page)MenuUi.Turn((int)page, ui.tab, TabNames.Length), 0); return true; }
            int n = Rows.Length;
            if (ui.move != 0) { sel = (sel + ui.move + n) % n; sure = false; note = ""; }
            if (page == Page.Mix) { MixTick(ui); return true; }
            int side = ui.side != 0 ? ui.side : page == Page.Player && sel == NumberRow ? Repeat() : 0;
            if (side != 0) Change(sel, side);
            if (page == Page.Pieces && sel < pieces.Count)
            {
                if (CopyPressed) Copy(Shown(pieces[sel]));
                if (PastePressed) { if (Clip is Color c) { pieces[sel].paint.Mix(c); note = "Pasted " + TeamSetup.Hex(c) + "."; } else note = "Nothing copied yet."; }
            }
            if (ui.confirm) Activate(sel);
            else if (ui.back) Back();
            return !closed;
        }

        void Change(int i, int d)
        {
            sure = false;
            if (page == Page.Team)
            {
                if (i == TeamNameRow) TeamSetup.TeamName += d;
                else if (i == TeamColorRow) TeamSetup.Jersey.Pick(TeamSetup.Jersey.Place + d);
                else if (i == RivalRow) TeamSetup.Rival.Pick(TeamSetup.Rival.Place + d);
            }
            else if (page == Page.Player)
            {
                if (i == LastNameRow) TeamSetup.PlayerName += d;
                else if (i == NumberRow) TeamSetup.Number += d;
                else if (i == SkinRow) TeamSetup.Skin.Pick(TeamSetup.Skin.Place + d);
                else if (i == HandRow) TeamSetup.LeftHanded = !TeamSetup.LeftHanded;
                else if (i == BuildRow) TeamSetup.Build += d;
            }
            else if (page == Page.Pieces && i < pieces.Count) pieces[i].paint.Pick(pieces[i].paint.Place + d);
            else if (page == Page.Profiles && i == TeamSetup.Profiles) copyTo = NextCopy(d);
        }

        int NextCopy(int d)
        {
            int to = copyTo;
            do to = (to + d + TeamSetup.Profiles) % TeamSetup.Profiles; while (to == TeamSetup.Profile);
            return to;
        }

        void Back()
        {
            if (page == Page.Type) Finish(false);
            else if (page == Page.Mix) Act(Done);
            else if (page == Page.Pieces) Go(Page.Gear, group);
            else closed = true;
        }

        void Activate(int i)
        {
            int count = Rows.Length;
            if (i >= count) return;
            switch (page)
            {
                case Page.Team:
                    if (i == TeamNameRow) Begin(Typing.Team);
                    else if (i == TeamColorRow) Open(TeamTarget);
                    else Open(RivalTarget);
                    break;
                case Page.Player:
                    if (i == LastNameRow) Begin(Typing.Last);
                    else if (i == NumberRow) Begin(Typing.Number);
                    else if (i == SkinRow) Open(SkinTarget);
                    else Change(i, 1);
                    break;
                case Page.Profiles:
                    if (i < TeamSetup.Profiles) { TeamSetup.Profile = i; sure = false; if (copyTo == i) copyTo = NextCopy(1); note = "Profile " + (i + 1) + " is in use. Changes save by themselves."; }
                    else if (!sure) sure = true;
                    else if (i == TeamSetup.Profiles) { TeamSetup.CopyTo(copyTo); sure = false; note = "Copied to profile " + (copyTo + 1) + "."; }
                    else { TeamSetup.ClearProfile(); sure = false; note = "Profile " + (TeamSetup.Profile + 1) + " is back to how it came."; }
                    break;
                case Page.Gear:
                    if (i < TeamSetup.MenuGroupNames.Length) OpenGroup(i);
                    else if (!sure) sure = true;
                    else { TeamSetup.ResetGear(); sure = false; }
                    break;
                case Page.Pieces:
                    if (i < pieces.Count) Open(pieces[i]);
                    else if (!sure) sure = true;
                    else { TeamSetup.ResetGear(group); sure = false; }
                    break;
                case Page.Mix:
                    MixActivate(i);
                    break;
            }
        }

        // ---------------------------------------------------------------- left and right held down

        float heldSince = -1f, owed;

        /// <summary>Extra steps while left or right stays down: slow at first, then fast. The first step comes from the menu itself.</summary>
        int Repeat(float slow = 8f, float fast = 30f)
        {
            float way = 0f;
            var g = Gamepad.current;
            var k = Keyboard.current;
            if (g != null) way = g.dpad.right.isPressed || g.leftStick.x.ReadValue() > 0.7f ? 1f : g.dpad.left.isPressed || g.leftStick.x.ReadValue() < -0.7f ? -1f : 0f;
            if (k != null && way == 0f) way = k.rightArrowKey.isPressed || k.dKey.isPressed ? 1f : k.leftArrowKey.isPressed || k.aKey.isPressed ? -1f : 0f;
            if (way == 0f) { heldSince = -1f; owed = 0f; return 0; }
            float now = Time.unscaledTime;
            if (heldSince < 0f) heldSince = now;
            if (now - heldSince < 0.35f) return 0;
            owed += way * (now - heldSince < 1.1f ? slow : fast) * Time.unscaledDeltaTime;
            int whole = (int)owed;
            owed -= whole;
            return whole;
        }

        // ---------------------------------------------------------------- copying a colour

        static Color? copied;

        /// <summary>The colour copied here, or a hex number copied anywhere else on the computer.</summary>
        static Color? Clip { get { return TeamSetup.TryHex(GUIUtility.systemCopyBuffer, out Color c) ? c : copied; } }

        void Copy(Color c)
        {
            copied = c;
            GUIUtility.systemCopyBuffer = TeamSetup.Hex(c);
            note = "Copied " + TeamSetup.Hex(c) + ".";
        }

        static bool CopyPressed { get { return (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame) || (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame); } }
        static bool PastePressed { get { return (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame) || (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame); } }

        // ---------------------------------------------------------------- the colour mixer

        const int HexRow = 3, UsedRow = 4, ListRow = 5, ActRow = 6;
        const int Drop = 0, CopyIt = 1, Paste = 2, Undo = 3, Done = 4; // the buttons side by side on the last row
        static readonly string[] Acts = { "EYEDROPPER", "COPY", "PASTE", "UNDO", "DONE" };
        static readonly string[] ActNotes = { "Take a color straight off the player or the stick.", "Copy this color.", "Use the color you copied.", "Put the old color back.", "Keep this color." };
        const float MixTop = 0.415f, MixArea = 0.42f;
        static readonly string[] Channels = { "RED", "GREEN", "BLUE" };
        Target target;
        Page mixFrom;
        int mixFromRow, oldRaw, used, listed, act;
        Color oldColor;
        readonly float[] mix = new float[3];    // red, green, blue: 0 to 255
        float hue, sat, val;                    // kept beside it, so grey does not forget its hue
        readonly List<Color> onPlayer = new List<Color>();
        Texture2D square, rainbow;
        float squareHue = -1f;
        int grabbed;                            // mouse: 1 = square, 2 = rainbow, 3 to 5 = a slider

        Color Mixed { get { return new Color(mix[0] / 255f, mix[1] / 255f, mix[2] / 255f); } }

        void Open(Target t)
        {
            mixFrom = page; mixFromRow = sel;
            target = t;
            oldRaw = t.paint.Value;
            oldColor = Shown(t);
            Take(oldColor);
            used = listed = -1;
            act = 0;
            grabbed = 0;
            onPlayer.Clear();
            See(TeamSetup.Home);
            See(TeamSetup.Skin.Picked.Value);
            foreach (var pieces in TeamSetup.MenuGroups) foreach (var g in pieces) See(Shown(new Target { paint = TeamSetup.Of(g), gear = g }));
            Go(Page.Mix, 0);

            void See(Color c)
            {
                foreach (var have in onPlayer) if (Mathf.Abs(have.r - c.r) + Mathf.Abs(have.g - c.g) + Mathf.Abs(have.b - c.b) < 0.03f) return;
                if (onPlayer.Count < 18) onPlayer.Add(c);
            }
        }

        /// <summary>The mixer shows this colour; nothing is saved.</summary>
        void Take(Color c)
        {
            mix[0] = Mathf.Round(c.r * 255f); mix[1] = Mathf.Round(c.g * 255f); mix[2] = Mathf.Round(c.b * 255f);
            Color.RGBToHSV(Mixed, out float h, out float s, out val);
            if (s > 0.001f && val > 0.001f) hue = h;
            if (val > 0.001f) sat = s;
        }

        void Use(Color c, bool save = true) { Take(c); target.paint.Mix(Mixed, save); }

        void MixTick(MenuUi ui)
        {
            if (sel < 3)
            {
                int d = ui.side + Repeat(40f, 160f);
                if (d != 0)
                {
                    mix[sel] = Mathf.Clamp(mix[sel] + d, 0f, 255f);
                    Use(Mixed, false);
                }
            }
            else if (ui.side != 0 && sel == UsedRow) { used = Step(used, onPlayer.Count, ui.side); Use(onPlayer[used]); }
            else if (ui.side != 0 && sel == ListRow) { listed = Step(listed, target.paint.List.Length, ui.side); PickListed(); }
            else if (ui.side != 0 && sel == ActRow) act = MenuUi.Turn(act, ui.side, Acts.Length);
            if (CopyPressed) Copy(Mixed);
            if (PastePressed) Act(Paste);
            if (ui.confirm) MixActivate(sel);
            else if (ui.back) Back();
        }

        static int Step(int at, int count, int d) { return at < 0 ? (d > 0 ? 0 : count - 1) : (at + d + count) % count; }

        void PickListed()
        {
            target.paint.Pick(listed);
            if (preview != null) preview.Show(true);
            Take(Shown(target));
            if (target.paint.IsStandard) note = "Standard: the color it came with.";
        }

        void MixActivate(int i)
        {
            note = "";
            if (i == HexRow) Begin(Typing.Hex);
            else if (i == UsedRow && onPlayer.Count > 0) { used = Step(used, onPlayer.Count, 1); Use(onPlayer[used]); }
            else if (i == ListRow) { listed = Step(listed, target.paint.List.Length, 1); PickListed(); }
            else if (i == ActRow) Act(act);
        }

        void Act(int i)
        {
            note = "";
            if (i == Drop)
            {
                if (preview == null) { note = "The player is not on the screen."; return; }
                dropping = true;
                under = null;
                dropAt = Mouse.current != null && Gamepad.current == null ? Mouse.current.position.ReadValue() : new Vector2(Screen.width * 0.75f, Screen.height * 0.5f);
            }
            else if (i == CopyIt) Copy(Mixed);
            else if (i == Paste) { if (Clip is Color c) Use(c); else note = "Nothing copied yet."; }
            else if (i == Undo) { target.paint.Set(oldRaw, true); Take(oldColor); }
            else if (i == Done) { PlayerPrefs.Save(); Go(mixFrom, mixFromRow); }
        }

        void Paintings()
        {
            const int n = 48;
            if (rainbow == null)
            {
                rainbow = new Texture2D(1, 96, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < 96; y++) rainbow.SetPixel(0, y, Color.HSVToRGB(y / 95f, 1f, 1f));
                rainbow.Apply();
            }
            if (square != null && Mathf.Abs(squareHue - hue) < 0.0005f) return;
            if (square == null) square = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            squareHue = hue;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) square.SetPixel(x, y, Color.HSVToRGB(hue, x / (n - 1f), y / (n - 1f)));
            square.Apply();
        }

        static Rect SliderIn(Rect row) { return new Rect(row.x + row.width * 0.2f, row.y + row.height * 0.24f, row.width * 0.64f, row.height * 0.52f); }

        static Rect Swatch(Rect row, int i, int count)
        {
            float room = row.width * 0.66f, box = Mathf.Min(row.height * 0.72f, room / count * 0.86f), step = Mathf.Min(row.height * 0.86f, room / count);
            return new Rect(row.x + row.width * 0.32f + i * step, row.y + (row.height - box) * 0.5f, box, box);
        }

        void MixDraw(MenuUi ui)
        {
            float h = Screen.height;
            int count = Rows.Length;
            Rect first = ui.Row(0, count, h * MixTop, h * MixArea);
            var field = new Rect(first.x, h * 0.15f, first.width * 0.52f, h * 0.245f);
            var strip = new Rect(field.xMax + h * 0.018f, field.y, h * 0.035f, field.height);
            var now = new Rect(strip.xMax + h * 0.03f, field.y + h * 0.032f, first.xMax - strip.xMax - h * 0.03f, field.height * 0.40f);
            var before = new Rect(now.x, now.yMax + h * 0.034f, now.width, field.height * 0.22f);

            Rect ActBox(int i)
            {
                Rect r = ui.Row(ActRow, count, h * MixTop, h * MixArea);
                float w = (r.width + h * 0.006f) / Acts.Length;
                return new Rect(r.x + i * w, r.y, w - h * 0.006f, r.height);
            }

            // the mouse first, so that a drag along a slider is not a click on its row
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                Vector2 m = e.mousePosition;
                grabbed = field.Contains(m) ? 1 : strip.Contains(m) ? 2 : 0;
                for (int i = 0; i < 3; i++) if (SliderIn(ui.Row(i, count, h * MixTop, h * MixArea)).Contains(m)) { grabbed = 3 + i; sel = i; }
                if (before.Contains(m)) { Act(Undo); e.Use(); }
                for (int i = 0; i < Acts.Length && !dropping; i++) if (ActBox(i).Contains(m)) { act = i; sel = ActRow; e.Use(); Sfx.Local(Sfx.MenuPick); Act(i); return; }
                Rect a = ui.Row(UsedRow, count, h * MixTop, h * MixArea), b = ui.Row(ListRow, count, h * MixTop, h * MixArea);
                for (int i = 0; i < onPlayer.Count; i++) if (Swatch(a, i, onPlayer.Count).Contains(m)) { used = i; sel = UsedRow; Use(onPlayer[i]); e.Use(); }
                for (int i = 0; i < target.paint.List.Length; i++) if (Swatch(b, i, target.paint.List.Length).Contains(m)) { listed = i; sel = ListRow; PickListed(); e.Use(); }
            }
            if (grabbed > 0 && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
            {
                Vector2 m = e.mousePosition;
                if (grabbed >= 3)
                {
                    Rect s = SliderIn(ui.Row(grabbed - 3, count, h * MixTop, h * MixArea));
                    mix[grabbed - 3] = Mathf.Round(Mathf.Clamp01((m.x - s.x) / s.width) * 255f);
                    Use(Mixed, false);
                }
                else
                {
                    if (grabbed == 2) hue = Mathf.Clamp(1f - (m.y - strip.y) / strip.height, 0f, 0.999f);
                    else { sat = Mathf.Clamp01((m.x - field.x) / field.width); val = Mathf.Clamp01(1f - (m.y - field.y) / field.height); }
                    float keepHue = hue, keepSat = sat;
                    Use(Color.HSVToRGB(hue, sat, val), false);
                    hue = keepHue; sat = keepSat;
                }
                e.Use();
            }
            if (e.rawType == EventType.MouseUp && grabbed > 0) { grabbed = 0; PlayerPrefs.Save(); }

            Paintings();
            MenuUi.Box(field, Color.white);
            GUI.DrawTexture(field, square);
            MenuUi.Box(strip, Color.white);
            GUI.DrawTexture(strip, rainbow);
            float dot = h * 0.014f;
            MenuUi.Box(new Rect(field.x + sat * field.width - dot * 0.5f, field.y + (1f - val) * field.height - dot * 0.5f, dot, dot), Mixed, true);
            MenuUi.Box(new Rect(strip.x - h * 0.004f, strip.y + (1f - hue) * strip.height - h * 0.003f, strip.width + h * 0.008f, h * 0.006f), Color.white);
            ui.Label(new Rect(now.x, now.y - h * 0.032f, now.width, h * 0.03f), "NOW", Color.white, 0.62f, true);
            MenuUi.Box(now, Mixed);
            ui.Label(new Rect(before.x, before.y - h * 0.032f, before.width, h * 0.03f), "BEFORE", Color.white, 0.62f, true);
            MenuUi.Box(before, oldColor);

            int clicked = ui.List(Rows, ref sel, h * MixTop, h * MixArea);

            for (int i = 0; i < 3; i++)
            {
                Rect r = ui.Row(i, count, h * MixTop, h * MixArea), s = SliderIn(r);
                Color ink = sel == i ? new Color(0.1f, 0.1f, 0.1f) : Color.white;
                ui.Label(new Rect(r.x + r.height * 0.4f, r.y, r.width * 0.2f, r.height), Channels[i], ink, 0.5f, true);
                Color full = i == 0 ? new Color(0.9f, 0.2f, 0.2f) : i == 1 ? new Color(0.2f, 0.75f, 0.3f) : new Color(0.25f, 0.45f, 1f);
                MenuUi.Box(s, new Color(0.12f, 0.13f, 0.15f));
                GUI.color = full;
                GUI.DrawTexture(new Rect(s.x, s.y, s.width * mix[i] / 255f, s.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                MenuUi.Box(new Rect(s.x + s.width * mix[i] / 255f - h * 0.003f, s.y - h * 0.003f, h * 0.006f, s.height + h * 0.006f), Color.white);
                ui.Label(new Rect(s.xMax, r.y, r.xMax - s.xMax, r.height), Mathf.RoundToInt(mix[i]).ToString(), ink);
            }
            Strip(UsedRow, "ON PLAYER", onPlayer, used);
            Strip(ListRow, "BASICS", target.paint.List, listed);
            for (int i = 0; i < Acts.Length; i++)
            {
                Rect r = ActBox(i);
                if (e.type == EventType.MouseMove && r.Contains(e.mousePosition)) act = i;
                bool on = sel == ActRow && act == i;
                MenuUi.Box(r, on ? new Color(1f, 0.85f, 0.2f) : new Color(0.17f, 0.25f, 0.22f));
                ui.Fit(r, Acts[i], r.height * 0.36f, TextAnchor.MiddleCenter, on ? new Color(0.1f, 0.1f, 0.1f) : Color.white);
            }

            if (clicked >= 0) { sel = clicked; if (clicked >= HexRow && clicked < UsedRow) MixActivate(clicked); }

            void Strip(int row, string label, IReadOnlyList<Color> colors, int at)
            {
                Rect r = ui.Row(row, count, h * MixTop, h * MixArea);
                ui.Label(new Rect(r.x + r.height * 0.4f, r.y, r.width * 0.3f, r.height), label, sel == row ? new Color(0.1f, 0.1f, 0.1f) : Color.white, 0.5f, true);
                for (int i = 0; i < colors.Count; i++)
                {
                    Rect s = Swatch(r, i, colors.Count);
                    bool standard = colors[i].a < 0.5f;
                    MenuUi.Box(s, standard ? new Color(0.25f, 0.27f, 0.3f) : colors[i], i == at);
                    if (standard) ui.Label(s, "S", Color.white, 0.7f);
                }
            }
        }

        // ---------------------------------------------------------------- the eyedropper

        bool dropping;
        Vector2 dropAt;         // pixels, from the bottom left
        float dropNext;
        Color? under;
        string underName = "";

        void DropTick()
        {
            var g = Gamepad.current;
            var k = Keyboard.current;
            var m = Mouse.current;
            if (m != null && m.delta.ReadValue().sqrMagnitude > 0f) dropAt = m.position.ReadValue();
            Vector2 way = g != null ? g.leftStick.ReadValue() : Vector2.zero;
            if (way.magnitude < 0.15f) way = Vector2.zero;
            if (g != null) way += g.dpad.ReadValue() * 0.4f;
            if (k != null) way += new Vector2((k.rightArrowKey.isPressed ? 1f : 0f) - (k.leftArrowKey.isPressed ? 1f : 0f), (k.upArrowKey.isPressed ? 1f : 0f) - (k.downArrowKey.isPressed ? 1f : 0f)) * 0.6f;
            dropAt += way * (Screen.height * 0.55f * Time.unscaledDeltaTime);
            dropAt = new Vector2(Mathf.Clamp(dropAt.x, 0f, Screen.width), Mathf.Clamp(dropAt.y, 0f, Screen.height));

            bool take = (g != null && g.buttonSouth.wasPressedThisFrame) || (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) || (m != null && m.leftButton.wasPressedThisFrame);
            bool stop = (g != null && g.buttonEast.wasPressedThisFrame) || (k != null && k.escapeKey.wasPressedThisFrame) || (m != null && m.rightButton.wasPressedThisFrame);
            if (take || Time.unscaledTime >= dropNext) // every triangle is looked at, so not every frame
            {
                dropNext = Time.unscaledTime + 0.08f;
                under = preview != null && preview.Pick(dropAt, out Color c, out underName) ? c : (Color?)null;
            }
            if (stop) { dropping = false; Sfx.Local(Sfx.MenuMove); }
            else if (take && under != null)
            {
                dropping = false;
                Use(under.Value);
                note = "Took " + TeamSetup.Hex(under.Value) + (underName.Length > 0 ? " from: " + underName.ToLowerInvariant() + "." : ".");
                Sfx.Local(Sfx.MenuPick);
            }
        }

        void DropDraw(MenuUi ui)
        {
            float h = Screen.height, x = dropAt.x, y = h - dropAt.y, arm = h * 0.02f, thin = Mathf.Max(2f, h / 400f);
            MenuUi.Box(new Rect(x - arm, y - thin * 0.5f, arm * 0.7f, thin), Color.white);
            MenuUi.Box(new Rect(x + arm * 0.3f, y - thin * 0.5f, arm * 0.7f, thin), Color.white);
            MenuUi.Box(new Rect(x - thin * 0.5f, y - arm, thin, arm * 0.7f), Color.white);
            MenuUi.Box(new Rect(x - thin * 0.5f, y + arm * 0.3f, thin, arm * 0.7f), Color.white);
            if (under == null) return;
            var tag = new Rect(Mathf.Min(x + arm * 1.6f, Screen.width - h * 0.30f), Mathf.Max(0f, y - arm * 3.4f), h * 0.05f, h * 0.05f);
            MenuUi.Box(tag, under.Value, true);
            MenuUi.Box(new Rect(tag.xMax + h * 0.006f, tag.y, h * 0.24f, tag.height), new Color(0.07f, 0.1f, 0.1f));
            ui.Label(new Rect(tag.xMax + h * 0.014f, tag.y, h * 0.23f, tag.height * 0.5f), underName, Color.white, 0.66f, true);
            ui.Label(new Rect(tag.xMax + h * 0.014f, tag.y + tag.height * 0.5f, h * 0.23f, tag.height * 0.5f), TeamSetup.Hex(under.Value), Color.white, 0.66f, true);
        }

        // ---------------------------------------------------------------- typing: a keyboard, or letters picked with a controller

        enum Typing { None, Team, Last, Number, Hex }
        Typing typing;
        string text = "", before = "";
        int beforeNumber, key;
        float eraseAt, nextKey;
        Keyboard heard;
        Page typeFrom;
        int typeFromRow;
        const int Across = 10;
        const string NameKeys = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-'.&! ", NumberKeys = "1234567890", HexKeys = "0123456789ABCDEF";

        string Keys { get { return typing == Typing.Number ? NumberKeys : typing == Typing.Hex ? HexKeys : NameKeys; } }
        int Most { get { return typing == Typing.Number ? 2 : typing == Typing.Hex ? 6 : TeamSetup.NameLength; } }

        void Begin(Typing what)
        {
            typeFrom = page; typeFromRow = sel;
            typing = what;
            before = what == Typing.Team ? TeamSetup.TypedTeam : TeamSetup.TypedLast;
            beforeNumber = TeamSetup.Number;
            text = what == Typing.Team || what == Typing.Last ? before : "";
            Go(Page.Type, 0);
            key = 0;
            heard = Keyboard.current;
            if (heard != null) heard.onTextInput += Letter;
        }

        void Letter(char c)
        {
            c = char.ToUpperInvariant(c);
            if (typing == Typing.Hex && c == '#') return;
            if (Keys.IndexOf(c) < 0 || text.Length >= Most) return;
            text += c;
            Try();
        }

        /// <summary>The player beside it wears what is typed so far.</summary>
        void Try()
        {
            if (typing == Typing.Team) TeamSetup.TypedTeam = text;
            else if (typing == Typing.Last) TeamSetup.TypedLast = text;
            else if (typing == Typing.Number && int.TryParse(text, out int n)) TeamSetup.Number = n;
        }

        void Erase() { if (text.Length > 0) { text = text.Substring(0, text.Length - 1); Try(); } }

        void TypeTick()
        {
            var g = Gamepad.current;
            var k = Keyboard.current;
            bool done = false, stop = false;
            if (k != null)
            {
                if (k.backspaceKey.wasPressedThisFrame) { Erase(); eraseAt = Time.unscaledTime + 0.4f; }
                else if (k.backspaceKey.isPressed && Time.unscaledTime > eraseAt) { Erase(); eraseAt = Time.unscaledTime + 0.04f; }
                if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) foreach (char c in (GUIUtility.systemCopyBuffer ?? "").Trim()) Letter(c);
                done = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                stop = k.escapeKey.wasPressedThisFrame;
            }
            if (g != null)
            {
                int count = Keys.Length + 2, x = 0, y = 0;
                Vector2 s = g.leftStick.ReadValue();
                bool pushed = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y)) > 0.6f;
                if (g.dpad.left.wasPressedThisFrame) x = -1; else if (g.dpad.right.wasPressedThisFrame) x = 1;
                else if (g.dpad.up.wasPressedThisFrame) y = -1; else if (g.dpad.down.wasPressedThisFrame) y = 1;
                else if (pushed && Time.unscaledTime >= nextKey)
                {
                    if (Mathf.Abs(s.x) > Mathf.Abs(s.y)) x = s.x > 0f ? 1 : -1; else y = s.y > 0f ? -1 : 1;
                    nextKey = Time.unscaledTime + 0.17f;
                }
                if (!pushed) nextKey = 0f;
                if (x != 0) key = (key + x + count) % count;
                if (y != 0)
                {
                    int to = key + y * Across, lines = (count + Across - 1) / Across;
                    if (to < 0) to += lines * Across;
                    else if (to >= lines * Across) to -= lines * Across;
                    key = Mathf.Min(to, count - 1);
                }
                if (x != 0 || y != 0) Sfx.Local(Sfx.MenuMove);
                if (g.buttonSouth.wasPressedThisFrame) { Press(key); return; }
                if (g.buttonWest.wasPressedThisFrame) Erase();
                done |= g.startButton.wasPressedThisFrame;
                stop |= g.buttonEast.wasPressedThisFrame;
            }
            if (done) Finish(true);
            else if (stop) Finish(false);
        }

        void Press(int i)
        {
            Sfx.Local(Sfx.MenuPick);
            if (i < Keys.Length) Letter(Keys[i]);
            else if (i == Keys.Length) Erase();
            else Finish(true);
        }

        void Finish(bool keep)
        {
            if (heard != null) heard.onTextInput -= Letter;
            heard = null;
            if (typing == Typing.None) return;
            var was = typing;
            typing = Typing.None;
            Go(typeFrom, typeFromRow);
            if (was == Typing.Hex)
            {
                if (keep && TeamSetup.TryHex(text, out Color c)) Use(c);
                else if (keep && text.Length > 0) note = "A hex color has six letters or numbers, like 1E90FF.";
            }
            else if (!keep)
            {
                if (was == Typing.Team) TeamSetup.TypedTeam = before;
                else if (was == Typing.Last) TeamSetup.TypedLast = before;
                else TeamSetup.Number = beforeNumber;
            }
        }

        void TypeDraw(MenuUi ui)
        {
            float h = Screen.height, w = ui.Width, x0 = Screen.width * ui.centre - w * 0.5f, cell = w / Across, gap = cell * 0.08f;
            var line = new Rect(x0, h * 0.31f, w, h * 0.085f);
            MenuUi.Box(line, new Color(0.05f, 0.1f, 0.08f));
            ui.Label(line, text + (text.Length < Most ? "_" : ""), Color.white, 0.6f);
            for (int i = 0; i < Keys.Length + 2; i++)
            {
                var r = new Rect(x0 + i % Across * cell + gap * 0.5f, h * 0.43f + i / Across * cell * 0.9f, cell - gap, cell * 0.9f - gap);
                string s = i == Keys.Length ? "DEL" : i > Keys.Length ? "OK" : Keys[i] == ' ' ? "SPC" : Keys[i].ToString();
                bool on = i == key && Gamepad.current != null;
                GUI.color = on ? new Color(1f, 0.85f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.12f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = Color.white;
                ui.Label(r, s, on ? new Color(0.1f, 0.1f, 0.1f) : Color.white, s.Length > 1 ? 0.34f : 0.5f);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { Press(i); return; }
            }
        }

        // ---------------------------------------------------------------- drawing

        string Heading
        {
            get
            {
                switch (page)
                {
                    case Page.Pieces: return TeamSetup.MenuGroupNames[group];
                    case Page.Mix: return target.paint.Label;
                    case Page.Type: return typing == Typing.Team ? "TEAM NAME" : typing == Typing.Last ? "LAST NAME" : typing == Typing.Number ? "NUMBER" : "HEX COLOR";
                    default: return "TEAM & PLAYER";
                }
            }
        }

        string Hint
        {
            get
            {
                if (note.Length > 0) return note;
                bool pad = Gamepad.current != null;
                if (dropping) return "Point at any piece of the player or the stick.";
                if (page == Page.Player) return sel == BuildRow ? TeamSetup.BuildNotes[TeamSetup.Build] : PlayerNotes[sel];
                if (page == Page.Team) return TeamNotes[sel];
                if (page == Page.Pieces && sel < pieces.Count) return pad ? "Cross: mix a color      Triangle: copy      Square: paste" : "Enter: mix a color      C: copy      V: paste";
                if (page == Page.Mix)
                {
                    if (sel == UsedRow) return "Every color already on this player.";
                    if (sel == ActRow) return ActNotes[act];
                    return pad ? "Triangle: copy      Square: paste" : "C: copy      V: paste      or drag with the mouse";
                }
                if (page == Page.Type) return typing == Typing.Hex ? "Six letters or numbers, like 1E90FF." : typing == Typing.Number ? "0 to 99" : "Up to " + TeamSetup.NameLength + " letters. Leave it empty for a name from the list.";
                return "Right stick (or Q / E, or drag) turns the player.";
            }
        }

        string Buttons
        {
            get
            {
                bool pad = Gamepad.current != null;
                if (dropping) return pad ? "Left stick: point      Cross: take the color      Circle: cancel" : "Mouse: point      Click: take the color      Esc: cancel";
                if (page == Page.Type) return pad ? "Cross: letter      Square: erase      Options: done      Circle: cancel" : "Type, then Enter      Esc: cancel";
                return null; // the usual line
            }
        }

        internal void Draw(MenuUi ui)
        {
            float h = Screen.height;
            ui.centre = preview != null ? 0.28f : 0.5f;
            int tab = -1, count = 0;
            if (page == Page.Mix)
            {
                ui.Side(h * 0.035f, h * 0.085f, Heading);
                if (dropping) GUI.enabled = false;
                MixDraw(ui);
                GUI.enabled = true;
                if (dropping) DropDraw(ui);
            }
            else
            {
                ui.Head(Heading, TeamSetup.HomeName + "   " + TeamSetup.PlayerTag);
                if (Tabbed) tab = ui.Tabs(TabNames, (int)page);
                if (page == Page.Type) TypeDraw(ui);
                else { count = Rows.Length; ListDraw(ui); }
            }
            if (count > 0 && page != Page.Mix && page != Page.Type) ui.Note(Rows.Length, Hint, RowsTop);
            else ui.Line(h * 0.88f, Hint);
            string buttons = Buttons;
            if (buttons != null) ui.Line(h * 0.94f, buttons, 0.65f); else ui.Buttons(Tabbed, true);
            if (!dropping && ui.BackButton()) Back();
            else if (tab >= 0) Go((Page)tab, 0);
        }

        /// <summary>Right under the tabs, or where the tabs would be.</summary>
        float RowsTop { get { return Tabbed ? MenuUi.Top : Screen.height * 0.225f; } }

        void ListDraw(MenuUi ui)
        {
            float h = Screen.height;
            var rows = Rows;
            int was = sel, clicked = ui.List(rows, ref sel, RowsTop, h * Area, true);
            if (sel != was && sel != clicked) { sure = false; note = ""; }
            float y0 = RowsTop;
            if (page == Page.Team) { Chip(TeamColorRow, 0, TeamSetup.Home); Chip(RivalRow, 0, TeamSetup.Rival.Picked.Value); }
            else if (page == Page.Player) Chip(SkinRow, 0, TeamSetup.Skin.Picked.Value);
            else if (page == Page.Pieces) for (int i = 0; i < pieces.Count; i++) Chip(i, 0, Shown(pieces[i]));
            else if (page == Page.Gear)
                for (int i = 0; i < TeamSetup.MenuGroups.Length; i++)
                    for (int j = 0; j < TeamSetup.MenuGroups[i].Length; j++)
                        Chip(i, TeamSetup.MenuGroups[i].Length - 1 - j, Shown(new Target { paint = TeamSetup.Of(TeamSetup.MenuGroups[i][j]), gear = TeamSetup.MenuGroups[i][j] }));
            if (clicked >= 0) { if (clicked != was) sure = false; sel = clicked; Activate(clicked); }

            void Chip(int row, int place, Color c)
            {
                Rect r = ui.Row(row, rows.Length, y0, h * Area);
                float box = r.height * 0.56f;
                if (page == Page.Gear) box = Mathf.Min(box, r.width * 0.03f);
                float right = page == Page.Gear ? r.xMax - r.height * 0.22f - place * box * 1.25f : r.x + r.width * 0.45f; // other rows: between the name and the value
                MenuUi.Box(new Rect(right - box, r.y + (r.height - box) * 0.5f, box, box), c);
            }
        }

        /// <summary>Clicking BACK with the mouse happens while drawing: the main menu asks here afterwards.</summary>
        internal bool Closed { get { bool c = closed; closed = false; return c; } }

        /// <summary>Leaving these screens, or the menu itself.</summary>
        internal void Leave()
        {
            Finish(true);
            dropping = false;
            PlayerPrefs.Save();
            Go(Page.Player, 0);
            if (preview != null) preview.Show(false);
        }

        internal void Close()
        {
            Leave();
            if (preview != null) Object.Destroy(preview.gameObject);
            if (square != null) Object.Destroy(square);
            if (rainbow != null) Object.Destroy(rainbow);
        }
    }
}
