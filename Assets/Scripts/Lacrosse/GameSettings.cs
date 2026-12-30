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

        /// <summary>The field under the lights (Art/Runtime/StadiumNight.cs). Looks only, so online everyone picks their own.</summary>
        public static bool NightGame { get { return PlayerPrefs.GetInt("LacrosseNight", 0) == 1; } set { Write("LacrosseNight", value ? 1 : 0, 2); } }

        /// <summary>SOLO: you are one player all game, seen from close behind. TEAM (off): you can switch players.</summary>
        public static bool Solo { get { return PlayerPrefs.GetInt("LacrosseSolo", 0) == 1; } set { Write("LacrosseSolo", value ? 1 : 0, 2); } }

        public static float BotSkill { get { return BotSkills[Difficulty]; } }
        public static float HalfSeconds { get { return Lengths[Length]; } }
        public static float TurnRate { get { return TurnRates[TurnSpeed] * (InvertCamera ? -1f : 1f); } }
        public static void ApplyVolume() { AudioListener.volume = Volume / 4f; }
    }
}
