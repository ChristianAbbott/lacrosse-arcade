using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// A short saved season: five games, then a title game if you won at least three. Quitting a game part-way doesn't count it.
    /// </summary>
    public static class Season
    {
        public const int Games = 5, WinsForTitle = 3;
        const string Key = "LacrosseSeason";

        static int Get(string name) { return PlayerPrefs.GetInt(Key + name, 0); }
        static void Set(string name, int v) { PlayerPrefs.SetInt(Key + name, v); }

        public static bool Started { get { return Get("Started") == 1; } }
        public static int Played { get { return Get("Played"); } }
        public static int Wins { get { return Get("Wins"); } }
        public static int Losses { get { return Played - Wins; } }
        public static bool Champion { get { return Get("Champion") == 1; } }
        public static int Size { get { return Mathf.Clamp(Get("Size"), 3, 6); } }
        public static bool TitleGame { get { return Played == Games && Wins >= WinsForTitle; } }
        public static bool Over { get { return Played > Games || (Played == Games && Wins < WinsForTitle); } }

        /// <summary>Set while a season match is on the field.</summary>
        public static bool InGame { get { return Get("InGame") == 1; } set { Set("InGame", value ? 1 : 0); } }

        public static void New(int teamSize)
        {
            Set("Started", 1); Set("Played", 0); Set("Wins", 0); Set("Champion", 0); Set("Size", teamSize); Set("InGame", 0);
            PlayerPrefs.Save();
        }

        // opponents: the other team names in order (the title game is a rematch with the first), each in a colour that isn't yours
        public static int OpponentName
        {
            get
            {
                int n = TeamSetup.TeamNames.Length;
                return (TeamSetup.TeamName + 1 + Mathf.Min(Played, Games) % Games) % n;
            }
        }

        public static int OpponentColor
        {
            get
            {
                int n = TeamSetup.ColorNames.Length;
                return (TeamSetup.TeamColor + 1 + Mathf.Min(Played, Games) % Games) % n;
            }
        }

        /// <summary>Fix the opponent for the game about to be played, so it stays the same on the results screen.</summary>
        public static void StartGame()
        {
            Set("OppName", OpponentName);
            Set("OppColor", OpponentColor);
            InGame = true;
            PlayerPrefs.Save();
        }

        public static int CurrentOpponentName { get { return Get("OppName"); } }
        public static int CurrentOpponentColor { get { return Get("OppColor"); } }

        public static void Record(bool won)
        {
            if (Over) return;
            if (TitleGame && won) Set("Champion", 1);
            if (won) Set("Wins", Wins + 1);
            Set("Played", Played + 1);
            PlayerPrefs.Save();
        }

        public static string Status
        {
            get
            {
                if (!Started) return "no season yet";
                if (Champion) return "CHAMPIONS!   " + Wins + " - " + Losses;
                if (Over) return "season over   " + Wins + " - " + Losses;
                if (TitleGame) return "you made the title game!   " + Wins + " - " + Losses;
                return "record " + Wins + " - " + Losses + "   (win " + WinsForTitle + " of " + Games + " to reach the title game)";
            }
        }
    }
}
