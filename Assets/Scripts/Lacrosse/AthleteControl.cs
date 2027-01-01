using UnityEngine;

namespace Crosse
{
    /// <summary>What the person at the controls does with their player: moving, shuffling, winding up and placing shots.</summary>
    public partial class Athlete
    {
        // ---------------------------------------------------------------- human control

        // ---- NHL-style shooting state ----
        public enum ShotPhase { None, Winding, Aiming }
        public ShotPhase shotPhase = ShotPhase.None;
        public bool ShotQuick { get { return shotQuick; } }
        /// <summary>Where in the goal the shot is headed: u = -1..1 across the mouth (screen right = +), v = 0..1 up from the ground.</summary>
        public Vector2 shotTarget = new Vector2(0f, 0.5f);
        float aimEndAt;
        bool shotQuick;
        bool shotBounce; // L1 / V pressed at any point of this shot
        bool windByStick;
        float lastNeutralAt;
        float lastPullAt;
        float prevRsY;
        Vector3 shotRun;              // the way he keeps running while the left stick places the shot (zero = he stops and plants)
        Vector2 shotRunStick;         // where the left stick was when the ball left
        Vector2 shotRunFrom;          // where it was when he set off the way he is running
        float shotRunUntil;
        const float RunOnSecs = 0.25f; // after the ball is gone, before a stick still held on the target steers him again

        const float FullChargeSecs = 0.36f; // right stick all the way back: this long to full power
        const float QuickBelow = 0.3f;      // let go with less than this wound up and it is a quick stick
        const float AimQuick = 0.1f, AimLight = 0.1f, AimFull = 0.18f; // s from letting go to the ball leaving: quick stick, lightest, full wind-up
        const float WindSlow = 0.1f;        // share of his speed a full wind-up costs
        const float QuickAsk = 0.6f;        // a quick stick asked for this long before the pass gets there goes the moment it does
        float quickAskAt = -9f;
        const float TapSecs = 0.16f;  // let go within this and it was a tap
        float dashWantedUntil, tapFrom = -1f;
        internal bool lobStickRested; // he has let the left stick go since the lob was thrown to him: it is his again
        bool sprintHeld;
        internal bool sprintOn;        // L3 sprint: stays on until the stick is let go or L3 is clicked again
        float sprintStickAt;           // last time the move stick was pushed
        const float SprintLetGo = 0.15f; // a stick swung through the middle does not end the sprint

