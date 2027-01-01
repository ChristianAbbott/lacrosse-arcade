using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Crosse
{
    /// <summary>Owns the whole match: builds the world, runs the clock and score, swaps human control, draws the HUD.</summary>
    public partial class LacrosseMatch : MonoBehaviour
    {
        // team size (field players per side, plus a goalie): 3v3 .. 6v6. The field grows with it.
        public const string SizePref = "LacrosseTeamSize";
        public static int TeamSize { get { return Online ? NetGame.Size : Mathf.Clamp(PlayerPrefs.GetInt(SizePref, 3), 3, 6); } }
        public static float HalfWid { get { return 19f + (TeamSize - 3) * 2.5f; } }   // 3v3: 38 m wide ... 6v6: 53 m wide
        public static float HalfLen { get { return 32f + (TeamSize - 3) * 2f; } }
        public static float GoalZ { get { return HalfLen - 7f; } }   // goal sits well in front of the end line so you can play behind the net      // goal sits well in front of the end boards so you can play behind the net
        public const float CreaseR = 2.74f;  // 9 ft crease radius
        const int WinScore = 7;

        public enum Phase { Countdown, Playing, GoalPause, GameOver, Penalty, Halftime } // Penalty: the whistle has gone, nobody is in the box yet

        public Phase phase = Phase.Countdown;
        public float phaseTimer = 3f;
        public float timeLeft;
        public bool overtime;
        /// <summary>1 or 2: a game is two halves, each GameSettings.HalfSeconds on the clock.</summary>
        public int half = 1;
        const float HalftimePause = 4f;
        public int[] score = new int[2];
        /// <summary>0..1, how sharp the bots are. Raise it for a harder game.</summary>
        public float botSkill = 0.6f;

        public readonly List<Athlete> athletes = new List<Athlete>();
        public Ball ball;
        public CameraRig cam;
        public Athlete controlled;
        float playStartedAt;
        [System.NonSerialized] public TeamDefense[] defense;
        [System.NonSerialized] public OffenseBrain[] offense;

        // ---- practice field: you and the goalie, a bot to guard at the other end (PracticeDefense.cs), no clock, no score limit ----
        public const string PracticePref = "LacrossePractice";
        public static bool Practice { get { return !Online && PlayerPrefs.GetInt(PracticePref, 0) == 1; } }
        /// <summary>Bot-vs-bot simulation: no human player, optional fast-forward, stats logged by SimStats.</summary>
        public const string SimPref = "LacrosseSim";
        public static bool Sim { get { return !Online && PlayerPrefs.GetInt(SimPref, 0) == 1 && !Practice; } }
        /// <summary>You are one player for the whole game, with a close camera. Off in practice and when bots play each other.</summary>
        public static bool Solo { get { return GameSettings.Solo && !Practice && !Sim && !Online; } }
        static LacrosseMatch running;
        /// <summary>A solo game is on right now (the main menu is not one).</summary>
        public static bool SoloNow { get { return running != null && Solo; } }
        /// <summary>After you pass, control goes with the ball.</summary>
        public bool FollowPass { get { return !Solo && !GameSettings.StayOffBall; } }
        const int SimGames = 10;
        static readonly float[] SimSpeeds = { 1f, 2f, 4f, 8f };
        int simSpeedIdx = 2;
        bool simDone;
        float simNextAt = -1f;
        int pGoals, pShots, pSaves;
        bool pWasShot;
        float pGoalieHoldAt = -1f, pLooseSince = -1f;
        bool pGoalieBall; // the tutorial is teaching defense: the goalie has the ball
        Athlete pPlayer, pGoalie;
        Drill drill; // tutorial or skills course, null in free practice and matches
        GameMenu menu;
        FaceOff faceOff;
        Replay replay;
        float replayAt = -1f; // when to show the goal or the penalty again, -1 = nothing to show
        bool recorded; // this game's result has been added to the season

        /// <summary>Set while the loading screen covers the field: no input, no clocks, no face-off.</summary>
        [System.NonSerialized] public bool Loading;
        /// <summary>The loading screen is gone: line up again so every timer starts now.</summary>
        public void BeginPlay()
        {
            Loading = false;
            if (Online) OnlineLoaded();
            if (Puppet) return; // the host says where everybody is
            if (Practice) PracticeReset(); else ResetKickoff();
        }

        public bool Paused { get { return (menu != null && menu.Blocking && !Online) || (replay != null && replay.Blocking); } }
        public bool Replaying { get { return replay != null && replay.Showing; } }
        public bool SimFinished { get { return Sim && simDone; } }
        public void RestartGame()
        {
            replay.Stop();
            if (Practice) { if (drill != null) drill.Restart(); pGoals = pShots = pSaves = dStops = dSaves = dGoals = 0; PracticeReset(); }
            else Restart();
        }

        /// <summary>Settings changed from the pause menu.</summary>
        public void ApplySettings()
        {
            if (!Sim) botSkill = Skill();
            cam.ApplyMode();
        }

        // the season's title game is played one notch harder
        static float Skill()
        {
            float s = GameSettings.BotSkill;
            return Season.InGame && Season.TitleGame ? Mathf.Min(0.95f, s + 0.2f) : s;
        }

        public int GroundBalls(int team)
        {
            int n = 0;
            foreach (var a in athletes) if (a.team == team) n += a.statGroundBalls;
            return n;
        }

        public string PlayerOfTheGame()
        {
            Athlete best = null;
            float bs = -1f;
            foreach (var a in athletes)
            {
                float s = a.statGoals * 3f + a.statAssists * 2f + a.statSaves + a.statGroundBalls * 0.5f;
                if (s > bs) { bs = s; best = a; }
            }
            if (best == null) return "-";
            string who = PersonName(best);
            if (who == null) who = !Online && best.team == 0 && best.index == 0 && !best.isGoalie ? TeamSetup.PlayerTag
                       : TeamSetup.Name(best.team) + (best.isGoalie ? " goalie" : " player " + (best.index + 1));
            return who + "   (" + best.statGoals + " G, " + best.statAssists + " A, " + best.statSaves + " SV, " + best.statGroundBalls + " GB)";
        }

        string banner = "GET READY";
        float bannerExpire = -1f; // when > 0 the banner fades out and disappears at that time
        string flashText = "";
        float flashUntil;

        // out-of-bounds restarts: only the awarded player may pick the ball up for a moment
        /// <summary>Radius of the two-point arch around each goal (PLL outdoor: 15 yd, about 13.7 m).</summary>
        public const float ArchR = 13.5f;

        public bool OutsideArch(Vector3 p, int shooterTeam)
        {
            Vector3 d = p - GoalPos(1 - shooterTeam);
            d.y = 0f;
            return d.magnitude > ArchR;
        }

        // shot clock (PLL style): keep attacking or lose the ball
        public const float ShotClockSecs = 30f;

        // bots work the ball: how many passes they make before they look to shoot (re-rolled every possession)
        public int passesThisPoss;
        public int wantPasses = 3;
        public void NotePass(int team) { if (team == possTeam || possTeam < 0) passesThisPoss++; SimStats.Pass(team); }

        /// <summary>A shot hit the goal frame or the goalie: the shot clock resets (once per shot).</summary>
        public void ShotHitIron(Ball b)
        {
            if (b.hitIron || b.lastKind != Ball.ThrowKind.Shot) return;
            b.hitIron = true;
            SimStats.ShotTouchedIron();
            shotClock = ShotClockSecs;
            passesThisPoss = 0;
            wantPasses = Random.Range(2, 5);
        }
        public float shotClock = ShotClockSecs;
        public int possTeam = -1;

        void UpdateShotClock()
        {
            if (Recouping) return;
            Athlete h = ball.holder;
            float dt = Time.deltaTime;
            if (h != null)
            {
                if (h.team != possTeam) { possTeam = h.team; shotClock = ShotClockSecs; passesThisPoss = 0; wantPasses = Random.Range(2, 5); }
                if (h.isGoalie) shotClock = ShotClockSecs; // a keeper clearing it has his own 4-second limit
                else shotClock -= dt;
            }
            else if (ball.lastKind == Ball.ThrowKind.Pass) shotClock -= dt;      // a pass in the air still counts
            else if (ball.lastKind == Ball.ThrowKind.Shot)
            {
                // a shot keeps the clock running until it hits the pipes or the goalie (ShotHitIron), is saved, or the other team gets the ball.
                // The clock can't run out while a shot is in the air.
                if (!ball.hitIron) shotClock = Mathf.Max(0.05f, shotClock - dt);
            }

            if (possTeam >= 0 && shotClock <= 0f)
            {
                Vector3 p = h != null ? h.Pos : ball.transform.position;
                Vector3 spot = new Vector3(Mathf.Clamp(p.x, -HalfWid + 1.2f, HalfWid - 1.2f), 0.4f, Mathf.Clamp(p.z, -HalfLen + 1.5f, HalfLen - 1.5f));
                Athlete other = NearestFieldPlayer(spot, 1 - possTeam);
                if (h != null) h.cantPickupUntil = Time.time + 1.5f;
                ball.ResetTo(spot);
                ballAward = other;
                StartRecoup();
                SimStats.ShotClock(possTeam);
                Flash("SHOT CLOCK - TURNOVER", 2.0f);
                Sfx.Play(Sfx.Foul);
                possTeam = -1;
                shotClock = ShotClockSecs;
            }
        }

        public Athlete ballAward;
        float awardUntil;

        // ---- dead-ball recoup: after a whistle everyone gets a moment to reset before the ball can be picked up
        public const float RecoupSecs = 2.0f;
        float recoupUntil;
        public bool Recouping { get { return Time.time < recoupUntil; } }
        /// <summary>Seconds until a dead ball may be picked up (0 = now).</summary>
        public float RecoupLeft { get { return Mathf.Max(0f, recoupUntil - Time.time); } }
        /// <summary>The ground ball scoops, shared by everyone. Null = the art is missing, and a player picks a ball up by standing near it.</summary>
        [System.NonSerialized] public GroundBallScoopV1 Scoops;
        void StartRecoup()
        {
            recoupUntil = Time.time + RecoupSecs;
            awardUntil = Time.time + RecoupSecs + 2.5f;
            nextOutCheck = Time.time + RecoupSecs + 1.5f;
        }

        // ---- over and back: once a team has the ball in its attacking half it may not throw it back over the midline
        readonly bool[] crossed = new bool[2];
        float obRelProg;
        /// <summary>True if a pass from 'from' to 'to' would send the ball back over the midline after this team crossed it.</summary>
        public bool PassWouldBeOverAndBack(int t, Vector3 from, Vector3 to)
        {
            if (!crossed[t]) return false;
            float dir = t == 0 ? 1f : -1f;
            return from.z * dir > 0.3f && to.z * dir < 0.8f;
        }

        void UpdateOverAndBack()
        {
            if (phase != Phase.Playing || Recouping) return;
            Athlete h = ball.holder;
            if (h != null)
            {
                if (h.isGoalie) { crossed[0] = crossed[1] = false; obRelProg = -99f; return; }
                crossed[1 - h.team] = false;
                float prog = h.Pos.z * h.AttackDir.z;
                if (prog > 0.8f) crossed[h.team] = true;
                else if (crossed[h.team] && prog < -0.4f) { OverAndBack(h.team, h); return; } // carried it back over the midline
                obRelProg = prog;
                return;
            }
            if (ball.lastKind == Ball.ThrowKind.Shot) { crossed[0] = crossed[1] = false; return; }
            if (ball.lastKind != Ball.ThrowKind.Pass || ball.lastThrower == null) return;
            int t = ball.lastThrower.team;
            if (!crossed[t] || obRelProg < 0.3f) return;
            if (ball.transform.position.z * ball.lastThrower.AttackDir.z < -0.3f) OverAndBack(t);
        }

        void OverAndBack(int t, Athlete carrier = null)
        {
            if (carrier != null) carrier.cantPickupUntil = Time.time + 1.5f;
            Vector3 p = ball.transform.position;
            Vector3 spot = new Vector3(Mathf.Clamp(p.x, -HalfWid + 1.5f, HalfWid - 1.5f), 0.4f, 0f);
            Athlete other = NearestFieldPlayer(spot, 1 - t);
            ball.ResetTo(spot);
            SetRestart(other);
            possTeam = -1;
            shotClock = ShotClockSecs;
            SimStats.OverAndBack(t);
            Sfx.Play(Sfx.Foul);
            Flash("OVER AND BACK - " + TeamSetup.Name(1 - t) + " BALL", 2.0f);
        }

        /// <summary>A carrier was knocked or leaned over the crease line: the other team gets the ball just outside it.</summary>
        public void PushedIntoCrease(Athlete carrier, Vector3 goal, Vector3 outward)
        {
            if (Practice || phase != Phase.Playing || Recouping || ball.holder != carrier) return;
            Vector3 spot = goal + outward * (CreaseR + 1.3f);
            spot.y = 0.4f;
            carrier.cantPickupUntil = Time.time + 1.5f;
            ball.ResetTo(spot);
            ballAward = NearestFieldPlayer(spot, 1 - carrier.team);
            StartRecoup();
            crossed[0] = crossed[1] = false;
            possTeam = -1;
            shotClock = ShotClockSecs;
            SimStats.CreasePush(carrier.team);
            Sfx.Play(Sfx.Foul);
            Flash("IN THE CREASE - " + TeamSetup.Name(1 - carrier.team) + " BALL", 2.0f);
        }

        float nextOutCheck;
        public bool AwardActive { get { return ballAward != null && Time.time < awardUntil && ball != null && ball.holder == null; } }
        public void ClearAward() { ballAward = null; }

        Athlete NearestFieldPlayer(Vector3 spot, int onlyTeam)
        {
            Athlete best = null;
            float bd = 1e9f;
            foreach (var a in athletes)
            {
                if (a.isGoalie || !a.hasStick || a.Out) continue;
                if (onlyTeam >= 0 && a.team != onlyTeam) continue;
                Vector3 d = a.Pos - spot;
                d.y = 0f;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = a; }
            }
            return best;
        }

        /// <summary>
        /// A pass that leaves the field is a turnover (nearest player of the other team gets it).
        /// A shot (or loose ball) that leaves goes to the nearest player at the end line on the side it went out.
        /// </summary>
        /// <summary>Restart: the player who gets the ball is put on the field right beside it, so he can't pick it up from outside the line and trigger another out-of-bounds.</summary>
        void PlaceAwardee(Athlete a, Vector3 spot)
        {
            if (a == null) return;
            Vector3 inward = new Vector3(-Mathf.Sign(spot.x) * 0.3f, 0f, -Mathf.Sign(spot.z) * 1.0f);
            Vector3 pos = spot + inward;
            pos.x = Mathf.Clamp(pos.x, -HalfWid + 1f, HalfWid - 1f);
            pos.z = Mathf.Clamp(pos.z, -HalfLen + 1f, HalfLen - 1f);
            pos.y = 0f;
            Vector3 face = new Vector3(0f, 0f, -Mathf.Sign(spot.z));
            // a restart on the midline (over and back) has no end line to step in from: stand behind the ball, facing the way you attack
            if (Mathf.Abs(spot.z) < 0.5f)
            {
                face = a.AttackDir;
                pos.z = spot.z - a.AttackDir.z;
            }
            a.Teleport(pos, face);
        }

        float deadBallSince = -1f;

        /// <summary>A ball lying in or against the net, where no field player may go and the keeper can't step, would stop the game: the keeper gets it.</summary>
        void KeeperPicksUpDeadBall()
        {
            int side = ball.transform.position.z > 0f ? 1 : 0;
            if (GoalPos(side).z * ball.transform.position.z < 0f) side = 1 - side;
            Vector3 d = ball.transform.position - GoalPos(side);
            d.y = 0f;
            bool dead = ball.holder == null && !AwardActive && !Recouping && d.magnitude < CreaseR + 0.3f && ball.Velocity.magnitude < 2f;
            if (!dead) { deadBallSince = -1f; return; }
            if (deadBallSince < 0f) deadBallSince = Time.time;
            if (Time.time - deadBallSince < 2.5f) return;
            deadBallSince = -1f;
            foreach (var a in athletes)
                if (a.isGoalie && a.team == side && a.hasStick) { SimStats.ShotEnded(); ball.Pickup(a); return; }
        }

        void CheckOutOfBounds()
        {
            if (phase != Phase.Playing || Time.time < nextOutCheck) return;

            // a carrier who steps over the line: dead ball, the other team gets it
            Athlete carrier = ball.holder;
            if (carrier != null)
            {
                Vector3 cp = carrier.Pos;
                if (Mathf.Abs(cp.x) <= HalfWid && Mathf.Abs(cp.z) <= HalfLen) return;
                Vector3 cs = new Vector3(Mathf.Clamp(cp.x, -HalfWid + 1.2f, HalfWid - 1.2f), 0.4f, Mathf.Clamp(cp.z, -HalfLen + 1.5f, HalfLen - 1.5f));
                Athlete other = NearestFieldPlayer(cs, 1 - carrier.team);
                ball.ResetTo(cs);
                carrier.cantPickupUntil = Time.time + 1.5f;
                ballAward = other;
                StartRecoup();
                PlaceAwardee(other, cs);
                Sfx.Play(Sfx.Whistle);
                Flash(other != null ? "OUT OF BOUNDS - " + TeamSetup.Name(other.team) + " BALL" : "OUT OF BOUNDS", 2.0f);
                return;
            }

            Vector3 p = ball.transform.position;
            if (Mathf.Abs(p.x) < HalfWid - 0.25f && Mathf.Abs(p.z) < HalfLen - 0.25f) return;

            Vector3 spot;
            Athlete awardee;
            Athlete thrower = ball.lastThrower;
            if (ball.lastKind == Ball.ThrowKind.Pass && thrower != null)
            {
                spot = new Vector3(Mathf.Clamp(p.x, -HalfWid + 1.2f, HalfWid - 1.2f), 0.4f, Mathf.Clamp(p.z, -HalfLen + 1.5f, HalfLen - 1.5f));
                awardee = NearestFieldPlayer(spot, 1 - thrower.team);
            }
            else
            {
                float endZ = thrower != null ? thrower.AttackDir.z * (HalfLen - 1.5f) : Mathf.Sign(p.z) * (HalfLen - 1.5f);
                spot = new Vector3(Mathf.Clamp(p.x, -HalfWid + 2f, HalfWid - 2f), 0.4f, endZ);
                awardee = NearestFieldPlayer(spot, -1);
            }

            if (ball.lastKind == Ball.ThrowKind.Shot) { possTeam = -1; shotClock = ShotClockSecs; } // a miss that leaves the field starts a fresh possession
            ball.ResetTo(spot);
            ballAward = awardee;
            StartRecoup();
            PlaceAwardee(awardee, spot);
            Sfx.Play(Sfx.Whistle);
            Flash(awardee != null ? "OUT OF BOUNDS - " + TeamSetup.Name(awardee.team) + " BALL" : "OUT OF BOUNDS", 2.0f);
        }

        // In the Editor, Unity only passes gamepad input to the game while the Game view has focus. Ask it not to.
        static void ConfigureInput()
        {
            try
            {
                var settings = UnityEngine.InputSystem.InputSystem.settings;
                if (settings == null) return;
                SetEnumProperty(settings, "editorInputBehaviorInPlayMode", "AllDeviceInputAlwaysGoesToGameView");
                SetEnumProperty(settings, "backgroundBehavior", "IgnoreFocus");
                var lim = settings.GetType().GetProperty("maxEventBytesPerUpdate");
                if (lim != null && lim.CanWrite) lim.SetValue(settings, 0);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Lacrosse] Could not adjust input focus settings: " + e.Message);
            }
        }

        static void SetEnumProperty(object target, string property, string value)
        {
            var p = target.GetType().GetProperty(property);
            if (p == null || !p.CanWrite) return;
            p.SetValue(target, System.Enum.Parse(p.PropertyType, value));
        }

        /// <summary>
        /// Send 'by' to the box and give 'victim' the ball. False (no call) in practice, with penalties switched off,
        /// or when the team already has as many men in the box as this format allows.
        /// </summary>
        public bool CallPenalty(Athlete by, Athlete victim, string name, float secs)
        {
            if (Practice || phase != Phase.Playing || by == null || by.isGoalie || by.Out || victim == null) return false;
            if (!Sim && !GameSettings.Penalties) return false;
            int serving = 0;
            foreach (var a in athletes) if (a.team == by.team && a.Out) serving++;
            if (serving >= (TeamSize >= 5 ? 2 : 1)) return false;

            if (replay.Wanted)
            {
                // let the foul play out for a moment, show it again, then send him off
                foulBy = by;
                fouled = victim;
                foulName = name;
                foulSecs = secs;
                phase = Phase.Penalty;
                Sfx.Play(Sfx.Foul);
                Flash("PENALTY - " + name, FoulPause + 1f);
                replay.MarkPenalty(by, victim, name + "  -  " + Who(by));
                replayAt = Time.time + FoulPause;
                return true;
            }
            Sfx.Play(Sfx.Foul);
            SendOff(by, victim, name, secs);
            return true;
        }

        const float FoulPause = 0.7f, GoalCheer = 1.1f; // the moment after the whistle or the goal, before the replay
        Athlete foulBy, fouled;
        string foulName;
        float foulSecs;

        static string Who(Athlete a)
        {
            return TeamSetup.Name(a.team) + (a.isGoalie ? " goalie" : !Online && a.team == 0 && a.index == 0 ? " " + TeamSetup.PlayerTag : " player " + (a.index + 1));
        }

        void SendOff(Athlete by, Athlete victim, string name, float secs)
        {
            phase = Phase.Playing;
            by.EnterBox(secs);
            SimStats.Penalty(by.team);
            SetRestart(victim.isGoalie ? NearestFieldPlayer(Vector3.zero, victim.team) : victim);
            possTeam = victim.team;
            shotClock = ShotClockSecs;
            passesThisPoss = 0;
            Flash("PENALTY - " + name + " - " + TeamSetup.Name(victim.team) + " MAN UP", 2.2f);
            Debug.Log("[Lacrosse] Penalty on team " + by.team + ": " + name);
        }

        /// <summary>Short pop-up message (BIG HIT!, YARD SALE!).</summary>
        public void Flash(string text, float seconds)
        {
            ShowFlash(text, seconds);
            if (Hosting) net.SendFlash(text, seconds);
        }

        internal void ShowFlash(string text, float seconds)
        {
            flashText = text;
            flashUntil = Time.time + seconds;
        }
        GUIStyle bigStyle, midStyle, smallStyle;

        // ---------------------------------------------------------------- setup

        void Awake()
        {
            BeginOnline();
            Application.targetFrameRate = 120;
            GameSettings.ApplyVolume();
            // bot-vs-bot runs keep the standard settings so their stats stay comparable
            if (!Sim) botSkill = Skill();
            running = this;
            Scoops = GroundBallScoopV1.Load();
            menu = new GameMenu(this);
            replay = Replay.Create(this);
            faceOff = new FaceOff(this);
            SimStats.ResetGame();
            timeLeft = HalfClock;
            defense = new TeamDefense[] { new TeamDefense(this, 0), new TeamDefense(this, 1) };
            offense = new OffenseBrain[] { new OffenseBrain(this, 0), new OffenseBrain(this, 1) };
            ConfigureInput();
            Sfx.Init();
            Sfx.Loop(gameObject, Sfx.Woods);

            var world = new GameObject("World").transform;
            world.SetParent(transform, false);

            // light + sky
            var sun = new GameObject("Sun");
            sun.transform.SetParent(transform, false);
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.15f;
            l.color = new Color(1f, 0.96f, 0.88f);
            l.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.7f);

            if (Sim) { SimStats.ResetRun(); Time.timeScale = SimSpeeds[simSpeedIdx]; }
            FieldBuilder.Build(world, this);
            ball = Ball.Create(world);
            cam = CameraRig.Create(this);
            AimGuide.Create(this);
            BallMarker.Create(this);
            PlayerRings.Create(this);

            for (int t = 0; t < 2; t++)
            {
                for (int i = 0; i <= TeamSize; i++) // 0..TeamSize-1 field players, TeamSize = goalie
                {
                    bool gk = i == TeamSize;
                    if (Practice && !OnPracticeField(t, i, gk)) continue; // PracticeDefense.cs
                    Vector3 p = SpawnPos(t, i, gk);
                    var a = Athlete.Create(this, world, t, i, p, gk);
                    athletes.Add(a);
                }
            }

            if (Practice)
            {
                FindPracticePlayers();
                controlled = null;
                if (Drill.Kind != Drill.Free) drill = new Drill(this, Drill.Kind);
                PracticeReset();
                return;
            }
            ResetKickoff();
            controlled = null;
            if (Online) { net = NetMatch.Create(this); return; }
            UpdateControlled();
        }

        // ---------------------------------------------------------------- practice mode

        void PracticeReset()
        {
            Vector3 spot = new Vector3(0f, 0f, 9f);
            if (drill != null) spot = drill.ResetSpot(spot);
            DefendOff();
            pGoalie.Teleport(pGoalie.homePos, pGoalie.AttackDir);
            pPlayer.Teleport(spot, Vector3.forward);
            ball.ResetTo(spot + Vector3.up * 0.5f);
            pGoalieBall = drill != null && drill.GoalieBall;
            ball.Pickup(pGoalieBall ? pGoalie : pPlayer);
            ballAward = null;
            possTeam = -1;
            pGoalieHoldAt = -1f;
            pLooseSince = -1f;
            pWasShot = false;
            if (controlled != pPlayer) SwitchTo(pPlayer);
            phase = Phase.Playing;
            banner = "";
        }

        void PracticeUpdate()
        {
            if (DefendTick()) return; // you are at the other end, playing defense
            KeepBallInPlay();
            if (Controls.RestartPressed()) { if (drill != null) drill.Restart(); PracticeReset(); return; }
            if (drill != null) drill.Update(pPlayer);

            if (phase == Phase.GoalPause)
            {
                phaseTimer -= Time.deltaTime;
                if (phaseTimer <= 0f) PracticeReset();
                return;
            }

            // the tutorial goes on to defense, or is over: the ball changes hands
            if (drill != null && drill.GoalieBall != pGoalieBall) { PracticeReset(); return; }
            if (pGoalieBall) { if (!pGoalie.HasBall) ball.Pickup(pGoalie); UpdateControlled(); return; }

            // count shots when one leaves the stick
            bool inFlight = ball.holder == null && ball.lastKind == Ball.ThrowKind.Shot;
            if (inFlight && !pWasShot)
            {
                pShots++;
                if (drill != null) drill.OnShot(pPlayer.Pos);
            }
            pWasShot = inFlight;

            // the goalie made the save: after a moment the ball comes back to you
            if (ball.holder != null && ball.holder.isGoalie)
            {
                if (pGoalieHoldAt < 0f) pGoalieHoldAt = Time.time;
                else if (Time.time - pGoalieHoldAt > 1.2f) { pSaves++; Flash("SAVED", 0.8f); PracticeReset(); return; }
            }
            else pGoalieHoldAt = -1f;

            // a loose ball that has died on the grass: back to you
            if (ball.holder == null && ball.Velocity.magnitude < 0.6f)
            {
                if (pLooseSince < 0f) pLooseSince = Time.time;
                else if (Time.time - pLooseSince > 2.5f) PracticeReset();
            }
            else pLooseSince = -1f;

            UpdateControlled();
        }

        Vector3 SpawnPos(int team, int index, bool goalie)
        {
            if (goalie) // goalie starts just in front of his goal
                return GoalPos(team) + (team == 0 ? Vector3.forward : Vector3.back) * 1.2f;
            int n = TeamSize;
            float span = HalfWid * 0.6f;
            float x = n <= 1 ? 0f : Mathf.Lerp(-span, span, index / (float)(n - 1));
            float z = 5f + (index % 3) * 3f;
            return new Vector3(x, 0f, team == 0 ? -z : z);
        }

        public Vector3 GoalPos(int defendingTeam)
        {
            return new Vector3(0f, 0f, defendingTeam == 0 ? -GoalZ : GoalZ);
        }

        // ---------------------------------------------------------------- helpers used by athletes

        public Athlete ChaserFor(int team)
        {
            Athlete best = null;
            float bd = 1e9f;
            Vector3 bp = ball.transform.position;
            foreach (var a in athletes)
            {
                if (a.team != team || a.Stunned || a.isGoalie || a.Out) continue;
                Vector3 d = a.Pos - bp;
                d.y = 0f;
                float m = d.sqrMagnitude;
                if (m < bd) { bd = m; best = a; }
            }
            return best;
        }

        public void SwitchTo(Athlete a)
        {
            if (a == null || a == controlled) return;
            if (controlled != null)
            {
                controlled.isControlled = false;
                controlled.sprintOn = false;
                controlled.CancelShot(false);
            }
            controlled = a;
            if (!a.isControlled) a.CancelShot(false); // a shot he had started on his own is not yours
            a.isControlled = true;
        }

        void UpdateControlled()
        {
            if (Sim) return; // nobody is controlled in a simulation
            if (Online) { net.SwitchPlayers(); return; }
            Vector3 bp = ball.transform.position;

            // manual switch (never in a solo game): LB / Q / Tab picks the teammate nearest the ball (other than the current one)
            if (!Solo && Controls.SwitchPressed(controlled != null && controlled.HasBall))
            {
                Athlete pick = null;
                float pd = 1e9f;
                foreach (var a in athletes)
                {
                    if (a.team != 0 || a.isGoalie || a.Out || a == controlled) continue;
                    Vector3 d = a.Pos - bp;
                    d.y = 0f;
                    if (d.magnitude < pd) { pd = d.magnitude; pick = a; }
                }
                if (pick != null)
                {
                    SwitchTo(pick);
                }
                return;
            }

            // Control only changes when you ask for it (above) or when you pass (Athlete hands control to your receiver).
            // It never jumps to whoever is closer to the ball. This just picks your first player when a match starts.
            if (controlled != null) return;
            Athlete first = null;
            float bd = 1e9f;
            foreach (var a in athletes)
            {
                if (a.team != 0 || a.isGoalie) continue;
                Vector3 d = a.Pos - bp;
                d.y = 0f;
                if (d.magnitude < bd) { bd = d.magnitude; first = a; }
            }
            SwitchTo(first);
        }

        // Safety net: if the ball ever escapes the field, put it back near where it left.
        void KeepBallInPlay()
        {
            if (ball.holder != null) return;
            Vector3 p = ball.transform.position;
            // (far enough out to reach the bleachers, snack bar and tree line and bounce off them: see Surroundings)
            bool outside = Mathf.Abs(p.x) > HalfWid + 16f || Mathf.Abs(p.z) > HalfLen + 16f || p.y > 40f || p.y < -2f; // (a high ball is left to come down by itself)
            if (!outside) return;
            p.x = Mathf.Clamp(p.x, -HalfWid + 2f, HalfWid - 2f);
            p.z = Mathf.Clamp(p.z, -20f, 20f);
            p.y = 0.5f;
            ball.ResetTo(p);
        }

        // ---------------------------------------------------------------- flow

        void Update()
        {
            if (Loading) return;
            if (replay.Showing) { if (!replay.Tick()) AfterReplay(); return; }
            if (menu.Tick() && !Online) return; // an online game goes on behind your menu
            if (Puppet) return;
            if (replayAt >= 0f && Time.time >= replayAt)
            {
                replayAt = -1f;
                if (replay.Play()) { if (Hosting && net != null) net.SendReplay(replay); return; }
                AfterReplay();
            }
            if (!Online && Controls.TeamSizePressed() && !Season.InGame)
            {
                int ns = TeamSize >= 6 ? 3 : TeamSize + 1;
                PlayerPrefs.SetInt(SizePref, ns);
                PlayerPrefs.SetInt(Bootstrap.MenuPref, 0); // reload straight into the match, not the menu
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                return;
            }
            if (Practice) { PracticeUpdate(); return; }
            if (Sim) SimUpdate();
            if (ball.holder != null) SimStats.ResolveClear(ball.holder);
            if (phase == Phase.Playing) SimStats.Possession(ball.holder != null && !ball.holder.isGoalie ? ball.holder.team : -1);
            KeepBallInPlay();

            switch (phase)
            {
                case Phase.Countdown:
                    bool live = faceOff.Tick();
                    banner = faceOff.Banner;
                    if (live)
                    {
                        phase = Phase.Playing;
                        playStartedAt = Time.time;
                    }
                    break;

                case Phase.Playing:
                    if (!overtime)
                    {
                        if (!Recouping) timeLeft -= Time.deltaTime;
                        if (timeLeft <= 0f)
                        {
                            timeLeft = 0f;
                            if (half == 1) Halftime();
                            else if (score[0] == score[1]) { overtime = true; banner = "SUDDEN DEATH!"; bannerExpire = Time.time + 2.5f; }
                            else { Sfx.Play(Sfx.Buzzer); EndMatch(); }
                        }
                    }
                    CheckOutOfBounds();
                    KeeperPicksUpDeadBall();
                    UpdateOverAndBack();
                    UpdateShotClock();
                    UpdateControlled();
                    break;

                case Phase.Halftime:
                    phaseTimer -= Time.deltaTime;
                    if (phaseTimer <= 0f) StartSecondHalf();
                    break;

                case Phase.GoalPause:
                    phaseTimer -= Time.deltaTime;
                    if (phaseTimer <= 0f) ResetKickoff();
                    break;

                case Phase.GameOver:
                    if (Sim && !simDone && Time.time >= simNextAt) { Restart(); }
                    break;
            }
        }

        void OnDestroy()
        {
            if (running == this) running = null;
            EndOnline();
            Time.timeScale = 1f;
        }

        /// <summary>The replay has filled the wait: straight on with the game.</summary>
        void AfterReplay()
        {
            if (Puppet) return; // the host runs the game
            if(phase == Phase.GoalPause) phaseTimer = 0f;
            else if (phase == Phase.Penalty) SendOff(foulBy, fouled, foulName, foulSecs);
        }

        /// <summary>Sim controls: + / - or D-pad right / left change the speed; R / Options start a fresh run once it has finished.</summary>
        void SimUpdate()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            var g = UnityEngine.InputSystem.Gamepad.current;
            int d = 0;
            if (k != null && (k.equalsKey.wasPressedThisFrame || k.numpadPlusKey.wasPressedThisFrame || k.periodKey.wasPressedThisFrame)) d = 1;
            if (k != null && (k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame || k.commaKey.wasPressedThisFrame)) d = -1;
            if (g != null && g.dpad.right.wasPressedThisFrame) d = 1;
            if (g != null && g.dpad.left.wasPressedThisFrame) d = -1;
            if (d != 0)
            {
                simSpeedIdx = Mathf.Clamp(simSpeedIdx + d, 0, SimSpeeds.Length - 1);
                Time.timeScale = SimSpeeds[simSpeedIdx];
            }
            if (simDone && Controls.RestartPressed())
            {
                SimStats.ResetRun();
                score[0] = score[1] = 0;
                simDone = false;
                Restart();
            }
        }

        public void OnGoal(int defendingTeam)
        {
            if (phase != Phase.Playing || Puppet) return;
            Debug.Log("[Lacrosse] Goal on team " + defendingTeam + "'s net. lastKind=" + ball.lastKind + " thrower=" + (ball.lastThrower != null ? ball.lastThrower.name : "none") + " t=" + (Time.time - playStartedAt).ToString("F2") + "s after play started");
            // a ball nobody has thrown can't score right after a face-off (guards against a rolling or popped ball counting)
            if (ball.lastThrower == null && Time.time - playStartedAt < 4f) return;
            if (Practice)
            {
                if (DefendGoal(defendingTeam)) return;
                pGoals++;
                if (drill != null) drill.OnGoal();
                Sfx.Play(Sfx.Net);
                Sfx.Play(Sfx.Horn);
                cam.Shake(0.3f);
                bool two2 = ball.lastKind == Ball.ThrowKind.Shot && ball.shotFromArc;
                banner = two2 ? "GOAL! (2 pts)" : "GOAL!";
                bannerExpire = Time.time + 1.5f;
                phase = Phase.GoalPause;
                phaseTimer = 1.6f;
                return;
            }
            int scorer = 1 - defendingTeam;
            bool two = ball.lastKind == Ball.ThrowKind.Shot && ball.shotFromArc && ball.lastThrower != null && ball.lastThrower.team == scorer;
            score[scorer] += two ? 2 : 1;
            Athlete shooter = ball.lastThrower;
            if (shooter != null && shooter.team == scorer)
            {
                shooter.statGoals++;
                Athlete helper = shooter.receivedFrom;
                if (helper != null && helper != shooter && helper.team == scorer) helper.statAssists++;
            }
            SimStats.Goal(scorer, two);
            foreach (var a in athletes) if (a.team != scorer && a.Out) a.LeaveBox(); // releasable: a man-up goal ends it
            Sfx.Play(Sfx.Net);
            Sfx.Play(Sfx.Horn);
            Shake(0.5f);
            if (replay.Wanted)
            {
                bool his = shooter != null && shooter.team == scorer;
                replay.MarkGoal(his ? shooter : null, (two ? "2-POINT GOAL  -  " : "GOAL  -  ") + (his ? Who(shooter) : TeamSetup.Name(scorer)));
                replayAt = Time.time + GoalCheer;
            }

            if (overtime || score[scorer] >= WinScore)
            {
                EndMatch();
                return;
            }
            phase = Phase.GoalPause;
            phaseTimer = 2.5f;
            banner = TeamSetup.Name(scorer) + (two ? " SCORES 2!" : " SCORES!");
        }

        float HalfClock { get { return Sim ? 75f : GameSettings.HalfSeconds; } }

        void Halftime()
        {
            phase = Phase.Halftime;
            phaseTimer = HalftimePause;
            Sfx.Play(Sfx.Buzzer);
            banner = "HALFTIME";
        }

        void StartSecondHalf()
        {
            half = 2;
            timeLeft = HalfClock;
            ResetKickoff();
        }

        void EndMatch()
        {
            phase = Phase.GameOver;
            string w = TeamSetup.Name(score[0] > score[1] ? 0 : 1) + " WINS!";
            banner = w;
            if (!Sim && Season.InGame && !recorded)
            {
                recorded = true;
                Season.Record(score[0] > score[1]);
            }
            if (Sim)
            {
                SimStats.EndGame(score[0], score[1], overtime);
                if (SimStats.games >= SimGames)
                {
                    simDone = true;
                    SimStats.LogRun();
                    banner = "SIM FINISHED (" + SimStats.games + " games)\nBlue " + SimStats.blueWins + "  -  Orange " + SimStats.orangeWins + "\nR / Options: run again";
                }
                else
                {
                    banner = w + "\nNext game in a moment";
                    simNextAt = Time.time + 2.5f;
                }
            }
        }

        void ResetKickoff()
        {
            foreach (var a in athletes)
            {
                a.drawSet = false;
                if (a.Out) a.SitInBox();
                else a.Teleport(a.homePos, a.AttackDir);
            }
            replayAt = -1f;
            replay.Clear();
            SimStats.EndPossession();
            possTeam = -1;
            shotClock = ShotClockSecs;
            ballAward = null;
            crossed[0] = crossed[1] = false;
            recoupUntil = 0f;
            ball.ResetTo(new Vector3(0f, 0.4f, 0f));
            phase = Phase.Countdown;
            faceOff.Begin();
            banner = faceOff.Banner;
        }

        void Restart()
        {
            score[0] = 0;
            score[1] = 0;
            SimStats.ResetGame();
            foreach (var a in athletes) { a.ClearStats(); a.penaltyLeft = 0f; }
            recorded = false;
            timeLeft = HalfClock;
            overtime = false;
            half = 1;
            ResetKickoff();
        }

        // ---------------------------------------------------------------- HUD

        void MakeStyles()
        {
            if (bigStyle != null) return;
            bigStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            midStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        }

        internal static void Shadowed(Rect r, string text, GUIStyle s, Color c)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f * c.a);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, s);
            GUI.color = c;
            GUI.Label(r, text, s);
            GUI.color = Color.white;
        }

        void OnGUI()
        {
            DrawHud();
            if (menu != null) menu.Draw();
        }

        void DrawHud()
        {
            MakeStyles();
            float w = Screen.width, h = Screen.height;
            bigStyle.fontSize = Mathf.RoundToInt(h / 11f);
            midStyle.fontSize = Mathf.RoundToInt(h / 20f);
            smallStyle.fontSize = Mathf.RoundToInt(h / 45f);
            if (Replaying) { replay.DrawHud(w, h, midStyle, smallStyle); return; }

            if (Practice)
            {
                Shadowed(new Rect(0f, 10f, w, h / 12f), drill != null ? drill.Title : "PRACTICE", midStyle, new Color(1f, 0.85f, 0.2f));
                if (drill != null)
                {
                    bool usePad = UnityEngine.InputSystem.Gamepad.current != null;
                    Shadowed(new Rect(0f, h * 0.20f, w, h / 20f), drill.Instruction(usePad), smallStyle, Color.white);
                    Shadowed(new Rect(0f, h * 0.25f, w, h / 30f), drill.SkipHint(usePad), smallStyle, new Color(1f, 1f, 1f, 0.7f));
                }
                if (!DefendHud(w, h)) Shadowed(new Rect(0f, 10f + h / 14f, w, h / 30f), "Goals " + pGoals + "    Saved " + pSaves + "    Shots " + pShots + "      (R / Options: reset ball     Esc / Share: pause" + (pBot != null ? "     other end: defense)" : ")"), smallStyle, Color.white);
            }
            else
            {
            // scoreboard
            int secs = Mathf.CeilToInt(timeLeft);
            string clock = overtime ? "OT" : (secs / 60) + ":" + (secs % 60).ToString("00");
            if (!overtime) Shadowed(new Rect(w * 0.5f + 70f, 10f, 60f, h / 12f), half == 1 ? "1st" : "2nd", smallStyle, Color.white);
            Shadowed(new Rect(w * 0.5f - 300f, 10f, 220f, h / 12f), score[0].ToString(), midStyle, Mats.Blue);
            Shadowed(new Rect(w * 0.5f - 100f, 10f, 200f, h / 12f), clock, midStyle, Color.white);
            Shadowed(new Rect(w * 0.5f + 80f, 10f, 220f, h / 12f), score[1].ToString(), midStyle, Mats.Orange);
            if (possTeam >= 0 && phase == Phase.Playing)
            {
                bool low = shotClock < 8f;
                Color sc = low ? new Color(1f, 0.3f, 0.25f) : (possTeam == 0 ? Mats.Blue : Mats.Orange);
                Shadowed(new Rect(w * 0.5f - 150f, 10f + h / 14f, 300f, h / 30f), "SHOT CLOCK  " + Mathf.CeilToInt(Mathf.Max(0f, shotClock)), smallStyle, sc);
            }
            if (overtime) Shadowed(new Rect(w * 0.5f - 150f, 10f + h / 14f + h / 28f, 300f, h / 30f), "SUDDEN DEATH", smallStyle, new Color(1f, 0.85f, 0.2f));
            }

            if (!Practice)
            {
                Shadowed(new Rect(w * 0.5f - 420f, 14f, 220f, h / 30f), TeamSetup.HomeName, smallStyle, Color.white);
                Shadowed(new Rect(w * 0.5f + 200f, 14f, 220f, h / 30f), TeamSetup.AwayName, smallStyle, Color.white);
            }
            if (Online) DrawOnline(w, h);
            else if (!Sim && controlled != null && controlled.index == 0 && !controlled.isGoalie)
                Shadowed(new Rect(w - 312f, 8f, 300f, h / 30f), TeamSetup.PlayerTag, smallStyle, new Color(1f, 0.92f, 0.2f));

            if (Sim)
            {
                Shadowed(new Rect(0f, h - h / 11f, w, h / 30f), "BOT vs BOT   game " + Mathf.Min(SimStats.games + (simDone ? 0 : 1), SimGames) + " of " + SimGames + "   speed " + SimSpeeds[simSpeedIdx] + "x   (+ / - or D-pad left/right: speed     Esc: pause)   stats in sim_stats.txt",
                    smallStyle, new Color(0.7f, 0.95f, 1f, 0.95f));
                var s0 = SimStats.t[0]; var s1 = SimStats.t[1];
                Shadowed(new Rect(0f, 10f + h / 14f + h / 28f, w, h / 30f), "shots " + s0.shots + "-" + s1.shots + "   saves " + s0.saves + "-" + s1.saves + "   turnovers " + s0.turnovers + "-" + s1.turnovers + "   shot-clock " + s0.shotClockViolations + "-" + s1.shotClockViolations,
                    smallStyle, new Color(1f, 1f, 1f, 0.85f));
            }
            Shadowed(new Rect(12f, 8f, 360f, h / 30f), TeamSize + "v" + TeamSize + (Solo ? " SOLO" : "") + (Online ? "   ONLINE" : "   (T / D-pad up: change team size)"), smallStyle, new Color(1f, 1f, 1f, 0.8f));

            if (!Practice && !Online && phase == Phase.Playing && ball != null && ball.holder != null && !ball.holder.isGoalie && ball.holder.team == 0)
                Shadowed(new Rect(12f, 8f + h / 30f, 460f, h / 30f), TeamSetup.AwayName + " defense: " + defense[1].ModeLabel, smallStyle, new Color(1f, 0.75f, 0.35f, 0.95f));

            if (!Practice && !Online && phase == Phase.Playing && ball != null && ball.holder != null && !ball.holder.isGoalie)
            {
                string play = offense[ball.holder.team].PlayLabel;
                if (play.Length > 0)
                    Shadowed(new Rect(12f, 8f + h / 15f, 460f, h / 30f), TeamSetup.Name(ball.holder.team) + " play: " + play, smallStyle, new Color(0.7f, 0.95f, 1f, 0.95f));
            }

            if (!Practice)
            {
                string box = "";
                foreach (var a in athletes)
                    if (a.Out) box += (box.Length > 0 ? "     " : "") + TeamSetup.Name(a.team) + (a == controlled ? " (YOU)" : "") + " IN BOX 0:" + Mathf.CeilToInt(a.penaltyLeft).ToString("00");
                if (box.Length > 0)
                    Shadowed(new Rect(0f, 10f + h / 14f + h / 14f, w, h / 30f), box, smallStyle, new Color(1f, 0.6f, 0.3f));
                if (!Sim && !Paused && (phase == Phase.Playing || phase == Phase.Countdown))
                    HudMarkers.Draw(cam.Cam, controlled, ball, smallStyle);
                if (Online) net.DrawNames(cam.Cam, smallStyle);
                    HudMarkers.Bobbles(cam.Cam, athletes, smallStyle);
            }

            // banner
            if (!string.IsNullOrEmpty(banner))
            {
                float alpha = 1f;
                if (bannerExpire > 0f)
                {
                    float left = bannerExpire - Time.time;
                    if (left <= 0f) { banner = ""; bannerExpire = -1f; }
                    else alpha = Mathf.Clamp01(left / 1f); // fade during the last second
                }
                if (!string.IsNullOrEmpty(banner))
                    Shadowed(new Rect(0f, h * 0.28f, w, h * 0.3f), banner, bigStyle, new Color(1f, 1f, 1f, alpha));
            }

            if (!Practice && !Paused && phase == Phase.Countdown) faceOff.Draw(w, h, smallStyle);

            // pop-up for big hits / yard sales
            if (Time.time < flashUntil)
                Shadowed(new Rect(0f, h * 0.16f, w, h * 0.14f), flashText, midStyle, new Color(1f, 0.85f, 0.2f));

            // off ball with a teammate carrying: remind the player he can ask for it
            if (!Sim && !Practice && phase == Phase.Playing && controlled != null && !controlled.HasBall
                && ball.holder != null && ball.holder.team == controlled.team)
            {
                string key = UnityEngine.InputSystem.Gamepad.current == null ? "X" : Controls.IsPlayStation() ? "Square or R2" : "X";
                Shadowed(new Rect(0f, h * 0.70f, w, h / 30f), "OFF BALL   get open, then press " + key + " to call for it", smallStyle, new Color(1f, 1f, 1f, 0.8f));
            }

            // lost-stick prompt for the human player
            if (controlled != null && !controlled.hasStick)
                Shadowed(new Rect(0f, h * 0.62f, w, h * 0.1f), "GRAB YOUR STICK!", midStyle, Color.white);

            // shot meter (only while winding up / aiming a shot)
            if (controlled != null && controlled.HasBall && phase == Phase.Playing && controlled.shotPhase != Athlete.ShotPhase.None)
            {
                float bw = Mathf.Min(420f, w * 0.5f), bh = 20f;
                float bx = w * 0.5f - bw * 0.5f, by = h - 150f;
                Texture2D t = Texture2D.whiteTexture;
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(new Rect(bx - 3f, by - 3f, bw + 6f, bh + 6f), t);
                bool aimingNow = controlled.shotPhase == Athlete.ShotPhase.Aiming;
                GUI.color = controlled.charge > 0.92f ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 1f, 1f, 0.95f);
                GUI.DrawTexture(new Rect(bx, by, bw * Mathf.Max(0.04f, controlled.charge), bh), t);
                GUI.color = Color.white;
                Shadowed(new Rect(bx, by - 28f, bw, 24f), aimingNow ? "AIM - left stick places the shot in the goal" : "Push the right stick forward to shoot", smallStyle, aimingNow ? new Color(0.3f, 1f, 0.45f) : Color.white);
            }

            // text sized to fit the window width, so small Game views don't clip
            int hudSize = Mathf.Max(10, Mathf.RoundToInt(Mathf.Min(h / 45f, w / 95f)));
            smallStyle.fontSize = hudSize;
            float lineH = hudSize * 1.5f;

            // input readout (shows what your controller reports; handy for diagnosing trigger problems)
            Shadowed(new Rect(0f, 4f, w * 0.5f, lineH), Controls.DebugText(), smallStyle, new Color(1f, 1f, 1f, 0.7f));
            if (controlled != null)
            {
                string st = "carrying=" + (controlled.HasBall ? "YES" : "no") + "  charging=" + (controlled.charging ? "YES" : "no")
                            + "  charge=" + controlled.charge.ToString("F2") + "  " + Controls.ShootDebug();
                Shadowed(new Rect(0f, 4f + lineH, w * 0.5f, lineH), st, smallStyle, new Color(1f, 1f, 1f, 0.7f));
            }

            // bottom bar: stick hand + controls for whichever device is in use
            bool pad = UnityEngine.InputSystem.Gamepad.current != null;
            bool carrying = controlled != null && controlled.HasBall; // the hints show what the buttons do right now
            string line1, line2;
            if (pad)
            {
                if (Controls.IsPlayStation())
                {
                    line1 = carrying ? "R Stick: pull back, then push to shoot (back to the side = sidearm)    R1 in the wind-up: Jump shot    L1 in the wind-up: Bounce    R3 / Circle: Fake    R2: Pass"
                        : "L Stick: Move    R1: Bump check    L1: Sticks up / screen    L1 + R Stick: Poke (up) / lift (down) / slap (side)    L2: Shuffle / stance";
                    line2 = carrying ? "L1 + R Stick: Face / split / roll / toe drag    L1 + R3: Between the legs    L2: Protect    Cross: Dash    L3: Sprint    R3: Hand    Options: Pause"
                        : "Circle: Switch    R2 / Square: Call for the ball    Cross: Dash    L3: Sprint    R3: Hand    Options: Pause";
                }
                else
                {
                    line1 = carrying ? "R Stick: pull back, then push to shoot (back to the side = sidearm)    RB in the wind-up: Jump shot    LB in the wind-up: Bounce    R3 / B: Fake    RT: Pass"
                        : "L Stick: Move    RB: Bump check    LB: Sticks up / screen    LB + R Stick: Poke (up) / lift (down) / slap (side)    LT: Shuffle / stance";
                    line2 = carrying ? "LB + R Stick: Face / split / roll / toe drag    LB + R3: Between the legs    LT: Protect    A: Dash    L3: Sprint    R3: Hand    Start: Pause"
                        : "B: Switch    RT / X: Call for the ball    A: Dash    L3: Sprint    R3: Hand    Start: Pause";
                }
            }
            else
            {
                line1 = carrying ? "Point at the cage, hold left click, let go to shoot (tap = quick, Z = sidearm)    Space in the wind-up: Jump shot    Shift: Bounce    F: Fake    Right click: Pass"
                    : "WASD: Move    F: Bump check    Shift: Sticks up / screen    Shift + tap W/A/D/S: Poke (W) / lift (S) / slap (A, D)    Ctrl: Shuffle / stance";
                line2 = carrying ? "Shift + tap: Face (W) / split (A, D) / roll (S+A, S+D) / toe drag (S)    Shift + E: Between the legs    Ctrl: Protect    Space: Dash    E: Hand    Esc: Pause"
                    : "Q: Switch    X / Right click: Call for the ball    Space: Dash    E: Hand    Esc: Pause";
            }

            if (Solo) line2 = line2.Replace("Circle: Switch    ", "").Replace("B: Switch    ", "").Replace("Q: Switch    ", "");
            line2 += pad ? "   R Stick: Look" : "   Z / C: Look";

            float barH = lineH * 3f + 10f;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(0f, h - barH, w, barH), Texture2D.whiteTexture);
            GUI.color = Color.white;

            string hand = controlled != null ? "Stick hand: " + (controlled.rightHanded ? "RIGHT" : "LEFT") : "";
            Shadowed(new Rect(0f, h - barH + 3f, w, lineH), hand, smallStyle, new Color(1f, 0.92f, 0.3f));
            Shadowed(new Rect(0f, h - barH + 3f + lineH, w, lineH), line1, smallStyle, Color.white);
            Shadowed(new Rect(0f, h - barH + 3f + lineH * 2f, w, lineH), line2, smallStyle, new Color(1f, 1f, 1f, 0.85f));
        }
    }
}
