using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Team offense for the bots (one per team, like TeamDefense). It does two things:
    ///
    ///  1. SPACING. Off-ball attackers stand on fixed spots around the cage (wings, crease, top, low wings) instead of
    ///     following the ball carrier, so the offense is spread out and the defense has to cover the whole field.
    ///     Spots are re-assigned by proximity; a player who just finished a cut keeps the spot he ended on.
    ///
    ///  2. PLAYS. Every couple of seconds one off-ball player runs a cut:
    ///       V-CUT      defender is tight: step toward the cage, plant, break out to the ball to get open.
    ///       BACKDOOR   his defender is watching the ball (between him and the ball) or left him to slide: slip behind
    ///                  the defender to the doorstep for an easy pass and shot.
    ///       CLEAR-OUT  the carrier is being pressed and I am in his path: run through the crease to the weak side,
    ///                  taking my defender (and help) with me so the carrier has room to dodge.
    ///     While a cutter is open (no defender close, clean lane) the carrier passes to him; the pass leads him.
    ///
    /// Athletes ask for their job with Get(). The carrier asks CutterOpen() who to pass to.
    /// </summary>
    public class OffenseBrain
    {
        public enum Kind { None, VCut, Backdoor, ClearOut }

        public struct Job
        {
            public Vector3 spot;   // where to run / stand
            public bool sprint;    // true while cutting: run flat out at the spot instead of easing in
            public Kind kind;
        }

        class State
        {
            public Kind kind;
            public Vector3[] pts;      // waypoints of the current cut
            public int leg;
            public float start, legStart, holdUntil;
            public bool arrived;       // reached the last waypoint: wait there for the pass
            public float nextPlayAt;   // this player's own cooldown between cuts
        }

        // spot layout around the cage: x = distance out from the goal along the attack axis, y = lateral (scaled by field width)
        static readonly Vector2[] SlotDefs =
        {
            new Vector2(10f, -12f),   // left wing
            new Vector2(10f, 12f),    // right wing
            new Vector2(5.8f, 0f),    // crease / doorstep
            new Vector2(15f, 0f),     // top
            new Vector2(7.5f, -7f),   // low left
            new Vector2(7.5f, 7f),    // low right
        };

        const float DoorstepD = 4.8f; // just outside the crease (radius 2.74)

        readonly LacrosseMatch match;
        readonly int team;
        readonly Dictionary<Athlete, State> st = new Dictionary<Athlete, State>();
        readonly Dictionary<Athlete, Vector3> slotPos = new Dictionary<Athlete, Vector3>();
        float nextAssign, nextTeamPlayAt, lastCall = -99f, labelUntil;
        string label = "";
        Kind lastKind = Kind.None;

        /// <summary>The playbook. It runs the offense whenever there is a set for the players on the field; the spots and cuts below are the backup.</summary>
        public readonly SetOffense sets;

        public OffenseBrain(LacrosseMatch m, int t) { match = m; team = t; sets = new SetOffense(m, t); }

        /// <summary>Name of the play that was just started (for the HUD), or empty.</summary>
        public string PlayLabel { get { return sets.Active ? sets.Label : Time.time < labelUntil ? label : ""; } }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return (a - b).magnitude; }
        Vector3 Fwd { get { return team == 0 ? Vector3.forward : Vector3.back; } }

        State GetState(Athlete a)
        {
            State s;
            if (!st.TryGetValue(a, out s)) { s = new State(); s.nextPlayAt = Time.time + Random.Range(0.5f, 2.5f); st[a] = s; }
            return s;
        }

        void ResetPossession()
        {
            st.Clear();
            slotPos.Clear();
            lastKind = Kind.None;
            nextAssign = 0f;
            nextTeamPlayAt = Time.time + 1.4f; // get spread out first, then start cutting
        }

        // ------------------------------------------------------------------------------------------ the clear

        class ClearState
        {
            public int role;          // 0 outlet (short, wide), 1 breaker (midfield), 2 hold (waits at the line)
            public int side;          // -1 / +1 in x
            public float startAt;     // a slow reaction delays the break (a mistake)
            public Vector3 offset;    // a sloppy player picks a poor spot
            public Vector3 spot;
            public float nextEval;
        }

        readonly Dictionary<Athlete, ClearState> clr = new Dictionary<Athlete, ClearState>();
        float clearLastCall = -99f, clearStart;

        /// <summary>
        /// Our goalie has the ball. Players get open for him: the two nearest the cage are the OUTLETS (short and wide, and they
        /// step back toward the keeper if smothered), midfielders BREAK upfield to the sides, and the rest HOLD at the line.
        /// Each player re-picks his exact spot from a few candidates, taking the one furthest from any defender.
        /// Mistakes: some players start late, some pick a poor spot.
        /// </summary>
        public Job ClearJob(Athlete a, Athlete goalie)
        {
            if (Time.time - clearLastCall > 1.0f) AssignClear();
            clearLastCall = Time.time;

            ClearState c;
            Job j;
            j.kind = Kind.None;
            j.sprint = false;
            if (!clr.TryGetValue(a, out c)) { j.spot = a.Pos; return j; }

            if (Time.time < c.startAt) { j.spot = a.Pos; return j; } // slow off the mark

            if (Time.time >= c.nextEval)
            {
                c.nextEval = Time.time + 0.3f;
                c.spot = PickClearSpot(a, c);
            }
            j.spot = c.spot;
            j.sprint = Time.time - c.startAt < 2.0f;
            return j;
        }

        void AssignClear()
        {
            clr.Clear();
            clearStart = Time.time;
            Vector3 g0 = match.GoalPos(team);
            var P = new List<Athlete>();
            foreach (var a in match.athletes)
                if (a.team == team && !a.isGoalie && !a.isControlled) P.Add(a);
            P.Sort((x, y) => Flat(x.Pos, g0).CompareTo(Flat(y.Pos, g0)));

            int n = P.Count;
            int nOut = n >= 4 ? 2 : 1;
            int nHold = n >= 6 ? 2 : (n >= 3 ? 1 : 0);
            float slow = 0.28f * (1.4f - match.botSkill);   // chance of a slow start
            float sloppy = 0.18f * (1.4f - match.botSkill); // chance of a poor spot
            int outSide = Random.value < 0.5f ? -1 : 1;
            int brkSide = Random.value < 0.5f ? -1 : 1;
            int holdSide = Random.value < 0.5f ? -1 : 1;
            for (int i = 0; i < n; i++)
            {
                var c = new ClearState();
                if (i < nOut) { c.role = 0; c.side = outSide; outSide = -outSide; }
                else if (i >= n - nHold) { c.role = 2; c.side = holdSide; holdSide = -holdSide; }
                else { c.role = 1; c.side = brkSide; brkSide = -brkSide; }
                c.startAt = clearStart + (Random.value < slow ? Random.Range(0.45f, 1.1f) : Random.Range(0f, 0.15f));
                c.offset = Random.value < sloppy ? new Vector3(Random.Range(-5f, 5f), 0f, Random.Range(-3f, 3f)) : Vector3.zero;
                c.spot = P[i].Pos;
                clr[P[i]] = c;
            }
        }

        Vector3 PickClearSpot(Athlete a, ClearState c)
        {
            Vector3 g0 = match.GoalPos(team);
            Vector3 fwd = Fwd;
            float F = LacrosseMatch.HalfWid, GZ = LacrosseMatch.GoalZ;
            float d, lat;
            if (c.role == 0) { d = 11.5f; lat = c.side * F * 0.62f; }
            else if (c.role == 1) { d = GZ * 0.72f; lat = c.side * F * 0.45f; }
            else { d = GZ - 1.5f; lat = c.side * F * 0.3f; }   // hold: just short of the midline

            Vector3 baseSpot = g0 + fwd * d + Vector3.right * lat + c.offset;
            // candidates: the base spot, shifted wider / narrower; outlets also come back toward the keeper when smothered
            Vector3[] cand = { baseSpot, baseSpot + Vector3.right * 4f, baseSpot - Vector3.right * 4f, baseSpot + fwd * 3f, baseSpot - fwd * 3f };
            Vector3 best = baseSpot;
            float bestScore = -99f;
            for (int i = 0; i < cand.Length; i++)
            {
                Vector3 s = cand[i];
                s.x = Mathf.Clamp(s.x, -(F - 2f), F - 2f);
                s.z = Mathf.Clamp(s.z, -(LacrosseMatch.GoalZ + 1f), LacrosseMatch.GoalZ + 1f);
                if (Flat(s, g0) < 5.5f) continue; // out of the crease area
                float clear = 8f;
                foreach (var e in match.athletes)
                {
                    if (e.team == team || e.isGoalie) continue;
                    clear = Mathf.Min(clear, Flat(e.Pos, s));
                }
                float score = clear - 0.12f * Flat(s, baseSpot) - 0.05f * Flat(s, a.Pos);
                if (score > bestScore) { bestScore = score; best = s; }
            }
            // an outlet who is covered tight steps back toward the goalie (the keeper's safety valve)
            if (c.role == 0)
            {
                float near = 9f;
                foreach (var e in match.athletes) { if (e.team != team && !e.isGoalie) near = Mathf.Min(near, Flat(e.Pos, a.Pos)); }
                if (near < 2.2f) best = g0 + fwd * 7.5f + Vector3.right * c.side * F * 0.4f;
            }
            return best;
        }

        // ------------------------------------------------------------------------------------------ per-athlete job

        public Job Get(Athlete a, Athlete holder)
        {
            if (Time.time - lastCall > 0.8f) ResetPossession();
            lastCall = Time.time;
            if (Time.time >= nextAssign) { Assign(holder); nextAssign = Time.time + 0.25f; }

            State s = GetState(a);
            Vector3 slot;
            if (!slotPos.TryGetValue(a, out slot)) slot = a.Pos;

            // standing on a spot: drift a little so the defender has to keep adjusting
            Job j;
            j.spot = slot + Vector3.right * (Mathf.Sin(Time.time * 0.7f + a.index * 1.9f) * 1.1f);
            j.sprint = false;
            j.kind = Kind.None;

            if (s.kind != Kind.None)
            {
                if (Advance(a, s, ref j)) return j;
                EndPlay(s);
                j.spot = slot;
                j.sprint = false;
                j.kind = Kind.None;
            }
            return j;
        }

        // true while the cut is still running
        bool Advance(Athlete a, State s, ref Job j)
        {
            if (a.Stunned || !a.hasStick || s.pts == null || s.pts.Length == 0) return false;
            if (Time.time - s.start > 5f) return false;

            Vector3 target = s.pts[s.leg];
            j.kind = s.kind;
            j.spot = target;

            if (s.arrived)
            {
                if (Time.time >= s.holdUntil) return false;
                j.sprint = false;
                return true;
            }

            j.sprint = true;
            if (Flat(a.Pos, target) < 1.0f || Time.time - s.legStart > 1.6f)
            {
                if (s.leg >= s.pts.Length - 1)
                {
                    s.arrived = true;
                    s.holdUntil = Time.time + 1.1f;
                    j.sprint = false;
                }
                else
                {
                    s.leg++;
                    s.legStart = Time.time;
                    j.spot = s.pts[s.leg];
                }
            }
            return true;
        }

        /// <summary>A pass was thrown to this player: his cut is over, he is catching now.</summary>
        public void OnPass(Athlete receiver)
        {
            State s;
            if (st.TryGetValue(receiver, out s) && s.kind != Kind.None) EndPlay(s);
        }

        void EndPlay(State s)
        {
            s.kind = Kind.None;
            s.pts = null;
            s.arrived = false;
            s.nextPlayAt = Time.time + Random.Range(4f, 7f);
        }

        // ------------------------------------------------------------------------------------------ spacing

        Vector3 ClampField(Vector3 p, Vector3 G)
        {
            float limX = LacrosseMatch.HalfWid - 3f;
            p.x = Mathf.Clamp(p.x, -limX, limX);
            float limZ = LacrosseMatch.GoalZ + 1f;
            p.z = Mathf.Clamp(p.z, -limZ, limZ);
            Vector3 fg = p - G;
            fg.y = 0f;
            if (fg.magnitude < DoorstepD) p = G + (fg.sqrMagnitude < 0.01f ? -Fwd : fg.normalized) * DoorstepD;
            p.y = 0f;
            return p;
        }

        void Assign(Athlete holder)
        {
            if (holder == null || holder.team != team || holder.isGoalie) return;
            Vector3 G = match.GoalPos(1 - team);
            Vector3 fwd = Fwd;
            float sx = LacrosseMatch.HalfWid / 19f;

            // the bots that are free to be placed (screeners / rollers are run by their own code, the human runs himself)
            var P = new List<Athlete>();
            foreach (var a in match.athletes)
                if (a.team == team && !a.isGoalie && !a.Out && a != holder && !a.isControlled && !a.Busy) P.Add(a);
            if (P.Count == 0) return;

            // spots, skipping any the carrier is standing on
            var slots = new List<Vector3>();
            foreach (var sd in SlotDefs)
            {
                if (slots.Count >= P.Count) break;
                Vector3 sp = ClampField(G - fwd * sd.x + Vector3.right * (sd.y * sx), G);
                if (Flat(sp, holder.Pos) < 4.5f) continue;
                slots.Add(sp);
            }
            int pad = 0;
            while (slots.Count < P.Count)
            {
                float side = (pad % 2 == 0) ? -1f : 1f;
                slots.Add(ClampField(G - fwd * (12f + pad * 1.5f) + Vector3.right * (side * 6f * sx), G));
                pad++;
            }

            // nearest-first matching of players to spots, with a little stickiness so they don't swap back and forth
            var pairs = new List<KeyValuePair<float, int>>();
            for (int i = 0; i < P.Count; i++)
            {
                Vector3 prev;
                bool hasPrev = slotPos.TryGetValue(P[i], out prev);
                for (int j = 0; j < slots.Count; j++)
                {
                    float d = Flat(P[i].Pos, slots[j]);
                    if (hasPrev && Flat(prev, slots[j]) < 2.5f) d -= 1.5f;
                    pairs.Add(new KeyValuePair<float, int>(d, i * 16 + j));
                }
            }
            pairs.Sort((x, y) => x.Key.CompareTo(y.Key));
            var usedP = new HashSet<int>();
            var usedS = new HashSet<int>();
            foreach (var pr in pairs)
            {
                int i = pr.Value / 16, j = pr.Value % 16;
                if (usedP.Contains(i) || usedS.Contains(j)) continue;
                usedP.Add(i);
                usedS.Add(j);
                slotPos[P[i]] = slots[j];
            }

            // time for a play?
            float hd = Flat(holder.Pos, G);
            if (Time.time >= nextTeamPlayAt && hd < 30f && hd > 5f) TryLaunch(P, holder, G);
        }

        // ------------------------------------------------------------------------------------------ choosing a play

        void TryLaunch(List<Athlete> P, Athlete holder, Vector3 G)
        {
            TeamDefense defRole = match.defense[1 - team];
            var enemies = new List<Athlete>();
            float pressD = 99f;
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out) continue;
                enemies.Add(e);
                pressD = Mathf.Min(pressD, Flat(e.Pos, holder.Pos));
            }
            if (enemies.Count == 0) return;

            Athlete bestA = null;
            Athlete bestMan = null;
            Kind bestK = Kind.None;
            float bestS = 0.85f;

            foreach (var a in P)
            {
                State s = GetState(a);
                if (s.kind != Kind.None || Time.time < s.nextPlayAt || a.Stunned || !a.hasStick) continue;
                float dG = Flat(a.Pos, G);

                // who is guarding me: the off-ball defender whose man is me
                Athlete man = null;
                foreach (var e in enemies)
                {
                    TeamDefense.Role r = defRole.Get(e, holder);
                    if (!r.onBall && r.man == a) { man = e; break; }
                }
                float dm = man != null ? Flat(man.Pos, a.Pos) : 99f;
                float rnd = Random.value * 0.35f;

                // BACKDOOR: my defender is between me and the ball (watching it), or nobody picked me up after a slide
                if (man != null && dm < 4.5f && dG < 22f)
                {
                    Vector3 toBall = holder.Pos - a.Pos; toBall.y = 0f;
                    Vector3 toMan = man.Pos - a.Pos; toMan.y = 0f;
                    bool denying = toBall.sqrMagnitude > 0.01f && toMan.sqrMagnitude > 0.01f && Vector3.Dot(toBall.normalized, toMan.normalized) > 0.35f;
                    float sc = (denying ? 1.1f : 0.5f) + rnd + (Flat(holder.Pos, G) < 18f ? 0.2f : 0f) - (lastKind == Kind.Backdoor ? 0.4f : 0f);
                    if (sc > bestS) { bestS = sc; bestA = a; bestMan = man; bestK = Kind.Backdoor; }
                }
                else if (man == null && dG < 20f)
                {
                    float sc = 1.0f + rnd - (lastKind == Kind.Backdoor ? 0.4f : 0f);
                    if (sc > bestS) { bestS = sc; bestA = a; bestMan = null; bestK = Kind.Backdoor; }
                }

                // V-CUT: a defender is tight on me: set him up, then break out to the ball
                if (man != null && dm < 3.6f)
                {
                    float sc = 0.75f + rnd + (dG > 9f ? 0.15f : 0f) - (lastKind == Kind.VCut ? 0.4f : 0f);
                    if (sc > bestS) { bestS = sc; bestA = a; bestMan = man; bestK = Kind.VCut; }
                }

                // CLEAR-OUT: the carrier is being pressed and I am ahead of him in his path: cut through to the weak side
                if (pressD < 4.5f)
                {
                    Vector3 hg = G - holder.Pos; hg.y = 0f;
                    float hl = hg.magnitude;
                    if (hl > 0.1f)
                    {
                        Vector3 hdir = hg / hl;
                        Vector3 rel = a.Pos - holder.Pos; rel.y = 0f;
                        float along = Vector3.Dot(rel, hdir);
                        float lat = Mathf.Abs(Vector3.Dot(rel, new Vector3(-hdir.z, 0f, hdir.x)));
                        if (along > 3f && along < 15f && lat < 6f)
                        {
                            float sc = 1.0f + rnd - (lastKind == Kind.ClearOut ? 0.4f : 0f);
                            if (sc > bestS) { bestS = sc; bestA = a; bestMan = man; bestK = Kind.ClearOut; }
                        }
                    }
                }
            }

            if (bestA == null) return;
            StartPlay(bestA, bestK, holder, G, bestMan);
            nextTeamPlayAt = Time.time + Mathf.Lerp(3.2f, 1.8f, match.botSkill) + Random.Range(0f, 1f);
        }

        // ------------------------------------------------------------------------------------------ building the cuts

        void StartPlay(Athlete a, Kind kind, Athlete holder, Vector3 G, Athlete man)
        {
            SimStats.Play(team, kind);
            Vector3 fwd = Fwd;
            Vector3 doorstep = G - fwd * DoorstepD;
            Vector3[] pts;
            string name;

            if (kind == Kind.VCut)
            {
                // step toward the cage (sell the cut inside), then break back out to the ball side
                Vector3 inward = G - a.Pos; inward.y = 0f;
                Vector3 p1 = a.Pos + inward.normalized * 3.0f;
                Vector3 hdir = G - holder.Pos; hdir.y = 0f;
                hdir = hdir.sqrMagnitude > 0.01f ? hdir.normalized : fwd;
                float sgn = Vector3.Dot(a.Pos - holder.Pos, Vector3.Cross(Vector3.up, hdir)) >= 0f ? 1f : -1f; // break to my own side, at either end
                Vector3 p2 = holder.Pos + Quaternion.AngleAxis(sgn * 55f, Vector3.up) * hdir * 7.5f;
                pts = new[] { ClampField(p1, G), ClampField(p2, G) };
                name = "V-CUT";
            }
            else if (kind == Kind.Backdoor)
            {
                if (man != null)
                {
                    // sell it toward the ball, then slip behind the defender on my side and finish at the doorstep
                    Vector3 toBall = holder.Pos - a.Pos; toBall.y = 0f;
                    Vector3 sell = a.Pos + (toBall.sqrMagnitude > 0.01f ? toBall.normalized : fwd) * 1.6f;
                    Vector3 toG = G - man.Pos; toG.y = 0f;
                    toG = toG.sqrMagnitude > 0.01f ? toG.normalized : fwd;
                    Vector3 lat = new Vector3(-toG.z, 0f, toG.x);
                    float sgn = Vector3.Dot(a.Pos - man.Pos, lat) >= 0f ? 1f : -1f;
                    Vector3 behind = man.Pos + toG * 2.4f + lat * (sgn * 1.4f);
                    float u = (behind.x - G.x >= 0f ? 1f : -1f) * 2.4f;
                    Vector3 finish = doorstep + Vector3.right * u;
                    pts = new[] { ClampField(sell, G), ClampField(behind, G), ClampField(finish, G) };
                    name = "BACKDOOR CUT";
                }
                else
                {
                    float u = (a.Pos.x - G.x >= 0f ? 1f : -1f) * 2.4f;
                    pts = new[] { ClampField(doorstep + Vector3.right * u, G) };
                    name = "SLIP TO THE CREASE";
                }
            }
            else
            {
                // clear-out: run through the front of the crease to the side away from the ball
                float side = holder.Pos.x > 1f ? -1f : (holder.Pos.x < -1f ? 1f : (a.Pos.x >= 0f ? -1f : 1f));
                float sx = LacrosseMatch.HalfWid / 19f;
                Vector3 mid = G - fwd * 6.0f;
                Vector3 weak = G - fwd * 5.2f + Vector3.right * (side * 5.0f * sx);
                pts = new[] { ClampField(mid, G), ClampField(weak, G) };
                name = "CLEAR-OUT CUT";
            }

            State s = GetState(a);
            s.kind = kind;
            s.pts = pts;
            s.leg = 0;
            s.start = Time.time;
            s.legStart = Time.time;
            s.arrived = false;
            lastKind = kind;
            label = name;
            labelUntil = Time.time + 2.2f;
        }

        // ------------------------------------------------------------------------------------------ cutting through

        // One man at a time runs from one side of the cage to the other, in front of it or around the back, so that the
        // man on the ball always has somebody moving. It sits on top of the set plays.
        class Through
        {
            public Vector3[] pts;
            public int leg;
            public float until, seen;
        }

        const float ThroughSecs = 5f;
        readonly Dictionary<Athlete, Through> through = new Dictionary<Athlete, Through>();
        float nextThroughAt;

        public bool IsCuttingThrough(Athlete a)
        {
            Through t;
            return through.TryGetValue(a, out t) && Time.time < t.until && Time.time - t.seen < 0.5f;
        }

        public void GiveAndGo(Athlete a)
        {
            if (Flat(a.Pos, match.GoalPos(1 - team)) > 18f) return;
            StartThrough(a);
        }

        void StartThrough(Athlete a)
        {
            Vector3 G = match.GoalPos(1 - team), fwd = Fwd;
            float side = a.Pos.x >= G.x ? 1f : -1f;
            float sx = LacrosseMatch.HalfWid / 19f;
            var t = new Through { until = Time.time + ThroughSecs, seen = Time.time };
            // out toward the end line is "behind": past the net, then back up the far side
            if (Random.value < 0.45f)
                t.pts = new[] { G + Vector3.right * side * 5f + fwd * 1f, G + Vector3.right * side * 3f + fwd * 4.2f,
                                G - Vector3.right * side * 3f + fwd * 4.2f, G - Vector3.right * side * 6f * sx - fwd * 2f };
            else
                t.pts = new[] { G + Vector3.right * side * 3f - fwd * 5f, G - Vector3.right * side * 3f - fwd * 5f,
                                G - Vector3.right * side * 8f * sx - fwd * 8f };
            through[a] = t;
            nextThroughAt = Time.time + Random.Range(3.5f, 6f);
        }

        /// <summary>Where this off-ball bot runs next if it is cutting through, starting a cut when the ball has sat too long.
        /// 'holder' is null while a pass is in the air.</summary>
        public bool CutThrough(Athlete a, Athlete holder, out Vector3 spot)
        {
            spot = a.Pos;
            if (!a.hasStick || a.Stunned || a.Busy) { through.Remove(a); return false; }
            Through t;
            if (!through.TryGetValue(a, out t) || Time.time >= t.until || Time.time - t.seen > 0.5f)
            {
                through.Remove(a);
                if (holder == null || holder.isGoalie || Time.time < nextThroughAt || Time.time - holder.pickupTime < 1.6f) return false;
                Vector3 G = match.GoalPos(1 - team);
                float d = Flat(a.Pos, G);
                if (d < 4f || d > 18f || Flat(holder.Pos, G) > 24f || (match.possTeam == team && match.shotClock < 7f)) return false;
                foreach (var kv in through) if (IsCuttingThrough(kv.Key)) return false;
                if (Random.value > Time.deltaTime * 2f) return false; // whoever it is varies
                StartThrough(a);
                t = through[a];
            }
            t.seen = Time.time;
            if (Flat(a.Pos, t.pts[t.leg]) < 1.5f)
            {
                if (t.leg >= t.pts.Length - 1) { through.Remove(a); return false; }
                t.leg++;
            }
            spot = sets.Route(a.Pos, t.pts[t.leg]);
            return true;
        }

        // ------------------------------------------------------------------------------------------ passing to a cutter

        /// <summary>A teammate who is mid-cut, has made his move, has no defender close and a clean lane: pass to him.</summary>
        public Athlete CutterOpen(Athlete passer)
        {
            Vector3 G = match.GoalPos(1 - team);
            Athlete best = null;
            float bestScore = -1f;
            foreach (var kv in st)
            {
                Athlete a = kv.Key;
                State s = kv.Value;
                if (a == null || a == passer || a.Out || !a.hasStick || a.team != team || s.kind == Kind.None || s.pts == null) continue;
                bool madeHisMove = s.leg >= 1 || s.arrived || s.pts.Length == 1;
                if (!madeHisMove) continue;

                float d = Flat(a.Pos, passer.Pos);
                if (d < 4f || d > 24f) continue;
                if (match.PassWouldBeOverAndBack(team, passer.Pos, a.Pos)) continue;

                float open = 9f;
                bool laneOk = true;
                foreach (var e in match.athletes)
                {
                    if (e.team == team || e.isGoalie) continue;
                    open = Mathf.Min(open, Flat(e.Pos, a.Pos));
                    if (SegDist(e.Pos, passer.Pos, a.Pos) < 1.7f) laneOk = false;
                }
                if (open < 2.3f || !laneOk) continue;

                float score = open + (30f - Flat(a.Pos, G)) * 0.15f;
                if (score > bestScore) { bestScore = score; best = a; }
            }
            return best;
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = 0f; a.y = 0f; b.y = 0f;
            Vector3 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 0.0001f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
            return Vector3.Distance(p, a + ab * t);
        }
    }
}