        Vector3 HumanControl(float dt)
        {
            Vector2 m = Controls.Move();
            Vector3 dir = ToWorld(m); // stick is relative to the camera view

            // passes go where the left stick points (like the NHL games); with no stick input, the way you're running.
            // Keyboard + mouse: the cursor aims passes.
            Vector3 aim;
            if (Controls.TryGetAim(match.cam.Cam, Pos, out aim)) facing = aim;
            else if (dir.sqrMagnitude > 0.09f) facing = dir.normalized;
            else facing = heading;

            bool handClick = Controls.HandSwitchPressed();
            bool winding = HasBall && shotPhase == ShotPhase.Winding; // no changing hands mid wind-up: R3 cancels the shot instead
            if (handClick && !winding && !(HasBall && Controls.ModifierHeld())) SwitchHand(); // with L1 held, R3 is the trick shot

            // shuffle (hold L2 / Ctrl): two hands on the stick, side-step and back-pedal while keeping your eyes on the man you're guarding.
            // On offense you can shuffle too, with or without the ball: you face the nearest defender and your stick stays up.
            Vector3 passDir = facing; // where passes go (the left stick / aim), even while the body is turned to a defender
            stance = Controls.DefenseHeld() && hasStick && !Airborne && (!HasBall || shotPhase == ShotPhase.None);
            if (stance && !stancePrev) sprintOn = false; // squeezing L2 settles him: click L3 again to run
            if (stance)
            {
                Athlete bh = match.ball.holder;
                bool theirPass = PassGoingBy(match.ball); // still defending while they move it: square up to the ball
                bool defending = theirPass || bh != null && bh.team != team;
                if (defending)
                {
                    // defense: ASSISTED, not locked. The body turns toward the carrier at a limited rate, so a defender who is
                    // positioned well stays square, but a quick cut leaves him a step behind (and his side-step speed suffers).
                    Athlete tgt = StanceTarget();
                    Vector3 cur = stancePrev ? stanceFace : (heading.sqrMagnitude > 0.01f ? heading : facing);
                    stanceFace = cur;
                    if (tgt != null)
                    {
                        Vector3 f = (theirPass ? match.ball.transform.position : tgt.Pos) - Pos;
                        f.y = 0f;
                        if (f.sqrMagnitude > 0.01f)
                        {
                            float rate = f.magnitude < 4.5f ? 300f : 170f; // degrees per second: quicker when he is close
                            stanceFace = Vector3.RotateTowards(cur, f.normalized, rate * Mathf.Deg2Rad * dt, 0f);
                        }
                    }
                    facing = stanceFace;
                }
                else
                {
                    // offense (with or without the ball): free. In the behind-player view you face where the camera looks, and the
                    // right stick turns the camera (so it turns you). In the broadcast view you keep facing the cage. Either way you
                    // can side-step and back-pedal any direction without being turned to a defender.
                    if (BehindView)
                    {
                        Vector3 cf = ToWorld(Vector2.up);
                        cf.y = 0f;
                        if (cf.sqrMagnitude > 0.01f) stanceFace = cf.normalized;
                    }
                    else
                    {
                        // keep squared to the cage as you move around it
                        Vector3 g = match.GoalPos(1 - team) - Pos;
                        g.y = 0f;
                        if (!stancePrev) stanceFace = heading.sqrMagnitude > 0.01f ? heading : facing;
                        if (g.magnitude > 3f) stanceFace = Vector3.RotateTowards(stanceFace, g.normalized, 540f * Mathf.Deg2Rad * dt, 0f);
                    }
                    facing = stanceFace;
                }
            }
            stancePrev = stance;
            if (!Protecting) protectSince = -1f;
            else if (protectSince < 0f) protectSince = Time.time;

            bool teamHasBall = match.ball.holder != null && match.ball.holder.team == team && !HasBall;
            screening = Controls.UpHeld() && teamHasBall && hasStick;           // L1 / V while your team has the ball = set a screen
            sticksUp = Controls.UpHeld() && !HasBall && hasStick && !teamHasBall && (!stance || Defending); // ... and on defense it's sticks up
            if (Controls.CheckPressed() && !HasBall && hasStick) TryStickCheck(facing);
            bool modifier = DefenseModifier;
            Vector2 flick = Controls.CheckFlick(modifier);
            if (flick != Vector2.zero) FlickCheck(flick);

            // ---------------- shooting: right stick (pull back = wind up, push forward = shoot) or hold left click ----------------
            Vector2 rs = Controls.SkillStick();
            bool padPull = rs.y < -0.45f;
            bool padPush = rs.y > 0.5f;
            bool btnHeld = Controls.ShootHeld();
            if (!btnHeld) holdUsed = false;
            if (rs.magnitude < 0.3f) lastNeutralAt = Time.time;
            if (padPull) lastPullAt = Time.time;
            bool stickBusy = HasBall && StickMoves(rs);
            if (modifier && rs.magnitude >= 0.35f) { stickLock = true; gestureReady = false; } // win the ball mid-flick: no shot or dodge until it is let go

            if (!HasBall)
            {
                CancelShot(false);
                Athlete carrier = match.ball.holder;
                // flick (or tap) while the pass is still coming: he one-times it
                if (PassComingToMe() && !modifier && (btnHeld || rs.y > 0.75f && prevRsY <= 0.75f && Time.time - lastNeutralAt < 0.3f && Mathf.Abs(rs.x) < 0.7f)) quickAskAt = Time.time;
                if (carrier != null && carrier.team == team)
                {
                    // ask for it the way you would throw it: L1 with the pass button, or a light squeeze of R2, asks for the arc
                    if (Controls.CallPressed())
                    {
                        if (hasStick)
                        {
                            callUntil = Time.time + 3f;
                            callAt = Time.time;
                            callLob = Controls.ModifierHeld();
                            match.Tell(this, callLob ? "CALLING FOR THE ARC" : "CALLING FOR IT", 0.8f);
                        }
                        else match.Tell(this, "PICK UP YOUR STICK FIRST", 1.0f);
                    }
                    Controls.PassPower asked;
                    if (Controls.PassRequested(out asked) && asked == Controls.PassPower.Lob && hasStick && (!callLob || Time.time > callUntil))
                    {
                        callUntil = Time.time + 3f; // a light squeeze is too soft to count as a press above
                        callLob = true;
                        match.Tell(this, "CALLING FOR THE ARC", 0.8f);
                    }
                }
            }
            else
            {
                bool cancel = Controls.CancelPressed() || (winding && handClick); // Circle / G, or R3 in the wind-up = fake
                if (shotPhase != ShotPhase.None && cancel && !Airborne) CancelShot(true);

                if (shotPhase == ShotPhase.None)
                {
                    bool startBtn = btnHeld && !holdUsed && Controls.HoldTime() < 0.5f;
                    bool stickFree = !stickBusy && !stickLock;
                    bool oneTime = receivedFrom != null && !btnHeld && pickupTime - quickAskAt < QuickAsk && Time.time - pickupTime < 0.1f;
                    if (stance)
                    {
                        // protecting the stick: no shooting until you let go
                        if (!stickBusy && padPull && prevRsY >= -0.45f || startBtn) match.Tell(this, "LET GO OF PROTECT TO SHOOT", 0.7f);
                        if (startBtn) holdUsed = true;
                        if (padPull) stickLock = true;
                    }
                    else if (padPull && stickFree || startBtn)
                    {
                        bool dodged = ShootOutOfDodge();
                        shotPhase = ShotPhase.Winding;
                        windByStick = !startBtn;
                        release = ShotRelease.Overhand;
                        shotBounce = false;
                        if (startBtn) holdUsed = true;
                        charging = true;
                        charge = 0f;
                        shotTarget = new Vector2(0f, 0.5f);
                        KeepRunning(m, dir, dodged); // the line he keeps while the left stick aims
                    }
                    else if (oneTime || stickFree && rs.y > 0.75f && prevRsY <= 0.75f && Time.time - lastNeutralAt < 0.3f && Mathf.Abs(rs.x) < 0.7f)
                    {
                        quickAskAt = -9f;
                        shotBounce = false;
                        release = ShotRelease.Overhand;
                        KeepRunning(m, dir, ShootOutOfDodge());
                        BeginAim(0.15f, true, m); // a quick flick forward with no wind-up = quick stick
                    }
                }
                else if (shotPhase == ShotPhase.Winding)
                {
                    // power builds while you hold it back; a deeper pull builds it faster
                    float pull = windByStick ? Mathf.Clamp01(-rs.y / 0.9f) : 1f;
                    charge = Mathf.Min(1f, charge + dt / FullChargeSecs * Mathf.Max(0.35f, pull));
                    UpdateShotTarget(m, dt); // the target follows the left stick while you wind up, so you can line it up early

                    ReadRelease(rs, padPull);
                    if (release != ShotRelease.Jump && (Controls.JumpPressed() || Controls.DashPressed())) JumpShot(); // R1 / Cross / Space in the wind-up

                    bool letGo = windByStick ? padPush : !btnHeld;
                    if (release == ShotRelease.Jump)
                    {
                        // it has to go before he lands
                        if (letGo || Time.time - jumpFrom >= JumpShootBy)
                        {
                            BeginAim(charge, charge < QuickBelow, m);
                            aimEndAt = Mathf.Clamp(aimEndAt, jumpFrom + JumpSoonest, jumpFrom + JumpRelease);
                        }
                    }
                    else if (letGo) BeginAim(charge, charge < QuickBelow, m);
                    else if (windByStick && Time.time - lastPullAt > 0.4f && rs.magnitude < 0.25f) CancelShot(false); // let it drop back to centre = abort
                }
                else // Aiming: a short window where the left stick places the shot anywhere in the goal
                {
                    UpdateShotTarget(m, dt);
                    if (Time.time >= aimEndAt) FireShot();
                }

                if (shotPhase != ShotPhase.None)
                {
                    if (release != ShotRelease.BetweenLegs && !dodgeModifier) shotBounce |= Controls.ModifierHeld();
                    Vector3 toGoal = match.GoalPos(1 - team) - Pos;
                    toGoal.y = 0f;
                    if (toGoal.sqrMagnitude > 0.01f) facing = toGoal.normalized;
                }

                Controls.PassPower power;
                if (Controls.PassRequested(out power) && !Airborne)
                {
                    CancelShot(false);
                    PassBest(stance ? passDir : facing, power);
                }
            }
            prevRsY = rs.y;

            // Shooting never stops his feet. From the moment he winds up, the left stick only places the shot: he runs on the way
            // he was going. Letting the stick go stops him, for a planted shot, and from a standstill he stays planted.
            if (shotPhase != ShotPhase.None && !mouseShot) // with the mouse aiming, the keys stay his feet
            {
                if (m.magnitude < 0.15f && shotPhase == ShotPhase.Aiming) shotRun = Vector3.zero;
                TurnBack(m, dir);
                dir = m.magnitude < 0.15f ? Vector3.zero : shotRun; // in the wind-up, pushing again picks the run back up
                shotRunStick = m;
                shotRunUntil = Time.time + RunOnSecs;
            }
            else if (shotPhase != ShotPhase.None || (m - shotRunStick).magnitude > 0.35f) shotRunUntil = 0f;
            else if (Time.time < shotRunUntil) dir = shotRun;

            // Cross is the move button (a dodge to the side or back with the ball, a body check without) and L3 sprints.
            // On the keyboard Space does both: tap for the move, hold to sprint.
            if (Controls.SprintClicked()) { sprintOn = !sprintOn; sprintStickAt = Time.time; }
            if (Time.time - sprintStickAt > SprintLetGo || shotPhase != ShotPhase.None || (stance && !Defending) || Gassed || winded) sprintOn = false; // on defense L3 in the stance is the side run
            if (m.magnitude > 0.35f) sprintStickAt = Time.time;

            if (shotPhase != ShotPhase.None) { dashWantedUntil = 0f; tapFrom = -1f; }
            else
            {
                if (Controls.DashPressed()) tapFrom = Time.time;
                if (Controls.DashHeld())
                {
                    if (tapFrom >= 0f && Time.time - tapFrom > TapSecs) { tapFrom = -1f; sprintHeld = true; }
                }
                else
                {
                    // let go quickly: a move, even if pressed a moment early. Straight out of a dodge it is the jump shot
                    if (tapFrom >= 0f && HasBall && DodgeShotOpen) { KeepRunning(m, dir, true); DodgeJumpShot(); }
                    else if (tapFrom >= 0f) dashWantedUntil = Time.time + MoveBuffer;
                    tapFrom = -1f;
                    sprintHeld = false;
                }
                if (sprintHeld || sprintOn) wantSprint = true;
            }

            // a lob hangs long enough that control has already moved to the man it is for: he runs under it by himself.
            // Let the stick go and push it again to take over.
            Ball air = match.ball;
            if (air.holder == null && air.lob && air.intended == this)
            {
                if (m.magnitude < 0.2f) lobStickRested = true;
                if (!lobStickRested || m.magnitude < 0.5f)
                {
                    Vector3 to = ReceivePoint(air) - Pos;
                    to.y = 0f;
                    dir = to.magnitude > 0.45f ? to.normalized : Vector3.zero;
                }
            }
            if (shotPhase == ShotPhase.None && !Airborne && Time.time < dashWantedUntil && Time.time >= dashReadyAt)
            {
                dashWantedUntil = 0f;
                Vector3 go = dir.sqrMagnitude > 0.05f ? dir.normalized : facing;
                if (!HasBall) StartDash(go);
                else if (Vector3.Angle(heading, go) > 35f) StartCarrierMove(go); // straight ahead is what sprinting is for
            }

            return dir;
        }

