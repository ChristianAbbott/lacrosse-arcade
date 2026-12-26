using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The playbook, and the team brain that runs it (one per team, owned by OffenseBrain).
    ///
    /// Every team size has two sets: a PATIENT one (swing the ball, use the shot clock, then run the play) and an ATTACKING one
    /// (go as soon as everybody is in place). A possession goes:
    ///   Setup   everyone runs to his spot, the carrier brings the ball to the starting spot
    ///   Run     the numbered steps, in order: passes, cuts, screens. Steps with the same number happen together
    ///   Finish  the man with the ball shoots or takes his man on; if nothing is there, the team sets up and runs another play
    ///   Attack  the shot clock is nearly out, or nobody is back on defense: go to the cage
    ///
    /// Spots are (x, d): x metres across from the middle of the goal, d metres out from the goal line (negative = behind the cage).
    /// Either set can be run to the left or to the right (mirror).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class SetOffense
    {
        enum Do { Pass, Run, Screen }

        class Step
        {
            public int n;           // order; equal numbers run together
            public Do what;
            public int who;         // passer / runner / screener
            public int to;          // Pass: receiver. Screen: the teammate whose defender gets screened
            public Vector2 spot;    // Run: where to
        }

        class Play
        {
            public string name;
            public bool patient;
            public Vector2[] spots; // starting formation; the index is the player's job in this play
            public int ball;        // who starts with the ball
            public int swing;       // the neighbour he swings it to while the team is being patient
            public Step[] steps;
        }

        static Vector2 At(float x, float d) { return new Vector2(x, d); }
        static Step Pass(int n, int from, int to) { return new Step { n = n, what = Do.Pass, who = from - 1, to = to - 1 }; }
        static Step Run(int n, int who, float x, float d) { return new Step { n = n, what = Do.Run, who = who - 1, spot = At(x, d) }; }
        static Step Screen(int n, int who, int forMan) { return new Step { n = n, what = Do.Screen, who = who - 1, to = forMan - 1 }; }

        // Players are numbered from 1 here, as in the playbook drawings.
        static readonly Play[] Book =
        {
            // ---- 3v3
            new Play { name = "TRIANGLE SWING", patient = true, ball = 1, swing = 2,
                spots = new[] { At(0f, 15f), At(-12f, 7f), At(12f, 7f) },
                steps = new[] { Pass(1, 1, 2), Run(2, 3, 2f, 5f), Run(2, 1, 11f, 10f), Pass(3, 2, 3) } },
            new Play { name = "PICK AND ROLL", ball = 1, swing = 3,
                spots = new[] { At(-11f, 10f), At(3f, 6f), At(12f, 8f) },
                steps = new[] { Screen(1, 2, 1), Run(2, 1, -1f, 11f), Run(3, 2, -2.5f, 4.5f), Pass(4, 1, 2) } },
            // ---- 4v4
            new Play { name = "BOX", patient = true, ball = 1, swing = 2,
                spots = new[] { At(-7.5f, 14f), At(7.5f, 14f), At(-10f, 4.5f), At(10f, 4.5f) },
                steps = new[] { Pass(1, 1, 2), Pass(2, 2, 4), Run(3, 3, 1f, 6f), Pass(4, 4, 3) } },
            new Play { name = "DIAMOND DODGE", ball = 1, swing = 2,
                spots = new[] { At(0f, 16f), At(-13f, 8f), At(13f, 8f), At(0f, 5f) },
                steps = new[] { Run(1, 4, -7f, 3f), Run(2, 1, 7f, 8f), Run(2, 3, 3f, 16f), Pass(3, 1, 4) } },
            // ---- 5v5
            new Play { name = "1-3-1", patient = true, ball = 1, swing = 3,
                spots = new[] { At(0f, 17f), At(-13f, 8f), At(13f, 8f), At(0f, 5.5f), At(-2.5f, -4.5f) },
                steps = new[] { Pass(1, 1, 2), Pass(2, 2, 5), Run(3, 5, 4.6f, -1.8f), Run(3, 4, -5f, 6f), Run(4, 3, 2.5f, 5f), Pass(5, 5, 3) } },
            new Play { name = "TWO-MAN UP TOP", ball = 1, swing = 2,
                spots = new[] { At(-8f, 15f), At(8f, 15f), At(-13f, 5f), At(13f, 5f), At(0f, 4.8f) },
                steps = new[] { Screen(1, 2, 1), Run(2, 1, 4f, 10f), Run(2, 5, 7f, 3f), Run(3, 2, -3f, 15f), Pass(4, 1, 2) } },
            // ---- 6v6
            new Play { name = "2-3-1", patient = true, ball = 2, swing = 4,
                spots = new[] { At(-8f, 16f), At(8f, 16f), At(-15f, 8f), At(15f, 8f), At(0f, 6f), At(-2.5f, -4.5f) },
                steps = new[] { Pass(1, 2, 1), Pass(2, 1, 3), Pass(3, 3, 6), Run(4, 6, 4.6f, -1.8f), Run(4, 5, -5f, 4f), Run(5, 2, 2.5f, 6f), Pass(6, 6, 2) } },
            new Play { name = "1-4-1", ball = 2, swing = 1,
                spots = new[] { At(0f, 18f), At(-15f, 8f), At(15f, 9f), At(-4f, 5.5f), At(4f, 5.5f), At(-2.5f, -4.5f) },
                steps = new[] { Pass(1, 2, 6), Run(2, 6, 5.5f, -0.5f), Screen(2, 4, 5), Run(3, 5, -1f, 9f), Pass(4, 6, 5) } },
        };

        enum Phase { Idle, Setup, Run, Finish, Attack }

        /// <summary>What the play wants from the man with the ball.</summary>
        public struct Orders
        {
            public bool active;      // false: use your own judgement (drive, dodge, shoot)
            public Vector3 spot;     // be here
            public bool drive;       // go there hard: this is the move, not just a place to stand
            public Athlete passTo;   // the next pass of the play
            public float waited;     // how long that pass has been on
            public bool feed;        // that pass is the last one, into traffic: only throw it when it is really there
            public bool look;        // a good shot may be taken right now
        }

        readonly LacrosseMatch match;
        readonly int team;

        Phase phase = Phase.Idle;
        Play play, lastPlay;
        readonly List<Athlete> men = new List<Athlete>();   // men[job] = the player doing it
        readonly List<Vector2> spots = new List<Vector2>(); // where each job stands right now
        readonly List<int> screens = new List<int>();       // screens[job] = the job he is screening for, or -1
        readonly List<Step> script = new List<Step>();
        readonly Dictionary<Athlete, Vector3> openSpot = new Dictionary<Athlete, Vector3>();
        readonly Dictionary<Athlete, float> openAt = new Dictionary<Athlete, float>();
        readonly HashSet<Athlete> working = new HashSet<Athlete>(); // covered, and running to get free
        float mirror = 1f, phaseAt, stepAt, lastTick = -99f, labelUntil;
        int at, ballJob, frame = -1, runs;
        bool breakaway;

        public SetOffense(LacrosseMatch m, int t) { match = m; team = t; }

        /// <summary>The team is running its offense (false when too few players are on the field for a set).</summary>
        public bool Active { get { return phase != Phase.Idle; } }
        public string Label { get { return Time.time < labelUntil && play != null ? play.name : ""; } }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return (a - b).magnitude; }
        Vector3 Fwd { get { return team == 0 ? Vector3.forward : Vector3.back; } }
        Vector3 Cage { get { return match.GoalPos(1 - team); } }
        /// <summary>Metres in front of the goal line (negative = behind the cage).</summary>
        float Front(Vector3 p) { return Vector3.Dot(Cage - p, Fwd); }

        Vector3 World(Vector2 s)
        {
            float lim = LacrosseMatch.HalfWid - 3f;
            float back = LacrosseMatch.HalfLen - LacrosseMatch.GoalZ - 2f;
            Vector3 p = Cage - Fwd * Mathf.Max(s.y, -back);
            p.x = Mathf.Clamp(s.x * mirror, -lim, lim);
            p.y = 0f;
            return p;
        }

        // ------------------------------------------------------------------------------------------ choosing and starting a play

        void Reset()
        {
            phase = Phase.Idle;
            play = null;
            men.Clear();
        }

        /// <summary>Start a play around the man who has the ball now. False when there is no set for the players we have.</summary>
        bool Begin(Athlete holder)
        {
            var P = new List<Athlete>();
            foreach (var a in match.athletes)
                if (a.team == team && !a.isGoalie && !a.Out && a != holder) P.Add(a);

            // use the shot clock on some possessions, attack early on others; when time is short there is only one choice
            bool wantPatient = Clock > 17f && Random.value < (lastPlay != null && lastPlay.patient ? 0.4f : 0.65f);
            play = null;
            foreach (var p in Book)
                if (p.spots.Length == P.Count + 1 && (play == null || p.patient == wantPatient)) play = p;
            if (play == null) { Reset(); return false; }
            lastPlay = play;

            // run it to whichever side is less running for everyone, with some luck in it so it can't be read
            float bestCost = 1e9f, bestMirror = 1f;
            int[] best = null;
            for (int m = 0; m < 2; m++)
            {
                mirror = m == 0 ? 1f : -1f;
                int[] jobs;
                float c = Assign(P, holder, out jobs) * Random.Range(0.75f, 1.25f);
                if (c < bestCost) { bestCost = c; bestMirror = mirror; best = jobs; }
            }
            mirror = bestMirror;

            men.Clear();
            spots.Clear();
            screens.Clear();
            openSpot.Clear();
            openAt.Clear();
            working.Clear();
            for (int j = 0; j < play.spots.Length; j++)
            {
                men.Add(best[j] < 0 ? holder : P[best[j]]);
                spots.Add(play.spots[j]);
                screens.Add(-1);
            }
            ballJob = play.ball - 1;
            phase = Phase.Setup;
            phaseAt = Time.time;
            return true;
        }

        /// <summary>Give every job the player who can get there with the least running overall (at most 5 players, so try them all).</summary>
        float Assign(List<Athlete> P, Athlete holder, out int[] best)
        {
            int n = play.spots.Length, ball = play.ball - 1;
            var cur = new int[n];
            var used = new bool[P.Count];
            int[] bestJobs = null;
            float bestCost = 1e9f;
            float start = Flat(holder.Pos, World(play.spots[ball]));
            System.Action<int, float> place = null;
            place = (j, cost) =>
            {
                if (cost >= bestCost) return;
                if (j == n) { bestCost = cost; bestJobs = (int[])cur.Clone(); return; }
                if (j == ball) { cur[j] = -1; place(j + 1, cost); return; }
                for (int i = 0; i < P.Count; i++)
                {
                    if (used[i]) continue;
                    used[i] = true;
                    cur[j] = i;
                    float d = Flat(P[i].Pos, World(play.spots[j]));
                    place(j + 1, cost + d + d * d * 0.03f);
                    used[i] = false;
                }
            };
            place(0, start * 1.5f);
            best = bestJobs;
            return bestCost;
        }

        float Clock { get { return match.possTeam == team ? match.shotClock : LacrosseMatch.ShotClockSecs; } }

        void StartRun()
        {
            phase = Phase.Run;
            at = 0;
            stepAt = Time.time;
            script.Clear();
            int b = play.ball, s = play.swing, n = -100;
            if (play.patient)
            {
                // work it to the neighbour and back a time or two first: the defense has to shift, and the clock runs
                int swings = Clock > 23f ? Random.Range(1, 3) : (Clock > 18f ? 1 : 0);
                for (int i = 0; i < swings; i++) { script.Add(Pass(n++, b, s)); script.Add(Pass(n++, s, b)); }
            }
            script.AddRange(play.steps);
            EnterStep();
            labelUntil = Time.time + 2.5f;
            SimStats.SetPlay(team, false);
        }

        void EnterStep()
        {
            stepAt = Time.time;
            for (int i = at; i < script.Count && script[i].n == script[at].n; i++)
            {
                Step s = script[i];
                if (s.what == Do.Run) { spots[s.who] = s.spot; screens[s.who] = -1; }
                else if (s.what == Do.Screen) screens[s.who] = s.to;
            }
        }

        // ------------------------------------------------------------------------------------------ running it

        /// <summary>Moves the play along. Called by every player of the team while it has the ball or a pass is in the air; works once a frame.</summary>
        public void Tick(Athlete holder)
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            if (Time.time - lastTick > 0.8f) { Reset(); lastPlay = null; breakaway = false; }
            lastTick = Time.time;
            if (holder == null) return;
            if (holder.isGoalie || holder.team != team) { Reset(); return; }

            int have = 0;
            foreach (var a in match.athletes) if (a.team == team && !a.isGoalie && !a.Out) have++;
            bool sameMen = Active && men.Count == have;
            if (sameMen) foreach (var a in men) if (a.Out) sameMen = false;
            if (!sameMen && !Begin(holder)) return;

            if (men[ballJob] != holder)
            {
                Step s = phase == Phase.Run && at < script.Count ? script[at] : null;
                if (s != null && s.what == Do.Pass && men[s.to] == holder) ballJob = s.to; // the pass arrived
                else if (phase == Phase.Attack) ballJob = men.IndexOf(holder);
                else if (!Begin(holder)) return;                                          // the ball went somewhere else: set up again around him
            }
            if (Clock < 7.5f && phase != Phase.Attack) Enter(Phase.Attack);

            float dG = Flat(holder.Pos, Cage);
            float since = Time.time - phaseAt;
            if (phase == Phase.Setup)
            {
                if (dG > 25f) { phaseAt = Time.time; }
                if (NobodyBack(holder, dG)) { breakaway = true; Enter(Phase.Attack); return; }
                int ready = 0;
                for (int j = 0; j < men.Count; j++) if (Flat(men[j].Pos, World(spots[j])) < 2.5f) ready++;
                bool ballReady = Flat(holder.Pos, World(spots[ballJob])) < 2.5f;
                if ((ballReady && ready >= men.Count) || (since > 2.5f && ballReady && ready >= men.Count - 1) || since > 5f) StartRun();
            }
            else if (phase == Phase.Run)
            {
                if (StepDone(holder))
                {
                    int n = script[at].n;
                    while (at < script.Count && script[at].n == n) at++;
                    if (at >= script.Count) { SimStats.SetPlay(team, true); Enter(Phase.Finish); }
                    else EnterStep();
                }
                else if (Time.time - stepAt > 2f && at + 1 >= script.Count) { SimStats.SetPlay(team, true); Enter(Phase.Finish); } // the last man is covered: keep it and go
                else if (Time.time - stepAt > (script[at].what == Do.Pass ? 3.8f : 5f)) Begin(holder); // it isn't there: pull it out and set up again
            }
            else if (phase == Phase.Finish)
            {
                if (since > 2.6f && Clock > 11f) Begin(holder);
            }
            else if (phase == Phase.Attack)
            {
                // a rebound or a stopped break: there is time to run offense again
                if (Clock > 14f && since > (breakaway ? 3.5f : 1f)) { breakaway = false; Begin(holder); }
            }
        }

        void Enter(Phase p) { phase = p; phaseAt = Time.time; for (int j = 0; j < screens.Count; j++) screens[j] = -1; }

        /// <summary>A fast break: no defender is between the carrier and the keeper.</summary>
        bool NobodyBack(Athlete holder, float dG)
        {
            if (dG > 32f || Front(holder.Pos) < 3f) return false;
            foreach (var e in match.athletes)
                if (e.team != team && !e.isGoalie && !e.Out && Flat(e.Pos, Cage) < dG + 0.5f) return false;
            return true;
        }

        bool StepDone(Athlete holder)
        {
            float t = Time.time - stepAt;
            for (int i = at; i < script.Count && script[i].n == script[at].n; i++)
            {
                Step s = script[i];
                Athlete a = men[s.who];
                if (s.what == Do.Pass) { if (holder != men[s.to]) return false; }
                else if (t > 2.6f) continue;                                         // held up: don't let the whole play wait for him
                else if (s.what == Do.Screen) { if (!a.IsScreen) return false; }
                else if (Flat(a.Pos, World(s.spot)) > (a == holder ? 1.6f : 2.4f)) return false; // a cutter is fed in stride, not after he stops
            }
            return true;
        }

        // ------------------------------------------------------------------------------------------ what each player does

        Athlete NearestDefender(Vector3 p, out float dist)
        {
            Athlete best = null;
            dist = 99f;
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out) continue;
                float d = Flat(e.Pos, p);
                if (d < dist) { dist = d; best = e; }
            }
            return best;
        }

        /// <summary>
        /// How safely a pass gets there, in metres to spare: follows the ball along its flight and asks of every defender how close he
        /// could be to it by then. A ball that is still over his head doesn't count. Below 0 somebody can pick it off.
        /// </summary>
        float LaneRoom(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from; dir.y = 0f;
            float dist = dir.magnitude;
            if (dist < 0.5f) return 5f;
            dir /= dist;
            float speed = Mathf.Clamp(10f + dist * 0.7f, 12f, 24f), T = dist / speed; // as Athlete.PassTo throws it
            float g = 9.81f * match.ball.gravityScale, vy = (1.4f - 1.9f) / T + 0.5f * g * T;
            float room = 5f;
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out || !e.hasStick) continue;
                bool onPasser = Flat(e.Pos, from) < 4.5f;
                for (float x = 1f; x < dist - 1.4f; x += 1f)
                {
                    float t = x / speed;
                    if (1.9f + vy * t - 0.5f * g * t * t > 2.4f) continue;
                    // he needs a moment to read it, then he steps into the lane with his stick
                    float reach = 1.2f + (onPasser ? 2f * t : 1.5f * Mathf.Max(0f, t - 0.3f));
                    room = Mathf.Min(room, Flat(e.Pos, from + dir * x) - reach);
                }
            }
            return room;
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = 0f; a.y = 0f; b.y = 0f;
            Vector3 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 0.0001f) return Vector3.Distance(p, a);
            return Vector3.Distance(p, a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2));
        }

        /// <summary>Nobody runs or throws through the net: the straight line stays clear of it.</summary>
        bool NetInTheWay(Vector3 from, Vector3 to, float room)
        {
            return SegDist(Cage + Fwd * 1.1f, from, to) < room || SegDist(Cage, from, to) < room;
        }

        /// <summary>Where to run next to reach 'to': straight there, or around the crease when it is in the way.</summary>
        public Vector3 Route(Vector3 from, Vector3 to)
        {
            Vector3 G = Cage;
            if (SegDist(G, from, to) > 3.3f || Flat(from, to) < 1.5f) return to;
            Vector3 dir = to - from; dir.y = 0f;
            Vector3 off = from - G; off.y = 0f;
            if (off.sqrMagnitude < 0.01f) return to;
            Vector3 lat = Vector3.Cross(Vector3.up, dir.normalized);
            float side = Vector3.Dot(from + dir * 0.5f - G, lat) >= 0f ? 1f : -1f;
            // slide along a circle just outside the crease, on the side that is already nearer
            Vector3 tangent = Vector3.Cross(Vector3.up, off.normalized);
            if (Vector3.Dot(tangent, dir) + 0.5f * Vector3.Dot(tangent, lat * side) < 0f) tangent = -tangent;
            Vector3 next = G + (off.normalized + tangent * 0.8f).normalized * 4.3f;
            next.y = 0f;
            return next;
        }

        /// <summary>Off the ball: where to be, whether to run flat out, and who to screen (null = nobody).</summary>
        public Vector3 Job(Athlete a, Athlete holder, out bool sprint, out Athlete screenOn)
        {
            sprint = false;
            screenOn = null;
            int j = men.IndexOf(a);
            if (j < 0) return a.Pos;
            Vector3 home = World(spots[j]);

            if (screens[j] >= 0 && phase == Phase.Run)
            {
                Athlete mate = men[screens[j]];
                float dist;
                Athlete d = NearestDefender(mate.Pos, out dist);
                Vector3 going = NextSpotOf(screens[j]) - mate.Pos; going.y = 0f;
                sprint = Flat(a.Pos, mate.Pos) > 4f;
                if (d != null && dist < 5f)
                {
                    // plant on the shoulder of his defender, on the side he is about to go
                    screenOn = d;
                    return d.Pos + going.normalized * 1.1f;
                }
                return mate.Pos + going.normalized * 1.8f;
            }

            float far = Flat(a.Pos, home);
            if (far > 2f) { sprint = phase != Phase.Setup || far > 4f; return Route(a.Pos, home); }

            // on his spot: stay available. Slide a couple of metres to wherever the passer can see him
            float at0;
            if (!openAt.TryGetValue(a, out at0) || Time.time >= at0)
            {
                openAt[a] = Time.time + 0.25f;
                Vector3 last;
                if (!openSpot.TryGetValue(a, out last)) last = home;
                bool covered;
                openSpot[a] = GetOpen(a, home, last, holder, phase == Phase.Run && at < script.Count && script[at].what == Do.Pass && script[at].to == j, out covered);
                if (covered) working.Add(a);
                else working.Remove(a);
            }
            // marked: he runs to shake his man instead of strolling there
            sprint = working.Contains(a) && Flat(a.Pos, openSpot[a]) > 1.2f;
            return openSpot[a];
        }

        /// <summary>
        /// Where to stand to be there for the man with the ball. A player who is unmarked with a clear lane barely moves; one who
        /// is covered looks all around his spot, farther out, for room and a lane, without crowding a teammate.
        /// </summary>
        Vector3 GetOpen(Athlete a, Vector3 home, Vector3 last, Athlete holder, bool next, out bool covered)
        {
            covered = false;
            if (holder == null) return home;
            float mine;
            NearestDefender(home, out mine);
            covered = mine < 2.6f || LaneRoom(holder.Pos, home) < 0.3f;
            // the next man on the list works harder for it, and pops out farther the longer his man denies him
            float reach = covered ? (next && Time.time - stepAt > 0.8f ? 4.2f : 3.2f) : (next ? 2.4f : 1.4f);
            Vector3 best = home;
            float bestScore = -99f;
            for (int i = 0; i < 9; i++)
            {
                Vector3 s = i == 0 ? home : home + Quaternion.AngleAxis(i * 45f, Vector3.up) * Fwd * reach;
                s.x = Mathf.Clamp(s.x, -(LacrosseMatch.HalfWid - 2f), LacrosseMatch.HalfWid - 2f);
                if (i > 0 && Flat(s, Cage) < 4.5f) continue; // not into the crease
                float d;
                NearestDefender(s, out d);
                float score = Mathf.Min(d, 4f) * 0.5f + Mathf.Min(LaneRoom(holder.Pos, s), 2.5f) - (i == 0 ? 0f : 0.5f);
                foreach (var mate in men)
                    if (mate != a && Flat(mate.Pos, s) < 4f) { score -= 1f; break; }
                if (Front(s) > 3f && Flat(s, Cage) < 11f) score += 0.4f; // open where he can shoot from
                if (Flat(s, last) < 1.5f) score += 0.35f;                // stick with a choice so he does not dither
                if (score > bestScore) { bestScore = score; best = s; }
            }
            return best;
        }

        Vector3 NextSpotOf(int job)
        {
            for (int i = at; i < script.Count; i++)
                if (script[i].what == Do.Run && script[i].who == job) return World(script[i].spot);
            return World(spots[job]);
        }

        /// <summary>The man with the ball asks what the play wants from him.</summary>
        public Orders ForCarrier(Athlete a)
        {
            var o = new Orders();
            int j = men.IndexOf(a);
            if (!Active || j < 0) return o;
            if (phase == Phase.Attack || phase == Phase.Finish)
            {
                // from behind the cage he first has to come around to the front
                if (Front(a.Pos) > 2f) return o;
                o.active = true;
                o.drive = true;
                float side = a.Pos.x >= 0f ? 1f : -1f;
                o.spot = Route(a.Pos, Cage - Fwd * 4.5f + Vector3.right * side * 4.5f);
                return o;
            }
            o.active = true;
            o.spot = Route(a.Pos, World(spots[j]));
            if (phase != Phase.Run || at >= script.Count) return o;
            for (int i = at; i < script.Count && script[i].n == script[at].n; i++)
            {
                Step s = script[i];
                if (s.who != j) continue;
                if (s.what == Do.Pass) { o.passTo = men[s.to]; o.waited = Time.time - stepAt; }
                else if (s.what == Do.Run) { o.drive = true; o.look = Front(a.Pos) > 3f; }
            }
            if (o.passTo != null && at + 1 >= script.Count) { o.feed = true; o.look = Front(a.Pos) > 3f; } // last pass of the play: his own shot is an option
            return o;
        }

        /// <summary>A pass to him would get there: he has a step on his man, the lane is open and the net is not in the way.</summary>
        public bool CanFeed(Athlete from, Athlete to, float needOpen, float needLane)
        {
            if (to == null || !to.hasStick || to.Out || to.Stunned) return false;
            float d = Flat(from.Pos, to.Pos), open;
            if (d < 2.5f || d > 26f) return false;
            if (match.PassWouldBeOverAndBack(team, from.Pos, to.Pos)) return false;
            NearestDefender(to.Pos, out open);
            return open >= needOpen && LaneRoom(from.Pos, to.Pos) >= needLane && !NetInTheWay(from.Pos, to.Pos, 1.7f);
        }

        /// <summary>His man is standing in the passing lane: step back and around him until the lane is there (zero = no need).</summary>
        public Vector3 ClearHands(Athlete a, Orders o)
        {
            if (o.passTo == null || Flat(a.Pos, o.spot) > 3.5f) return Vector3.zero;
            float d;
            Athlete e = NearestDefender(a.Pos, out d);
            if (e == null || d > 4f || LaneRoom(a.Pos, o.passTo.Pos) > 0.6f) return Vector3.zero;
            Vector3 lane = o.passTo.Pos - a.Pos; lane.y = 0f; lane.Normalize();
            Vector3 off = e.Pos - a.Pos; off.y = 0f;
            if (Vector3.Dot(off, lane) < -0.3f) return Vector3.zero; // he is behind the throw
            Vector3 side = off - lane * Vector3.Dot(off, lane);
            Vector3 go = side.sqrMagnitude > 0.04f ? -side.normalized : -Fwd;
            Vector3 dir = (go - off.normalized * 0.6f).normalized;
            float edge = LacrosseMatch.HalfWid - 1.5f;
            if (Mathf.Abs(a.Pos.x) > edge && dir.x * a.Pos.x > 0f) dir = (-Fwd - off.normalized * 0.3f).normalized; // no room at the sideline
            return dir;
        }

        /// <summary>Reads the field for the carrier: a teammate standing free right in front of the cage, whatever the play says.</summary>
        public Athlete FreeInFront(Athlete from)
        {
            Athlete best = null;
            float bestScore = 0f;
            foreach (var a in men)
            {
                if (a == from) continue;
                float f = Front(a.Pos), d = Flat(a.Pos, Cage);
                if (f < 3f || d > 10.5f || Mathf.Abs(a.Pos.x) > 8f || d > Flat(from.Pos, Cage) + 3f) continue;
                if (!CanFeed(from, a, 2.4f, 0.8f)) continue;
                if (12f - d > bestScore) { bestScore = 12f - d; best = a; }
            }
            return best;
        }
    }
}
