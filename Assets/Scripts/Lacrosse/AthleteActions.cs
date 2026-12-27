using UnityEngine;

namespace Crosse
{
    /// <summary>Things any athlete does with the ball or to a carrier: throws, passes, dashes, pickups, dropped sticks and checks landing.</summary>
    public partial class Athlete
    {
        // ---------------------------------------------------------------- actions

        // ---- throw: the ball leaves the stick a beat after the stick starts moving, so you see the cock-back and the whip ----
        bool pendingThrow;
        float pendingAt, lastReleaseAt = -9f, cock;
        Vector3 pDir, pAimAt; float pSpeed, pDist, pHeight; Ball.ThrowKind pKind;

        public void Throw(Vector3 dirH, float speed, float targetDist, float targetHeight, Ball.ThrowKind kind = Ball.ThrowKind.Pass)
        {
            if (pendingThrow) return;
            pLobSecs = 0f;
            float delay = kind == Ball.ThrowKind.Pass ? PassDelay(dirH) : ((shotQuick || !isControlled && !botWound) ? SnapDelay : 0f); // charged shots are already cocked
            if (BallRolling) delay = Mathf.Max(delay, SeatLeft + 0.06f); // not before the ball is in the pocket
            if (delay <= 0f) { ThrowNow(dirH, speed, targetDist, targetHeight, kind); return; }
            dirH.y = 0f;
            if (dirH.sqrMagnitude > 0.0001f) facing = dirH.normalized;
            pendingThrow = true;
            pendingAt = Time.time + delay;
            pDir = dirH; pSpeed = speed; pDist = targetDist; pHeight = targetHeight; pKind = kind;
            pAimAt = Pos + dirH.normalized * targetDist;
        }

        /// <summary>Seconds from the pass button to the ball leaving.</summary>
        float PassDelay(Vector3 way)
        {
            if (isGoalie) return ClearWind;
            way.y = 0f;
            return PassWind + PassTurnWind * Mathf.InverseLerp(PassOpen + 30f, 180f, Vector3.Angle(way, yawRot * Vector3.forward));
        }

        /// <summary>The ball leaves now. He has run on since he let go: a shot still goes at the spot he picked, not beside it.</summary>
        void ReleasePending()
        {
            pendingThrow = false;
            if (pKind == Ball.ThrowKind.Pass && passTarget != null) // both men have run on: aim again, at his stick
            {
                if (pLobSecs > 0f) AimLob(passTarget, 0f); else AimPass(passTarget, 0f);
            }
            Vector3 to = pAimAt - Pos;
            to.y = 0f;
            if (pKind == Ball.ThrowKind.Shot && to.magnitude > 1.5f) { pDir = to; pDist = to.magnitude; }
            ThrowNow(pDir, pSpeed, pDist, pHeight, pKind);
        }

        /// <summary>
        /// Bounce shot: aimed at a spot on the grass a few metres in front of the target so it skips up and in. The bounce spot is
        /// searched so the ball arrives near the wanted height. The goalie has to read the bounce.
        /// </summary>
        public void ThrowBounce(Vector3 dirH, float speed, float targetDist, float targetHeight)
        {
            dirH.y = 0f;
            if (dirH.sqrMagnitude < 0.0001f) dirH = facing;
            dirH.Normalize();
            Ball b = match.ball;
            float td = Mathf.Max(5f, targetDist);
            MoveToReleasePoint(ref dirH, ref td, true);
            float y0 = b.transform.position.y;
            float g = 9.81f * b.gravityScale;
            float best = 1e9f, bestVy = 0f;
            // the hop happens in the last part of the flight, in front of the cage
            for (float d1 = Mathf.Max(2.0f, td * 0.55f); d1 <= td - 1.2f; d1 += 0.25f)
            {
                float t1 = d1 / speed;
                float vy1 = (0.2f - y0) / t1 + 0.5f * g * t1;
                float vimp = vy1 - g * t1;
                if (vimp >= 0f) continue; // has to be coming down at the bounce spot
                float vy2 = -vimp * Ball.BounceUp;
                float t2 = (td - d1) / (speed * Ball.BounceFwd);
                float yEnd = 0.2f + vy2 * t2 - 0.5f * g * t2 * t2;
                float err = Mathf.Abs(yEnd - targetHeight) + (yEnd < 0.1f ? 2f : 0f);
                if (err < best) { best = err; bestVy = vy1; }
            }
            if (best > 1e8f) { ThrowNow(dirH, speed, td, targetHeight, Ball.ThrowKind.Shot); return; } // no solution: straight shot
            lastReleaseAt = Time.time;
            cantPickupUntil = Time.time + 0.45f;
            facing = dirH;
            Sfx.Play(Sfx.Shot, Mathf.Clamp01(speed / 30f));
            b.Release(dirH * speed + Vector3.up * bestVy, this, Ball.ThrowKind.Shot);
            b.bounceShot = true;
            NoteRelease(Ball.ThrowKind.Shot);
            MarkShot(b);
            if (!isGoalie) SimStats.Shot(team, b.shotFromArc);
            match.Tell(this, "BOUNCE SHOT", 0.7f);
        }