        // shot targets are stored in world left/right; flip the stick when the camera is turned to look back the other way
        float AimSide()
        {
            return ToWorld(Vector2.right).x < 0f ? -1f : 1f;
        }

        bool mouseShot; // this shot is placed with the pointer, not the left stick

        /// <summary>Where this person is pointing the shot: the mouse over the cage, or else the left stick.</summary>
        Vector2 WantedAim(Vector2 m)
        {
            Vector2 p;
            mouseShot = Controls.TryGetShotAim(match.cam != null ? match.cam.Cam : null, match.GoalPos(1 - team), out p);
            return mouseShot ? new Vector2(p.x * AimSide(), p.y) : AimFor(m);
        }

        void UpdateShotTarget(Vector2 m, float dt)
        {
            Vector2 want = WantedAim(m);
            shotTarget = mouseShot ? want : Vector2.MoveTowards(shotTarget, want, 9f * dt);
        }

        const float RunShotSecs = 0.6f, RunShotMost = 8.5f; // a shot off a dodge or a sprint keeps that speed this long, up to this (m/s)
        float shotPace, shotPaceUntil;

        /// <summary>A shot has started: his feet carry on. Straight out of a dodge he goes on the way the dodge took him.</summary>
        void KeepRunning(Vector2 m, Vector3 dir, bool dodged)
        {
            Vector3 going = new Vector3(velocity.x, 0f, velocity.z);
            shotRun = m.magnitude < 0.15f ? Vector3.zero : dodged && going.magnitude > 3f ? going.normalized : dir;
            shotRunFrom = m;
            shotPace = Mathf.Min(going.magnitude, RunShotMost);
            shotPaceUntil = Time.time + RunShotSecs;
        }

