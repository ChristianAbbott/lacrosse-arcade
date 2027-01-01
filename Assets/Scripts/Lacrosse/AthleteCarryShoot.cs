using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Puts the approved V4.1 carries and shots (CarryShootV41) into play. The game decides which carry shows and which frame a
    /// shot is on, so that frame 52, where the ball leaves the authored pocket, is always the moment the ball is really thrown.
    /// A pass is the same throw made small: a short coil, and a follow-through that stops at the man it is for. Checks, dodges, protecting, sticks up, sidearm and
    /// between-the-legs keep their own poses.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        const float HighAbove = 2.2f, HighBelow = 5.2f;  // m/s: the high cradle between these, the regular one below and above
        const float HighAfter = 0.12f;                   // he has to stay in that range this long, so starts and stops do not flash it
        const float CarrySecs = 0.2f, FreeHandSecs = 0.14f; // changing carry, and the bottom hand leaving the stick or coming back
        const float WindFrame = 36f, WindRate = 160f;    // how far into the shot a full wind-up goes, and the fastest the stick gets there (frames a second)
        const float QuickCoil = 0.65f;                   // a quick stick turns this much of the full wind-up
        const float FollowSecs = 0.62f, QuickFollowSecs = 0.45f;
        const float PlantBelow = 1.0f, RunAbove = 3.0f;  // m/s: feet set, and the running shot
        const float LookAfterShot = 0.35f;               // the chest stays on the cage this long after the ball is gone
        const float BottomGrip = 0.287f, ClearOfBody = 0.3f; // m: middle of the shaft to the bottom hand; and how near his middle it may pass
        const float CrowdedSecs = 0.14f;                 // easing back after a shot let go with a defender in the way
        const float ShuffleCradle = 1.75f;               // cradles a second in the shuffle, whichever way his feet are going
        const float SnapDelay = 0.07f;                   // the beat between a quick shot being fired and the ball leaving

        const float PassWind = 0.2f, PassTurnWind = 0.1f; // the beat before a pass leaves, and how much more when he has to turn right round for it
        const float PassCoil = 0.45f;                    // a pass turns this much of the full wind-up
        const float PassFollowSecs = 0.42f, PassHold = 0.14f, PassFollowFrames = 1.5f; // how long its follow-through shows, stays out, and how far past the release his body turns
        const float PassPush = 0.055f;                   // s: how quickly his top hand pushes the head out after the ball
        const float PassOpen = 40f;                      // degrees off the throw his chest may stay
        const float LookAfterPass = 0.2f;

        CarryShootV41 carryShoot;
        CarryShootV41.Mix mix;
        FieldStickV3.Sample v41Sample;
        bool v41On, v41Shooting;       // the stick is on a V4.1 pose this frame; ... and it is a shot
        /// <summary>Sprinting without the ball, one hand on the stick, whichever team has it. The art lets go with the other.</summary>
        public bool ChasingOneHanded { get; private set; }
        float highSince = -1f, sprintCarry, highCarry, runCarry, idleClock;
        float shotIn, shotFrame, aimFrom, aimSecs, aimT0 = -1f;
        bool shotFollows, shotWasQuick, shotWasPass;
        float v41ReleaseAt = -9f;
        Vector3 shotLook = Vector3.forward;
        float cradleStep, feetStep;    // where the cradle is in its swing, and the feet it keeps time with
        float level;                   // 1 = the stick is posed in the level frame the clips were made in, 0 = on the leaning body
        Vector3 enterC, enterD = Vector3.up;
        float enterRoll, enterAt = -9f, enterSecs = 0.14f, leftV41At = -9f;
        Vector3 crowded;               // a shot let go short of the authored pocket: how far off it the ball left, in stick terms

        /// <summary>Where he stands, raised with him in a jump. The authored poses are measured from here.</summary>
        public Vector3 Ground { get { return transform.position + Vector3.up * (JumpHeight * JumpT); } }

        /// <summary>The stick is on an authored carry or shot, so the ball sits still in the pocket.</summary>
        public bool PocketSettled { get { return v41On || scoopStick; } }

        /// <summary>The chest is turned to the cage for a shot: winding up, throwing or just after.</summary>
        bool ShotFacing(out Vector3 look)
        {
            look = shotLook;
            if (isGoalie) return false;
            if (shotPhase != ShotPhase.None) { look = facing; return true; }
            if (pendingThrow && pKind == Ball.ThrowKind.Shot) { look = pDir; return true; }
            if (pendingThrow && carryShoot != null) { look = PassLook(pDir); return true; }
            return Time.time - v41ReleaseAt < (shotWasPass ? LookAfterPass : LookAfterShot) && !HasBall && !stance && !Dashing;
        }

        /// <summary>For a pass his chest comes round only as far as it has to.</summary>
        Vector3 PassLook(Vector3 way)
        {
            way.y = 0f;
            float off = Vector3.SignedAngle(way, yawRot * Vector3.forward, Vector3.up);
            return Quaternion.AngleAxis(Mathf.Clamp(off, -PassOpen, PassOpen), Vector3.up) * way;
        }

        bool FollowingShot
        {
            get { return shotFollows && !HasBall && Time.time - v41ReleaseAt < (shotWasPass ? PassFollowSecs : shotWasQuick ? QuickFollowSecs : FollowSecs); }
        }

        /// <summary>Seconds until the ball leaves, once that is settled.</summary>
        float ShotLeavesIn
        {
            get
            {
                if (pendingThrow) return Mathf.Max(0f, pendingAt - Time.time);
                return Mathf.Max(0f, aimEndAt - Time.time) + (shotQuick && !shotBounce ? SnapDelay : 0f);
            }
        }

        /// <summary>Poses the stick from V4.1. False = nothing there fits what he is doing (or the art is missing).</summary>
        bool PoseCarryShoot(float dt, float speed)
        {
            bool was = v41On;
            v41On = v41Shooting = ChasingOneHanded = false;
            if (carryShoot == null && !isGoalie) carryShoot = facingRoot.GetComponentInChildren<CarryShootV41>();
            if (carryShoot == null || isGoalie) return false;

            float check = Time.time - checkStartAt;
            bool busy = drawSet || !hasStick || Stunned || (check >= 0f && check < 0.28f && !HasBall); // winning the ball cuts the swing short
            bool ownShot = release == ShotRelease.Sidearm || release == ShotRelease.BetweenLegs; // these keep their own poses
            bool winding = !busy && !ownShot && shotPhase != ShotPhase.None;
            bool throwing = !busy && !ownShot && pendingThrow && pKind == Ball.ThrowKind.Shot;
            bool passing = !busy && pendingThrow && pKind == Ball.ThrowKind.Pass;
            throwing |= passing;
            // L1 is still down after a bounce shot: finish the swing before the stick goes up
            bool following = !busy && !defenseOn && !reachOn && (!stance || shotWasPass) && (!sticksUp || Time.time - v41ReleaseAt < LookAfterShot) && FollowingShot;
            // a defender on him does not change the cradle: he turns his chest away from him instead (ProtectTurn)
            bool cradling = HasBall && !reachOn && !DragShowing && !FaceDodging && !Spinning && Time.time - pickupTime >= 0.18f;
            // without the ball: a sprint takes one hand off the stick, like a carrier's does. Any other run is the plain one,
            // on offense and defense alike: there is nothing to cradle (a pass on its way to him has its own pose)
            bool empty = !HasBall && !reachOn && !sticksUp && !defenseOn && !screening && !Airborne && !PassComingToMe() && Time.time - lastReleaseAt >= AfterThrow;
            bool chasing = empty && Sprinting && !stance;
            // on a scoop the carry stays out of it: claiming the stick each frame restarted the blend into whichever pose
            // shows, so a sprinter's head never got down to the grass
            bool carrying = !scoopStick && !busy && !winding && !pendingThrow && (cradling || chasing);
            ChasingOneHanded = chasing && carrying;

            // which carry: one hand only while the sprint button is down, high in the middle (and in the shuffle), regular otherwise
            bool middling = !Sprinting && speed > HighAbove - (highCarry > 0.5f ? 0.3f : 0f) && speed < HighBelow + (highCarry > 0.5f ? 0.3f : 0f);
            if (stance) middling = speed > 0.3f; // the shuffle keeps the upright cradle at any pace; the run cradle holds the stick out
            if (!middling) highSince = -1f;
            else if (highSince < 0f) highSince = Time.time;
            bool high = middling && Time.time - highSince >= HighAfter;
            sprintCarry = Mathf.MoveTowards(sprintCarry, Sprinting && carrying ? 1f : 0f, dt / FreeHandSecs);
            highCarry = Mathf.MoveTowards(highCarry, high ? 1f : 0f, dt / CarrySecs);
            runCarry = Mathf.MoveTowards(runCarry, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 2.4f, speed)), dt / CarrySecs);
            idleClock = Mathf.Repeat(idleClock + dt, 52f / 60f);

            // where in the shot
            bool shooting = winding || throwing || following, jumping = Airborne && release == ShotRelease.Jump && !passing;
            if (winding && shotPhase == ShotPhase.Winding)
            {
                aimT0 = -1f;
                shotFrame = Mathf.MoveTowards(shotFrame, WindFrame * (jumping ? 1f : charge), dt * WindRate); // in the air he always turns all the way
                shotIn = Mathf.MoveTowards(shotIn, 1f, dt / 0.1f);
            }
            else if (winding || throwing)
            {
                float left = ShotLeavesIn;
                bool snap = passing || !jumping && (shotQuick || throwing && !isControlled);
                if (aimT0 < 0f)
                {
                    aimT0 = Time.time;
                    aimSecs = Mathf.Max(0.001f, left);
                    // a quick stick starts already coiled; its short time covers the last frames at their own speed
                    aimFrom = snap ? Mathf.Max(shotFrame, CarryShootV41.ReleaseFrame - aimSecs * 60f) : shotFrame;
                }
                float u = 1f - Mathf.Clamp01(left / aimSecs);
                shotFrame = IntoRelease(aimFrom, u, aimSecs * 60f);
                float turned = snap ? Mathf.Lerp(passing ? PassCoil : QuickCoil, 1f, Mathf.InverseLerp(46f, CarryShootV41.ReleaseFrame, shotFrame)) : 1f;
                shotIn = Mathf.MoveTowards(shotIn, turned, dt / Mathf.Clamp(aimSecs * 0.6f, 0.02f, 0.15f));
            }
            else
            {
                aimT0 = -1f;
                float since = Time.time - v41ReleaseAt;
                if (following && shotWasPass)
                {
                    // the head stops pointing after the ball, then comes back in front of him to the carry
                    shotFrame = CarryShootV41.ReleaseFrame + PassFollowFrames * (1f - Mathf.Exp(-since * 60f / PassFollowFrames));
                    shotIn = 1f - Mathf.InverseLerp(PassHold, PassFollowSecs, since);
                }
                else if (following) { shotFrame = CarryShootV41.ReleaseFrame + (Time.time - v41ReleaseAt) * 60f; shotIn = 1f; }
                else
                {
                    // done, or called off: the body eases out of it, and an abandoned wind-up unwinds
                    shotIn = Mathf.MoveTowards(shotIn, 0f, dt / 0.25f);
                    if (shotIn <= 0f) shotFrame = 0f;
                    else if (shotFrame >= CarryShootV41.ReleaseFrame) shotFrame += shotWasPass ? 0f : dt * 60f;
                    else shotFrame = Mathf.MoveTowards(shotFrame, 0f, dt * 90f);
                }
            }

            mix.sprint = sprintCarry;
            mix.high = highCarry * (1f - sprintCarry);
            float regular = Mathf.Max(0f, 1f - mix.sprint - mix.high);
            mix.run = regular * runCarry;
            mix.idle = regular - mix.run;
            mix.still = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.6f, speed));
            mix.carryBody = Mathf.MoveTowards(mix.carryBody, carrying || winding || throwing ? 1f : 0f, dt / 0.2f);
            mix.shot = Mathf.SmoothStep(0f, 1f, shotIn);
            float set = Airborne ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PlantBelow, RunAbove, speed));
            mix.plant = shotIn <= dt * 8f ? set : Mathf.MoveTowards(mix.plant, set, dt / 0.15f);
            mix.shotFrame = shotFrame;
            mix.pass = !shotWasPass || winding || throwing ? 0f : 1f - Mathf.Exp(-(Time.time - v41ReleaseAt) / PassPush);
            mix.idleTime = idleClock;
            mix.step = CradleStep(dt, speed);
            mix.hand = handT;

            v41On = shooting || carrying;
            v41Shooting = shooting;
            level = Mathf.MoveTowards(level, v41On || defenseOn ? 1f : 0f, dt / 0.1f);
            if (was && !v41On && !defenseOn) leftV41At = Time.time - dt;
            if (!v41On) return false;

            if (!was) EnterPose(dt, aimT0 >= 0f ? Mathf.Min(0.14f, Mathf.Max(0.02f, aimSecs * 0.7f)) : Time.time - caughtAt < 0.4f ? 0.24f : 0.14f);
            TakeV41Pose(EnteredPose);
            return true;
        }

        /// <summary>The cradle keeps time with the feet. The stride stands still in a back-pedal, so in the shuffle the stick
        /// keeps its own time instead, and finds the feet again once he runs.</summary>
        float CradleStep(float dt, float speed)
        {
            float feet = Mathf.Repeat(carryShoot.Step - feetStep, 1f);
            feetStep = carryShoot.Step;
            if (feet > 0.5f) feet = 0f; // his feet started over
            if (stance && HasBall && speed > 0.3f) feet = ShuffleCradle * dt;
            else
            {
                float off = Mathf.Repeat(feetStep - (cradleStep + feet) + 0.5f, 1f) - 0.5f;
                feet += Mathf.Clamp(off, -0.6f * dt, 1.2f * dt);
            }
            cradleStep = Mathf.Repeat(cradleStep + feet, 1f);
            return cradleStep;
        }

        /// <summary>Authored poses take over from wherever the stick is now, over this many seconds.</summary>
        void EnterPose(float dt, float secs)
        {
            enterC = stickC; enterD = stickD; enterRoll = stickRoll;
            enterAt = Time.time - dt;
            enterSecs = secs;
        }

        float EnteredPose { get { return Mathf.SmoothStep(0f, 1f, (Time.time - enterAt) / enterSecs); } }

        /// <summary>From the wind-up frame to 52, arriving at the speed the shot was made at.</summary>
        static float IntoRelease(float from, float u, float frames)
        {
            float d = CarryShootV41.ReleaseFrame - from, m = Mathf.Min(frames, 3f * d), u2 = u * u, u3 = u2 * u;
            return from + m * (u3 - 2f * u2 + u) + d * (3f * u2 - 2f * u3) + m * (u3 - u2);
        }

        void TakeV41Pose(float k)
        {
            v41Sample = JumpShotPose.Follow(carryShoot.StickPose(mix), mix.shotFrame, JumpShotPose.Weight(JumpAge, AirSecs) * mix.shot);
            TakeSample(v41Sample, k);
            // with a defender on him the ball left early: the head starts there and swings back onto the authored path
            if (HasBall) crowded = Vector3.zero;
            else stickC += crowded * (1f - Mathf.SmoothStep(0f, 1f, (Time.time - v41ReleaseAt) / CrowdedSecs));
        }

        /// <summary>Put the stick on an authored pose, or this far (0 to 1) of the way there from where it was.</summary>
        void TakeSample(in FieldStickV3.Sample s, float k)
        {
            Vector3 d = s.shaft;
            Vector3 c = s.pocket - d * RigPocket.magnitude;
            Vector3 face = Quaternion.FromToRotation(RigShaft, d) * RigFace;
            float roll = Vector3.SignedAngle(face, Vector3.ProjectOnPlane(s.face, d), d);
            if (k < 1f)
            {
                // both ends of the grip travel round the body, so the bottom hand does not cut through it either
                Vector3 low = AroundBody(enterC - enterD * BottomGrip, c - d * BottomGrip, k);
                c = AroundBody(enterC, c, k);
                if ((c - low).sqrMagnitude > 0.0025f) d = c - low;
                roll = Mathf.LerpAngle(enterRoll, roll, k);
            }
            stickC = c; stickD = d.normalized; stickRoll = roll;
        }

        /// <summary>From one stick spot to another by way of his front, not straight through his chest.</summary>
        static Vector3 AroundBody(Vector3 a, Vector3 b, float k)
        {
            float turn = Mathf.Lerp(Mathf.Atan2(a.x, a.z), Mathf.Atan2(b.x, b.z), k);
            float end = new Vector2(b.x, b.z).magnitude, far = Mathf.Lerp(new Vector2(a.x, a.z).magnitude, end, k);
            far = Mathf.Max(far, Mathf.Lerp(ClearOfBody, Mathf.Min(end, ClearOfBody), k) * Mathf.Clamp01(k * 4f));
            return new Vector3(Mathf.Sin(turn) * far, Mathf.Lerp(a.y, b.y, k), Mathf.Cos(turn) * far);
        }

        /// <summary>The body driver reads the mix even while it is fading out, so this goes in every frame.</summary>
        void PresentCarryShoot()
        {
            if (carryShoot == null || isGoalie) return;
            carryShoot.Submit(mix);
            if (!v41On || study == null && (study = facingRoot.GetComponentInChildren<FieldStickV3>()) == null) return;
            study.Present(stickRig.localScale.x > 0f ? v41Sample : CarryShootV41.Mirror(v41Sample));
        }

        /// <summary>The level frame the clips were made in: upright, on the ground under him, turned the way his body faces.</summary>
        Quaternion LevelYaw()
        {
            Vector3 f = facingRoot.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.001f ? Quaternion.LookRotation(f) : yawRot;
        }

        /// <summary>A shot that V4.1 shows leaves from the authored pocket, on frame 52. False = the plain release spot.</summary>
        bool AuthoredRelease(Vector3 plain, out Vector3 from)
        {
            from = plain;
            if (carryShoot == null || isGoalie || !hasStick || release == ShotRelease.Sidearm || release == ShotRelease.BetweenLegs) return false;
            CarryShootV41.Mix m = mix;
            m.shot = 1f;
            m.pass = 0f;
            m.shotFrame = CarryShootV41.ReleaseFrame;
            Vector3 p = carryShoot.StickPose(m).pocket;
            p.x *= handT >= 0f ? 1f : -1f;
            from = Ground + LevelYaw() * p;
            // the pocket is out in front of him by then: a defender pressed up against him is still in the way
            // of the ball, so it leaves from as far along as there is room for
            Vector3 full = from;
            for (float reach = 1f; reach > 0.1f; reach -= 0.2f)
            {
                from = Vector3.Lerp(plain, full, reach);
                Vector3 end = new Vector3(from.x, Pos.y, from.z);
                bool clear = true;
                foreach (var o in match.athletes)
                    if (o.team != team && !o.Out && DistToSegment(o.Pos, Pos, end) < 0.6f) { clear = false; break; }
                if (clear) return true;
            }
            from = plain;
            return false;
        }

        /// <summary>The ball has just left on a shot V4.1 shows: put the stick on frame 52 in this same frame and follow through.</summary>
        void FollowV41(bool quick, bool pass = false)
        {
            v41ReleaseAt = Time.time;
            shotFollows = true;
            shotWasQuick = quick;
            shotWasPass = pass;
            shotLook = pass ? PassLook(facing) : facing;
            shotFrame = CarryShootV41.ReleaseFrame;
            shotIn = 1f;
            level = 1f;
            mix.shot = 1f;
            mix.pass = 0f;
            mix.shotFrame = shotFrame;
            v41On = v41Shooting = true;
            enterAt = -9f;
            crowded = Vector3.zero;
            TakeV41Pose(1f);
            Vector3 left = Quaternion.Inverse(LevelYaw()) * (match.ball.transform.position - Ground);
            left.x *= handT >= 0f ? 1f : -1f;
            left -= v41Sample.pocket;
            if (left.magnitude > 0.1f) { crowded = left; stickC += left; }
            ApplyStick();
            PresentCarryShoot();
        }
    }
}
