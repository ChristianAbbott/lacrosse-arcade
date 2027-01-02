using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Your team and your player from the TEAM &amp; PLAYER screens. Everything is saved the moment it changes, in the profile
    /// that is in use (three of them). Names can be typed; left and right still go through a list, for a controller.
    /// </summary>
    public static class TeamSetup
    {
        public static readonly string[] TeamNames = { "BLUE", "RIPTIDE", "IRONCLADS", "TIMBERWOLVES", "COMETS", "OUTLAWS", "SENTINELS", "VIPERS" };
        public static readonly string[] PlayerNames = { "ROOKIE", "ACE", "DUKE", "BLAZE", "TANK", "SNIPER", "GHOST", "CAPTAIN" };
        public static readonly string[] ColorNames = { "BLUE", "ORANGE", "RED", "GREEN", "PURPLE", "GOLD", "BLACK", "TEAL", "WHITE" };   // new ones go last: the saved choice is a place in this list
        static readonly Color[] Colors = {
            new Color(0.15f, 0.45f, 0.95f), new Color(1.0f, 0.5f, 0.1f), new Color(0.85f, 0.13f, 0.16f), new Color(0.1f, 0.6f, 0.3f),
            new Color(0.5f, 0.22f, 0.75f), new Color(0.95f, 0.75f, 0.1f), new Color(0.24f, 0.24f, 0.28f), new Color(0.05f, 0.65f, 0.7f),
            new Color(0.93f, 0.92f, 0.94f) };

        // ---------------------------------------------------------------- profiles

        public const int Profiles = 3;
        const string ProfilePref = "LacrosseProfile";

        /// <summary>The profile in use, 0 to 2. The first one keeps the old key names, so a look saved before profiles is profile 1.</summary>
        public static int Profile
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(ProfilePref, 0), 0, Profiles - 1); }
            set { PlayerPrefs.SetInt(ProfilePref, Mathf.Clamp(value, 0, Profiles - 1)); PlayerPrefs.Save(); }
        }

        static string Slot(string key, int profile) { return profile == 0 ? key : key + ".P" + (profile + 1); }
        static string Slot(string key) { return Slot(key, Profile); }

        /// <summary>"#7 ABBOTT, RIPTIDE" for any profile, used or not.</summary>
        public static string ProfileTag(int profile)
        {
            string last = PlayerPrefs.GetString(Slot(PlayerText, profile), ""), team = PlayerPrefs.GetString(Slot(TeamText, profile), "");
            if (last.Length == 0) last = PlayerNames[Mathf.Clamp(PlayerPrefs.GetInt(Slot("LacrossePlayerName", profile), 0), 0, PlayerNames.Length - 1)];
            if (team.Length == 0) team = TeamNames[Mathf.Clamp(PlayerPrefs.GetInt(Slot("LacrosseTeamName", profile), 0), 0, TeamNames.Length - 1)];
            return "#" + Mathf.Clamp(PlayerPrefs.GetInt(Slot("LacrosseNumber", profile), 7), 0, 99) + " " + last + ", " + team;
        }

        /// <summary>The player in use, written over another profile.</summary>
        public static void CopyTo(int profile)
        {
            if (profile == Profile || profile < 0 || profile >= Profiles) return;
            foreach (string k in SharedKeys) Copy(k);
            Copy("LacrosseLefty");
            foreach (string k in SharedTexts)
                if (PlayerPrefs.HasKey(Slot(k))) PlayerPrefs.SetString(Slot(k, profile), PlayerPrefs.GetString(Slot(k)));
                else PlayerPrefs.DeleteKey(Slot(k, profile));
            PlayerPrefs.Save();

            void Copy(string k)
            {
                if (PlayerPrefs.HasKey(Slot(k))) PlayerPrefs.SetInt(Slot(k, profile), PlayerPrefs.GetInt(Slot(k)));
                else PlayerPrefs.DeleteKey(Slot(k, profile));
            }
        }

        /// <summary>The profile in use, back to how it came.</summary>
        public static void ClearProfile()
        {
            foreach (string k in SharedKeys) PlayerPrefs.DeleteKey(Slot(k));
            foreach (string k in SharedTexts) PlayerPrefs.DeleteKey(Slot(k));
            PlayerPrefs.DeleteKey(Slot("LacrosseLefty"));
            PlayerPrefs.Save();
        }

        // ---------------------------------------------------------------- a guest in an online game sees the host's teams, not their own

        static readonly Dictionary<string, int> borrowed = new Dictionary<string, int>();
        static readonly Dictionary<string, string> borrowedText = new Dictionary<string, string>();

        static readonly string[] SharedTexts = { TeamText, PlayerText };
        static readonly string[] SharedKeys = MakeKeys();
        static string[] MakeKeys()
        {
            var keys = new List<string> { "LacrosseTeamName", "LacrossePlayerName", "LacrosseTeamColor", "LacrosseRivalColor", "LacrosseNumber", "LacrosseBuild", "LacrosseSkin" };
            foreach (Gear g in System.Enum.GetValues(typeof(Gear))) keys.Add("LacrosseGear" + g);
            return keys.ToArray();
        }

        /// <summary>The host's choices, to send to the guests.</summary>
        internal static int[] Lend()
        {
            var v = new int[SharedKeys.Length];
            for (int i = 0; i < v.Length; i++) v[i] = PlayerPrefs.GetInt(Slot(SharedKeys[i]), SharedKeys[i] == "LacrosseRivalColor" ? 1 : SharedKeys[i] == "LacrosseNumber" ? 7 : 0);
            return v;
        }
        internal static string[] LendTexts() { return new[] { Text(TeamText), Text(PlayerText) }; }

        /// <summary>Use these instead of the saved ones until told otherwise (null = your own again).</summary>
        internal static void Borrow(int[] v, string[] texts)
        {
            borrowed.Clear();
            borrowedText.Clear();
            if (v == null || texts == null) return;
            for (int i = 0; i < SharedKeys.Length && i < v.Length; i++) borrowed[SharedKeys[i]] = v[i];
            for (int i = 0; i < SharedTexts.Length && i < texts.Length; i++) borrowedText[SharedTexts[i]] = Clean(texts[i], NameLength);
        }

        // ---------------------------------------------------------------- reading and writing

        static int Raw(string key, int def) { return borrowed.TryGetValue(key, out int b) ? b : PlayerPrefs.GetInt(Slot(key), def); }
        static int Read(string key, int def, int count) { return Mathf.Clamp(Raw(key, def), 0, count - 1); }
        static void Write(string key, int v, int count) { PlayerPrefs.SetInt(Slot(key), (v % count + count) % count); PlayerPrefs.Save(); }

        public const int NameLength = 12;
        const string TeamText = "LacrosseTeamText", PlayerText = "LacrossePlayerText";

        static string Text(string key) { return borrowedText.TryGetValue(key, out string b) ? b : Clean(PlayerPrefs.GetString(Slot(key), ""), NameLength); }
        static void SetText(string key, string s) { PlayerPrefs.SetString(Slot(key), Clean(s, NameLength).Trim()); PlayerPrefs.Save(); }

        /// <summary>Only what the jersey lettering can draw, in capitals.</summary>
        public static bool CanWrite(char c) { return (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || " -'.&!".IndexOf(c) >= 0; }
        public static string Clean(string s, int most)
        {
            var b = new StringBuilder();
            foreach (char k in s ?? "")
            {
                char c = char.ToUpperInvariant(k);
                if (CanWrite(c) && b.Length < most) b.Append(c);
            }
            return b.ToString();
        }

        // ---------------------------------------------------------------- the team and the player

        /// <summary>Which listed name. Picking one puts away a typed name.</summary>
        public static int TeamName { get { return Read("LacrosseTeamName", 0, TeamNames.Length); } set { Write("LacrosseTeamName", value, TeamNames.Length); SetText(TeamText, ""); } }
        public static int PlayerName { get { return Read("LacrossePlayerName", 0, PlayerNames.Length); } set { Write("LacrossePlayerName", value, PlayerNames.Length); SetText(PlayerText, ""); } }
        public static string HomeName { get { string t = Text(TeamText); return t.Length > 0 ? t : TeamNames[TeamName]; } }
        public static string LastName { get { string t = Text(PlayerText); return t.Length > 0 ? t : PlayerNames[PlayerName]; } }
        /// <summary>The typed names; empty = the one from the list.</summary>
        public static string TypedTeam { get { return Text(TeamText); } set { SetText(TeamText, value); } }
        public static string TypedLast { get { return Text(PlayerText); } set { SetText(PlayerText, value); } }
        public static int Number { get { return Read("LacrosseNumber", 7, 100); } set { Write("LacrosseNumber", value, 100); } }
        public static bool LeftHanded { get { return PlayerPrefs.GetInt(Slot("LacrosseLefty"), 0) == 1; } set { Write("LacrosseLefty", value ? 1 : 0, 2); } }

        public static readonly string[] BuildNames = { "BALANCED", "SPEEDSTER", "SHOOTER", "DEFENDER" };
        public static readonly string[] BuildNotes = { "No strengths, no weaknesses.", "Faster on foot, a softer shot.", "Harder, truer shot, a step slower.", "Better checks and shuffle, a wilder shot." };
        public static int Build { get { return Read("LacrosseBuild", 0, BuildNames.Length); } set { Write("LacrosseBuild", value, BuildNames.Length); } }

        // ---------------------------------------------------------------- colours

        /// <summary>One colour you can choose. Saved as a place in its list, or as any red, green and blue with the Mixed bit set.</summary>
        public sealed class Paint
        {
            const int Mixed = 1 << 24;
            readonly string key;
            readonly string[] names;
            readonly int def;
            readonly bool standard;             // the first place in the list means "as it came"
            public readonly string Label;
            public readonly Color[] List;

            internal Paint(string key, string label, string[] names, Color[] list, int def, bool standard)
            { this.key = key; Label = label; this.names = names; List = list; this.def = def; this.standard = standard; }

            internal int Value { get { return Raw(key, def); } }
            public bool IsMixed { get { return (Value & Mixed) != 0; } }
            /// <summary>Place in the list; for a mixed colour the nearest one.</summary>
            public int Place { get { return IsMixed ? Nearest(Unpack(Value)) : Mathf.Clamp(Value, 0, List.Length - 1); } }
            public bool IsStandard { get { return standard && !IsMixed && Place == 0; } }
            /// <summary>The colour picked, or null for the standard one.</summary>
            public Color? Picked { get { return IsMixed ? Unpack(Value) : IsStandard ? (Color?)null : List[Place]; } }
            public string Name { get { return IsMixed ? Hex(Unpack(Value)) : names[Place]; } }

            /// <summary>save = false while a slider is being dragged; call PlayerPrefs.Save afterwards.</summary>
            public void Mix(Color c, bool save = true) { Set(Pack(c), save); }
            public void Pick(int place) { Set((place % List.Length + List.Length) % List.Length, true); }
            internal void Set(int raw, bool save) { PlayerPrefs.SetInt(Slot(key), raw); if (save) PlayerPrefs.Save(); }

            int Nearest(Color c)
            {
                int best = standard ? 1 : 0;
                for (int i = best + 1; i < List.Length; i++) if (Apart(List[i], c) < Apart(List[best], c)) best = i;
                return best;
            }
            static int Pack(Color c) { Color32 k = c; return Mixed | k.r << 16 | k.g << 8 | k.b; }
            static Color Unpack(int v) { return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255); }
        }

        public static string Hex(Color c) { Color32 k = c; return "#" + k.r.ToString("X2") + k.g.ToString("X2") + k.b.ToString("X2"); }
        public static bool TryHex(string s, out Color c)
        {
            c = Color.white;
            s = (s ?? "").Trim().TrimStart('#');
            if (s.Length != 6 || !int.TryParse(s, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out int v)) return false;
            c = new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
            return true;
        }
        static float Apart(Color a, Color b) { float r = a.r - b.r, g = a.g - b.g, l = a.b - b.b; return Mathf.Sqrt(r * r + g * g + l * l); }
        public static float Light(Color c) { return c.r * .3f + c.g * .59f + c.b * .11f; }

        public static readonly Paint Jersey = new Paint("LacrosseTeamColor", "TEAM COLOR", ColorNames, Colors, 0, false);
        public static readonly Paint Rival = new Paint("LacrosseRivalColor", "RIVAL COLOR", ColorNames, Colors, 1, false);

        /// <summary>Place of your colour in the list. The season gives each opponent one of the others.</summary>
        public static int TeamColor { get { return Jersey.Place; } }

        public static readonly string[] SkinNames = { "TONE 1", "TONE 2", "TONE 3", "TONE 4", "TONE 5", "TONE 6", "TONE 7", "TONE 8" };
        public static readonly Color[] SkinTones = {
            new Color32(240, 172, 135, 255), new Color32(250, 208, 178, 255), new Color32(224, 164, 116, 255), new Color32(201, 137, 92, 255),
            new Color32(172, 110, 70, 255), new Color32(139, 85, 54, 255), new Color32(106, 63, 41, 255), new Color32(77, 46, 33, 255) };
        public static readonly Paint Skin = new Paint("LacrosseSkin", "SKIN", SkinNames, SkinTones, 0, false);

        /// <summary>Every piece your team's gear and stick come apart into. The names are in the saved keys, so do not change them.</summary>
        public enum Gear
        {
            Helmet, Cage, Shorts, Socks, Gloves, Pads, Cleats, StickHead, StickShaft,
            HelmetPanel, HelmetTrim, GloveBack, GloveCuff, PadTrim, CleatStripe, CleatSole,
            StickString, StickString2, StickString3, StickLace, StickMesh, StickTape, StickEnd,
            JerseyShoulder, JerseyTrim, JerseyNumber, JerseyOutline
        }
        public static readonly string[] GearColorNames = { "STANDARD", "WHITE", "SILVER", "BLACK", "NAVY", "BLUE", "ORANGE", "RED", "GREEN", "PURPLE", "GOLD", "TEAL", "PINK" };
        static readonly Color[] GearPalette = {
            Color.clear, new Color(0.93f, 0.92f, 0.94f), new Color(0.66f, 0.68f, 0.72f), new Color(0.13f, 0.13f, 0.16f), new Color(0.11f, 0.16f, 0.36f),
            new Color(0.15f, 0.45f, 0.95f), new Color(1.0f, 0.5f, 0.1f), new Color(0.85f, 0.13f, 0.16f), new Color(0.1f, 0.6f, 0.3f),
            new Color(0.5f, 0.22f, 0.75f), new Color(0.95f, 0.75f, 0.1f), new Color(0.05f, 0.65f, 0.7f), new Color(0.95f, 0.36f, 0.62f) };

        static readonly string[] GearLabels = {
            "SHELL", "FACE MASK", "SHORTS", "SOCKS", "GLOVE FINGERS", "ELBOW PAD", "CLEATS", "HEAD", "SHAFT",
            "PANELS", "TRIM AND CLIPS", "GLOVE BACK", "GLOVE CUFF, THUMB", "ELBOW CAP, TRIM", "CLEAT STRIPE", "CLEAT SOLE, TONGUE",
            "TOP SHOOTER", "MIDDLE SHOOTER", "LOW SHOOTER", "SIDEWALL STRING", "MESH", "GRIP TAPE", "BUTT END",
            "SHOULDERS", "COLLAR AND CUFFS", "NUMBER AND NAMES", "NUMBER OUTLINE" };
        static readonly Paint[] gear = MakeGear();
        static Paint[] MakeGear()
        {
            var p = new Paint[GearLabels.Length];
            for (int i = 0; i < p.Length; i++) p[i] = new Paint("LacrosseGear" + (Gear)i, GearLabels[i], GearColorNames, GearPalette, 0, true);
            return p;
        }
        public static Paint Of(Gear g) { return gear[(int)g]; }

        /// <summary>The piece this one goes along with while it has no colour of its own, or itself.</summary>
        public static Gear Leader(Gear g)
        {
            switch (g)
            {
                case Gear.HelmetPanel: case Gear.HelmetTrim: return Gear.Helmet;
                case Gear.GloveBack: case Gear.GloveCuff: return Gear.Gloves;
                case Gear.PadTrim: return Gear.Pads;
                case Gear.CleatStripe: return Gear.Cleats;
                case Gear.StickString2: case Gear.StickString3: return Gear.StickString;
                default: return g;
            }
        }
        /// <summary>The colour picked for a piece, its own or its leader's; null for the standard one.</summary>
        public static Color? GearColor(Gear g) { return Of(g).Picked ?? Of(Leader(g)).Picked; }

        /// <summary>The pieces that belong together. The stick is the last group; the stick and player painters count on that.</summary>
        public static readonly Gear[][] Groups = {
            new[] { Gear.JerseyShoulder, Gear.JerseyTrim, Gear.JerseyNumber, Gear.JerseyOutline },
            new[] { Gear.Helmet, Gear.HelmetPanel, Gear.HelmetTrim, Gear.Cage },
            new[] { Gear.Gloves, Gear.GloveBack, Gear.GloveCuff },
            new[] { Gear.Pads, Gear.PadTrim },
            new[] { Gear.Shorts, Gear.Socks },
            new[] { Gear.Cleats, Gear.CleatStripe, Gear.CleatSole },
            new[] { Gear.StickHead, Gear.StickShaft, Gear.StickString, Gear.StickString2, Gear.StickString3, Gear.StickLace, Gear.StickMesh, Gear.StickTape, Gear.StickEnd } };

        /// <summary>The rows of the GEAR tab and what each one opens. Only the menu uses these: every piece of Groups, in lists of about the same length.</summary>
        public static readonly string[] MenuGroupNames = { "JERSEY", "HELMET", "GLOVES & ELBOW PADS", "SHORTS, SOCKS & CLEATS", "STICK", "STRINGING" };
        public static readonly Gear[][] MenuGroups = {
            Groups[0],
            Groups[1],
            new[] { Gear.Gloves, Gear.GloveBack, Gear.GloveCuff, Gear.Pads, Gear.PadTrim },
            new[] { Gear.Shorts, Gear.Socks, Gear.Cleats, Gear.CleatStripe, Gear.CleatSole },
            new[] { Gear.StickHead, Gear.StickShaft, Gear.StickTape, Gear.StickEnd },
            new[] { Gear.StickString, Gear.StickString2, Gear.StickString3, Gear.StickLace, Gear.StickMesh } };

        /// <summary>Back to standard: one row of the GEAR tab, or everything.</summary>
        public static void ResetGear(int menuGroup = -1)
        {
            for (int i = 0; i < MenuGroups.Length; i++)
                if (menuGroup < 0 || menuGroup == i) foreach (var g in MenuGroups[i]) Of(g).Set(0, false);
            PlayerPrefs.Save();
        }

        /// <summary>Changes whenever anything you can see on your player does.</summary>
        internal static string Signature
        {
            get
            {
                var b = new StringBuilder();
                b.Append(Jersey.Value).Append(',').Append(Skin.Value).Append(',').Append(HomeName).Append(',').Append(LastName).Append(',').Append(Number);
                foreach (var p in gear) b.Append(',').Append(p.Value);
                return b.ToString();
            }
        }

        // ---------------------------------------------------------------- the two teams

        public static Color Home { get { return Jersey.Picked.Value; } }
        /// <summary>The other team. Never the same colour as yours.</summary>
        public static Color Away
        {
            get
            {
                Color home = Home;
                if (Season.InGame) return Clear(Colors[Season.CurrentOpponentColor], Season.CurrentOpponentColor);
                if (!Jersey.IsMixed && !Rival.IsMixed) return Colors[Rival.Place == TeamColor ? (TeamColor + 1) % Colors.Length : Rival.Place];
                return Clear(Rival.Picked.Value, Rival.Place);

                Color Clear(Color c, int place)
                {
                    if (!Jersey.IsMixed && !Rival.IsMixed) return c;
                    for (int i = 1; i <= Colors.Length && Apart(c, home) < .35f; i++) c = Colors[(place + i) % Colors.Length];
                    return c;
                }
            }
        }
        public static string AwayName { get { return Season.InGame ? TeamNames[Season.CurrentOpponentName] : HomeName != "ORANGE" && TeamName == 0 ? "ORANGE" : "RIVALS"; } }
        public static string Name(int team) { return team == 0 ? HomeName : AwayName; }
        public static string PlayerTag { get { return "#" + Number + " " + LastName; } }
    }
}
