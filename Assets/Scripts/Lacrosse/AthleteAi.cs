using UnityEngine;

namespace Crosse
{
    /// <summary>Bot field players and goalies, plus the defensive swings and blocks they share with a human player.</summary>
    public partial class Athlete
    {
        // ---------------------------------------------------------------- bot AI

        // playing defense, what he is doing holds until it is clearly time for something else: right on a limit he would flip
        // between running and his stance many times a second
        const float SetWithin = 1.9f, SetUntil = 3.2f; // m from his spot off the ball: he gets into his stance, and runs again
        const float SquareUp = 1f;                     // m nearer the carrier than where he breaks into a run before he squares up again
        const float HoldSlack = 1.2f;                  // m the carrier must come inside the line he waits on before he goes out to him
        SettledSteps settled;
        bool wasSet, heldBack;                         // off the ball he is in his stance; on it he is waiting for the carrier

        static Vector3 Arrive(Vector3 from, Vector3 spot)
        {
            Vector3 d = spot - from;
            d.y = 0f;
            float m = d.magnitude;
            if (m < 0.3f) return Vector3.zero;
            return d / m * Mathf.Clamp01(m / 2f);
        }

        // ---- shared helpers -----------------------------------------------------------------------------------

        static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = 0f;
            a.y = 0f;
            b.y = 0f;
            Vector3 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 0.0001f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>True if no opponent is close enough to the straight line from -> to to pick the pass off.</summary>
        /// <summary>You asked for it, so he takes a tighter window: only a defender right in the lane stops him.</summary>
        bool CallLaneClear(Vector3 from, Vector3 to)
        {
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out) continue;
                if (Vector3.Distance(e.Pos, from) < 1.6f) continue; // the man on the carrier: he throws around him
                if (DistToSegment(e.Pos, from, to) < 1.0f) return false;
            }
            return true;
        }

        bool LaneClear(Vector3 from, Vector3 to)
        {
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out) continue;
                if (DistToSegment(e.Pos, from, to) < 2.0f) return false;
            }
            return true;
        }

        /// <summary>How likely a stick check is to knock the ball loose. Stick-side hits are far more dangerous.</summary>
        public float StripChance(Athlete by, float baseChance)
        {
            Vector3 toChecker = by.Pos - Pos;
            toChecker.y = 0f;
            float expo = toChecker.sqrMagnitude > 0.01f
                ? Mathf.Clamp01((Vector3.Dot(toChecker.normalized, ExposedSide) + 1f) * 0.5f) // 0 = body side, 1 = stick side
                : 0.5f;
            float c = (baseChance + 0.35f * expo) * by.checkMul;
            if (!isControlled) c *= Mathf.Lerp(1.25f, 0.7f, match.botSkill); // skilled bots protect the ball better
            return Mathf.Clamp(c, 0.03f, 0.95f);
        }

        /// <summary>A bot's dodge: usually a split to the open side, sometimes a roll.</summary>
        void StartDodge(Vector3 dir)
        {
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : facing;
            if (!HasBall) return;
            if (Random.value < 0.3f) RollDodge(dir, Random.value < 0.5f ? -1f : 1f);
            else SplitDodge(dir);
        }

        const float LungeDodge = 0.15f, LungeDodgeSkill = 0.35f; // chance a bot carrier slips a body check: worst bots, and what skill adds
        float lungeRead = -1f;

        void SlipLunge(Athlete lunger, Vector3 goalDir)
        {
            Vector3 lat = Vector3.Cross(Vector3.up, lunger.dashDir);
            float s = Vector3.Dot(Pos - lunger.Pos, lat);
            if (Mathf.Abs(s) < 0.05f) s = Random.value < 0.5f ? -1f : 1f;
            StartDodge(lat * Mathf.Sign(s) + goalDir * 0.3f);
        }

        Athlete StanceTarget()
        {
            Athlete h = match.ball.holder;
            if (h != null && h.team != team) return h;
            Athlete best = null;
            float bd = 12f;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out) continue;
                float d = Vector3.Distance(o.Pos, Pos);
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        /// <summary>
        /// Defensive stance = two hands on the stick, squared up on the carrier. It doesn't strip the ball by itself, but a
        /// carrier with a stancing defender in his face is slower and can't dodge as hard (it breaks his rhythm).
        /// </summary>
        void StanceCheck(float dt)
        {
            if (!stance || Stunned || !hasStick || Time.time < beatenUntil) return;
            Athlete h = match.ball.holder;
            if (h == null || h.team == team || h.isGoalie) return;
            Vector3 to = h.Pos - Pos;
            to.y = 0f;
            float d = to.magnitude;
            if (d > 2.4f || d < 0.01f || Vector3.Dot(to / d, facing) < 0.3f) return;
            h.pressuredUntil = Time.time + 0.25f;

            // body block: a carrier dashing/dodging into a set defender is stopped short
            if (h.Dashing && d < 1.6f && Vector3.Dot(h.dashDir, -to / d) > 0.4f && Vector3.Dot(to / d, facing) > 0.5f)
            {
                h.dashUntil = 0f;
                h.velocity *= 0.25f;
                velocity += h.dashDir * 1.5f;
            }
        }

        // ---- manual stick check -------------------------------------------------------------------------------------

        public bool TryStickCheck(Vector3 dir, bool bait = false, DefenderV1.Move? kind = null)
        {
            if (Time.time < checkReadyAt || Stunned || !hasStick || HasBall) return false;
            if (!CanPayForCheck)
            {
                if (isControlled) match.Tell(this, "TOO TIRED TO CHECK", 0.8f);
                return false;
            }
            PayForCheck();
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = facing;
            dir.Normalize();

            checkDir = dir;
            facing = dir;
            checkStartAt = Time.time;
            checkReadyAt = Time.time + 1.0f;
            checkResolved = bait; // a bait swing plays out but can never connect (the defender bit on a fake)
            checkHit = false;
            slashRolled = slashComing = false;
            DefenderV1.Move move = kind ?? FittingCheck();
            checkDrives = !bait && move == DefenderV1.Move.Bump && Vector3.Dot(velocity, dir) >= BodyFrom;
            if (poser != null) poser.Check(move);
            return true;
        }

        const float SlashChance = 0.15f;                   // a swing from behind that lands can draw the flag
        const float TouchBody = 0.65f, TouchStick = 0.45f; // how near the stick has to come to his body, or to his stick
        bool slashRolled, slashComing;

        /// <summary>Is the stick on him right now, going by where it is drawn (the shaft from the hands to the head).</summary>
        bool StickTouches(Athlete h)
        {
            Vector3 head = pocket.position, hands = Pos + Vector3.up * 1.1f;
            for (int i = 2; i <= 6; i++)
            {
                Vector3 p = Vector3.Lerp(hands, head, i / 6f);
                Vector3 body = h.Pos + Vector3.up * Mathf.Clamp(p.y - h.Pos.y, 0.3f, 1.8f);
                if ((p - body).magnitude < TouchBody || (p - h.pocket.position).magnitude < TouchStick) return true;
            }
            return false;
        }

        /// <summary>The active part of a swing (after a short wind-up) hits a carrier within reach in front of the swing.</summary>
        void ResolveStickCheck()
        {
            if (checkResolved) return;
            float t = Time.time - checkStartAt;
            if (t < 0.12f) { facing = checkDir; return; }
            if (t > 0.28f) { checkResolved = true; return; }
            if (!hasStick || Stunned) { checkResolved = true; return; }

            Athlete h = match.ball.holder;
            if (h == null || h.team == team || h.isGoalie) return;
            // a dodge only beats the check while the stick is kept away from it: the rest of the swing can still find it
            if (h.Dodging && !h.StickShowingTo(Pos)) return;
            Vector3 to = h.Pos - Pos;
            to.y = 0f;
            float d = to.magnitude;
            if (d > 2.3f || d < 0.01f || Vector3.Dot(to / d, checkDir) < 0.25f) return;

            if (DriveThrough(h, to, d, t)) return;
            if (h.ToeDragging) { MissedTheDrag(); return; }
            // hacking at a man from behind is a gamble: it can be called a slash, but only if the stick really gets to him
            if (!slashRolled && Vector3.Dot(-to / d, h.heading) < -0.75f && !h.Spinning)
            {
                slashRolled = true;
                slashComing = Random.value < SlashChance;
            }
            if (slashComing && !StickTouches(h)) return; // not there yet: if it never is, the swing just misses
            checkResolved = true;
            checkHit = true;
            if (slashComing && match.CallPenalty(this, h, "SLASHING", 15f)) return;
            h.GetChecked(this, stance ? 0.52f : 0.40f, true); // set in the stance = a better check
        }

        // ---- sticks up: block passes and shots thrown at head height -------------------------------------------------

        const float UpReach = 1.4f, ReadyReach = 1.15f; // how near the ball has to come: stick up in the lane, and squared up in the stance
        const float UpPick = 0.35f, UpKnock = 0.35f;    // stick up: chance he catches it, and that he knocks it down (else it gets by)
        const float ReadyPick = 0.12f, ReadyKnock = 0.2f; // the same with the stick at the ready
        const float StickTop = 2.7f;                    // the highest a raised stick gets to a pass
        int passRead = -1;                              // the pass he has had his one try at

        /// <summary>The other team's pass is in the air. Standing near it does not stop it: that takes a stick (PickOff).</summary>
        bool PassGoingBy(Ball b)
        {
            return !isGoalie && b.holder == null && b.lastKind == Ball.ThrowKind.Pass && !b.grounded && b.lastThrower != null && b.lastThrower.team != team;
        }

        /// <summary>
        /// A pass goes by unless this defender's stick is in the lane: raised, or squared up to the ball in the stance with it
        /// right in front of him. He gets one try at each pass.
        /// </summary>
        void PickOff(Ball b)
        {
            bool met = StickMeets(b);
            if (passRead == b.throwId)
            {
                if (!met) return;
                bool his = pickHow == Pick.Catch;
                pickHow = Pick.Nothing;
                if (his) { StartGive(b); WinBall(b); } else Knock(b);
                return;
            }
            if (!hasStick || Stunned || Time.time < beatenUntil || Time.time < cantPickupUntil || match.Recouping) return;
            bool up = sticksUp && sticksUpT > 0.7f;
            if (!up && (!stance || stanceT < 0.7f)) return;
            // where it goes by him, if that is about to happen: his stick needs a moment to get there
            Vector3 to = Vector3.zero;
            float d = 1e9f;
            for (int i = 0; i <= 10; i++)
            {
                Vector3 q = b.FlightAt(PickSee * i / 10f) - Pos;
                float far = new Vector2(q.x, q.z).magnitude;
                if (far < d) { d = far; to = q; }
            }
            if (d > (up ? UpReach : ReadyReach) || to.y < 0.4f || to.y > (up ? StickTop : 2f)) return;
            to.y = 0f;
            if (d > 0.3f && Vector3.Dot(to / d, facing) < (up ? -0.1f : 0.3f)) return; // behind him
            passRead = b.throwId;
            float r = Random.value / (isControlled ? 1f : BotPickShare), pick = up ? UpPick : ReadyPick;
            // it happens when his stick gets to the ball
            pickHow = r < pick ? Pick.Catch : r < pick + (up ? UpKnock : ReadyKnock) ? Pick.Knock : Pick.Nothing;
        }

        const float PickSee = 0.2f;     // s ahead that he sees a pass is going to come by
        const float BotPickShare = 0.35f; // a bot gets a hand on this share of those: a pass now travels right to the stick, past whoever is marking it
        enum Pick { Nothing, Catch, Knock }
        Pick pickHow;                   // what he will do with the pass he has read

        int passSeen = -1;
        float stickUpAt;

        /// <summary>A bot does not have his stick up the instant a pass is thrown: he has to see it, and sometimes he never does.</summary>
        bool ReadsPass(Ball b)
        {
            if (b.lastKind != Ball.ThrowKind.Pass) return true;
            if (passSeen != b.throwId)
            {
                passSeen = b.throwId;
                stickUpAt = Random.value < Mathf.Lerp(0.3f, 0.7f, match.botSkill) ? b.releasedAt + Random.Range(0.15f, 0.4f) * Mathf.Lerp(1.3f, 0.8f, match.botSkill) : 1e9f;
            }
            return Time.time >= stickUpAt;
        }

        void BlockBalls()
        {
            if (PassGoingBy(match.ball)) { PickOff(match.ball); return; }
            if (!sticksUp || !hasStick || Stunned || Time.time < blockReadyAt) return;
            Ball b = match.ball;
            if (b.holder != null || b.lastKind == Ball.ThrowKind.Loose) return;
            if (b.lastThrower != null && b.lastThrower.team == team) return;
            Vector3 bp = b.transform.position;
            if (bp.y < 0.9f || bp.y > 3.5f) return;
            // a sidearm goes under a raised stick, and a jump shot goes over the man right in front of it
            if (b.lastKind == Ball.ThrowKind.Shot && b.release == ShotRelease.Sidearm && bp.y < 1.5f) return;
            if (b.lastKind == Ball.ThrowKind.Shot && b.release == ShotRelease.Jump && b.lastThrower != null && Vector3.Distance(b.lastThrower.Pos, Pos) < 3.5f) return;
            Vector3 flat = bp - Pos;
            flat.y = 0f;
            if (flat.magnitude > 1.5f) return;
            Vector3 bv = b.Velocity;
            if (bv.magnitude < 5f) return;

            blockReadyAt = Time.time + 0.6f;
            if (Random.value > 0.45f) return; // the shot gets by
            Knock(b);
        }

        void Knock(Ball b)
        {
            Vector3 bp = b.transform.position;
            Vector3 rnd = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
            b.ResetTo(bp);
            b.Release(rnd * 4f + Vector3.up * 3f);
            cantPickupUntil = Time.time + 0.3f;
            match.Flash("BLOCKED!", 0.8f);
            Sfx.Play(Sfx.Crack);
        }

        /// <summary>Choose a running lane toward goal that stays clear of defenders.</summary>
        Vector3 PickLane(Vector3 goalDir)
        {
            Vector3 best = goalDir;
            float bestScore = -99f;
            for (int i = -2; i <= 2; i++)
            {
                float ang = i * 28f;
                Vector3 dir = Quaternion.AngleAxis(ang, Vector3.up) * goalDir;
                Vector3 end = Pos + dir * 6f;
                float clear = 4f;
                foreach (var o in match.athletes)
                {
                    if (o.team == team || o.isGoalie || o.Out) continue;
                    clear = Mathf.Min(clear, DistToSegment(o.Pos, Pos, end));
                }
                float edge = LacrosseMatch.HalfWid - Mathf.Abs(end.x);
                float score = Mathf.Cos(ang * Mathf.Deg2Rad) * 1.2f + clear * 0.6f + (edge < 2f ? -1f : 0f);
                if (DefendersNear(Pos + dir * 3f, 2.8f) >= 2) score -= 2f; // not into two of them
                if (score > bestScore) { bestScore = score; best = dir; }
            }
            laneDir = Vector3.Lerp(laneDir, best, 1f - Mathf.Exp(-9.75f * Time.deltaTime)); // same turn rate at any frame rate or sim speed
            return laneDir.sqrMagnitude > 0.001f ? laneDir.normalized : best;
        }

        // ---- field-player AI ------------------------------------------------------------------------------------

        /// <summary>Bots use the same button: to win a loose ball, to stay with the carrier and to take open grass.
        /// In a race for the ball or a man they empty the tank, so they get gassed and can be beaten.</summary>
        void BotSprint(Vector3 desired)
        {
            if (Time.time < digUntil)
            {
                // dug in: he runs until the tank is empty, whatever happens, and cannot square up while he does
                if (winded || Gassed || desired.sqrMagnitude < 0.25f) digUntil = 0f;
                else { wantSprint = true; stance = false; return; }
            }
            if (desired.sqrMagnitude < 0.8f) return;
            Ball b = match.ball;
            Athlete h = b.holder;
            bool run, allOut = false;
            if (h == null) run = allOut = match.ChaserFor(team) == this && Vector3.Distance(b.transform.position, Pos) > 2f;
            else if (h == this)
            {
                Vector3 goal = match.GoalPos(1 - team) - Pos;
                goal.y = 0f;
                run = goal.magnitude > 7f && Vector3.Dot(desired.normalized, goal.normalized) > 0.5f;
                foreach (var o in match.athletes)
                    if (o.team != team && !o.isGoalie && !o.Out && Vector3.Distance(o.Pos, Pos + desired.normalized * 3f) < 2.5f) run = false;
            }
            else if (h.team != team)
            {
                float d = Vector3.Distance(h.Pos, Pos); // once he runs with him he keeps at it: no stopping and starting at his shoulder
                run = allOut = d < 9f && d > (Sprinting ? 1.3f : 1.8f) && h.velocity.magnitude > (Sprinting ? 4f : 5f);
            }
            else run = false;
            // in his stance a bot only breaks into the side run with legs to spare
            if (stance && stamina < (Sprinting ? 0.35f : 0.6f)) run = allOut = false;
            // out of a race, a good bot keeps something in the tank
            float keep = allOut ? 0f : Mathf.Lerp(0.02f, 0.3f, match.botSkill);
            float toStart = allOut ? 0.1f : keep + 0.35f;
            if (allOut && h != null && !winded && DigsIn(h)) { digAt = Time.time; digUntil = Time.time + 6f; }
            if (run && (Sprinting ? stamina > 0f && stamina >= keep : stamina > toStart)) wantSprint = true;
        }

        /// <summary>Every so often the closest man on the carrier sells out to run him down. One per team, so it stays a moment to spot.</summary>
        bool DigsIn(Athlete carrier)
        {
            float mine = Vector3.Distance(carrier.Pos, Pos);
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out) continue;
                if (Time.time - o.digAt < DigEvery || Vector3.Distance(carrier.Pos, o.Pos) < mine) return false;
            }
            return Time.time - digAt >= DigEvery;
        }

        Vector3 AiControl()
        {
            Ball b = match.ball;
            Athlete holder = b.holder;
            // the other team's pass is in the air: play the man it is going to instead of all running at the ball.
            // Only the man it flies right past goes for the ball itself.
            bool passAtUs = holder == null && !match.AwardActive && !match.Recouping && b.lastKind == Ball.ThrowKind.Pass && b.intended != null && !b.intended.isGoalie
                            && b.intended.team != team && b.lastThrower != null && b.Velocity.magnitude > 6f;
            if (passAtUs)
            {
                Vector3 rel = b.transform.position - Pos;
                rel.y = 0f;
                if (rel.magnitude < 5f && Vector3.Dot(b.Velocity, rel) < 0f && ReadsPass(b)) sticksUp = true;
                if (!(match.ChaserFor(team) == this && rel.magnitude < 3f && Time.time - b.lastThrower.lastReleaseAt > 0.2f)) holder = b.intended; // nobody reads a throw the instant it leaves the stick
            }
            Vector3 myGoal = match.GoalPos(team);
            Vector3 enemyGoal = match.GoalPos(1 - team);
            Vector3 move = Vector3.zero;
            Vector3 fwd = AttackDir;

            if (!(holder != null && holder.team == team && holder != this)) { screenActive = false; rollUntil = 0f; }
            if ((match.Recouping || match.AwardActive) && b.holder == null && match.ballAward != null && match.ballAward.team != team && hasStick)
                return DropBack();
            if (match.Recouping && match.ballAward != null && match.ballAward != this && b.holder == null)
            {
                // dead ball: give the restart some room and wait for the whistle
                Vector3 off = Pos - b.transform.position;
                off.y = 0f;
                if (off.magnitude < 5f) return off.sqrMagnitude > 0.01f ? off.normalized : Vector3.right;
                return Vector3.zero;
            }
            if (!hasStick)
            {
                // yard sale: go and get the stick first
                Vector3 toStick = droppedStick != null ? droppedStick.transform.position - Pos : Vector3.zero;
                toStick.y = 0f;
                if (toStick.sqrMagnitude < 0.01f) return Vector3.zero;
                facing = toStick.normalized;
                return toStick.normalized;
            }

            if (shotPhase != ShotPhase.None && !HasBall) CancelShot(false);
            if (shotPhase != ShotPhase.None) return BotWindUp(enemyGoal);
            if (HasBall && TryOneTimer(enemyGoal)) return heading * 0.6f;
            if (HasBall && TryAnswerCall()) nextDecisionAt = Time.time + 0.5f; // your call comes before his own plan

            if (HasBall)
            {
                Vector3 toGoal = enemyGoal - Pos;
                toGoal.y = 0f;
                float dGoal = toGoal.magnitude;
                if (match.possTeam == team && match.shotClock < 7f) shootDist = Mathf.Max(shootDist, 16f); // shot clock running down: let it fly
                Vector3 goalDir = toGoal.normalized;
                float workDist = Mathf.Min(shootDist, match.shotClock < 7f ? 16f : 11f); // where he settles in; a long shot is only taken when he likes it (LikesIt)

                // nearest defender ahead, and anyone lunging at me with a check
                Athlete threat = null;
                float threatDist = 99f;
                Athlete lunger = null;
                foreach (var o in match.athletes)
                {
                    if (o.team == team || o.Out) continue;
                    Vector3 to = o.Pos - Pos;
                    to.y = 0f;
                    float dd = to.magnitude;
                    if (dd < 0.01f) continue;
                    if (dd < 6f && Vector3.Dot(to / dd, goalDir) > 0f && dd < threatDist) { threatDist = dd; threat = o; }
                    if (o.Dashing && !o.dashIsDodge && dd < 4.5f && Vector3.Dot(o.dashDir, -to / dd) > 0.6f) lunger = o;
                    else if (o.Swinging && dd < 3.2f) lunger = o;
                }

                // the playbook tells him where to be and who gets the next pass; without orders he goes to the cage on his own
                SetOffense sets = match.offense != null ? match.offense[team].sets : null;
                SetOffense.Orders orders = default(SetOffense.Orders);
                if (sets != null) { sets.Tick(this); orders = sets.ForCarrier(this); }

                move = PickLane(goalDir);
                facing = goalDir;
                ShieldHandAi();

                // use a set screen: drive off the far shoulder of the screener, away from my defender
                Athlete roller = null;
                foreach (var o in match.athletes)
                {
                    if (o.team != team || o == this || o.isGoalie || !o.hasStick) continue;
                    if (o.IsScreen && threat != null && Vector3.Distance(o.Pos, Pos) < 6f && Vector3.Distance(o.Pos, threat.Pos) < 3.2f)
                    {
                        Vector3 away = o.Pos - threat.Pos; away.y = 0f;
                        Vector3 tgt = o.Pos + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right) * 1.2f + goalDir * 3.5f;
                        move = (tgt - Pos).normalized;
                    }
                    if (Time.time < o.rollUntil && Vector3.Distance(o.Pos, enemyGoal) < 14f) roller = o;
                }

                // work the ball: only shoot after a few passes (or when the clock is running down, or the look is wide open)
                float heldFor = Time.time - pickupTime;
                bool clockLow = match.possTeam == team && match.shotClock < 10f;
                bool patient = clockLow || (sets != null && sets.Active) || heldFor > 4.0f || match.passesThisPoss >= match.wantPasses;
                if (!patient && dGoal < workDist + 7f)
                {
                    // shuffle along the arc and wait for a teammate to come open instead of driving at the cage
                    if (Time.time >= probeSideUntil) { probeSide = Random.value < 0.5f ? -1f : 1f; probeSideUntil = Time.time + Random.Range(0.8f, 1.6f); }
                    Vector3 plat = Vector3.Cross(Vector3.up, goalDir) * probeSide;
                    if (Mathf.Abs(Pos.x) > LacrosseMatch.HalfWid - 4f && Mathf.Sign(plat.x) == Mathf.Sign(Pos.x)) { probeSide = -probeSide; plat = -plat; }
                    move = (plat * 0.9f - goalDir * (dGoal < workDist + 2f ? 0.5f : 0f)).normalized * 0.75f;
                }

                if (orders.active)
                {
                    Vector3 toSpot = orders.spot - Pos;
                    toSpot.y = 0f;
                    if (orders.drive) move = toSpot.magnitude > 0.5f ? toSpot.normalized : Vector3.zero;
                    else if (toSpot.magnitude > 5f) move = PickLane(toSpot.normalized);
                    else
                    {
                        // on his spot with the ball: keep it moving a little, away from whoever is on him
                        move = Arrive(Pos, orders.spot);
                        if (threat != null && threatDist < 2.4f && toSpot.magnitude < 3f) move += (Pos - threat.Pos).normalized * 0.6f;
                        Vector3 free = sets.ClearHands(this, orders);
                        if (free != Vector3.zero) move = free;
                    }
                }

                // two of them closing in: protect possession, get the ball out and back away from the crowd
                if (DefendersNear(Pos, 3f) >= 2)
                {
                    move = AwayFromCrowd(3f);
                    Athlete bail = pendingThrow || heldFor < 0.2f || Time.time < nextDecisionAt ? null : EscapeMate();
                    if (bail != null)
                    {
                        PassTo(bail);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                }

                // sidestep a defender who is lunging in
                if (lunger != null && lunger.dashUntil != lungeRead && Time.time >= dodgeReadyAt)
                {
                    lungeRead = lunger.dashUntil; // one read a lunge: rolling every frame let him slip every single one
                    if (Random.value < LungeDodge + LungeDodgeSkill * match.botSkill) SlipLunge(lunger, goalDir);
                }

                bool inFront = Vector3.Dot(enemyGoal - Pos, fwd) > 1.5f; // never shoot at the back of the net
                Athlete mine = pendingThrow || Time.time < nextDecisionAt ? null : OpenHuman(heldFor);
                bool myShot = inFront && dGoal < 7f && threatDist > 3.2f; // nobody gives up a clean one in close
                if (mine != null && !myShot)
                {
                    PassTo(mine); // you're open: you get it
                    nextDecisionAt = Time.time + 0.5f;
                }
                else if (orders.active)
                {
                    if (Time.time >= nextDecisionAt && heldFor > 0.35f) RunPlayWithBall(sets, orders, enemyGoal, dGoal, inFront);
                }
                else if (Time.time >= nextDecisionAt && heldFor > (patient && dGoal < 11f ? 0.25f : 0.55f))
                {
                    // end of a play: nobody on him and a clean look, he shoots; his man (or the slide) is on him, he finds the free man
                    // in front; no shots into a defender's body, and a covered one from far out only when the clock is short
                    bool setPlay = sets != null && sets.Active;
                    float onMe = 99f;
                    foreach (var o in match.athletes)
                        if (o.team != team && !o.isGoalie && !o.Out) onMe = Mathf.Min(onMe, Vector3.Distance(o.Pos, Pos));
                    Athlete free = setPlay && onMe < 3f ? sets.FreeInFront(this) : null;
                    bool forced = setPlay && ((!clockLow && dGoal > 6.5f && onMe < 1.9f) || (dGoal > 4f && match.shotClock > 3f && !LaneClearToCage(enemyGoal)));
                    Athlete cutter = match.offense != null ? match.offense[team].CutterOpen(this) : null;
                    Athlete open = setPlay ? OpenMan() : null;
                    Athlete swing; // picked once: the score has a random part, so asking twice can give nobody
                    if (free != null && Vector3.Distance(free.Pos, enemyGoal) < dGoal + 2f)
                    {
                        PassTo(free);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (heldFor > 0.35f && LikesIt(dGoal, enemyGoal))
                    {
                        AiShoot(enemyGoal);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (setPlay && inFront && dGoal < 11f && onMe > 2.8f && LaneClearToCage(enemyGoal))
                    {
                        AiShoot(enemyGoal);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (!forced && inFront && dGoal < workDist && Mathf.Abs(Pos.x) < 9f && (patient || (dGoal < 7f && threatDist > 3.2f)))
                    {
                        AiShoot(enemyGoal);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (open != null)
                    {
                        Feed(open); // somebody has a clearly better shot than mine
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (cutter != null && Random.value < 0.85f && !match.PassWouldBeOverAndBack(team, Pos, cutter.Pos))
                    {
                        PassTo(cutter); // a teammate has cut open: hit him in stride
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if ((swing = OpenCutThrough()) != null && Random.value < 0.8f)
                    {
                        PassTo(swing); // he has cut through and come open
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (heldFor > 3f && !clockLow && (swing = BestSwingMate()) != null)
                    {
                        PassTo(swing); // never just stand on it
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (roller != null && Random.value < 0.8f && LaneOpenTo(roller) && !match.PassWouldBeOverAndBack(team, Pos, roller.Pos))
                    {
                        PassTo(roller); // the screener rolled to the cage: hit him
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (!patient && heldFor > passHold && Random.value < 0.75f && (swing = BestSwingMate()) != null)
                    {
                        PassTo(swing); // ball movement: make the defense move
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (threat != null && threatDist < 3.0f)
                    {
                        Athlete mate = BestOpenMate();
                        if (Random.value < 0.45f && Time.time >= dodgeReadyAt)
                        {
                            Vector3 lat = Vector3.Cross(Vector3.up, goalDir);
                            float s = -Mathf.Sign(Vector3.Dot(threat.Pos - Pos, lat) + 0.001f); // go the other way
                            StartDodge(lat * s + goalDir * 0.4f);
                        }
                        else if (mate != null) PassTo(mate);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                }
            }
            else if (holder != null && holder.team == team)
            {
                // support the carrier
                Vector3 c = holder.Pos;
                Vector3 spot;
                bool sprint = false;
                if (holder.isGoalie && match.offense != null)
                {
                    // our keeper has the ball: get open for the clear (outlets, breakers, line holders)
                    OffenseBrain.Job cj = match.offense[team].ClearJob(this, holder);
                    spot = cj.spot;
                    sprint = cj.sprint;
                }
                else if (holder.isGoalie)
                {
                    // the goalie has the ball: spread wide and get open as an outlet
                    float lateral = (index % 2 == 0 ? -1f : 1f) * (6f + (index / 2) * 2.5f);
                    float depthOut = 9f + (index % 3) * 3.5f;
                    spot = myGoal + fwd * depthOut + Vector3.right * lateral;
                    foreach (var o in match.athletes)
                    {
                        if (o.team == team || o.isGoalie || o.Out) continue;
                        if (Vector3.Distance(o.Pos, spot) < 3f)
                        {
                            Vector3 push = spot - o.Pos;
                            push.y = 0f;
                            spot += push.normalized * 3f;
                        }
                    }
                }
                else if (match.offense != null && match.offense[team].CutThrough(this, holder, out spot)) { sprint = true; }
                else if (match.offense != null && RunPlayOffBall(match.offense[team].sets, holder, out spot, out sprint)) { }
                else if (AiScreenWork(holder, enemyGoal, fwd, out spot)) { }
                else if (match.offense != null)
                {
                    // team offense: hold a spot around the cage, or run a cut (V-cut, backdoor, clear-out)
                    OffenseBrain.Job job = match.offense[team].Get(this, holder);
                    spot = job.spot;
                    sprint = job.sprint;
                }
                else
                {
                    // spread around the carrier: alternate sides, each next one a bit deeper and wider. The third man takes the far side.
                    int ring = index / 2;
                    float side = index % 2 == 0 ? -1f : 1f;
                    if (index == 2) side = c.x >= 0f ? -1f : 1f;
                    spot = c + fwd * (4.5f + ring * 3.5f + (index % 2) * 2.5f) + Vector3.right * side * (5.5f + ring * 1.8f);
                    float lim = Mathf.Abs(enemyGoal.z) - 5f;
                    spot.z = Mathf.Clamp(spot.z, -lim, lim);
                }
                spot.x = Mathf.Clamp(spot.x, -(LacrosseMatch.HalfWid - 3f), LacrosseMatch.HalfWid - 3f);
                spot.z = Mathf.Clamp(spot.z, -(LacrosseMatch.HalfLen - 1.5f), LacrosseMatch.HalfLen - 1.5f);
                if (sprint)
                {
                    Vector3 toSpot = spot - Pos;
                    toSpot.y = 0f;
                    move = toSpot.sqrMagnitude > 0.09f ? toSpot.normalized : Vector3.zero; // cutting: full speed
                }
                else move = Arrive(Pos, spot);
                if (move.sqrMagnitude > 0.15f) facing = move.normalized;
                else
                {
                    // set on my spot: turn to the ball carrier, stick out, ready for the pass
                    Vector3 tc = holder.Pos - Pos;
                    tc.y = 0f;
                    if (tc.sqrMagnitude > 0.01f) facing = tc.normalized;
                }
            }
            else if (holder != null)
            {
                // defend: the nearest man pressures the carrier (jockeying, not charging in), the rest drop back
                Vector3 hp = holder.Pos;
                var role = match.defense[team].Get(this, holder);
                if (!trackInit || (trackPos - hp).sqrMagnitude > 100f) { trackPos = hp; trackInit = true; }
                // the defender reads the carrier with a little lag (a good cut leaves him a step behind), less for skilled bots
                trackPos = Vector3.Lerp(trackPos, hp, 1f - Mathf.Exp(-Time.deltaTime / Mathf.Lerp(0.30f, 0.14f, match.botSkill)));
                if (role.onBall)
                {
                    hp = trackPos;
                    Vector3 toH = hp + holder.velocity * 0.12f - Pos;
                    toH.y = 0f;
                    float dh = toH.magnitude;
                    bool holds = HoldsBack(holder, role.pickUp - (heldBack ? HoldSlack : 0f), myGoal);
                    heldBack = holds;
                    float runAt = role.mode == TeamDefense.Mode.Soft ? 7f : 4.5f;
                    if (!wasSet) runAt -= SquareUp;
                    if (holder.isGoalie)
                    {
                        // can't enter the crease: stand off it and cover the outlets
                        stance = true;
                        move = Arrive(Pos, hp - fwd * 3.8f);
                        facing = (hp - Pos).sqrMagnitude > 0.01f ? (hp - Pos).normalized : facing;
                    }
                    else if (role.sprint && Vector3.Distance(Pos, hp + (myGoal - hp).normalized * 2f) > 4f
                             && (myGoal - Pos).magnitude > role.pickUp)
                    {
                        // fast break: turn and run back to where he can stop the ball, not shuffle there
                        Vector3 back = myGoal + (hp - myGoal).normalized * role.pickUp - Pos;
                        back.y = 0f;
                        move = back.normalized;
                        if (move.sqrMagnitude > 0.01f) facing = move;
                    }
                    else if (dh > runAt && !holds)
                    {
                        move = toH.normalized;                      // close the gap at full speed
                        if (move.sqrMagnitude > 0.01f) facing = move.normalized;
                    }
                    else
                    {
                        // get goal-side of the carrier and shuffle with him, poking at the stick
                        stance = true;
                        Vector3 gd = (myGoal - hp).normalized;
                        float gap = role.mode == TeamDefense.Mode.Press ? 1.4f : (role.mode == TeamDefense.Mode.Force ? 1.9f : 3.6f);
                        Vector3 spot = hp + gd * gap;
                        // force: take away the inside shoulder so the only lane is toward the sideline
                        if (role.mode == TeamDefense.Mode.Force) spot += Vector3.right * (-role.forceX) * 1.1f;
                        // the carrier has his body in the way: work round to the side his stick is on
                        if (holder.ProtectingLong) spot = hp + (gd * 0.6f + holder.StickSide).normalized * 1.5f;
                        if (role.sliding) // the slider comes from the side he is already on, not on top of his teammate
                        {
                            Vector3 lat = new Vector3(-gd.z, 0f, gd.x); // flips with the end being defended, so pick the sign against it
                            spot = hp + gd * 1.5f + lat * (Vector3.Dot(Pos - hp, lat) >= 0f ? 1.3f : -1.3f);
                        }
                        // he does not chase out to the arch: he waits on the line between the carrier and the cage
                        if (holds)
                        {
                            Vector3 fromCage = spot - myGoal;
                            fromCage.y = 0f;
                            if (fromCage.magnitude > role.pickUp) spot = myGoal + fromCage.normalized * role.pickUp;
                        }
                        move = settled.Toward(Pos, spot, false, Time.deltaTime);
                        if (toH.sqrMagnitude > 0.01f)
                            facing = Vector3.RotateTowards(facing, toH.normalized, Mathf.Lerp(240f, 480f, match.botSkill) * Mathf.Deg2Rad * Time.deltaTime, 0f); // reads him, but not instantly

                        // he dodges and leaves the stick out: a good defender takes a poke at it
                        if (holder.Dodging && dh < 2.3f && Time.time >= nextDodgeReadAt && Time.time >= beatenUntil && holder.StickShowingTo(Pos))
                        {
                            nextDodgeReadAt = Time.time + 0.8f;
                            float read = (0.15f + 0.35f * match.botSkill) * (role.mode == TeamDefense.Mode.Soft ? 0.5f : 1f);
                            if (stamina >= 0.35f && Random.value < read) TryStickCheck(toH);
                        }

                        // stick checks when close (skilled bots time them better), and an occasional body lunge when he pulls away
                        if (Time.time >= nextDecisionAt && holder.HasBall)
                        {
                            float checkP = role.mode == TeamDefense.Mode.Press ? 0.42f : (role.mode == TeamDefense.Mode.Force ? 0.26f : 0.05f);
                            if (stamina < 0.35f) checkP *= 0.4f; // low on legs: stop hacking
                            bool lunges = role.mode != TeamDefense.Mode.Soft;
                            if (Time.time < beatenUntil) { }
                            else if (dh < 2.1f && Random.value < checkP * (0.5f + match.botSkill)) TryStickCheck(toH);
                            else if (lunges && dh < 3.2f && Time.time >= dashReadyAt && Vector3.Dot(holder.velocity, toH) > 2f
                                     && Vector3.Dot((Pos - hp).normalized, holder.velocity.normalized) > -0.4f
                                     && Vector3.Dot((Pos - hp).normalized, holder.heading) > -0.3f // never lunge into his back
                                     && Random.value < 0.25f * (0.5f + match.botSkill)) StartDash(toH);
                            nextDecisionAt = Time.time + 0.55f;
                        }
                    }
                }
                else
                {
                    // off the ball: cover my man goal-side, sag toward the cage when he is far away, rotate when a teammate slides
                    Vector3 spot = role.spot;
                    float ds = Vector3.Distance(Pos, spot);
                    heldBack = false;
                    if (role.sprint && ds > 1.5f)
                    {
                        // beaten up the field: run back and pick a man up
                        Vector3 back = spot - Pos;
                        back.y = 0f;
                        move = back.normalized;
                        facing = move;
                    }
                    else if (ds < (wasSet ? SetUntil : SetWithin))
                    {
                        move = settled.Toward(Pos, spot, true, Time.deltaTime);
                        stance = true; // set: shuffle with the man, eyes on him and the ball
                        Vector3 look = (role.man != null ? role.man.Pos : hp) - Pos;
                        look.y = 0f;
                        if (look.sqrMagnitude > 0.01f) facing = look.normalized;
                    }
                    else
                    {
                        move = Arrive(Pos, spot);
                        if (move.sqrMagnitude > 0.01f) facing = move.normalized;
                    }
                }
                wasSet = stance;
                if (!stance) settled.Forget();
            }
            else
            {
                // loose ball (or an awarded ball after going out of bounds: only the awarded player may take it)
                // a throw is coming at me: stick up to block it
                if (b.lastKind != Ball.ThrowKind.Loose && b.lastThrower != null && b.lastThrower.team != team && !isGoalie)
                {
                    Vector3 rel = b.transform.position - Pos;
                    rel.y = 0f;
                    if (rel.magnitude < 5f && Vector3.Dot(b.Velocity, rel) < 0f && ReadsPass(b)) sticksUp = true;
                }
                bool myPass = !isGoalie && b.lastKind == Ball.ThrowKind.Pass && b.lastThrower != null && b.lastThrower.team == team && b.intended != null;
                bool faceBall = false;
                bool iChase = match.AwardActive ? match.ballAward == this : match.ChaserFor(team) == this;
                if (myPass && b.intended == this)
                {
                    // the pass is coming to me: get to where it will be, square up to it and catch it
                    Vector3 rp = ReceivePoint(b) - Pos;
                    rp.y = 0f;
                    move = rp.magnitude > 0.45f ? rp.normalized : Vector3.zero;
                    faceBall = true;
                }
                else if (myPass && match.offense != null && match.offense[team].CutThrough(this, null, out Vector3 cutSpot))
                {
                    Vector3 cs = cutSpot - Pos;
                    cs.y = 0f;
                    move = cs.normalized;
                    wantSprint = stamina > 0.3f;
                }
                else if (myPass && match.offense != null && RunPlayOffBall(match.offense[team].sets, null, out Vector3 playSpot, out bool playSprint))
                {
                    // the play goes on while the ball is in the air
                    Vector3 ps = playSpot - Pos;
                    ps.y = 0f;
                    move = playSprint && ps.magnitude > 0.6f ? ps.normalized : Arrive(Pos, playSpot);
                    faceBall = move.sqrMagnitude < 0.1f;
                }
                else if (myPass && b.lastThrower == this)
                {
                    // give-and-go: after passing, cut toward the cage looking for the return pass
                    Vector3 tg = enemyGoal - Pos;
                    tg.y = 0f;
                    move = tg.magnitude > 9f ? tg.normalized * 0.85f : Vector3.zero;
                    faceBall = true;
                }
                else if (myPass)
                {
                    // my teammate is catching it: hold my spot, turn to the ball, be ready for the next pass
                    move = Vector3.zero;
                    faceBall = true;
                }
                else if (iChase)
                {
                    Vector3 target = b.transform.position + b.Velocity * 0.3f;
                    Vector3 to = target - Pos;
                    to.y = 0f;
                    move = to.normalized;
                    if (Scoops != null && hasStick && Scoopable(b))
                    {
                        // he runs past it on the stick side, not over it, and sets his feet if it is already under him
                        if (to.magnitude > 2.6f) move = (to - Vector3.Cross(Vector3.up, move) * (rightHanded ? 0.4f : -0.4f)).normalized;
                        else if (to.magnitude < (match.Recouping ? 1.75f : 1.3f) && scoop != ScoopState.Down) { move = Vector3.zero; faceBall = true; }
                    }
                }
                else
                {
                    Vector3 spot = homePos + (b.transform.position - homePos) * 0.35f;
                    move = Arrive(Pos, spot);
                }
                if (faceBall)
                {
                    Vector3 tb = b.transform.position - Pos;
                    tb.y = 0f;
                    if (tb.sqrMagnitude > 0.01f) facing = tb.normalized;
                }
                else if (move.sqrMagnitude > 0.01f) facing = move.normalized;
            }
            return Vector3.ClampMagnitude(move, 1f);
        }

        const float RestartRoom = 5.5f; // metres a defender gives the man restarting

        /// <summary>A whistle: the side without the ball hustles back and picks up its men, goal-side.</summary>
        Vector3 DropBack()
        {
            TeamDefense.Role role = match.defense[team].Get(this, match.ballAward);
            Vector3 ball = match.ball.transform.position;
            ball.y = 0f;
            Vector3 goal = match.GoalPos(team);
            Vector3 spot = role.onBall ? ball + (goal - ball).normalized * RestartRoom : role.spot;
            Vector3 off = spot - ball;
            off.y = 0f;
            if (off.magnitude < RestartRoom) spot = ball + (off.sqrMagnitude > 0.01f ? off.normalized : (goal - ball).normalized) * RestartRoom;
            Vector3 to = spot - Pos;
            to.y = 0f;
            Vector3 move = to.magnitude > 2f ? to.normalized : Arrive(Pos, spot);
            if (to.magnitude > 6f && stamina > 0.4f) wantSprint = true;
            Vector3 look = move.sqrMagnitude > 0.1f ? move : ball - Pos;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) facing = look.normalized;
            return move;
        }

        // ---- the player at the controls ---------------------------------------------------------------------

        float humanOpenAt = -1f;

        /// <summary>The player at the controls, once they have stood open for half a second and a pass would get there (else null).</summary>
        Athlete OpenHuman(float heldFor)
        {
            Athlete me = null;
            foreach (var o in match.athletes)
                if (o != this && o.team == team && o.isControlled && !o.isGoalie) me = o;
            if (me == null || match.offense == null || !match.offense[team].sets.CanFeed(this, me, 3f, 0.3f))
            {
                humanOpenAt = -1f;
                return null;
            }
            if (humanOpenAt < 0f || humanOpenAt < pickupTime) humanOpenAt = Time.time;
            // straight back to the one who just threw it looks silly: hold it a moment longer
            float wait = me == receivedFrom ? 1.4f : 0.4f;
            return heldFor >= wait && Time.time - humanOpenAt >= 0.4f ? me : null;
        }

        /// <summary>A teammate cutting through who can be hit right now, in front of the cage.</summary>
        Athlete OpenCutThrough()
        {
            if (match.offense == null) return null;
            OffenseBrain brain = match.offense[team];
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || !brain.IsCuttingThrough(o)) continue;
                if (Vector3.Dot(match.GoalPos(1 - team) - o.Pos, AttackDir) < 2f) continue; // still behind it
                if (brain.sets.CanFeed(this, o, 2.6f, 0.5f)) return o;
            }
            return null;
        }

        /// <summary>
        /// Bot carrier inside a set play: take a good shot, find a free man in front of the cage, make the next pass of the play when
        /// it is there, or swing it to somebody else when the defense has taken it away.
        /// </summary>
        void RunPlayWithBall(SetOffense sets, SetOffense.Orders o, Vector3 enemyGoal, float dGoal, bool inFront)
        {
            if (pendingThrow) return;
            float near = 99f;
            foreach (var e in match.athletes)
                if (e.team != team && !e.isGoalie && !e.Out) near = Mathf.Min(near, Vector3.Distance(e.Pos, Pos));

            float think = Mathf.Lerp(0.3f, 0.1f, match.botSkill); // better bots read it sooner
            Athlete free;
            bool open = near > 2.6f && LaneClearToCage(enemyGoal);
            if (inFront && Mathf.Abs(Pos.x) < 9f && open && dGoal < (o.look ? Mathf.Min(shootDist, 11f) : 7f) || LikesIt(dGoal, enemyGoal))
            {
                AiShoot(enemyGoal);
                think = 0.5f;
            }
            else if ((free = OpenMan()) != null)
            {
                Feed(free);
                think = 0.5f;
            }
            else if ((free = sets.FreeInFront(this)) != null || (free = OpenCutThrough()) != null)
            {
                PassTo(free);
                think = 0.5f;
            }
            else if (o.passTo == null && Time.time - pickupTime > 3f && (free = BestSwingMate()) != null && sets.CanFeed(this, free, 2f, 0.2f))
            {
                PassTo(free); // the play has nothing for him: keep it moving
                think = 0.5f;
            }
            else if (o.passTo != null)
            {
                bool pressed = near < 1.9f;
                float ease = Mathf.Clamp01(o.waited / 2.5f); // picky at first, then takes what is there
                if ((o.waited > passHold * 0.6f || pressed) && sets.CanFeed(this, o.passTo, Mathf.Lerp(2.4f, 1.6f, ease), Mathf.Lerp(o.feed ? 1.2f : 0.6f, o.feed ? 1f : -0.1f, ease)))
                {
                    PassTo(o.passTo);
                    think = 0.5f;
                }
                else if (o.waited > 3.2f || (pressed && o.waited > 1.6f))
                {
                    Athlete swing = BestSwingMate();
                    if (swing != null && sets.CanFeed(this, swing, 2f, 0.2f)) { PassTo(swing); think = 0.5f; }
                }
            }
            nextDecisionAt = Time.time + think;
        }

        // ---- finding the open man ------------------------------------------------------------------------------

        const float BetterBy = 0.45f; // how much better a teammate's shot has to be before the ball goes to him

        /// <summary>How good a shot this player would have from where he stands: close, unmarked and a clear line. 0 = none.</summary>
        float ShotLook(Athlete a)
        {
            Vector3 cage = match.GoalPos(1 - team);
            Vector3 to = cage - a.Pos;
            to.y = 0f;
            float d = to.magnitude;
            if (Vector3.Dot(to, AttackDir) < 1.5f || d > 13f || Mathf.Abs(a.Pos.x) > 9f) return 0f;
            float open = 4f;
            bool blocked = false;
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out) continue;
                open = Mathf.Min(open, Vector3.Distance(e.Pos, a.Pos));
                if (DistToSegment(e.Pos, a.Pos, cage) < 1f) blocked = true;
            }
            return (13f - d) / 10f + open / 4f + (blocked ? 0f : 0.6f);
        }

        /// <summary>The teammate a pass can reach who has a clearly better shot than this player (null = nobody).</summary>
        Athlete OpenMan()
        {
            if (match.offense == null) return null;
            SetOffense sets = match.offense[team].sets;
            Athlete best = null;
            float bestLook = ShotLook(this) + BetterBy;
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || !o.hasStick) continue;
                float look = ShotLook(o);
                if (look <= bestLook || !sets.CanFeed(this, o, 2.4f, 0.5f)) continue;
                bestLook = look;
                best = o;
            }
            return best;
        }

        // the pass that sets up a shot: fizzed in when it has some way to go
        void Feed(Athlete mate)
        {
            PassTo(mate, Vector3.Distance(Pos, mate.Pos) > 9f ? Controls.PassPower.Zip : Controls.PassPower.Firm);
        }

        /// <summary>Under a double team: the safest teammate to get rid of it to.</summary>
        Athlete EscapeMate()
        {
            if (match.offense == null) return BestSwingMate();
            SetOffense sets = match.offense[team].sets;
            Athlete best = null;
            float bestOpen = 0f;
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || !o.hasStick) continue;
                if (!sets.CanFeed(this, o, 2f, 0f)) continue;
                float open = 8f;
                foreach (var e in match.athletes)
                    if (e.team != team && !e.isGoalie && !e.Out) open = Mathf.Min(open, Vector3.Distance(e.Pos, o.Pos));
                if (open > bestOpen) { bestOpen = open; best = o; }
            }
            return best;
        }

        /// <summary>
        /// The man on the ball holds his pick-up line. A carrier winding up a shot is closed down wherever he is, so a long
        /// one is not free.
        /// </summary>
        static bool HoldsBack(Athlete carrier, float pickUp, Vector3 cage)
        {
            Vector3 d = carrier.Pos - cage;
            d.y = 0f;
            float far = d.magnitude;
            return far > pickUp && !(carrier.charging && far < 19f);
        }

        /// <summary>No defender (the keeper aside) stands in the shooting lane.</summary>
        bool LaneClearToCage(Vector3 cage)
        {
            foreach (var e in match.athletes)
                if (e.team != team && !e.isGoalie && !e.Out && DistToSegment(e.Pos, Pos, cage) < 1.0f) return false;
            return true;
        }

        /// <summary>Bot without the ball inside a set play: his spot, cut or screen. False when no set is on.</summary>
        bool RunPlayOffBall(SetOffense sets, Athlete holder, out Vector3 spot, out bool sprint)
        {
            spot = Pos;
            sprint = false;
            sets.Tick(holder);
            if (!sets.Active) return false;
            Athlete man;
            spot = sets.Job(this, holder, out sprint, out man);
            if (man != null && Vector3.Distance(Pos, spot) < 0.9f)
            {
                screening = true; // planted
                spot = Pos;
                sprint = false;
            }
            return true;
        }

        /// <summary>Where a pass thrown to me can be caught: the point on its flight (ball between knee and head height) closest to me that I can reach in time.</summary>
        Vector3 ReceivePoint(Ball b)
        {
            float g = 9.81f * b.gravityScale;
            Vector3 p = b.transform.position - CatchOffset, v = b.Velocity; // he stands beside its path, with his stick on it
            Vector3 best = new Vector3(p.x, 0f, p.z);
            float bestD = 1e9f;
            Vector3 land = best;
            for (int i = 1; i <= 60; i++) // long enough for a lob
            {
                float t = i * 0.05f;
                Vector3 q = new Vector3(p.x + v.x * t, p.y + v.y * t - 0.5f * g * t * t, p.z + v.z * t);
                if (q.y < 0.2f) break;
                land = new Vector3(q.x, 0f, q.z);
                if (q.y < 0.5f || q.y > 2.3f) continue;
                float fd = new Vector2(q.x - Pos.x, q.z - Pos.z).magnitude;
                if (fd <= 7.8f * t + 1.0f && fd < bestD) { bestD = fd; best = land; }
            }
            return bestD < 1e8f ? best : land; // can't reach it in time: run to where it comes down
        }

        bool LaneOpenTo(Athlete mate)
        {
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out) continue;
                if (DistToSegment(o.Pos, Pos, mate.Pos) < 1.3f) return false;
            }
            return true;
        }

        /// <summary>
        /// Off-ball offense: the support player nearest the carrier goes and sets a screen on the carrier's defender,
        /// holds it for a couple of seconds, then rolls to the cage looking for the pass.
        /// Returns true (with the spot to stand on) while this player is busy with it.
        /// </summary>
        bool AiScreenWork(Athlete holder, Vector3 enemyGoal, Vector3 fwd, out Vector3 spot)
        {
            spot = Pos;
            if (Time.time < rollUntil)
            {
                // roll: cut to the front of the cage on the side away from the ball
                float side = holder.Pos.x >= 0f ? -1f : 1f;
                spot = enemyGoal - fwd * 4.2f + Vector3.right * side * 2.0f;
                return true;
            }
            if (screenActive)
            {
                if (screenTarget == null || Time.time >= screenEndAt)
                {
                    screenActive = false;
                    rollUntil = Time.time + 1.8f;
                    screenCooldownAt = Time.time + 5f;
                    return false;
                }
                // plant just goal-side of the defender, on the side I'm already on
                Vector3 d = screenTarget.Pos;
                Vector3 toGoal = (enemyGoal - d); toGoal.y = 0f; toGoal.Normalize();
                Vector3 lat = new Vector3(-toGoal.z, 0f, toGoal.x);
                float sgn = Vector3.Dot(Pos - d, lat) >= 0f ? 1f : -1f;
                spot = d + toGoal * 0.6f + lat * sgn * 1.0f;
                if (Vector3.Distance(Pos, spot) < 0.8f) { screening = true; spot = Pos; }
                return true;
            }
            if (Time.time < screenCooldownAt || holder.isGoalie) return false;

            // am I the nearest support player? is there a defender worth screening, in the attacking half?
            if (Vector3.Distance(holder.Pos, enemyGoal) > 24f || Vector3.Distance(holder.Pos, enemyGoal) < 6f) return false;
            foreach (var o in match.athletes)
            {
                if (o.team != team || o == this || o == holder || o.isGoalie) continue;
                if (o.screenActive || Time.time < o.rollUntil) return false;
                if (Vector3.Distance(o.Pos, holder.Pos) < Vector3.Distance(Pos, holder.Pos)) return false;
            }
            Athlete tgt = null; float td = 7.5f;
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out) continue;
                float dd = Vector3.Distance(e.Pos, holder.Pos);
                bool ahead = Vector3.Dot(e.Pos - holder.Pos, enemyGoal - holder.Pos) > 0f;
                if (ahead && dd < td) { td = dd; tgt = e; }
            }
            if (tgt == null) return false;
            screenTarget = tgt;
            screenActive = true;
            screenEndAt = Time.time + 3.2f;
            return true;
        }

        // ---- where bots shoot from (see TUNING.md)
        const float InsideShare = 0.3f, MidShare = 0.4f;    // how often he looks to get in close, and for one from inside the arch; else he is a threat from two-point range
        const float LikeClose = 0.7f, LikeMid = 0.45f, LikeDeep = 0.4f; // chance he lets it go when a look like that is there; he asks himself again half a second later
        const float OneTimer = 0.65f, OneTimerFrom = 8.5f;  // chance a bot shoots a pass straight out of the air in front of the cage, and from how far
        const float BotWindFrom = 7f;                       // farther out than this he winds up first, so the defense gets its chance
        float nextLookAt, botShotAt;
        bool quickTried, botWound;

        /// <summary>How far out this man is ready to shoot from, picked anew every time he gets the ball.</summary>
        static float PickRange()
        {
            float r = Random.value;
            if (r < InsideShare) return Random.Range(6.5f, 9f);
            return r < InsideShare + MidShare ? Random.Range(9f, LacrosseMatch.ArchR) : Random.Range(LacrosseMatch.ArchR + 1f, LacrosseMatch.ArchR + 4f);
        }

        /// <summary>He has room, a clear line and an angle from here, and he fancies it.</summary>
        bool LikesIt(float dGoal, Vector3 cage)
        {
            if (dGoal > shootDist || Time.time < nextLookAt || pendingThrow) return false;
            float front = Vector3.Dot(cage - Pos, AttackDir);
            if (front < 2f || front < Mathf.Abs(Pos.x - cage.x) * 0.6f || !LaneClearToCage(cage)) return false;
            float need = Mathf.Lerp(1.8f, 2.8f, Mathf.InverseLerp(7f, 15f, dGoal));
            foreach (var e in match.athletes) // a man he has just beaten does not count
                if (e.team != team && !e.isGoalie && !e.Out && !e.Stunned && Time.time >= e.beatenUntil && Vector3.Distance(e.Pos, Pos) < need) return false;
            nextLookAt = Time.time + 0.5f;
            return Random.value < (dGoal < 8.5f ? LikeClose : dGoal < LacrosseMatch.ArchR ? LikeMid : LikeDeep);
        }

        /// <summary>A pass across the front of the cage: catch and shoot in one go.</summary>
        bool TryOneTimer(Vector3 cage)
        {
            if (quickTried || receivedFrom == null || pendingThrow || Time.time - pickupTime < 0.05f) return false;
            quickTried = true;
            Vector3 to = cage - Pos;
            to.y = 0f;
            if (to.magnitude > OneTimerFrom || Vector3.Dot(to, AttackDir) < Mathf.Max(1.5f, Mathf.Abs(to.x) * 0.5f)) return false;
            if (Random.value > OneTimer || !LaneClearToCage(cage)) return false;
            LetGo(cage);
            nextDecisionAt = Time.time + 0.5f;
            return true;
        }

        void AiShoot(Vector3 goal)
        {
            Vector3 to = goal - Pos;
            to.y = 0f;
            if (to.magnitude < BotWindFrom || match.shotClock < 1f) { LetGo(goal); return; }
            // back and through, on the move: the same swing a person makes
            shotPhase = ShotPhase.Winding;
            shotQuick = shotBounce = false;
            charging = true;
            charge = 0f;
            release = to.magnitude < 13f && Random.value < 0.2f ? ShotRelease.Sidearm : ShotRelease.Overhand;
            botShotAt = Time.time + FullChargeSecs * Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(BotWindFrom, 15f, to.magnitude));
            shotRun = velocity.magnitude > 2f ? heading * 0.8f : Vector3.zero;
            shotPace = 0f;
        }

        Vector3 BotWindUp(Vector3 goal)
        {
            Vector3 to = goal - Pos;
            to.y = 0f;
            facing = to.normalized;
            if (shotPhase == ShotPhase.Winding)
            {
                charge = Mathf.Min(1f, charge + Time.deltaTime / FullChargeSecs);
                if (Time.time >= botShotAt) { shotPhase = ShotPhase.Aiming; aimEndAt = Time.time + Mathf.Lerp(AimLight, AimFull, charge); }
            }
            else if (Time.time >= aimEndAt)
            {
                shotPhase = ShotPhase.None;
                charging = false;
                charge = 0f;
                botWound = true;
                LetGo(goal);
                botWound = false;
            }
            return to.magnitude < 5f ? Vector3.zero : shotRun;
        }

        void LetGo(Vector3 goal)
        {
            float far = Mathf.InverseLerp(7f, 15f, Vector3.Distance(goal, Pos));
            // from outside he goes for a corner, and puts more on it
            float x = Random.Range(-0.6f, 0.6f);
            if (Random.value < far) x = Mathf.Sign(x) * Random.Range(0.4f, 0.8f);
            Vector3 target = goal + Vector3.right * x;
            Vector3 d = target - Pos;
            d.y = 0f;
            float dist = d.magnitude;
            float err = Random.Range(-1f, 1f) * (1.5f + (1f - match.botSkill) * 5f);
            d = Quaternion.AngleAxis(err, Vector3.up) * d.normalized;
            float speed = Random.Range(24f, 29f) + 3f * far, height = Random.Range(0.4f, 1.5f);
            if (dist > 7f && release == ShotRelease.Overhand && Random.value < 0.3f) ThrowBounce(d, speed, dist, Random.Range(0.3f, 0.9f));
            else
            {
                if (release == ShotRelease.Sidearm) readDelay = ReadDelay(height);
                Throw(d, speed, dist, height, Ball.ThrowKind.Shot);
            }
        }

        /// <summary>Goalie: stays inside the crease, tracks the ball / incoming shot, then clears the ball upfield.</summary>
        /// <summary>Simulates the ball forward (gravity, drag, bounces) to where it crosses the goalie's line.</summary>
        bool GoalieForecast(Ball b, Vector3 gc, Vector3 inward, out Vector3 cross, out float tc)
        {
            cross = b.transform.position;
            tc = 0f;
            float g = 9.81f * b.gravityScale;
            float zPlane = Pos.z + inward.z * MeetAhead; // out where the mouth of his stick is
            Vector3 p = b.transform.position, v = b.Velocity;
            bool bounced = b.hasBounced;
            const float dt = 0.02f;
            for (int i = 0; i < 120; i++)
            {
                Vector3 pn = p + v * dt;
                v.y -= g * dt;
                v *= 1f - 0.12f * dt;
                if (pn.y <= 0.2f && v.y < 0f)
                {
                    pn.y = 0.2f;
                    if (b.bounceShot && !bounced) { bounced = true; v = new Vector3(v.x * Ball.BounceFwd, -v.y * Ball.BounceUp, v.z * Ball.BounceFwd); }
                    else v = new Vector3(v.x * 0.8f, -v.y * 0.32f, v.z * 0.8f);
                }
                if ((p.z - zPlane) * (pn.z - zPlane) <= 0f && Mathf.Abs(pn.z - p.z) > 0.0001f)
                {
                    float f = (zPlane - p.z) / (pn.z - p.z);
                    cross = Vector3.Lerp(p, pn, f);
                    tc = (i + f) * dt;
                    return true;
                }
                p = pn;
            }
            return false;
        }

        Vector3 AiGoalie()
        {
            Ball b = match.ball;
            Vector3 gc = match.GoalPos(team);
            Vector3 inward = team == 0 ? Vector3.forward : Vector3.back;

            if (HasBall)
            {
                float held = Time.time - pickupTime;
                goalieStickActive = false; // caught: bring the stick back in

                // find open space inside the crease: slide away from any attackers hanging around the edge
                Vector3 away = Vector3.zero;
                foreach (var o in match.athletes)
                {
                    if (o.team == team || o.isGoalie || o.Out) continue;
                    Vector3 off = Pos - o.Pos;
                    off.y = 0f;
                    float od = off.magnitude;
                    if (od > 0.01f && od < 7f) away += off / od * (1f - od / 7f);
                }
                Vector3 spot = gc + inward * 1.7f + Vector3.right * Mathf.Clamp(away.x * 1.5f, -1.3f, 1.3f);

                facing = inward;
                // throw only when a teammate is open with a clear lane (a long wait forces the clear, like the real 4-second rule)
                Athlete outlet = BestOpenMate();
                if (outlet == null && held > ArcAfter) outlet = BestArcMate(inward);
                if (outlet == null && held > 2.8f)
                {
                    float bestOpen = -1f;
                    foreach (var m in match.athletes)
                    {
                        if (m.team != team || m.isGoalie || m.Out || !m.hasStick) continue;
                        float open = 99f;
                        foreach (var e in match.athletes)
                        {
                            if (e.team == team || e.isGoalie || e.Out) continue;
                            open = Mathf.Min(open, Vector3.Distance(e.Pos, m.Pos));
                        }
                        if (open > bestOpen) { bestOpen = open; outlet = m; }
                    }
                }
                if (pendingThrow) { } // already winding up the clear
                else if (!Gathered) { } // stick up and both hands settled first
                else if (TryAnswerCall()) { } // your call for the clear comes first
                else if (outlet != null)
                {
                    Vector3 toO = outlet.Pos - Pos;
                    toO.y = 0f;
                    if (toO.sqrMagnitude > 0.01f) facing = toO.normalized;
                    if (held > 0.5f)
                    {
                        if (LaneClear(Pos, outlet.Pos)) PassTo(outlet);
                        else Lob(toO.normalized, outlet); // up and over whoever is in the way
                    }
                }
                return Arrive(Pos, spot);
            }

            Vector3 bp = b.transform.position;
            Vector3 aimPt = bp;
            Vector3 bv = b.Velocity;
            bool incoming = b.holder == null && Vector3.Dot(bv, inward) < -3f && bv.magnitude > 10f;
            goalieStickActive = goNow = false;
            if (incoming)
            {
                if (goalieReactAt <= 0f)
                {
                    // a keeper needs a moment to read the shot, and never reads it perfectly. Bounce shots take longer to read.
                    float bounceExtra = (b.bounceShot ? BounceReadExtra : 0f) + b.readDelay;
                    goalieReactAt = Time.time + Random.Range(ReadSoonest, ReadLatest) + bounceExtra;
                    goalieDropAt = Time.time + Random.Range(BounceDropSoonest, BounceDropLatest) + b.readDelay;
                    goalieStepAt = Time.time + Random.Range(StepSoonest, StepLatest) + b.readDelay;
                    goalieStepShare = Random.Range(StepLeast, 1f);
                    float sk = 1f - match.botSkill;
                    goalieNoise = Random.Range(-1f, 1f) * (0.35f + sk * 0.7f);
                    goalieNoiseStickX = Random.Range(-1f, 1f) * (0.1f + sk * 0.22f);
                    goalieNoiseStickY = Random.Range(-1f, 1f) * (0.12f + sk * 0.25f) * (b.bounceShot ? 1.7f : 1f);
                    if (b.lastKind == Ball.ThrowKind.Pass && b.lastThrower != null && b.lastThrower.team == team)
                    {
                        goalieReactAt = Time.time; // a pass back to him: he knows it is coming
                        goalieNoise = goalieNoiseStickX = goalieNoiseStickY = 0f;
                    }
                }
                if (Time.time < goalieReactAt)
                {
                    if (b.bounceShot && Time.time >= goalieDropAt) DropForBounce(b, gc, inward);
                    else if (!b.bounceShot && Time.time >= goalieStepAt) StepToShot(b, gc, inward);
                }
                else
                {
                    Vector3 cross; float tc;
                    if (GoalieForecast(b, gc, inward, out cross, out tc))
                    {
                        aimPt = cross;
                        aimPt.x += goalieNoise;

                        // the stick goes to where the ball will cross the goalie. Dominant-hand side = tighter and longer reach,
                        // off-hand side (across the body) = sloppier and shorter. High shots need the stick raised overhead.
                        float sgnH = rightHanded ? 1f : -1f;
                        float lateral = Vector3.Dot(cross - Pos, facingRoot.right) * sgnH; // + = stick side
                        bool dom = lateral > 0f;
                        float nx = goalieNoiseStickX * (dom ? StickSideMiss : OffSideMiss);
                        float ny = goalieNoiseStickY * (cross.y > 1.9f ? 1.3f : 1f);
                        Vector3 want = cross - facingRoot.forward * HeadMouth + facingRoot.right * nx + Vector3.up * ny;
                        Vector3 loc = facingRoot.InverseTransformPoint(want);
                        float lx = loc.x * sgnH;                 // + = stick side
                        lx = Mathf.Clamp(lx, -1.3f, 1.9f);       // longer reach on the stick side, shorter across the body
                        loc.x = lx * sgnH;
                        loc.y = Mathf.Clamp(loc.y, 0.2f, 2.7f);
                        loc.z = Mathf.Clamp(loc.z, MeetLeast, 1.3f); // out in front of his chest, or the ball gets there first
                        goalieStickTarget = facingRoot.TransformPoint(loc);
                        meetIn = tc;
                        goalieStickActive = true;
                        if (driveThrow != b.throwId) StartDrive(b.throwId);
                        if (b.lastKind == Ball.ThrowKind.Shot && b.lastThrower != null && b.lastThrower.team != team) CommitToSave(b, cross, tc);
                    }
                }
            }
            else
            {
                goalieReactAt = 0f;
                Vector3 to;
                if (GoForLoose(b, gc, inward, out to)) return to;
            }

            Vector3 dir = aimPt - gc;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = inward;
            dir.Normalize();
            if (Vector3.Dot(dir, inward) < 0.3f) dir = (dir + inward).normalized;

            // always square to the ball, with the stick up. No hand switching: the stick stays on his dominant side.
            // Going for a shot he opens his chest toward the save, but never turns his shoulder to the shooter.
            Vector3 toBall = bp - Pos;
            toBall.y = 0f;
            if (!goalieStickActive) facing = toBall.sqrMagnitude > 0.01f ? toBall.normalized : dir;
            else
            {
                Vector3 toSave = aimPt - Pos;
                toSave.y = 0f;
                facing = Vector3.RotateTowards(inward, toSave, SaveTurn * Mathf.Deg2Rad, 0f).normalized;
            }

            // positioning: on the line between the ball and the middle of the goal, stepping out a bit as the ball gets closer
            // to cut down the angle (never too far out, never flat on the line). From a sharp angle he plays the pipe: stand
            // tight to the post on that side so the stick covers the pipe and the body covers the rest of the net.
            Vector3 ballLocal = bp - gc;
            float fwdB = Vector3.Dot(ballLocal, inward);
            float latB = ballLocal.x;
            float ballDist = new Vector2(ballLocal.x, ballLocal.z).magnitude;
            float angle = Mathf.Atan2(Mathf.Abs(latB), Mathf.Max(0.01f, fwdB)) * Mathf.Rad2Deg;
            Vector3 pipe = gc + inward * 0.7f + Vector3.right * Mathf.Sign(latB == 0f ? 1f : latB) * (FieldBuilder.GoalHalfW - 0.4f);
            float outD = Mathf.Lerp(0.9f, 2.0f, Mathf.Clamp01(1f - ballDist / 20f));
            float hug = Mathf.Max(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PipeFrom, PipeFull, angle)), Mathf.InverseLerp(3.5f, 2f, fwdB));
            Vector3 stand = Vector3.Lerp(gc + dir * outD, pipe, hug);
            if (goalieStickActive) { standSet = false; return Arrive(Pos, stand); } // going for a shot: straight there
            Vector3 step = EaseStand(stand) - Pos;
            step.y = 0f;
            return Vector3.ClampMagnitude(step / 1.2f, 1f) * Mathf.InverseLerp(0.03f, 0.15f, step.magnitude); // eases into the spot, no stop and go
        }

        /// <summary>Crease rule: field players may not walk into either crease (see AthleteCrease.cs for being pushed). The goalie must stay in his own.</summary>
        void EnforceCrease(float dt)
        {
            float r = LacrosseMatch.CreaseR;
            if (isGoalie)
            {
                Vector3 gc = match.GoalPos(team);
                Vector3 inward = team == 0 ? Vector3.forward : Vector3.back;
                Vector3 d = Pos - gc;
                d.y = 0f;
                float maxR = r - 0.4f;
                if (d.magnitude > maxR) cc.Move(-d.normalized * (d.magnitude - maxR));
                float front = Vector3.Dot(d, inward);
                if (front < 0.5f) cc.Move(inward * (0.5f - front));
                return;
            }

            for (int t = 0; t < 2; t++) HoldCrease(match.GoalPos(t), t == 0 ? Vector3.forward : Vector3.back, dt);
        }

        /// <summary>A teammate to move the ball to: open, clean lane, prefers a better look at the cage (not just whoever is furthest upfield).</summary>
        Athlete BestSwingMate()
        {
            Athlete best = null;
            float bestScore = 0.2f;
            Vector3 G = match.GoalPos(1 - team);
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || !o.hasStick) continue;
                float d = Vector3.Distance(Pos, o.Pos);
                if (d < 4f || d > 24f) continue;
                if (match.PassWouldBeOverAndBack(team, Pos, o.Pos)) continue;
                float open = 6f;
                foreach (var e in match.athletes)
                {
                    if (e.team == team || e.Out) continue;
                    open = Mathf.Min(open, Vector3.Distance(e.Pos, o.Pos));
                }
                if (open < 2.6f) continue;
                if (!LaneClear(Pos, o.Pos)) continue;
                float look = Mathf.Clamp01((22f - Vector3.Distance(o.Pos, G)) / 16f);
                float sc = open * 0.12f + look * 0.6f + Random.Range(0f, 0.25f) - (o == receivedFrom ? 0.2f : 0f);
                if (sc > bestScore) { bestScore = sc; best = o; }
            }
            return best;
        }

        const float ArcAfter = 1f; // s the keeper looks for a straight clear before he tosses one over the ride

        /// <summary>Keeper: an open man he can only reach over somebody's head.</summary>
        Athlete BestArcMate(Vector3 inward)
        {
            Athlete best = null;
            float bestScore = 0f;
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || o.Stunned || !o.hasStick) continue;
                Vector3 to = o.Pos - Pos;
                to.y = 0f;
                float d = to.magnitude;
                if (d < 7f || d > 32f || Vector3.Dot(to / d, inward) < 0.15f) continue; // not back through his own cage
                float open = 8f;
                foreach (var e in match.athletes)
                    if (e.team != team && !e.isGoalie && !e.Out) open = Mathf.Min(open, Vector3.Distance(e.Pos, o.Pos));
                if (open < 3f) continue;
                float sc = open * 0.12f + Vector3.Dot(to, inward) * 0.05f;
                if (sc > bestScore) { bestScore = sc; best = o; }
            }
            return best;
        }

        Athlete BestOpenMate()
        {
            Athlete best = null;
            float bestScore = 0.5f;
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || !o.hasStick) continue;
                float d = Vector3.Distance(Pos, o.Pos);
                if (d < 5f || d > 22f) continue;
                float progress = (o.Pos.z - Pos.z) * AttackDir.z;
                float open = 6f;
                foreach (var e in match.athletes)
                {
                    if (e.team == team || e.Out) continue;
                    open = Mathf.Min(open, Vector3.Distance(e.Pos, o.Pos));
                }
                if (open < 3f) continue;
                if (match.PassWouldBeOverAndBack(team, Pos, o.Pos)) continue;
                if (!LaneClear(Pos, o.Pos)) continue; // a defender sits on the passing line
                float sc = progress * 0.1f + open * 0.1f;
                if (sc > bestScore) { bestScore = sc; best = o; }
            }
            return best;
        }
    }
}