        // Winding up while he backs away from the cage, flipping the stick turns him round: he is not stuck going backwards.
        // Compared on the stick, not in the world, so a camera that swings during the wind-up does not turn him by itself.
        void TurnBack(Vector2 m, Vector3 dir)
        {
            if (shotPhase != ShotPhase.Winding || shotRun == Vector3.zero || m.magnitude < 0.5f || shotRunFrom.magnitude < 0.15f) return;
            if (Vector2.Dot(m.normalized, shotRunFrom.normalized) > -0.5f) return;
            Vector3 toGoal = match.GoalPos(1 - team) - Pos;
            toGoal.y = 0f;
            if (Vector3.Dot(shotRun.normalized, toGoal.normalized) > -0.3f) return; // going at the cage, the stick back only aims low
            shotRun = dir;
            shotRunFrom = m;
            shotPaceUntil = 0f;
        }

        void BeginAim(float c, bool quick, Vector2 m)
        {
            shotPhase = ShotPhase.Aiming;
            shotQuick = quick;
            charge = c;
            aimEndAt = Time.time + (quick ? AimQuick : Mathf.Lerp(AimLight, AimFull, c));
            shotTarget = WantedAim(m);
        }

        // the aim goes past the frame: x = 1 is a post and y = 1 the crossbar, so a stick all the way over misses the cage
        const float AimWide = 1.35f, AimHigh = 1.2f;
        Vector2 AimFor(Vector2 m)
        {
            return new Vector2(Mathf.Clamp(m.x * AimSide() * AimWide, -AimWide, AimWide), Mathf.Clamp(0.5f + 0.75f * m.y, 0f, AimHigh));
        }

