using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Who everybody is: skin, number and last name for each place on a team. Yours come from TEAM &amp; PLAYER; the rest are made up
    /// from the team's name, so a team keeps its players from game to game and online everyone sees the same ones. Looks only.
    /// </summary>
    public static class Roster
    {
        const int GoaliePlace = 6;
        static readonly string[] LastNames = {
            "MARTIN", "BROOKS", "HAYES", "OKAFOR", "SULLIVAN", "REYES", "WALSH", "CARTER", "NGUYEN", "FOSTER", "THOMPSON", "DIAZ",
            "BENNETT", "WASHINGTON", "KIM", "MURPHY", "JACOBS", "PATEL", "COLEMAN", "RHODES", "LYONS", "MORALES", "WHITE", "BISHOP",
            "GRANT", "TURNER", "SANTOS", "PRICE", "MCCOY", "HUNTER", "SILVA", "POWELL", "GREENE", "ROSS", "HILL", "CHEN" };

        static bool You(int team, int index, bool goalie) { return team == 0 && index == 0 && !goalie; }
        static int Place(int index, bool goalie) { return goalie ? GoaliePlace : index % GoaliePlace; }

        static int Seed(int team)
        {
            uint h = 2166136261;
            foreach (char c in TeamSetup.Name(team)) h = (h ^ c) * 16777619;
            return (int)((h ^ h >> 15) % 100000) + team * 31;
        }

        /// <summary>Everyone on a team gets a different tone from the list.</summary>
        public static Color Skin(int team, int index, bool goalie)
        {
            if (You(team, index, goalie)) return TeamSetup.Skin.Picked.Value;
            int n = TeamSetup.SkinTones.Length;
            return TeamSetup.SkinTones[(Seed(team) + Place(index, goalie) * 3) % n];
        }

        /// <summary>1 to 99, different for everyone on the team.</summary>
        public static int Number(int team, int index, bool goalie)
        {
            if (You(team, index, goalie)) return TeamSetup.Number;
            int n = 1 + (Seed(team) / 7 + Place(index, goalie) * 38) % 99;
            return team == 0 && n == TeamSetup.Number ? 1 + (n + 49) % 99 : n;
        }

        public static string LastName(int team, int index, bool goalie)
        {
            if (You(team, index, goalie)) return TeamSetup.LastName;
            return LastNames[(Seed(team) / 3 + Place(index, goalie) * 5) % LastNames.Length];
        }
    }
}
