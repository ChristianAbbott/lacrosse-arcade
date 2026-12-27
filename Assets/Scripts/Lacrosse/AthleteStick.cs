using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The athlete's stick work and moves: how the stick is carried (cradle, defense, sticks up, wind-up, follow-through,
    /// catch), the face-off set, the split and roll dodges, the goalie's save body language and time in the penalty box.
    /// Only the gameplay proxy (stick rig, arms, legs) is posed here; the art models follow it.
    /// </summary>
    public partial class Athlete
    {
        // ---------------------------------------------------------------- stick poses

        // the rig's authored shaft: its centre and its direction (butt to head), for a right-hand grip
        internal static readonly Vector3 RigCentre = new Vector3(0.5f, 1.0f, 0.4f);
        internal static readonly Vector3 RigShaft = new Vector3(0f, 0.574f, 0.819f);

        Vector3 stickC = new Vector3(0.14f, 1.08f, 0.38f);                 // shaft centre, body space, right-hand values
        Vector3 stickD = new Vector3(0.3f, 0.7f, 0.65f).normalized;        // shaft direction
        float stickRoll, cradlePhase;

        /// <summary>Set by the match while this player is down on the line for a face-off.</summary>
        [System.NonSerialized] public bool drawSet;

        void PoseStick(float dt, float speed)
        {
            if (Out) { reachShown = 0f; PoseBoxIdle(); return; }
            if (PoseFaceoff(dt, speed)) { reachShown = 0f; ApplyStick(); return; }
            Vector3 c, d;
            float roll = 0f, rate = 12f;
            float since = Time.time - lastReleaseAt;
            float t = Time.time - checkStartAt;
            bool winding = shotPhase != ShotPhase.None;

            Vector3 cradleC = new Vector3(0.36f, 1.34f, 0.22f), cradleD = new Vector3(0.1f, 0.92f, 0.38f);

            if (drawSet)
            {
                c = new Vector3(0.1f, 0.72f, 0.55f); d = new Vector3(0.8f, -0.5f, 0.33f);
            }
            else if (t >= 0f && t < 0.28f && !HasBall)
            {
                // stick check: lift, then chop across at the other stick
                if (t < 0.09f) { c = new Vector3(0.28f, 1.48f, 0.28f); d = new Vector3(0.7f, 0.7f, 0.15f); }
                else { c = new Vector3(-0.05f, 1.1f, 0.65f); d = new Vector3(-0.5f, 0.05f, 0.87f); }
                rate = 38f;
            }
            else if (winding && release == ShotRelease.BetweenLegs)
            {
                c = new Vector3(0.12f, 0.72f, -0.12f); d = new Vector3(-0.1f, -0.45f, -0.88f); // head down behind the legs
                rate = 22f;
            }
            else if (winding && release == ShotRelease.Sidearm)
            {
                // hands drop to the waist, stick out level to the side and back
                float w = Mathf.Clamp01(0.4f + 0.6f * charge);
                c = Vector3.Lerp(cradleC, new Vector3(0.58f, 1.1f, 0.0f), w);
                d = Vector3.Slerp(cradleD.normalized, new Vector3(0.78f, 0.08f, -0.62f).normalized, w);
                rate = 24f;
            }
            else if (winding)
            {
                // hands back and high behind the stick-side shoulder, head pointing back; deeper with more power
                float w = Mathf.Clamp01(0.3f + 0.7f * charge);
                c = Vector3.Lerp(cradleC, new Vector3(0.46f, 1.68f, -0.08f), w);
                d = Vector3.Slerp(cradleD.normalized, new Vector3(0.3f, 0.5f, -0.81f).normalized, w);
                rate = 24f;
            }
            else if (pendingThrow && isGoalie && pendingAt - Time.time < ClearWhip)
            {
                c = new Vector3(0.2f, 1.62f, 0.5f); d = new Vector3(0f, 0.8f, 0.6f); // the head is on its way through when the ball goes
                rate = 30f;
            }
            else if (pendingThrow)
            {
                c = new Vector3(0.4f, 1.66f, 0.0f); d = new Vector3(0.25f, 0.85f, -0.46f);
                rate = 18f;
            }
            else if (since < 0.11f)
            {
                c = new Vector3(0.15f, 1.55f, 0.55f); d = new Vector3(-0.15f, 0.55f, 0.82f); // snap over the top
                rate = 40f;
            }
            else if (since < 0.36f)
            {
                c = new Vector3(-0.14f, 1.08f, 0.48f); d = new Vector3(-0.62f, -0.3f, 0.72f); // follow through across the body
                rate = 16f;
            }
            else if (HasBall && DragShowing)
            {
                ToeDragPose(cradleC, cradleD, out c, out d);
                rate = 30f;
            }
            else if (HasBall && FaceDodging)
            {
                // one sweep across the face and back, same hands, up and over rather than straight through
                float w = FaceSweep;
                c = Vector3.Lerp(cradleC, new Vector3(-0.22f, 1.46f, 0.3f), w) + Vector3.up * (0.08f * w);
                d = Vector3.Slerp(cradleD.normalized, new Vector3(-0.34f, 0.93f, 0.14f).normalized, w);
                rate = 30f;
            }
            else if (HasBall && stance)
            {
                // offensive shuffle with the ball: both hands, stick pulled back and tight to the stick-side shoulder
                cradlePhase += dt * 6f;
                float rock = Mathf.Sin(cradlePhase) * 0.3f;
                c = new Vector3(0.46f, 1.36f, 0.02f); d = new Vector3(0.3f + rock * 0.05f, 0.92f, -0.25f);
                roll = rock * 30f;
                rate = 16f;
            }
            else if (HasBall)
            {
                // cradle: stick up by the helmet, rocking with the run; tucked behind the body under pressure
                bool protect = Spinning || Time.time < pressuredUntil;
                c = protect ? new Vector3(0.44f, 1.3f, 0.02f) : cradleC;
                d = protect ? new Vector3(0.18f, 0.96f, -0.2f) : cradleD;
                if (Time.time - pickupTime < 0.18f) { c = new Vector3(0.42f, 1.46f, 0.08f); d = new Vector3(0.15f, 0.9f, -0.4f); } // give with the catch
                float k = Mathf.Clamp01(speed / 6f);
                cradlePhase += dt * Mathf.Lerp(5f, 14f, k);
                float rock = Mathf.Sin(cradlePhase) * Mathf.Lerp(0.35f, 1f, k);
                roll = rock * 40f;
                c.x += rock * 0.035f;
                d.x += rock * 0.1f;
                rate = 11f;
            }
            else if (sticksUp)
            {
                c = new Vector3(0.12f, 1.78f, 0.32f); d = new Vector3(0.05f, 0.98f, 0.18f);
                rate = 20f;
            }
            else if (PassComingToMe())
            {
                c = new Vector3(0.4f, 1.48f, 0.34f); d = new Vector3(0.18f, 0.96f, 0.2f); // give the passer a target
            }
            else if (stance)
            {
                Athlete h = match.ball.holder;
                if (h != null && h.team != team && !h.isGoalie && Vector3.Distance(h.Pos, Pos) < 4.5f)
                {
                    // on the ball: hands out in front, head on the carrier's stick
                    c = new Vector3(0.06f, 1.16f, 0.54f);
                    Vector3 to = facingRoot.InverseTransformPoint(h.pocket.position);
                    to.x *= handT >= 0f ? 1f : -1f;
                    d = (to - c).normalized;
                    d.y = Mathf.Clamp(d.y, 0.05f, 0.75f);
                    d.z = Mathf.Max(d.z, 0.55f);
                    d.x = Mathf.Clamp(d.x, -0.7f, 0.7f);
                }
                else
                {
                    c = new Vector3(0.16f, 1.34f, 0.42f); d = new Vector3(0.14f, 0.88f, 0.45f); // off ball: stick up in the passing lane
                }
            }
            else
            {
                // running or waiting without the ball: across the body, head up
                c = new Vector3(0.15f, 1.12f, 0.36f); d = new Vector3(0.42f, 0.74f, 0.52f);
                c.z += Mathf.Sin(walkPhase) * 0.05f * Mathf.Clamp01(speed / 6f);
            }

            Vector3 studyC, studyD;
            float studyRoll, studyRate;
            if (StudyPose(speed, out studyC, out studyD, out studyRoll, out studyRate)) { c = studyC; d = studyD; roll = studyRoll; rate = studyRate; }

            TickReach(dt);
            ScoopClock(dt, speed);
            TickDefense(dt);
            float wasLevel = level;
            bool v41 = PoseCarryShoot(dt, speed);
            if (scoopStick)
            {
                v41On = v41Shooting = ChasingOneHanded = false; // the cradle is ready underneath, for when he comes up
                level = Mathf.MoveTowards(wasLevel, 1f, dt / 0.1f);
                PlaceScoop();
                return;
            }
            if (v41) { ApplyStick(); return; }
            if (reachOn)
            {
                level = Mathf.MoveTowards(wasLevel, 1f, dt / 0.1f);
                TakeSample(reachSample, EnteredPose);
                ApplyStick();
                return;
            }
            if (defenseOn) { TakeDefensePose(); ApplyStick(); return; }

            float ease = 1f - Mathf.Exp(-rate * dt);
            ease *= Mathf.Clamp01((Time.time - leftV41At) / 0.08f); // get going out of a V4.1 carry instead of jumping
            stickC = Vector3.Lerp(stickC, c, ease);
            stickD = Vector3.Slerp(stickD, d.normalized, ease);
            stickRoll = Mathf.Lerp(stickRoll, roll, ease);
            ApplyStick();
        }

        /// <summary>Move the stick rig so its shaft sits at stickC / stickD. handT mirrors everything for a lefty.</summary>
        void ApplyStick()
        {
            float m = handT >= 0f ? 1f : -1f;
            Vector3 centre = new Vector3(stickC.x * handT, stickC.y, stickC.z);
            Vector3 dir = new Vector3(stickD.x * handT, stickD.y, stickD.z).normalized;
            Quaternion rot = Quaternion.AngleAxis(stickRoll * m, dir) * Quaternion.FromToRotation(RigShaft, dir);
            Vector3 rigCentre = new Vector3(RigCentre.x * stickRig.localScale.x, RigCentre.y, RigCentre.z);
            Vector3 at = centre - rot * rigCentre;
            if (level > 0f)
            {
                // the authored poses are level; the body they hang on leans and bobs
                Quaternion up = Quaternion.Inverse(facingRoot.rotation), yaw = LevelYaw();
                Vector3 levelAt = up * (Ground + yaw * at - facingRoot.position);
                at = Vector3.Lerp(at, levelAt, level);
                rot = Quaternion.Slerp(rot, up * yaw * rot, level);
            }
            stickRig.localRotation = rot;
            stickRig.localPosition = at;
        }

        /// <summary>Remember where the stick is (the goalie poses it his own way), so the next pose blends from there.</summary>
        void SyncStick()
        {
            float m = handT >= 0f ? 1f : -1f;
            Vector3 rigCentre = new Vector3(RigCentre.x * stickRig.localScale.x, RigCentre.y, RigCentre.z);
            Vector3 centre = stickRig.localPosition + stickRig.localRotation * rigCentre;
            Vector3 dir = stickRig.localRotation * RigShaft;
            stickC = new Vector3(centre.x * m, centre.y, centre.z);
            stickD = new Vector3(dir.x * m, dir.y, dir.z).normalized;
            stickRoll = 0f;
        }

        bool PassComingToMe()
        {
            Ball b = match.ball;
            return b.holder == null && b.lastKind == Ball.ThrowKind.Pass && b.intended == this;
        }

        // ---------------------------------------------------------------- dodges

        float spinFrom = -9f, spinSign = 1f;
        const float SpinSecs = 0.4f;
        public bool Spinning { get { return Time.time < spinFrom + SpinSecs; } }

        /// <summary>
        /// The carrier's move, picked by where you push against the way you're running:
        /// ahead = burst, to the side = split dodge (stick swaps to the new side), back = roll dodge (spin, stick protected).
        /// </summary>
        public void StartCarrierMove(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = facing;
            dir.Normalize();
            float angle = Vector3.SignedAngle(heading, dir, Vector3.up);
            if (Mathf.Abs(angle) > 115f) RollDodge(dir, angle >= 0f ? 1f : -1f);
            else if (Mathf.Abs(angle) > 35f) SplitDodge(dir);
            else StartDash(dir);
        }

        void SplitDodge(Vector3 dir)
        {
            bool toRight = Vector3.Dot(dir, Vector3.Cross(Vector3.up, heading)) > 0f;
            if (rightHanded != toRight && !(reachOn && !isControlled)) { rightHanded = toRight; nextHandSwitchAt = Time.time + 0.3f; }
            Burst(dir, 0.26f, 1.7f);
            if (isControlled) match.Tell(this, "SPLIT DODGE", 0.6f);
        }

        void RollDodge(Vector3 dir, float sign)
        {
            spinFrom = Time.time;
            spinSign = sign;
            Burst(dir, SpinSecs, 2.2f);
            if (isControlled) match.Tell(this, "ROLL DODGE", 0.6f);
        }

        /// <summary>
        /// A dodge in front of the cage may go across the man but not away from it: turned toward the cage until it is no more
        /// than CageAngle off the line to it.
        /// </summary>
        Vector3 TowardCage(Vector3 dir)
        {
            Vector3 goal = match.GoalPos(1 - team), g = goal - Pos;
            g.y = 0f;
            bool inFront = team == 0 ? Pos.z < goal.z - 1f : Pos.z > goal.z + 1f;
            if (!inFront || g.magnitude > CageFar || g.magnitude < LacrosseMatch.CreaseR + 1f) return dir;
            float off = Vector3.SignedAngle(g.normalized, dir, Vector3.up);
            if (Mathf.Abs(off) <= CageAngle) return dir;
            return Quaternion.AngleAxis(Mathf.Sign(off) * CageAngle, Vector3.up) * g.normalized;
        }

        void Burst(Vector3 dir, float secs, float cooldown)
        {
            dir = TowardCage(dir);
            dodgeShotUntil = Time.time + DodgeShotSecs;
            dashDir = dir;
            heading = dir;
            dashUntil = Time.time + secs;
            dashReadyAt = Time.time + Mathf.Min(1.5f, cooldown);
            dodgeReadyAt = Time.time + cooldown;
            dashIsDodge = true;
            dashHit = true;
            Sfx.Play(Sfx.Dodge, isControlled ? 1f : 0.45f);
            BeatNearbyDefenders(dir);
        }

        // ---------------------------------------------------------------- goalie body language

        float saveSide, saveLow;

        /// <summary>0 = waiting, 1 = set for a shot: an opponent has the ball in range, or a shot is on its way.</summary>
        [System.NonSerialized] public float goalieSet;
        /// <summary>1 = squatting, ready for the shot that is being wound up.</summary>
        [System.NonSerialized] public float goalieReady;
        const float SquatFrom = 22f;  // m from the goal: a wind-up from farther out does not worry him
        const float SquatDeep = 0.13f, SquatLean = 7f; // m he sinks, and degrees his chest comes forward over his knees
        float squatUntil;
        float Squat { get { return Mathf.SmoothStep(0f, 1f, goalieReady); } }

        void UpdateGoalieSet(float dt)
        {
            Athlete h = match.ball.holder;
            bool threat = goalieStickActive || (h != null && h.team != team && (h.Pos - match.GoalPos(team)).magnitude < 19f);
            goalieSet = Mathf.MoveTowards(goalieSet, threat ? 1f : 0f, dt * 4f);
            // a shot is being wound up: he sinks into a small squat, and comes out of it into the save
            if (h != null && h.team != team && h.shotPhase != ShotPhase.None && (h.Pos - match.GoalPos(team)).magnitude < SquatFrom) squatUntil = Time.time + 0.25f;
            bool squat = Time.time < squatUntil && !goalieStickActive && !HasBall;
            goalieReady = Mathf.MoveTowards(goalieReady, squat ? 1f : 0f, dt * (squat ? 5f : 3.5f));
        }

        /// <summary>The keeper steps and leans toward the shot, drops for low ones and stretches for high ones.</summary>
        void UpdateSaveBody(float dt)
        {
            float side = sideSave.Now, low = lowSave.Now; // getting back up from the last save
            if (goalieStickActive)
            {
                Vector3 rel = Quaternion.Inverse(yawRot) * (goalieStickTarget - Pos);
                side = Mathf.Clamp(rel.x / 1.1f, -1f, 1f);
                low = Mathf.Clamp((1.35f - rel.y) / 1.1f, -0.6f, 1f);
            }
            float rate = (goalieStickActive ? 7f : 3f) * dt;
            bool back = goalieStickActive && (side - saveSide) * sideDriveFrom < 0f, up = goalieStickActive && low < saveLow;
            saveSide = Mathf.MoveTowards(saveSide, side, rate * (back ? sideDrive : 1f));
            saveLow = Mathf.MoveTowards(saveLow, low, rate * (up ? riseDrive : 1f));
        }

        // ---------------------------------------------------------------- penalty box

        /// <summary>Seconds left in the penalty box (0 = on the field).</summary>
        [System.NonSerialized] public float penaltyLeft;
        float protectedUntil; // just been fouled: nobody can hit him for a moment
        public bool Out { get { return penaltyLeft > 0f; } }

        /// <summary>Released, and still on his way on to the field from the box.</summary>
        [System.NonSerialized] public bool comingOn;

        // where the hands and stick are in the box, for a right-hander: metres from his feet, x to his right, z ahead
        static readonly Vector3 BoxShaft = new Vector3(-0.06f, 0.66f, 0.75f).normalized;
        static readonly Vector3 BoxHand = new Vector3(0.42f, 0.98f, 0.14f); // the one hand on the stick, beside his hip
        const float BoxPocket = 0.6f;                                        // m up the shaft from it to the head

        /// <summary>Serving time he stands tall, the stick in one hand by his hip with the head up, the other arm at his side.</summary>
        void PoseBoxIdle()
        {
            v41On = v41Shooting = defenseOn = studyOn = false;
            ChasingOneHanded = true; // tells the art a hand is off the stick with no ball, as in a sprint
            level = 1f;
            stickD = BoxShaft;
            stickC = BoxHand + BoxShaft * BoxPocket - BoxShaft * RigPocket.magnitude;
            stickRoll = 0f;
            ApplyStick();
        }

        void PresentBoxIdle()
        {
            if (study == null) study = facingRoot.GetComponentInChildren<FieldStickV3>();
            if (study == null) return;
            bool right = stickRig.localScale.x > 0f;
            float m = right ? 1f : -1f;
            System.Func<float, float, float, Vector3> at = (x, y, z) => new Vector3(x * m, y, z);
            Vector3 shaft = at(BoxShaft.x, BoxShaft.y, BoxShaft.z);
            Vector3 hand = at(BoxHand.x, BoxHand.y, BoxHand.z);
            study.Present(new FieldStickV3.Sample
            {
                rightHanded = right,
                freeGuide = true,
                shaft = shaft,
                top = hand,
                pocket = hand + shaft * BoxPocket,
                face = Vector3.ProjectOnPlane(Vector3.forward, shaft).normalized,
                topElbow = at(0.42f, 1.2f, -0.12f),
                topWrist = at(0.45f, 1.02f, 0.05f),
                topPalm = at(0.3f, 0f, 0.95f).normalized,
                guide = at(-0.38f, 0.84f, 0.04f),
                guideElbow = at(-0.39f, 1.17f, -0.03f),
                guideWrist = at(-0.39f, 0.92f, 0.03f),
                guidePalm = at(1f, 0f, 0f)
            });
        }

        public void EnterBox(float secs)
        {
            CancelShot(false);
            penaltyLeft = secs;
            stance = false;
            sticksUp = false;
            screening = false;
            screenActive = false;
            rollUntil = 0f;
            pendingThrow = false;
            if (screenDisc != null) screenDisc.SetActive(false);
            SitInBox();
        }

        public void SitInBox()
        {
            float z = (team == 0 ? -1f : 1f) * (2.5f + 1.4f * (index % 3));
            Teleport(new Vector3(-LacrosseMatch.HalfWid - 1.4f, 0f, z), Vector3.right);
        }

        public void LeaveBox()
        {
            if (!Out) return;
            penaltyLeft = 0f;
            comingOn = true; // he runs on from where he stands, like the real game
        }

        /// <summary>A released bot heads straight on to the field before anything else. A person just runs him on.</summary>
        Vector3 ComeOn(Vector3 desired)
        {
            if (!comingOn) return desired;
            if (Pos.x > -LacrosseMatch.HalfWid + 1.5f) { comingOn = false; return desired; }
            if (isControlled) return desired;
            stance = sticksUp = screening = false;
            return Vector3.right;
        }

        /// <summary>The man who was fouled keeps (or gets back) the ball and has a moment to use it.</summary>
        public void TakeFreeBall()
        {
            stunUntil = 0f;
            knockdownUntil = 0f;
            dazeUntil = 0f;
            cantPickupUntil = 0f;
            protectedUntil = Time.time + 1.6f;
            RestoreStick();
            CancelHit();
            if (match.ball.holder != this) match.ball.Pickup(this);
            pickupTime = Time.time;
            receivedFrom = null;
        }

        public void Beaten(float secs) { beatenUntil = cantPickupUntil = Time.time + secs; }
    }
}
