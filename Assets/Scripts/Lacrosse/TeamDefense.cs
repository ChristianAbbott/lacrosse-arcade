using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Team defense for the bots: man-to-man with help, like real lacrosse.
    ///  - One defender is on the ball. The rest sit goal-side of their man and sag toward the cage when the man is
    ///    far from it (they only play tight when the man is close to the goal or has the ball).
    ///  - When the carrier is near the cage or has beaten his defender, the nearest defender whose man is least
    ///    dangerous SLIDES to the ball. The slider stays on the ball (double team) and the other defenders ROTATE:
    ///    they re-cover the most dangerous uncovered attackers, leaving the far-side man open.
    ///  - When the ball is passed the roles are recomputed and the defenders scramble back out to their new men.
    ///  - On a fast break they run back, the man already goal-side slows the ball and the rest find someone to cover.
    ///  - How far out they pressure depends on the game: behind, late, or facing a tired carrier they go and take it;
    ///    ahead, or with nobody behind them to help, they sit in.
    /// One TeamDefense per team; athletes ask it for their role (cached, recomputed a few times a second).
    /// </summary>
    public class TeamDefense
    {
        public struct Role
        {
            public bool onBall;      // primary or slider: go play the carrier
            public bool sliding;     // this is the slider
            public Vector3 spot;     // where to stand when off the ball
            public Athlete man;      // who he is covering (may be null)
            public Mode mode;        // how the on-ball defender plays the carrier
            public float forceX;     // Force: the side (+1 / -1 in x) the carrier is being pushed toward
            public float pickUp;     // on the ball: how far from the cage he goes out to meet the carrier
            public bool sprint;      // caught on a fast break: run back, don't shuffle
        }

        const float PickUpAt = 12f;    // an even game: meet him about here; urgency moves it in or out
        const float PickUpSwing = 7f;  // how far urgency (-1..1) moves it
        const float BreakPickUp = 10f; // on a fast break, stop the ball here
        const float ShellOut = 11f;    // off-ball defenders usually stand no farther from the cage than this
        const float ChaseShellOut = 18f, BreakShellOut = 9f;
        const float ChaseAt = 0.6f;    // urgency above this: hunt the ball and deny the outlets
        float breakUntil;

        /// <summary>
        /// How the man on the ball plays the carrier.
        ///   Press: tight and aggressive near the cage - lots of checks, lunges.
        ///   Force: shade one shoulder to push the carrier toward the sideline (away from the middle and the cage), into help.
        ///   Soft : sit off, stay goal-side, keep him in front and make him pass or take a long shot. No gambling.
        /// </summary>
        public enum Mode { Press, Force, Soft }
        public string ModeLabel
        {
            get { return curMode == Mode.Press ? "PRESSING" : (curMode == Mode.Force ? "FORCING TO THE SIDELINE" : "PLAYING SOFT"); }
        }
        Mode curMode = Mode.Force;
        float modeUntil, forceX = 1f, aggr;
        Athlete lastHolder;

        readonly LacrosseMatch match;
        readonly int team;
        readonly Dictionary<Athlete, Role> roles = new Dictionary<Athlete, Role>();
        readonly Dictionary<Athlete, Athlete> lastMan = new Dictionary<Athlete, Athlete>();
        float nextCompute;
        Athlete primary, slider;
        float sliderUntil;

        public TeamDefense(LacrosseMatch m, int t) { match = m; team = t; }

        public Role Get(Athlete a, Athlete holder)
        {
            if (Time.time >= nextCompute) { Compute(holder); nextCompute = Time.time + 0.12f; }
            Role r;
            if (!roles.TryGetValue(a, out r)) { r.onBall = false; r.sliding = false; r.man = null; r.spot = a.Pos; }
            return r;
        }

        /// <summary>The man he was last given to cover, or null. For looks only: it works nothing out.</summary>
        internal Athlete Covering(Athlete a) { return roles.TryGetValue(a, out Role r) ? r.man : null; }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return (a - b).magnitude; }

        static bool BehindCage(Vector3 p, Vector3 goal) { return (p.z - goal.z) * Mathf.Sign(goal.z) > 0.5f; }

        void Compute(Athlete holder)
        {
            roles.Clear();
            Vector3 goal = match.GoalPos(team);
            var D = new List<Athlete>();
            var A = new List<Athlete>();
            foreach (var a in match.athletes)
            {
                if (a.isGoalie || a.Out) continue;
                if (a.team == team) { if (!a.Stunned) D.Add(a); }
                else if (a != holder) A.Add(a);
            }
            if (D.Count == 0 || holder == null) return;

            Vector3 hp = holder.Pos;
            float hd = Flat(hp, goal);
            bool ride = holder.isGoalie; // the other team's keeper has it: we are riding the clear, no sliding

            // 1. who is on the ball (a little stickiness so it doesn't flicker)
            Athlete best = null; float bd = 1e9f;
            foreach (var d in D) { float x = Flat(d.Pos, hp); if (x < bd) { bd = x; best = d; } }
            if (primary != null && D.Contains(primary) && Flat(primary.Pos, hp) < bd + 1.5f) best = primary;
            primary = best;
            if (ride) { Ride(D, A, holder, goal, hp); return; }

            // fast break: the ball is coming and there are not enough of us between it and the cage
            int back = 0, threats = 1;
            foreach (var d in D) if (Flat(d.Pos, goal) < hd + 1f) back++;
            foreach (var a in A) if (Flat(a.Pos, goal) < hd + 4f) threats++;
            Vector3 toCage = goal - hp; toCage.y = 0f;
            if (hd > 10f && back < D.Count && back < threats && Vector3.Dot(holder.velocity, toCage.normalized) > 2f) breakUntil = Time.time + 1f;
            bool onBreak = Time.time < breakUntil && back < D.Count;
            if (onBreak && Flat(primary.Pos, goal) > hd + 1f)
            {
                // the nearest man is trailing the play: whoever is already goal-side takes the ball
                float gb = 1e9f;
                foreach (var d in D)
                {
                    float x = Flat(d.Pos, hp);
                    if (Flat(d.Pos, goal) <= hd + 1f && x < gb) { gb = x; primary = d; }
                }
            }

            // screened? switch with the nearest teammate who can take the carrier (the screener's defender usually)
            if (primary.Screened && !ride && Random.value < 0.9f)
            {
                Athlete alt = null; float ad = 5f;
                foreach (var d in D)
                {
                    if (d == primary) continue;
                    float x = Flat(d.Pos, hp);
                    if (x < ad && !d.Screened) { ad = x; alt = d; }
                }
                if (alt != null) primary = alt;
            }

            // how do we play him? depends on where he is and a per-possession "personality" so it isn't always the same
            if (holder != lastHolder) { lastHolder = holder; aggr = Random.Range(-1f, 1f); modeUntil = 0f; }
            if (Time.time >= modeUntil)
            {
                float t1 = 10f + 2.5f * aggr;       // inside this: press
                float t2 = 22f + 3f * aggr;         // inside this: force him to a side; beyond: sit off
                curMode = hd < t1 ? Mode.Press : (hd < t2 ? (aggr > 0.55f ? Mode.Soft : Mode.Force) : Mode.Soft);
                if (ride) curMode = Mode.Press;
                if (Mathf.Abs(hp.x) > 2.5f || Mathf.Abs(forceX) < 0.5f) forceX = hp.x >= 0f ? 1f : -1f; // push him to the nearer sideline
                modeUntil = Time.time + 1.2f;
            }

            // 2. slide? the carrier is close to the cage, or has beaten his man (primary no longer goal-side)
            bool primaryGoalSide = Vector3.Dot(primary.Pos - hp, goal - hp) > 0f;
            bool beaten = Flat(primary.Pos, hp) > 3.6f || !primaryGoalSide;
            bool behind = BehindCage(hp, goal); // he can't score from there: nobody leaves his man for him
            bool needSlide = !ride && !behind && D.Count >= 2 && hd < 14f && (hd < 8.5f || beaten);
            bool keep = slider != null && D.Contains(slider) && slider != primary && Time.time < sliderUntil && hd < 16f && !behind;
            if (!needSlide && !keep) slider = null;
            else if (needSlide && (slider == null || !D.Contains(slider) || slider == primary))
            {
                // pick the nearest defender whose own man is least dangerous (far from the goal)
                Athlete pick = null; float ps = 1e9f;
                foreach (var d in D)
                {
                    if (d == primary) continue;
                    float manDanger = 0f;
                    Athlete m = NearestAttacker(d, A);
                    if (m != null) manDanger = Mathf.Max(0f, 16f - Flat(m.Pos, goal));
                    float s = Flat(d.Pos, hp) + 0.7f * manDanger;
                    if (s < ps) { ps = s; pick = d; }
                }
                slider = pick;
                sliderUntil = Time.time + 1.0f;
            }

            // roles for the ball defenders
            bool help = false;
            foreach (var d in D) if (d != primary && Flat(d.Pos, goal) < hd) help = true;
            float urgency = Urgency(holder, help);
            Mode mode = behind ? Mode.Soft : curMode;
            if (!behind)
            {
                if (onBreak) mode = hd < 10f ? Mode.Press : Mode.Soft;       // no gambling while outnumbered
                else if (urgency > ChaseAt && help) mode = Mode.Press;       // we need the ball
                else if (urgency < -0.5f && hd > 12f) mode = Mode.Soft;      // no need to risk anything
            }
            float pickUp = onBreak ? BreakPickUp : Mathf.Clamp(PickUpAt + PickUpSwing * urgency, 9.5f, 24f);
            Role r = new Role { onBall = true, sliding = false, man = holder, spot = hp, mode = mode, forceX = forceX, pickUp = pickUp, sprint = onBreak };
            roles[primary] = r;
            if (slider != null) { r.sliding = true; r.mode = Mode.Press; roles[slider] = r; } // the slide comes hard

            // 3. rotation: the remaining defenders cover the most dangerous uncovered attackers
            var rem = new List<Athlete>();
            foreach (var d in D) if (d != primary && d != slider) rem.Add(d);
            // everyone not already covered is picked up by whoever is closest. If there are more attackers than free
            // defenders, the least dangerous attackers (farthest from the cage) are the ones left open.
            A.Sort((x, y) => Flat(x.Pos, goal).CompareTo(Flat(y.Pos, goal)));
            while (A.Count > rem.Count && A.Count > 0) A.RemoveAt(A.Count - 1);

            var pairs = new List<KeyValuePair<float, int>>();
            for (int i = 0; i < rem.Count; i++)
                for (int j = 0; j < A.Count; j++)
                {
                    float dist = Flat(rem[i].Pos, A[j].Pos);
                    Athlete prev;
                    if (lastMan.TryGetValue(rem[i], out prev) && prev == A[j]) dist -= 1.2f; // small stickiness so they don't swap back and forth
                    pairs.Add(new KeyValuePair<float, int>(dist, i * 16 + j));
                }
            pairs.Sort((x, y) => x.Key.CompareTo(y.Key));
            var usedD = new HashSet<int>();
            var usedA = new HashSet<int>();
            var assign = new Dictionary<Athlete, Athlete>();
            foreach (var pr in pairs)
            {
                int i = pr.Value / 16, j = pr.Value % 16;
                if (usedD.Contains(i) || usedA.Contains(j)) continue;
                usedD.Add(i); usedA.Add(j);
                assign[rem[i]] = A[j];
            }
            lastMan.Clear();
            foreach (var kv in assign) lastMan[kv.Key] = kv.Value;

            // 4. where each off-ball defender stands
            foreach (var d in rem)
            {
                Athlete man;
                assign.TryGetValue(d, out man);
                Vector3 spot;
                if (man == null)
                {
                    // spare defender: sit in the middle of the shell between the ball and the cage
                    Vector3 dirB = hp - goal; dirB.y = 0f;
                    spot = goal + dirB.normalized * 6.5f;
                }
                else
                {
                    Vector3 mp = man.Pos;
                    float dm = Flat(mp, goal);
                    Vector3 toGoal = goal - mp; toGoal.y = 0f; toGoal.Normalize();
                    float gap;
                    if (ride) gap = 1.6f;                                   // riding: tight on the outlets
                    else if (dm < 9f) gap = 1.8f;                           // man is close to the cage: tight
                    else gap = Mathf.Lerp(2.2f, 4.5f, Mathf.Clamp01((dm - 9f) / 12f)); // farther away: sag off, but stay closer than before
                    spot = mp + toGoal * gap;

                    // help side: shade a bit toward the ball so the passing lane is awkward
                    Vector3 toBall = hp - spot; toBall.y = 0f;
                    float shade = dm < 10f ? 0.8f : 1.8f;
                    if (toBall.magnitude > 0.1f) spot += toBall.normalized * Mathf.Min(shade, toBall.magnitude);
                    if (curMode == Mode.Force && !ride) spot.x += forceX * 1.0f; // help waits on the side we're pushing him toward

                    // chasing the game: get up into the man and take the pass away. Otherwise stay in the shell.
                    bool chase = !onBreak && urgency > ChaseAt;
                    if (chase && toBall.magnitude > 0.1f) spot = mp + (hp - mp).normalized * 1.6f;
                    float shell = onBreak ? BreakShellOut : (chase ? ChaseShellOut : ShellOut);
                    Vector3 fromGoal = spot - goal; fromGoal.y = 0f;
                    if (fromGoal.magnitude > shell) spot = goal + fromGoal.normalized * shell;
                }
                // his man is behind the cage: wait for him in front of it, on the side he is on, where he can also help on cutters
                if (man != null && !ride && BehindCage(man.Pos, goal))
                    spot = goal + new Vector3(Mathf.Clamp(man.Pos.x, -2.5f, 2.5f), 0f, -Mathf.Sign(goal.z) * 4.5f);
                // out of the crease, within the field
                Vector3 fg = spot - goal; fg.y = 0f;
                if (fg.magnitude < 4.3f) spot = goal + (fg.sqrMagnitude < 0.01f ? Vector3.forward : fg.normalized) * 4.3f;
                spot.y = 0f;
                roles[d] = new Role { onBall = false, sliding = false, man = man, spot = spot, sprint = onBreak };
            }
        }

        /// <summary>-1 = sit in and protect the cage, +1 = go and get the ball. Read from the game, with some mood mixed in.</summary>
        float Urgency(Athlete holder, bool help)
        {
            float u = aggr * 0.4f;
            int down = match.score[1 - team] - match.score[team];
            float late = match.overtime || match.half < 2 ? 0f : Mathf.Clamp01(1f - match.timeLeft / 60f); // builds over the last minute
            if (down > 0) u += Mathf.Min(down, 3) * 0.2f + late * 0.7f;
            else if (down < 0) u -= Mathf.Min(-down, 3) * 0.1f + late * 0.5f;
            if (holder.stamina < 0.3f) u += 0.3f; // he is gassed: go at him
            if (!help) u -= 0.3f;                 // beat me and there is nobody left
            return Mathf.Clamp(u, -1f, 1f);
        }

        // ------------------------------------------------------------------------------------------ riding the clear

        float rideLast = -99f;
        int rideDrop;
        float rideTight, rideDeny;
        readonly Dictionary<Athlete, float> rideLate = new Dictionary<Athlete, float>();

        /// <summary>
        /// The other team's goalie has the ball (a clear). Each clear the team picks a plan, so it is never the same:
        ///   - one defender pressures the goalie at the crease edge,
        ///   - some defenders DROP back to our own half so the offense can't get a man-up break,
        ///   - the others RIDE their man: either tight and goal-side, or DENY - stand in the passing lane between the goalie
        ///     and the nearest outlet so the keeper has nobody to throw to.
        /// A defender may also be slow to react (a mistake), so the keeper sometimes finds a man open.
        /// </summary>
        void Ride(List<Athlete> D, List<Athlete> A, Athlete holder, Vector3 goal, Vector3 hp)
        {
            if (Time.time - rideLast > 1.0f)
            {
                int n = D.Count;
                rideDrop = n >= 2 ? Mathf.Clamp(Mathf.RoundToInt(n * Random.Range(0.1f, 0.4f)), 0, n - 2) : 0;
                rideTight = Random.Range(1.2f, 2.2f);
                rideDeny = Random.Range(0.3f, 0.7f);
                rideLate.Clear();
                float slow = 0.26f * (1.4f - match.botSkill); // chance a defender is slow to pick up his man
                foreach (var d in D) rideLate[d] = Random.value < slow ? Time.time + Random.Range(0.5f, 1.1f) : 0f;
            }
            rideLast = Time.time;

            roles[primary] = new Role { onBall = true, sliding = false, man = holder, spot = hp, mode = Mode.Press, forceX = 0f };

            var rem = new List<Athlete>();
            foreach (var d in D) if (d != primary) rem.Add(d);
            if (rem.Count == 0) return;

            // droppers: the defenders already farthest back (closest to our own goal)
            rem.Sort((x, y) => Flat(y.Pos, hp).CompareTo(Flat(x.Pos, hp)));
            int dn = Mathf.Min(rideDrop, rem.Count);
            var droppers = rem.GetRange(0, dn);
            var riders = rem.GetRange(dn, rem.Count - dn);

            // attackers: the ones nearest the keeper are the outlets, the riders take them; the rest are the break-outs the droppers watch
            A.Sort((x, y) => Flat(x.Pos, hp).CompareTo(Flat(y.Pos, hp)));
            var near = new List<Athlete>();
            var far = new List<Athlete>();
            for (int i = 0; i < A.Count; i++) { if (i < riders.Count) near.Add(A[i]); else far.Add(A[i]); }
            far.Sort((x, y) => Flat(x.Pos, goal).CompareTo(Flat(y.Pos, goal)));

            var riderMen = Match(riders, near);
            var dropMen = Match(droppers, far);

            // the outlet closest to the keeper: the one an adjacent-denying defender goes after
            Athlete adj = near.Count > 0 ? near[0] : null;

            foreach (var d in riders)
            {
                Athlete man; riderMen.TryGetValue(d, out man);
                Vector3 spot;
                if (man == null) spot = hp + (goal - hp).normalized * 9f;
                else
                {
                    Vector3 mp = man.Pos;
                    bool deny = man == adj ? rideDeny > 0.45f : (d.index & 1) == 0 && rideDeny > 0.55f;
                    if (deny)
                    {
                        // between the keeper and the man, close to the man: take away the pass
                        Vector3 toB = hp - mp; toB.y = 0f;
                        spot = mp + toB.normalized * 1.3f;
                    }
                    else
                    {
                        Vector3 tg = goal - mp; tg.y = 0f;
                        spot = mp + tg.normalized * rideTight;
                    }
                }
                Place(d, man, spot);
            }
            foreach (var d in droppers)
            {
                Athlete man; dropMen.TryGetValue(d, out man);
                Vector3 spot;
                if (man == null)
                {
                    Vector3 dirB = hp - goal; dirB.y = 0f;
                    spot = goal + dirB.normalized * 14f;
                }
                else
                {
                    Vector3 tg = goal - man.Pos; tg.y = 0f;
                    spot = man.Pos + tg.normalized * 3.5f; // settled: goal-side with room
                }
                Place(d, man, spot);
            }
        }

        void Place(Athlete d, Athlete man, Vector3 spot)
        {
            float late;
            if (rideLate.TryGetValue(d, out late) && Time.time < late) spot = d.Pos; // slow to react: still standing there
            Vector3 goal = match.GoalPos(team);
            Vector3 fg = spot - goal; fg.y = 0f;
            if (fg.magnitude < 4.3f) spot = goal + (fg.sqrMagnitude < 0.01f ? Vector3.forward : fg.normalized) * 4.3f;
            spot.y = 0f;
            roles[d] = new Role { onBall = false, sliding = false, man = man, spot = spot };
        }

        /// <summary>Greedy nearest pairing of defenders to attackers.</summary>
        static Dictionary<Athlete, Athlete> Match(List<Athlete> ds, List<Athlete> men)
        {
            var res = new Dictionary<Athlete, Athlete>();
            var pairs = new List<KeyValuePair<float, int>>();
            for (int i = 0; i < ds.Count; i++)
                for (int j = 0; j < men.Count; j++)
                    pairs.Add(new KeyValuePair<float, int>(Flat(ds[i].Pos, men[j].Pos), i * 16 + j));
            pairs.Sort((x, y) => x.Key.CompareTo(y.Key));
            var usedD = new HashSet<int>();
            var usedA = new HashSet<int>();
            foreach (var pr in pairs)
            {
                int i = pr.Value / 16, j = pr.Value % 16;
                if (usedD.Contains(i) || usedA.Contains(j)) continue;
                usedD.Add(i); usedA.Add(j);
                res[ds[i]] = men[j];
            }
            return res;
        }

        static Athlete NearestAttacker(Athlete d, List<Athlete> A)
        {
            Athlete best = null; float bd = 1e9f;
            foreach (var a in A) { float x = Flat(a.Pos, d.Pos); if (x < bd) { bd = x; best = a; } }
            return best;
        }
    }
}