        // field players let go up over the stick-side shoulder, in front of the body (the stick is still coming through)
        void MoveToReleasePoint(ref Vector3 dirH, ref float targetDist, bool shot)
        {
            Ball b = match.ball;
            if (isGoalie || b.holder != this) return;
            float up, side, ahead;
            ReleaseSpot(shot ? release : ShotRelease.Overhand, out up, out side, out ahead);
            Vector3 from = Pos + Vector3.up * up + StickSide * side + dirH * ahead;
            AuthoredRelease(from, out from);
            Vector3 aimAt = Pos + dirH * targetDist;
            Vector3 line = new Vector3(aimAt.x - from.x, 0f, aimAt.z - from.z);
            if (targetDist > 1.5f && line.sqrMagnitude > 0.25f) { targetDist = line.magnitude; dirH = line / targetDist; }
            b.MoveTo(from);
        }

        float readDelay;
        const float CrossLate = 0.24f;                // s the keeper is late to a shot straight off a pass across the cage, at most
        const float CrossFrom = 30f, CrossFull = 75f; // degrees the ball swung round the cage for any of that, and for all of it
        const float CrossSoon = 0.5f, CrossOver = 0.9f; // s after the catch: all of it until then, none of it after

        /// <summary>Quick stick off a cross-crease pass: the keeper is still sliding over, so he reads the shot late.</summary>
        float CrossedLate()
        {
            if (receivedFrom == null || receivedFrom.team != team) return 0f;
            Vector3 cage = match.GoalPos(1 - team), a = receivedFrom.Pos - cage, b = Pos - cage;
            a.y = b.y = 0f;
            return CrossLate * Mathf.InverseLerp(CrossFrom, CrossFull, Vector3.Angle(a, b)) * Mathf.InverseLerp(CrossOver, CrossSoon, Time.time - pickupTime);
        }

        // what the keeper and a raised stick need to know about a shot; the next one starts plain again
        void MarkShot(Ball b)
        {
            b.release = release;
            b.readDelay = readDelay + CrossedLate();
            readDelay = 0f;
            release = ShotRelease.Overhand;
        }

        void ThrowNow(Vector3 dirH, float speed, float targetDist, float targetHeight, Ball.ThrowKind kind)
        {
            lastReleaseAt = Time.time;
            dirH.y = 0f;
            if (dirH.sqrMagnitude < 0.0001f) dirH = facing;
            dirH.Normalize();

            Ball b = match.ball;
            MoveToReleasePoint(ref dirH, ref targetDist, kind == Ball.ThrowKind.Shot);
            float startY = b.transform.position.y;
            float t = Mathf.Max(0.15f, targetDist / speed);
            float lobSecs = kind == Ball.ThrowKind.Pass ? pLobSecs : 0f;
            float g = lobSecs > 0f ? pLobFall : 9.81f * b.gravityScale;
            float vy = (targetHeight - startY) / t + 0.5f * g * t;
            pLobSecs = 0f;
            if (lobSecs > 0f)
            {
                // the air shortens it: solve for the speed that still gets there on time
                float k = b.rb.linearDamping, reach = (1f - Mathf.Exp(-k * lobSecs)) / k;
                speed = targetDist / reach;
                vy = (targetHeight - startY + g * lobSecs / k) / reach - g / k;
            }

            cantPickupUntil = Time.time + 0.45f;
            facing = dirH;
            if (kind == Ball.ThrowKind.Shot) Sfx.Play(Sfx.Shot, Mathf.Clamp01(speed / 30f));
            else Sfx.Play(Sfx.Pass, Mathf.Clamp01(speed / 20f));
            b.Release(dirH * speed + Vector3.up * vy, this, kind);
            if (lobSecs > 0f) b.gravityScale = g / 9.81f;
            if (kind == Ball.ThrowKind.Pass && passTarget != null && passTarget.team == team)
            {
                b.SendTo(passTarget, pMiss);
                b.lob = lobSecs > 0f;
                passTarget.lobStickRested = false;
                if (match.offense != null) match.offense[team].OnPass(passTarget); // his cut is over: he catches now
            }
            passTarget = null;
            NoteRelease(kind);
            if (kind == Ball.ThrowKind.Shot) MarkShot(b);
            if (kind == Ball.ThrowKind.Shot && !isGoalie) SimStats.Shot(team, b.shotFromArc);
            if (kind == Ball.ThrowKind.Pass && isGoalie) SimStats.ClearThrown(team);
        }

