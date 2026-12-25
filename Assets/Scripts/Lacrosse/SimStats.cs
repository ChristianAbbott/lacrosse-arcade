using System.Text;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Counters for the bot-vs-bot simulation mode. Static so any system can report an event with one line.
    /// Collected in every match (not practice); in the bot-vs-bot sim the per-game and run summaries go to the Console and to sim_stats.txt.
    /// Index 0 = blue, 1 = orange.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SimStats
    {
        public class Team
        {
            public int passes, overAndBacks, clearsTried, clearsOk, goals, twoPointers, shots, shotsOnArc, saves, turnovers, shotClockViolations, possessions, shotEnds, penalties, setsRun, setsDone, hits, knockdowns, creasePushes;
            public float possTime;
            public int endGoal, endSaved, endIron, endWide, endShort; // where each shot ended up
            public int playVCut, playBackdoor, playClearOut, playShots; // playShots: shots taken within 6 s of a play starting
        }

        public static Team[] t = { new Team(), new Team() };   // this game
        public static Team[] run = { new Team(), new Team() }; // whole run (all games so far)
        public static int games, blueWins, orangeWins, overtimeGames;
        static float[] lastPlayAt = { -99f, -99f };
        static float possStart = -1f;
        static int possOf = -1;
        static bool possShot; // the team with the ball has shot since it last held it

        public static string FilePath { get { return System.IO.Path.Combine(Application.persistentDataPath, "sim_stats.txt"); } }

        public static void ResetRun()
        {
            run = new[] { new Team(), new Team() };
            games = blueWins = orangeWins = overtimeGames = 0;
            ResetGame();
        }

        public static void ResetGame()
        {
            t = new[] { new Team(), new Team() };
            lastPlayAt = new[] { -99f, -99f };
            possStart = -1f;
            possOf = -1;
            possShot = false;
            liveShot = -1;
        }

        // ---- shot outcomes: one shot is followed until it scores, is caught, or the play moves on ----
        static int liveShot = -1;
        static bool liveIron, liveWide;

        public static void ShotTouchedIron() { if (liveShot >= 0) liveIron = true; }
        public static void ShotPassedGoal() { if (liveShot >= 0) liveWide = true; }

        /// <summary>The shot is over without a goal or a catch by the keeper.</summary>
        public static void ShotEnded()
        {
            if (liveShot < 0) return;
            if (liveIron) t[liveShot].endIron++;
            else if (liveWide) t[liveShot].endWide++;
            else t[liveShot].endShort++;
            liveShot = -1;
        }

        static bool On { get { return !LacrosseMatch.Practice; } }

        /// <summary>After a goal or restart: the next pickup starts a fresh possession rather than counting as a turnover.</summary>
        public static void EndPossession()
        {
            if (possOf >= 0) t[possOf].possTime += Time.time - possStart;
            possOf = -1;
            possShot = false;
        }

        public static void Shot(int team, bool fromArc)
        {
            if (!On) return;
            ShotEnded();
            liveShot = team;
            if (team == possOf) possShot = true;
            liveIron = liveWide = false;
            t[team].shots++;
            if (fromArc) t[team].shotsOnArc++;
            if (Time.time - lastPlayAt[team] < 6f) t[team].playShots++;
        }

        public static void Goal(int team, bool two) { if (!On) return; if (liveShot == team) { t[team].endGoal++; liveShot = -1; } t[team].goals += two ? 2 : 1; if (two) t[team].twoPointers++; }
        public static void Pass(int team) { if (On) t[team].passes++; }
        public static void OverAndBack(int team) { if (On) t[team].overAndBacks++; }
        /// <summary>A playbook set was started, or run all the way to its last step.</summary>
        public static void SetPlay(int team, bool done) { if (!On) return; if (done) t[team].setsDone++; else { t[team].setsRun++; lastPlayAt[team] = Time.time; } }
        public static void Penalty(int team) { if (On) t[team].penalties++; }

        // counted for the team it happened to
        public static void Hit(int team) { if (On) t[team].hits++; }
        public static void Knockdown(int team) { if (On) t[team].knockdowns++; }
        public static void CreasePush(int team) { if (On) t[team].creasePushes++; }

        static int clearTeam = -1;
        /// <summary>A goalie threw the ball: a clear attempt. It succeeds if a teammate (not the goalie) ends up holding it.</summary>
        public static void ClearThrown(int team) { if (!On) return; t[team].clearsTried++; clearTeam = team; }
        public static void ResolveClear(Athlete holder)
        {
            if (!On || clearTeam < 0 || holder == null) return;
            if (holder.team == clearTeam && !holder.isGoalie) t[clearTeam].clearsOk++;
            if (!(holder.team == clearTeam && holder.isGoalie)) clearTeam = -1;
        }

        public static void Save(int goalieTeam)
        {
            if (!On) return;
            t[goalieTeam].saves++;
            if (liveShot >= 0 && liveShot != goalieTeam) { t[liveShot].endSaved++; liveShot = -1; }
        }
        public static void ShotClock(int team) { if (On) t[team].shotClockViolations++; }

        public static void Play(int team, OffenseBrain.Kind k)
        {
            if (!On) return;
            lastPlayAt[team] = Time.time;
            if (k == OffenseBrain.Kind.VCut) t[team].playVCut++;
            else if (k == OffenseBrain.Kind.Backdoor) t[team].playBackdoor++;
            else if (k == OffenseBrain.Kind.ClearOut) t[team].playClearOut++;
        }

        /// <summary>
        /// Call every frame with the ball holder's team (or -1). Counts possessions, lengths and turnovers.
        /// Losing the ball after a shot (a save or a missed shot the other team picks up) is not a turnover.
        /// </summary>
        public static void Possession(int holderTeam)
        {
            if (!On || holderTeam < 0) return;
            if (holderTeam == possOf) { possShot = false; return; } // still (or again) ours: an earlier shot no longer matters
            if (possOf >= 0)
            {
                if (possShot) t[possOf].shotEnds++;
                else t[possOf].turnovers++;
                t[possOf].possTime += Time.time - possStart;
            }
            possOf = holderTeam;
            possShot = false;
            possStart = Time.time;
            t[holderTeam].possessions++;
        }

        public static void EndGame(int blue, int orange, bool overtime)
        {
            if (!On) return;
            if (possOf >= 0) { t[possOf].possTime += Time.time - possStart; possStart = Time.time; }
            ShotEnded();
            games++;
            if (blue > orange) blueWins++; else orangeWins++;
            if (overtime) overtimeGames++;
            for (int i = 0; i < 2; i++) Add(run[i], t[i]);
            string s = "[Sim] Game " + games + ": BLUE " + blue + " - " + orange + " ORANGE" + (overtime ? " (OT)" : "") + "\n" + Table(t, 1);
            Debug.Log(s);
            Append(s);
        }

        static void Add(Team a, Team b)
        {
            a.passes += b.passes; a.overAndBacks += b.overAndBacks; a.clearsTried += b.clearsTried; a.clearsOk += b.clearsOk; a.goals += b.goals; a.twoPointers += b.twoPointers; a.shots += b.shots; a.shotsOnArc += b.shotsOnArc; a.saves += b.saves;
            a.turnovers += b.turnovers; a.shotClockViolations += b.shotClockViolations; a.possessions += b.possessions; a.shotEnds += b.shotEnds; a.penalties += b.penalties; a.setsRun += b.setsRun; a.setsDone += b.setsDone; a.possTime += b.possTime;
            a.playVCut += b.playVCut; a.playBackdoor += b.playBackdoor; a.playClearOut += b.playClearOut; a.playShots += b.playShots;
            a.hits += b.hits; a.knockdowns += b.knockdowns; a.creasePushes += b.creasePushes;
            a.endGoal += b.endGoal; a.endSaved += b.endSaved; a.endIron += b.endIron; a.endWide += b.endWide; a.endShort += b.endShort;
        }

        public static string RunSummary()
        {
            return "[Sim] RUN TOTAL after " + games + " games (blue wins " + blueWins + ", orange wins " + orangeWins + ", OT games " + overtimeGames + ")\n" + Table(run, Mathf.Max(1, games));
        }

        public static void LogRun()
        {
            string s = RunSummary();
            Debug.Log(s);
            Append(s);
        }

        /// <summary>Per-game table (div = number of games to average over).</summary>
        public static string Table(Team[] x, int div)
        {
            var sb = new StringBuilder();
            string tag = div > 1 ? " (per game)" : "";
            Row(sb, "stat" + tag, "BLUE", "ORANGE");
            Row(sb, "goals", F(x[0].goals, div), F(x[1].goals, div));
            Row(sb, "  two-pointers", F(x[0].twoPointers, div), F(x[1].twoPointers, div));
            Row(sb, "shots", F(x[0].shots, div), F(x[1].shots, div));
            Row(sb, "  from outside the arch", F(x[0].shotsOnArc, div), F(x[1].shotsOnArc, div));
            Row(sb, "  shooting %", Pct(x[0].goals, x[0].shots), Pct(x[1].goals, x[1].shots));
            Row(sb, "  ended: goal / caught", x[0].endGoal + "/" + x[0].endSaved, x[1].endGoal + "/" + x[1].endSaved);
            Row(sb, "  ended: off keeper or pipe", F(x[0].endIron, div), F(x[1].endIron, div));
            Row(sb, "  ended: wide or high", F(x[0].endWide, div), F(x[1].endWide, div));
            Row(sb, "  ended: blocked or short", F(x[0].endShort, div), F(x[1].endShort, div));
            Row(sb, "saves (by this team's goalie)", F(x[0].saves, div), F(x[1].saves, div));
            Row(sb, "possessions", F(x[0].possessions, div), F(x[1].possessions, div));
            Row(sb, "  avg possession (s)", Avg(x[0].possTime, x[0].possessions), Avg(x[1].possTime, x[1].possessions));
            Row(sb, "passes per possession", Avg(x[0].passes, x[0].possessions), Avg(x[1].passes, x[1].possessions));
            Row(sb, "turnovers (lost without a shot)", F(x[0].turnovers, div), F(x[1].turnovers, div));
            Row(sb, "lost after a shot (save or miss)", F(x[0].shotEnds, div), F(x[1].shotEnds, div));
            Row(sb, "penalties (committed)", F(x[0].penalties, div), F(x[1].penalties, div));
            Row(sb, "body hits taken: stood / went down", F(x[0].hits, div) + "/" + F(x[0].knockdowns, div), F(x[1].hits, div) + "/" + F(x[1].knockdowns, div));
            Row(sb, "pushed into the crease", F(x[0].creasePushes, div), F(x[1].creasePushes, div));
            Row(sb, "clears: completed / tried", x[0].clearsOk + "/" + x[0].clearsTried, x[1].clearsOk + "/" + x[1].clearsTried);
            Row(sb, "over-and-back violations", F(x[0].overAndBacks, div), F(x[1].overAndBacks, div));
            Row(sb, "shot clock violations", F(x[0].shotClockViolations, div), F(x[1].shotClockViolations, div));
            Row(sb, "plays: v-cut / backdoor / clear-out", x[0].playVCut + "/" + x[0].playBackdoor + "/" + x[0].playClearOut, x[1].playVCut + "/" + x[1].playBackdoor + "/" + x[1].playClearOut);
            Row(sb, "set plays: started / finished", x[0].setsRun + "/" + x[0].setsDone, x[1].setsRun + "/" + x[1].setsDone);
            int p0 = x[0].playVCut + x[0].playBackdoor + x[0].playClearOut + x[0].setsRun, p1 = x[1].playVCut + x[1].playBackdoor + x[1].playClearOut + x[1].setsRun;
            Row(sb, "  shots within 6 s of a play", Pct(x[0].playShots, p0), Pct(x[1].playShots, p1));
            return sb.ToString();
        }

        static void Row(StringBuilder sb, string a, string b, string c) { sb.Append("  ").Append(a.PadRight(36)).Append(b.PadRight(10)).Append(c).Append('\n'); }
        static string F(int v, int div) { return div <= 1 ? v.ToString() : ((float)v / div).ToString("F1"); }
        static string Pct(int a, int b) { return b <= 0 ? "-" : (100f * a / b).ToString("F0") + "%"; }
        static string Avg(float sum, int n) { return n <= 0 ? "-" : (sum / n).ToString("F1"); }

        static void Append(string s)
        {
            try { System.IO.File.AppendAllText(FilePath, System.DateTime.Now.ToString("s") + "  " + s + "\n"); }
            catch (System.Exception) { /* logging to a file is best-effort */ }
        }
    }
}