        const float ShakeFrom = 0.45f, ShakeMost = 0.22f; // wind-up where the aim starts to shake, and how far at full power (metres)

        /// <summary>The harder the shot, the more the aim shakes. The ball goes where the ring is when it leaves.</summary>
        public Vector2 AimShake
        {
            get
            {
                if (LacrosseMatch.Puppet) return mirrorShake;
                if (shotPhase == ShotPhase.None || shotPhase == ShotPhase.Aiming && shotQuick) return Vector2.zero;
                float a = ShakeMost * Mathf.InverseLerp(ShakeFrom, 1f, charge), t = Time.time;
                return new Vector2(Mathf.Sin(t * 31f) + 0.5f * Mathf.Sin(t * 47f + 2f), Mathf.Sin(t * 37f + 1f) + 0.5f * Mathf.Sin(t * 53f)) * (a / 1.5f);
            }
        }

        /// <summary>Stop a shot. A cancel with the fake button is a deke: defenders close by may bite.</summary>
        public void CancelShot(bool fake)
        {
            bool wasShooting = shotPhase != ShotPhase.None;
            shotPhase = ShotPhase.None;
            charging = false;
            charge = 0f;
            release = ShotRelease.Overhand;
            readDelay = 0f;
            if (fake && wasShooting)
            {
                shotRunUntil = 0f;
                FakeBait();
                stickLock = true;
                if (Time.time < nextFakeChainAt) return; // no fake-dodge-fake-dodge without a breather
                nextFakeChainAt = Time.time + 2.5f;
                // straight into a dodge: it is ready at once, and the stick does not have to come back to the middle first
                fakeChainUntil = Time.time + FakeChain;
                dashReadyAt = Mathf.Min(dashReadyAt, Time.time);
                gestureReady = false;
                gestureFrom = Controls.SkillStick();
            }
        }