        /// <summary>The teammate a pass would go to if you aimed along 'aim' (null = no one in the cone).</summary>
        public Athlete FindPassTarget(Vector3 aim)
        {
            aim.y = 0f;
            aim.Normalize();
            Athlete best = null;
            float bestScore = 0.7f;
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || !o.hasStick) continue;
                Vector3 to = o.Pos - Pos;
                to.y = 0f;
                float d = to.magnitude;
                if (d < 2.5f) continue;
                float dot = Vector3.Dot(aim, to / d);
                float sc = dot - d * 0.004f;
                if (dot > 0.7f && sc > bestScore) { bestScore = sc; best = o; }
            }
            return best;
        }

        public void PassBest(Vector3 aim, Controls.PassPower power = Controls.PassPower.Firm)
        {
            aim.y = 0f;
            aim.Normalize();
            if (power == Controls.PassPower.Lob) { Lob(aim, FindLobTarget(aim)); return; }
            Athlete best = FindPassTarget(aim);
            if (best != null) PassTo(best, power);
            else { passTarget = null; Throw(aim, power == Controls.PassPower.Zip ? 24f : 15f, 12f, 1.2f); }
        }

        // ---- the arching pass (skip pass): about as quick as a normal one, but up and over the sticks in between ----
        const float LobCone = 0.5f;                        // how close to him you have to aim (0.5 = 60 degrees either side)
        const float LobRiseShort = 1.5f, LobRiseLong = 2.5f; // metres it bows above a straight line, for a short one and a cross-field one
        const float LobShort = 8f, LobLong = 35f;          // and the distances those two are for
        const float LobPace = 24f, LobDrop = 1.9f;         // m/s along the ground at most, and how hard it may fall (1 = real gravity)
        const float LobLeadMost = 6f;                      // it is thrown ahead of a running man, but no farther than this
        const float LobNoMan = 16f;                        // how far it goes with nobody that way
        float pLobSecs, pLobFall;                          // flight time of the one being thrown (0 = a plain pass), and how fast it falls

        static float LobRise(float dist) { return Mathf.Lerp(LobRiseShort, LobRiseLong, Mathf.InverseLerp(LobShort, LobLong, dist)); }
        static float LobSecs(float dist, float rise) { return Mathf.Max(dist / LobPace, Mathf.Sqrt(8f * rise / (9.81f * LobDrop))); }

        const float KeeperOver = 3.1f, KeeperRiseMost = 5f; // m: the keeper gets his arc this high over a man in the way, bowing no more than this

        /// <summary>How far the arc to there bows. The keeper puts it over whoever stands in front of him, raised stick and all.</summary>
        float ArcRise(Vector3 spot, float dist)
        {
            float rise = LobRise(dist);
            if (!isGoalie) return rise;
            Vector3 way = spot - Pos;
            way.y = 0f;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.Out || DistToSegment(o.Pos, Pos, spot) > 1.4f) continue;
                float u = Vector3.Dot(o.Pos - Pos, way) / Mathf.Max(1f, way.sqrMagnitude);
                if (u < 0.03f || u > 0.85f) continue; // on his way down to his man it has to come low
                rise = Mathf.Max(rise, Mathf.Min(KeeperRiseMost, (KeeperOver - 2f) / (4f * u * (1f - u))));
            }
            return rise;
        }

        /// <summary>The teammate a lob is for: the one you are aiming at most nearly, near or far.</summary>
        Athlete FindLobTarget(Vector3 aim)
        {
            Athlete best = null;
            float bestDot = LobCone;
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || !o.hasStick) continue;
                Vector3 to = o.Pos - Pos;
                to.y = 0f;
                if (to.magnitude < 4f) continue;
                float dot = Vector3.Dot(aim, to.normalized);
                if (dot > bestDot) { bestDot = dot; best = o; }
            }
            return best;
        }

        /// <summary>L1 + pass, or a light squeeze: a quick ball that arches over everybody in between and drops to your man.</summary>
        void Lob(Vector3 aim, Athlete mate)
        {
            if (pendingThrow) return;
            passTarget = mate;
            pMiss = Vector3.zero;
            if (mate != null && !isGoalie) match.NotePass(team);
            AimLob(mate, PassDelay(aim), aim);
            float secs = pLobSecs, fall = pLobFall;
            Throw(pDir, pSpeed, pDist, pHeight);
            pLobSecs = secs;
            pLobFall = fall;
            if (mate != null && isControlled) match.FollowBall(this, mate);
        }

        /// <summary>Works out the arc to his stick (or to open grass) for a ball that leaves this many seconds from now.</summary>
        void AimLob(Athlete mate, float wait, Vector3 aim = default)
        {
            Vector3 spot = Pos + aim * LobNoMan;
            pHeight = 1.4f;
            if (mate != null)
            {
                float far = Mathf.Max(6f, Vector3.Distance(Pos, mate.Pos));
                Vector3 lead = mate.velocity * (LobSecs(far, ArcRise(mate.Pos, far)) + wait);
                lead.y = 0f;
                spot = mate.Pos + Vector3.ClampMagnitude(lead, LobLeadMost);
                spot.x = Mathf.Clamp(spot.x, -LacrosseMatch.HalfWid + 1.5f, LacrosseMatch.HalfWid - 1.5f);
                spot.z = Mathf.Clamp(spot.z, -LacrosseMatch.HalfLen + 1.5f, LacrosseMatch.HalfLen - 1.5f);
                for (int t = 0; t < 2; t++) // never into a crease: he could not go and get it
                {
                    Vector3 off = spot - match.GoalPos(t);
                    off.y = 0f;
                    float min = LacrosseMatch.CreaseR + 1.4f;
                    if (off.magnitude < min) spot = match.GoalPos(t) + (off.sqrMagnitude > 0.01f ? off.normalized : (t == 0 ? Vector3.forward : Vector3.back)) * min;
                }
                spot += mate.CatchOffset;
                pHeight = TargetSpot.y;
            }
            Vector3 way = spot - Pos;
            way.y = 0f;
            float dist = Mathf.Max(6f, way.magnitude), rise = ArcRise(spot, dist), secs = LobSecs(dist, rise);
            pDir = way;
            pDist = dist;
            pSpeed = dist / secs;
            pLobSecs = secs;
            pLobFall = 8f * rise / (secs * secs);
        }

        Athlete passTarget;
        bool pZip;
        float pMissDeg;
        Vector3 pMiss;   // how far off his stick this one is thrown

        /// <summary>Works out a straight pass to the head of his stick for a ball that leaves this many seconds from now.</summary>
        void AimPass(Athlete mate, float wait)
        {
            float dist = Vector3.Distance(Pos, mate.Pos);
            Vector3 spot = mate.Pos, to = Vector3.zero;
            for (int i = 0; i < 3; i++)
            {
                pSpeed = pZip ? Mathf.Clamp(18f + dist * 0.6f, 22f, 30f) : Mathf.Clamp(10f + dist * 0.7f, 12f, 24f);
                spot = mate.CatchSpotIn(wait + dist / pSpeed);
                to = spot - Pos;
                to.y = 0f;
                dist = to.magnitude;
            }
            pDir = Quaternion.AngleAxis(pMissDeg, Vector3.up) * to;
            pMiss = pDir - to;
            pDist = dist;
            pHeight = spot.y;
        }

        public void PassTo(Athlete mate, Controls.PassPower power = Controls.PassPower.Firm)
        {
            if (mate == null || !mate.hasStick) return; // nobody throws to a man without his stick
            // he has asked for the arc: whatever made a bot decide to find him, that is how it goes
            if (!isControlled && mate.callLob && Time.time < mate.callUntil)
            {
                mate.callUntil = 0f;
                Lob((mate.Pos - Pos).normalized, mate);
                return;
            }
            if (pendingThrow) return; // the last one is still on its way out of his stick
            passTarget = mate;
            if (!isGoalie) match.NotePass(team);
            // give and go: a bot that finds you runs on through to give the offense somewhere to go next
            if (!isControlled && !isGoalie && mate.isControlled && match.offense != null) match.offense[team].GiveAndGo(this);
            pZip = power == Controls.PassPower.Zip;
            // a pocket pass (set your feet first) is accurate; throwing on the run is looser
            float runSpd = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            float errDeg = Mathf.Lerp(0.5f, 3.5f, Mathf.Clamp01(runSpd / 6.5f));
            if (!isControlled) errDeg *= Mathf.Lerp(1.6f, 0.8f, match.botSkill);
            if (isGoalie && !isControlled) errDeg += Random.Range(0f, 2.5f) * (1.3f - match.botSkill); // a keeper's clear is not always on the money
            pMissDeg = Random.Range(-errDeg, errDeg);
            Vector3 way = mate.Pos - Pos;
            AimPass(mate, PassDelay(way));
            Throw(pDir, pSpeed, pDist, pHeight);
            if (isControlled) match.FollowBall(this, mate);
        }

        public void StartDash(Vector3 dir)
        {
            dir.y = 0f;
            dashDir = dir.sqrMagnitude > 0.01f ? dir.normalized : facing;
            heading = dashDir;
            dashUntil = Time.time + 0.28f;
            dashReadyAt = Time.time + 1.5f;
            dashIsDodge = false;
            dashHit = false;
            if (Time.time < coastUntil) coastUntil = Mathf.Max(coastUntil, dashUntil); // a check out of a sprint hits at sprint speed
            if (HasBall) BeatNearbyDefenders(dashDir);
        }

        /// <summary>
        /// The carrier's edge: a dash or dodge that goes AROUND a defender (not straight into him, which is body-blocked) leaves
        /// that defender a step behind, so a good move actually gets you past a defender who is squared up.
        /// </summary>
        void BeatNearbyDefenders(Vector3 dir)
        {
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Stunned) continue;
                Vector3 to = o.Pos - Pos;
                to.y = 0f;
                float d = to.magnitude;
                if (d > 3.2f || d < 0.01f) continue;
                Vector3 tn = to / d;
                float into = Vector3.Dot(dir, tn);               // 1 = straight at him
                float across = Mathf.Abs(dir.x * tn.z - dir.z * tn.x); // 1 = straight across him
                if (into > 0.8f) continue;                       // straight into a set defender is still a body block
                if (across < 0.35f && into < 0f) continue;       // running directly away from him beats nobody
                o.beatenUntil = Mathf.Max(o.beatenUntil, Time.time + (Time.time < fakeChainUntil ? 0.9f : 0.6f)); // off a fake he is slower to recover
                o.velocity *= 0.6f;
            }
        }

        // ---------------------------------------------------------------- yard sale

        /// <param name="far">How far from him it lands, metres.</param>
        void DropStick(Vector3 dir, float far)
        {
            hasStick = false;
            shotPhase = ShotPhase.None;
            charging = false;
            pendingThrow = false;
            callUntil = 0f;

            var go = new GameObject("DroppedStick");
            Vector3 p = Pos + dir * far + Vector3.Cross(Vector3.up, dir) * (far * Random.Range(-0.45f, 0.45f));
            p.x = Mathf.Clamp(p.x, -LacrosseMatch.HalfWid + 1f, LacrosseMatch.HalfWid - 1f);
            p.z = Mathf.Clamp(p.z, -LacrosseMatch.HalfLen + 1f, LacrosseMatch.HalfLen - 1f);
            // never inside a crease: field players can't go in there to get it
            for (int t = 0; t < 2; t++)
            {
                Vector3 gc = match.GoalPos(t), off = p - gc;
                off.y = 0f;
                float min = LacrosseMatch.CreaseR + 0.9f;
                if (off.magnitude < min) p = gc + (off.sqrMagnitude > 0.01f ? off.normalized : (t == 0 ? Vector3.forward : Vector3.back)) * min;
            }
            p.y = 0f;
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            // a copy of the stick he was holding, turned so the shaft lies along the grass with its middle on the spot
            var copy = Instantiate(stickRig.gameObject, go.transform);
            copy.name = "Stick";
            copy.transform.localScale = Vector3.one;
            Quaternion flat = Quaternion.AngleAxis(35f, Vector3.right);
            copy.transform.localRotation = flat;
            copy.transform.localPosition = new Vector3(0f, 0.09f, 0f) - flat * new Vector3(0.5f, 1.0f, 0.4f);

            droppedStick = go;
            float lands = Time.time + FlyingStick.Launch(go, copy.transform, stickRig, RigCentre);
            // he can't snatch it straight back up (knocked flat, the wait starts once he is on his feet)
            stickLandsAt = Mathf.Max(lands, knockdownUntil > Time.time ? knockdownUntil + LostGripGettingUp : Time.time + LostStick);
            stickRig.gameObject.SetActive(false);
        }

        public Vector3? DroppedStickPos { get { return LacrosseMatch.Puppet ? (hasStick ? (Vector3?)null : MirrorStick) : droppedStick != null ? droppedStick.transform.position : (Vector3?)null; } }

        /// <summary>His stick while it is flying or lying on the grass (null = in his hands).</summary>
        internal Transform LooseStick { get { return droppedStick != null ? droppedStick.transform.Find("Stick") : null; } }

        void RestoreStick()
        {
            hasStick = true;
            if (stickRig != null) stickRig.gameObject.SetActive(true);
            if (droppedStick != null)
            {
                Destroy(droppedStick);
                droppedStick = null;
            }
        }

        // What a player pays for losing the ball or his stick: he can't pick it up again for this long.
        const float LostBall = 2.5f;           // s after the hit before he can take the ball again
        const float LostStick = 2f;            // the same for his stick (never before it has landed)
        const float LostGripGettingUp = 1f;    // s after he is back on his feet, for either, if it put him down

        void TryRetrieveStick()
        {
            if (hasStick || droppedStick == null || Time.time < knockdownUntil || Time.time < stickLandsAt) return;
            Vector3 d = droppedStick.transform.position - Pos;
            d.y = 0f;
            if (d.magnitude < 1.1f) RestoreStick();
        }

        /// <summary>
        /// Somebody else can take this ball right now and is closer to it (the man a pass is meant for counts as closer).
        /// Without this the players that update first won every tie, so one team had the better hands all game.
        /// </summary>
        bool BetterPlaced(Ball b, float mine)
        {
            foreach (var o in match.athletes)
            {
                if (o == this || o.isGoalie || o.Out || !o.hasStick || o.Stunned || Time.time < o.cantPickupUntil) continue;
                if (o.PassGoingBy(b)) continue; // being near the other team's pass is not having it (PickOff)
                bool his = b.intended == o && b.lastKind == Ball.ThrowKind.Pass;
                Vector3 d = b.transform.position - o.Pos;
                if (d.y > (his ? 2.7f : 2.2f)) continue;
                d.y = 0f;
                float m = d.magnitude;
                if (m < (his ? 1.8f : 1.4f) && m - (his ? 0.8f : 0f) < mine) return true;
            }
            return false;
        }

        /// <summary>Field players only: the keeper's stick has to touch the ball (AthleteGoalieContact.cs).</summary>
        void TryPickup()
        {
            Ball b = match.ball;
            if (!hasStick || b.holder != null || Stunned || Time.time < cantPickupUntil) return;
            if (match.Recouping) return; // dead ball: nobody touches it until the recoup is over
            if (match.AwardActive && match.ballAward != this) return; // after going out of bounds only the awarded player may take it

            bool got;
            {
                // nobody but the keeper catches a live shot out of the air: field players only stop one with their body
                if (b.lastKind == Ball.ThrowKind.Shot && b.Velocity.magnitude > 10f) return;
                if (PassGoingBy(b)) { contestUntil = -1f; return; } // the other team's pass takes a stick in the lane (PickOff)
                bool mine = b.intended == this && b.lastKind == Ball.ThrowKind.Pass;
                // a low ball takes a scoop (AthleteScoop.cs), falling or rolling; one up by his hands he catches
                if (Scoops != null && b.lastKind == Ball.ThrowKind.Loose && !b.grounded && Time.time - b.releasedAt < KnockedLoose) { contestUntil = -1f; return; } // nobody plucks it out of the air the moment it is knocked loose
                bool stuck = b.transform.position.y > LowBall && b.Velocity.magnitude < 0.5f; // lying on somebody: it can't be scooped there
                if (Scoops != null && !stuck && (b.grounded || b.lastKind != Ball.ThrowKind.Pass) && b.transform.position.y < CatchAgainAt) { contestUntil = -1f; return; }
                bool inAir = !stuck && (!b.grounded || b.transform.position.y >= CatchAgainAt);
                Vector3 d = b.transform.position - Pos;
                if (inAir) { contestUntil = -1f; if (StickMeets(b)) { StartGive(b); WinBall(b); } return; } // out of the air it takes the stick (AthleteCatch.cs)
                if (d.y > (mine ? 2.7f : 2.2f)) return;
                d.y = 0f;
                got = d.magnitude < (mine ? 1.8f : 1.4f); // a bit of forgiveness for the man the pass was thrown to
                if (got && BetterPlaced(b, d.magnitude - (mine ? 0.8f : 0f))) got = false;

                // ground-ball scrum: with an opponent also on it, each player needs a moment to scoop, and the quicker one wins
                if (got && b.transform.position.y < 0.9f)
                {
                    bool contested = false;
                    foreach (var o in match.athletes)
                    {
                        if (o.team == team || o.isGoalie || !o.hasStick || Time.time < o.cantPickupUntil) continue; // a man who just lost it does not slow you down
                        Vector3 od = b.transform.position - o.Pos;
                        od.y = 0f;
                        if (od.magnitude < 1.6f) { contested = true; break; }
                    }
                    if (contested)
                    {
                        if (contestUntil < 0f) contestUntil = Time.time + Random.Range(0.12f, 0.45f);
                        if (Time.time < contestUntil) return;
                    }
                    else contestUntil = -1f;
                }
            }

            if (!got) contestUntil = -1f;
            if (got)
            {
                contestUntil = -1f;
                if (!isGoalie && b.transform.position.y < 0.6f && b.Velocity.magnitude < 7f) scoopUntil = Time.time + 0.3f; // scooping a ground ball slows you
                WinBall(b);
            }
        }

        /// <summary>The ball is his: out of the air, off the grass or saved.</summary>
        void WinBall(Ball b)
        {
            if (isGoalie && b.lastKind == Ball.ThrowKind.Shot) { SimStats.Save(team); statSaves++; }
            SimStats.ShotEnded();
            if (!isGoalie && b.lastKind != Ball.ThrowKind.Pass && b.transform.position.y < 0.9f) statGroundBalls++;
            bool offGrass = b.transform.position.y < 0.6f; // else out of the air
            Sfx.Play(offGrass ? Sfx.Scoop : Sfx.Catch, isControlled ? 1f : 0.6f);
            receivedFrom = b.lastKind == Ball.ThrowKind.Pass ? b.lastThrower : null;
            b.Pickup(this);
            match.ClearAward();
            pickupTime = Time.time;
            shootDist = PickRange();
            nextLookAt = 0f;
            quickTried = false;
            passHold = Random.Range(0.7f, 1.7f);
            charging = false;
            charge = 0f;
        }

        void CheckStrip()
        {
            if (!Dashing || HasBall || dashIsDodge || dashHit) return;
            Athlete hit = null;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out || Time.time < o.knockdownUntil) continue;
                Vector3 d = o.Pos - Pos;
                d.y = 0f;
                if (o.HasBall) { if (d.magnitude < 1.6f) { hit = o; break; } }                     // the carrier first
                else if (d.magnitude < 1.25f && Vector3.Dot(d.normalized, dashDir) > 0.4f) hit = o; // or whoever he runs into
            }
            if (hit == null) return;
            dashHit = true; // one dash = one body-check attempt
            hit.GetChecked(this, 0.18f, false);
        }

        public void GetChecked(Athlete by, float baseChance = 0.18f, bool stickCheck = false)
        {
            if (Time.time < protectedUntil || match.Recouping) return;
            bool dodging = stickCheck && Dodging;
            Vector3 toChecker = by.Pos - Pos;
            toChecker.y = 0f;

            // a body check into the back is a foul: the checker is penalised, the carrier keeps the ball
            if (!stickCheck && toChecker.sqrMagnitude > 0.01f && Vector3.Dot(toChecker.normalized, heading) < -0.75f)
            {
                by.stunUntil = Time.time + 1.5f;
                by.velocity = Vector3.zero;
                by.dashUntil = 0f;
                Shove(-toChecker.normalized, 4f, 26f);
                if (!match.CallPenalty(by, this, "ILLEGAL BODY CHECK", 20f))
                {
                    match.Flash("FOUL - HIT FROM BEHIND", 1.5f);
                    Sfx.Play(Sfx.Foul);
                }
                return;
            }

            Vector3 away = Pos - by.Pos;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : by.facing;

            // How hard was the hit? Closing speed of the checker, plus me running into him (head-on is the worst).
            float impact = stickCheck ? 0f : ImpactOf(by, away);
            // Off the ball he is fair game only while it is loose and close. Otherwise he is just shoved.
            bool carrier = HasBall;
            if (!carrier && (stickCheck || match.ball.holder != null || (match.ball.transform.position - Pos).magnitude > LooseBallRange))
            {
                if (!stickCheck) BounceOff(by, away, impact, 0.75f);
                return;
            }

            // Shielding: a check that comes from the side opposite the stick hits the carrier's body, not the stick. He keeps the
            // ball unless it is hard enough to put him down, which is less likely from there.
            bool doubled = carrier && DoubleTeamed; // two men on him: he cannot hide the stick from both
            // in a dodge what counts is where the stick really is, not which hand it is in
            bool loading = carrier && shotPhase != ShotPhase.None; // winding up for a shot
            bool shielded = carrier && !doubled && toChecker.sqrMagnitude > 0.01f
                            && (dodging ? !StickShowingTo(by.Pos)
                                        : Vector3.Dot(toChecker.normalized, ExposedSide) < (loading ? LoadingCover : stickCheck && Protecting ? ProtectCover : -0.3f));
            bool knockdown = !stickCheck && (Airborne || Random.value < KnockdownChance(loading ? impact + LoadingImpact : impact) * (shielded ? ShieldedKnock : 1f) * (loading ? LoadingKnock : 1f));
            if (shielded && !knockdown)
            {
                if (stickCheck)
                {
                    CheckFx.Tap(this);
                    Reel(away, 8f);
                    by.stunUntil = Time.time + 0.35f; // the checker bounces off
                    by.velocity = Vector3.zero;
                    by.dashUntil = 0f;
                }
                else BounceOff(by, away, impact, 0.9f);
                return;
            }

            // Players have good stick skills: most checks don't pop the ball out, and stick-side hits are the dangerous ones.
            if (carrier && !knockdown && Random.value > StripChance(by, baseChance) + (Airborne ? 0.25f : 0f) + (doubled ? DoubleStripBonus : 0f) + (loading ? LoadingStrip : 0f)) // nothing to brace with in the air
            {
                if (!stickCheck) { BounceOff(by, away, impact); return; } // knocked about, but he keeps the ball
                CheckFx.Tap(this);
                by.velocity = by.velocity * 0.2f;
                KnockBack(away, 2.5f, 0.12f);
                Reel(away, 13f); // he feels it, but it is only a stick
                return;
            }

            bool drops = carrier; // he had the ball knocked out, so the others get first go at it
            cantPickupUntil = Time.time + (drops ? LostBall : 0.6f);
            charge = 0f;
            charging = false;
            Sfx.Play(stickCheck ? Sfx.Crack : Sfx.Hit);
            if (!stickCheck) Sfx.Play(Sfx.Grunt, isControlled || by.isControlled ? 1f : 0.7f);
            if (carrier) CheckFx.Strip(this, by);
            if (carrier) match.ball.Release(away * 5f + Vector3.up * 3.5f);

            // yard sale off a stick check: more likely from a defender who is set in the stance
            if (stickCheck && !isGoalie && hasStick && Random.value < (by.stance ? 0.35f : 0.22f))
            {
                stunUntil = Time.time + 0.5f;
                velocity = away * 4f;
                Reel(away, 10f);
                DropStick(away, Random.Range(2.4f, 3.4f));
                cantPickupUntil = Time.time + LostBall; // the ball too, if it was loose at his feet
                match.Flash("YARD SALE!", 1.8f);
                return;
            }

            if (!knockdown)
            {
                stunUntil = Time.time + (stickCheck ? 0.4f : 0.8f);   // stumble: ball out, no fall
                velocity = away * 8f;
                Reel(away, stickCheck ? 14f : HardFold);
                creaseOpenUntil = Time.time + CreaseOpenSecs;
                if (!stickCheck) { by.Reel(-away, 10f); CheckFx.Body(this, 0.5f); SimStats.Hit(team); }
                return;
            }

            // BIG HIT: flattened, then dazed for a moment after getting up
            stunUntil = Time.time + 1.5f;
            knockdownUntil = stunUntil;
            dazeUntil = stunUntil + 1.2f;
            bool yardSale = !isGoalie && hasStick && Random.value < 0.22f; // rarely, the stick goes flying
            if (drops || yardSale) cantPickupUntil = knockdownUntil + LostGripGettingUp;
            Flatten(away, impact, hasStick && !yardSale);
            match.Shake(0.4f);

            if (yardSale)
            {
                DropStick(away, Random.Range(4.2f, 6f));
                match.Flash("YARD SALE!", 1.8f);
            }
            else
            {
                match.Flash("BIG HIT!", 1.2f);
            }
        }
    }
}
