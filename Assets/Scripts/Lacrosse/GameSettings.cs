using UnityEngine;

namespace Crosse
{
    /// <summary>Player options from the SETTINGS screen, saved in PlayerPrefs.</summary>
    public static class GameSettings
    {
        public static readonly string[] DifficultyNames = { "ROOKIE", "PRO", "ALL-STAR" };
        static readonly float[] BotSkills = { 0.35f, 0.6f, 0.85f };
        public static readonly string[] LengthNames = { "2 x 1:30", "2 x 3:00", "2 x 4:00" };
        static readonly float[] Lengths = { 90f, 180f, 240f };
        public static readonly string[] TurnNames = { "SLOW", "NORMAL", "FAST" };
        static readonly float[] TurnRates = { 90f, 150f, 220f };
        public static readonly string[] VolumeNames = { "OFF", "25%", "50%", "75%", "100%" };

        static int Read(string key, int def, int count) { return Mathf.Clamp(PlayerPrefs.GetInt(key, def), 0, count - 1); }
        static void Write(string key, int v, int count) { PlayerPrefs.SetInt(key, (v % count + count) % count); PlayerPrefs.Save(); }

        public static int Difficulty { get { return Read("LacrosseDifficulty", 1, 3); } set { Write("LacrosseDifficulty", value, 3); } }
        public static int Length { get { return Read("LacrosseLength", 1, 3); } set { Write("LacrosseLength", value, 3); } }
        public static int TurnSpeed { get { return Read("LacrosseTurnSpeed", 1, 3); } set { Write("LacrosseTurnSpeed", value, 3); } }
        public static int Volume { get { return Read("LacrosseVolume", 4, 5); } set { Write("LacrosseVolume", value, 5); ApplyVolume(); } }
        public static bool InvertCamera { get { return PlayerPrefs.GetInt("LacrosseInvertCam", 0) == 1; } set { Write("LacrosseInvertCam", value ? 1 : 0, 2); } }
        /// <summary>The camera turns toward the ball by itself. Off: only the right stick turns it.</summary>
        public static bool FollowCamera { get { return PlayerPrefs.GetInt("LacrosseFollowCam", 0) == 1; } set { Write("LacrosseFollowCam", value ? 1 : 0, 2); } }
        public static bool ScreenShake { get { return PlayerPrefs.GetInt("LacrosseShake", 1) == 1; } set { Write("LacrosseShake", value ? 1 : 0, 2); } }

        /// <summary>After you pass: false = control follows the ball to your receiver, true = you stay with your player and play off ball.</summary>
        public static bool StayOffBall { get { return PlayerPrefs.GetInt("LacrosseStayAfterPass", 1) == 1; } set { Write("LacrosseStayAfterPass", value ? 1 : 0, 2); } }

        public static bool Penalties { get { return PlayerPrefs.GetInt("LacrossePenalties", 1) == 1; } set { Write("LacrossePenalties", value ? 1 : 0, 2); } }

        /// <summary>Slow-motion replays of goals and penalties.</summary>
        public static bool Replays { get { return PlayerPrefs.GetInt("LacrosseReplays", 1) == 1; } set { Write("LacrosseReplays", value ? 1 : 0, 2); } }

        /// <summary>SOLO: you are one player all game, seen from close behind. TEAM (off): you can switch players.</summary>
        public static bool Solo { get { return PlayerPrefs.GetInt("LacrosseSolo", 0) == 1; } set { Write("LacrosseSolo", value ? 1 : 0, 2); } }

        public static float BotSkill { get { return BotSkills[Difficulty]; } }
        public static float HalfSeconds { get { return Lengths[Length]; } }
        public static float TurnRate { get { return TurnRates[TurnSpeed] * (InvertCamera ? -1f : 1f); } }
        public static void ApplyVolume() { AudioListener.volume = Volume / 4f; }
    }

    /// <summary>Your team and your player from the TEAM &amp; PLAYER screen. Names come from lists so a controller can pick them.</summary>
    public static class TeamSetup
    {
        public static readonly string[] TeamNames = { "BLUE", "RIPTIDE", "IRONCLADS", "TIMBERWOLVES", "COMETS", "OUTLAWS", "SENTINELS", "VIPERS" };
        public static readonly string[] PlayerNames = { "ROOKIE", "ACE", "DUKE", "BLAZE", "TANK", "SNIPER", "GHOST", "CAPTAIN" };
        public static readonly string[] ColorNames = { "BLUE", "ORANGE", "RED", "GREEN", "PURPLE", "GOLD", "BLACK", "TEAL" };
        static readonly Color[] Colors = {
            new Color(0.15f, 0.45f, 0.95f), new Color(1.0f, 0.5f, 0.1f), new Color(0.85f, 0.13f, 0.16f), new Color(0.1f, 0.6f, 0.3f),
            new Color(0.5f, 0.22f, 0.75f), new Color(0.95f, 0.75f, 0.1f), new Color(0.24f, 0.24f, 0.28f), new Color(0.05f, 0.65f, 0.7f) };

        // ---- a guest in an online game sees the host's teams, not their own
        static readonly System.Collections.Generic.Dictionary<string, int> borrowed = new System.Collections.Generic.Dictionary<string, int>();

        static string[] SharedKeys
        {
            get
            {
                var keys = new System.Collections.Generic.List<string> { "LacrosseTeamName", "LacrossePlayerName", "LacrosseTeamColor", "LacrosseRivalColor", "LacrosseNumber", "LacrosseBuild" };
                foreach (Gear g in System.Enum.GetValues(typeof(Gear))) keys.Add("LacrosseGear" + g);
                return keys.ToArray();
            }
        }

