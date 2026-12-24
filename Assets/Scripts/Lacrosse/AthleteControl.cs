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

        Vector3 HumanControl(float dt)
        {
            Vector2 m = Controls.Move();
            Vector3 dir = match.cam != null ? match.cam.ToWorld(m) : new Vector3(m.x, 0f, m.y); // stick is relative to the camera view

            // passes go where the left stick points (like the NHL games); with no stick input, the way you're running.
            // Keyboard + mouse: the cursor aims passes.
            Vector3 aim;
            aimActive = Controls.TryGetAim(match.cam.Cam, Pos, out aim);
            if (aimActive) facing = aim;
            else if (dir.sqrMagnitude > 0.09f) facing = dir.normalized;
            else facing = heading;

            if (Controls.HandSwitchPressed()) SwitchHand();

            // shuffle (hold L2 / Ctrl): two hands on the stick, side-step and back-pedal while keeping your eyes on the man you're guarding.
            // On offense you can shuffle too, with or without the ball: you face the nearest defender and your stick stays up.
            Vector3 passDir = facing; // where passes go (the left stick / aim), even while the body is turned to a defender
            stance = Controls.DefenseHeld() && hasStick;
            if (stance)
            {
                Athlete bh = match.ball.holder;
                bool defending = bh != null && bh.team != team;
                if (defending)
                {
                    // defense: ASSISTED, not locked. The body turns toward the carrier at a limited rate, so a defender who is
                    // positioned well stays square, but a quick cut leaves him a step behind (and his side-step speed suffers).
                    Athlete tgt = StanceTarget();
                    Vector3 cur = stancePrev ? stanceFace : (heading.sqrMagnitude > 0.01f ? heading : facing);
                    stanceFace = cur;
                    if (tgt != null)
                    {
                        Vector3 f = tgt.Pos - Pos;
                        f.y = 0f;
                        if (f.sqrMagnitude > 0.01f)
                        {
                            float rate = f.magnitude < 4.5f ? 200f : 110f; // degrees per second: quicker when he is close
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
                    if (match.cam != null && match.cam.Behind)
                    {
                        Vector3 cf = match.cam.ToWorld(Vector2.up);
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

            bool teamHasBall = match.ball.holder != null && match.ball.holder.team == team && !HasBall;
            screening = Controls.UpHeld() && teamHasBall && hasStick;           // L1 / V while your team has the ball = set a screen
            sticksUp = Controls.UpHeld() && !HasBall && hasStick && !stance && !teamHasBall; // ... and on defense it's sticks up
            if (Controls.CheckPressed() && !HasBall && hasStick) TryStickCheck(facing);

            // ---------------- shooting: right stick (pull back = wind up, push forward = shoot) or hold left click ----------------
            Vector2 rs = Controls.SkillStick();
            bool padPull = rs.y < -0.45f;
            bool padPush = rs.y > 0.5f;
            bool btnHeld = Controls.ShootHeld();
            if (!btnHeld) holdUsed = false;
            if (rs.magnitude < 0.3f) lastNeutralAt = Time.time;
            if (padPull) lastPullAt = Time.time;

            if (!HasBall)
            {
                CancelShot(false);
                Athlete carrier = match.ball.holder;
                if (carrier != null && carrier.team == team && Controls.CallPressed())
                {
                    if (hasStick)
                    {
                        callUntil = Time.time + 3f;
                        match.Flash("CALLING FOR IT", 0.8f);
                    }
                    else match.Flash("PICK UP YOUR STICK FIRST", 1.0f);
                }
            }
            else
            {
                if (shotPhase != ShotPhase.None && Controls.CancelPressed()) CancelShot(true); // Circle / G = fake

                if (shotPhase == ShotPhase.None)
                {
                    bool startBtn = btnHeld && !holdUsed && Controls.HoldTime() < 0.5f;
                    if (padPull || startBtn)
                    {
                        shotPhase = ShotPhase.Winding;
                        windByStick = padPull;
                        shotBounce = false;
                        if (startBtn) holdUsed = true;
                        charging = true;
                        charge = 0f;
                        shotTarget = new Vector2(0f, 0.5f);
                    }
                    else if (rs.y > 0.75f && prevRsY <= 0.75f && Time.time - lastNeutralAt < 0.3f && Mathf.Abs(rs.x) < 0.7f)
                    {
                        shotBounce = false;
                        BeginAim(0.15f, true, m); // a quick flick forward with no wind-up = quick stick
                    }
                }
                else if (shotPhase == ShotPhase.Winding)
                {
                    // power builds while you hold it back; a deeper pull builds it faster
                    float pull = windByStick ? Mathf.Clamp01(-rs.y / 0.9f) : 1f;
                    charge = Mathf.Min(1f, charge + dt / 0.9f * Mathf.Max(0.35f, pull));
                    UpdateShotTarget(m, dt); // the target follows the left stick while you wind up, so you can line it up early

                    bool release = windByStick ? padPush : !btnHeld;
                    if (release) BeginAim(charge, charge < 0.2f, m);
                    else if (windByStick && Time.time - lastPullAt > 0.4f && rs.magnitude < 0.25f) CancelShot(false); // let it drop back to centre = abort
                }
                else // Aiming: a short window where the left stick places the shot anywhere in the goal
                {
                    UpdateShotTarget(m, dt);
                    if (Time.time >= aimEndAt) FireShot();
                }

                if (shotPhase != ShotPhase.None)
                {
                    shotBounce |= Controls.ModifierHeld();
                    Vector3 toGoal = match.GoalPos(1 - team) - Pos;
                    toGoal.y = 0f;
                    if (toGoal.sqrMagnitude > 0.01f) facing = toGoal.normalized;
                }

                if (Controls.PassPressed())
                {
                    CancelShot(false);
                    PassBest(stance ? passDir : facing);
                }
            }
            prevRsY = rs.y;

            if (shotPhase == ShotPhase.Aiming) dir = Vector3.zero; // planted while the shot is released

            if (shotPhase == ShotPhase.None && Controls.DashPressed() && Time.time >= dashReadyAt)
            {
                Vector3 go = dir.sqrMagnitude > 0.05f ? dir.normalized : facing;
                if (HasBall) StartCarrierMove(go);
                else StartDash(go);
            }

            return dir;
        }

        // shot targets are stored in world left/right; flip the stick when the camera is turned to look back the other way
        float AimSide()
        {
            return match.cam != null && match.cam.ToWorld(Vector2.right).x < 0f ? -1f : 1f;
        }

        void UpdateShotTarget(Vector2 m, float dt)
        {
            Vector2 want = new Vector2(Mathf.Clamp(m.x * AimSide(), -1f, 1f), Mathf.Clamp01(0.5f + 0.5f * m.y));
            shotTarget = Vector2.MoveTowards(shotTarget, want, 9f * dt);
        }

        void BeginAim(float c, bool quick, Vector2 m)
        {
            shotPhase = ShotPhase.Aiming;
            shotQuick = quick;
            charge = c;
            aimEndAt = Time.time + (quick ? 0.14f : Mathf.Lerp(0.2f, 0.4f, c));
            shotTarget = new Vector2(Mathf.Clamp(m.x * AimSide(), -1f, 1f), Mathf.Clamp01(0.5f + 0.5f * m.y));
        }

        /// <summary>Stop a shot. A cancel with the fake button is a deke: defenders close by may bite.</summary>
        public void CancelShot(bool fake)
        {
            bool wasShooting = shotPhase != ShotPhase.None;
            shotPhase = ShotPhase.None;
            charging = false;
            charge = 0f;
            if (fake && wasShooting) FakeBait();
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
            match.Flash("FAKE!", 0.6f);
        }

        /// <summary>How far off (metres, radius at the goal) a shot from here would land. Used to size the target ring.</summary>
        public float ShotErrorMeters(bool quick)
        {
            float dist = (match.GoalPos(1 - team) - Pos).magnitude;
            float err = 0.10f;
            if (quick) err += 0.20f;                                        // no time to set up
            if (Time.time < pressuredUntil) err += 0.15f;                   // a defender is in your face
            err += 0.015f * new Vector3(velocity.x, 0f, velocity.z).magnitude; // shooting on the run
            if (charge > 0.92f) err += 0.08f;                               // cranked it
            err += dist * 0.010f;                                           // farther = harder
            if (Mathf.Abs(shotTarget.x) > 0.85f || shotTarget.y > 0.85f || shotTarget.y < 0.1f) err += 0.10f; // picking a corner is risky
            return err * shotErrMul;
        }

        void FireShot()
        {
            float c = charge;
            bool quick = shotQuick;
            float err = ShotErrorMeters(quick);
            Vector2 tgt = shotTarget;
            shotPhase = ShotPhase.None;
            charging = false;
            charge = 0f;

            Vector3 gp = match.GoalPos(1 - team);
            Vector2 off = Random.insideUnitCircle * err;
            Vector3 tw = new Vector3(gp.x + tgt.x * FieldBuilder.GoalHalfW + off.x,
                                     Mathf.Max(0.08f, tgt.y * FieldBuilder.GoalHeight + off.y),
                                     gp.z);

            Vector3 dirH = tw - Pos;
            dirH.y = 0f;
            float td = Mathf.Max(2f, dirH.magnitude);
            if (dirH.sqrMagnitude < 0.01f) dirH = AttackDir;
            dirH.Normalize();

            float speed = (quick ? 19f : Mathf.Lerp(15f, 31f, c)) * shotPowerMul;
            float maxRange = quick ? 13f : Mathf.Lerp(10f, 44f, c);
            float th = tw.y;
            if (td > maxRange)
            {
                td = maxRange; // not enough on it: it dies short of the goal
                th = 0.3f;
                match.Flash("TOO FAR - WIND UP FOR DISTANCE", 1.2f);
            }
            Debug.Log("[Lacrosse] Shot: charge=" + c.ToString("F2") + " quick=" + quick + " target=(" + tgt.x.ToString("F2") + "," + tgt.y.ToString("F2") + ") err=" + err.ToString("F2") + " m");
            if ((shotBounce || Controls.ModifierHeld()) && td > 5f && td <= maxRange) ThrowBounce(dirH, speed, td, tw.y);
            else Throw(dirH, speed, td, th, Ball.ThrowKind.Shot);
        }

        /// <summary>True if aiming along d reaches the enemy goal plane; dist is the horizontal distance to it.</summary>
        public bool TryGoalPlaneDistance(Vector3 d, out float dist)
        {
            float goalZ = match.GoalPos(1 - team).z;
            if (Mathf.Abs(d.z) > 0.1f && (goalZ - Pos.z) * d.z > 0f)
            {
                dist = Mathf.Clamp((goalZ - Pos.z) / d.z, 5f, 45f);
                return true;
            }
            dist = 22f;
            return false;
        }

        float DistanceToGoalPlane(Vector3 d)
        {
            float goalZ = match.GoalPos(1 - team).z;
            if (Mathf.Abs(d.z) > 0.1f && (goalZ - Pos.z) * d.z > 0f)
                return Mathf.Clamp((goalZ - Pos.z) / d.z, 5f, 45f);
            return 22f;
        }
    }
}