        void FakeBait()
        {
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.isControlled || !o.hasStick || o.Out) continue;
                Vector3 to = Pos - o.Pos;
                to.y = 0f;
                if (to.magnitude > 3.8f) continue;
                // a good defender doesn't bite as often
                if (Random.value < 0.65f - 0.35f * match.botSkill) o.TryStickCheck(to, true);
            }
            match.Tell(this, "FAKE!", 0.6f);
        }

        /// <summary>How far off (metres, radius at the goal) a shot from here would land. Used to size the target ring.</summary>
        public float ShotErrorMeters(bool quick)
        {
            if (LacrosseMatch.Puppet) return mirrorError;
            float dist = (match.GoalPos(1 - team) - Pos).magnitude;
            // time and room buys precision: the longer the wind-up, the smaller the target. A quick stick is tight in close
            // and loosens with range; a loaded shot holds its line from far out
            float err = quick ? 0.14f : Mathf.Lerp(0.22f, 0.06f, charge);
            if (Time.time < pressuredUntil) err += 0.15f;                   // a defender is in your face
            err += 0.01f * new Vector3(velocity.x, 0f, velocity.z).magnitude; // shooting on the run
            err += dist * (quick ? 0.022f : Mathf.Lerp(0.018f, 0.006f, charge)); // farther = harder, less so with more on it
            if (Mathf.Abs(shotTarget.x) > 0.85f || shotTarget.y > 0.85f || shotTarget.y < 0.1f) err += 0.10f; // picking a corner is risky
            err += ReleaseError(dist);
            return Mathf.Max(0.05f, err) * shotErrMul;
        }

        void FireShot()
        {
            float c = charge;
            bool quick = shotQuick;
            float err = ShotErrorMeters(quick);
            Vector2 tgt = shotTarget;
            Vector2 shake = AimShake;
            shotPhase = ShotPhase.None;
            charging = false;
            charge = 0f;

            Vector3 gp = match.GoalPos(1 - team);
            Vector2 off = Random.insideUnitCircle * err + shake;
            Vector3 tw = new Vector3(gp.x + tgt.x * FieldBuilder.GoalHalfW + off.x,
                                     Mathf.Max(0.08f, tgt.y * FieldBuilder.GoalHeight + off.y),
                                     gp.z);

            Vector3 dirH = tw - Pos;
            dirH.y = 0f;
            float td = Mathf.Max(2f, dirH.magnitude);
            if (dirH.sqrMagnitude < 0.01f) dirH = AttackDir;
            dirH.Normalize();

            float speed = (quick ? 23f : Mathf.Lerp(15f, 33f, c)) * shotPowerMul * (release == ShotRelease.Sidearm ? 0.94f : 1f);
            float maxRange = quick ? 13f : Mathf.Lerp(10f, 44f, c);
            float th = tw.y;
            if (td > maxRange)
            {
                td = maxRange; // not enough on it: it dies short of the goal
                th = 0.3f;
                match.Tell(this, "TOO FAR - WIND UP FOR DISTANCE", 1.2f);
            }
            Debug.Log("[Lacrosse] Shot: charge=" + c.ToString("F2") + " quick=" + quick + " target=(" + tgt.x.ToString("F2") + "," + tgt.y.ToString("F2") + ") err=" + err.ToString("F2") + " m");
            if (release != ShotRelease.BetweenLegs && !quick && !dodgeModifier && Controls.ModifierHeld()) shotBounce = true;
            readDelay = ReadDelay(th);
            if (release == ShotRelease.Sidearm) match.Tell(this, "SIDEARM", 0.6f);
            else if (release == ShotRelease.BetweenLegs) match.Flash("BETWEEN THE LEGS!", 0.9f);
            if (shotBounce && td > 5f && td <= maxRange) ThrowBounce(dirH, speed, td, tw.y);
            else Throw(dirH, speed, td, th, Ball.ThrowKind.Shot);
        }
    }
}