        /// <summary>The host's choices, to send to the guests.</summary>
        internal static int[] Lend()
        {
            return new[] { TeamName, PlayerName, TeamColor, RivalColor, Number, Build, GearChoice(Gear.Helmet), GearChoice(Gear.Cage), GearChoice(Gear.Shorts), GearChoice(Gear.Socks),
                           GearChoice(Gear.Gloves), GearChoice(Gear.Pads), GearChoice(Gear.Cleats), GearChoice(Gear.StickHead), GearChoice(Gear.StickShaft) };
        }

        /// <summary>Use these instead of the saved ones until told otherwise (null = your own again).</summary>
        internal static void Borrow(int[] v)
        {
            borrowed.Clear();
            if (v == null) return;
            var keys = SharedKeys;
            for (int i = 0; i < keys.Length && i < v.Length; i++) borrowed[keys[i]] = v[i];
        }

        static int Read(string key, int def, int count) { return Mathf.Clamp(borrowed.TryGetValue(key, out int b) ? b : PlayerPrefs.GetInt(key, def), 0, count - 1); }
        static void Write(string key, int v, int count) { PlayerPrefs.SetInt(key, (v % count + count) % count); PlayerPrefs.Save(); }

        public static int TeamName { get { return Read("LacrosseTeamName", 0, TeamNames.Length); } set { Write("LacrosseTeamName", value, TeamNames.Length); } }
        public static int PlayerName { get { return Read("LacrossePlayerName", 0, PlayerNames.Length); } set { Write("LacrossePlayerName", value, PlayerNames.Length); } }
        public static int TeamColor { get { return Read("LacrosseTeamColor", 0, Colors.Length); } set { Write("LacrosseTeamColor", value, Colors.Length); } }
        public static int RivalColor { get { return Read("LacrosseRivalColor", 1, Colors.Length); } set { Write("LacrosseRivalColor", value, Colors.Length); } }
        public static int Number { get { return Read("LacrosseNumber", 7, 100); } set { Write("LacrosseNumber", value, 100); } }
        public static bool LeftHanded { get { return PlayerPrefs.GetInt("LacrosseLefty", 0) == 1; } set { Write("LacrosseLefty", value ? 1 : 0, 2); } }

        public static readonly string[] BuildNames = { "BALANCED", "SPEEDSTER", "SHOOTER", "DEFENDER" };
        public static readonly string[] BuildNotes = { "No strengths, no weaknesses.", "Faster on foot, a softer shot.", "Harder, truer shot, a step slower.", "Better checks and shuffle, a wilder shot." };
        public static int Build { get { return Read("LacrosseBuild", 0, BuildNames.Length); } set { Write("LacrosseBuild", value, BuildNames.Length); } }

        // ---- gear colours (your team only). 0 = STANDARD, the colour the model was made with.
        public enum Gear { Helmet, Cage, Shorts, Socks, Gloves, Pads, Cleats, StickHead, StickShaft }
        public static readonly string[] GearNames = { "HELMET", "FACE MASK", "SHORTS", "SOCKS", "GLOVES", "PADS", "CLEATS", "STICK HEAD", "STICK SHAFT" };
        public static readonly string[] GearColorNames = { "STANDARD", "WHITE", "SILVER", "BLACK", "NAVY", "BLUE", "ORANGE", "RED", "GREEN", "PURPLE", "GOLD", "TEAL", "PINK" };
        static readonly Color[] GearPalette = {
            Color.clear, new Color(0.93f, 0.92f, 0.94f), new Color(0.66f, 0.68f, 0.72f), new Color(0.13f, 0.13f, 0.16f), new Color(0.11f, 0.16f, 0.36f),
            new Color(0.15f, 0.45f, 0.95f), new Color(1.0f, 0.5f, 0.1f), new Color(0.85f, 0.13f, 0.16f), new Color(0.1f, 0.6f, 0.3f),
            new Color(0.5f, 0.22f, 0.75f), new Color(0.95f, 0.75f, 0.1f), new Color(0.05f, 0.65f, 0.7f), new Color(0.95f, 0.36f, 0.62f) };

        public static int GearChoice(Gear g) { return Read("LacrosseGear" + g, 0, GearPalette.Length); }
        public static void SetGearChoice(Gear g, int v) { Write("LacrosseGear" + g, v, GearPalette.Length); }
        /// <summary>The colour picked for a piece of gear, or null for the standard one.</summary>
        public static Color? GearColor(Gear g) { int i = GearChoice(g); return i == 0 ? (Color?)null : GearPalette[i]; }
        public static void ResetGear() { for (int i = 0; i < GearNames.Length; i++) SetGearChoice((Gear)i, 0); }

        public static Color Home { get { return Colors[TeamColor]; } }
        /// <summary>The other team. Never the same colour as yours.</summary>
        public static Color Away
        {
            get
            {
                if (Season.InGame) return Colors[Season.CurrentOpponentColor];
                return Colors[RivalColor == TeamColor ? (TeamColor + 1) % Colors.Length : RivalColor];
            }
        }
        public static string HomeName { get { return TeamNames[TeamName]; } }
        public static string AwayName { get { return Season.InGame ? TeamNames[Season.CurrentOpponentName] : TeamName == 0 ? "ORANGE" : "RIVALS"; } }
        public static string Name(int team) { return team == 0 ? HomeName : AwayName; }
        public static string PlayerTag { get { return "#" + Number + " " + PlayerNames[PlayerName]; } }
    }
}
