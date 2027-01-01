using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Passes, and the fallback if the V4.1 art is missing (see AthleteCarryShoot.cs, which has the carries and shots).
    /// Puts ChatGPT's five stick motion studies (FieldStickV3) into play: two-hand cradle, one-hand sprint cradle, feed, quick
    /// shot and full shot. The game picks the motion and the frame from what the player is doing, moves the stick along it and
    /// tells the art where the hands go. It changes only what you see: the ball still leaves from the same spot at the same time.
    /// Checks, dodges, protecting, sticks up, sidearm and between-the-legs keep their own poses.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        const float StillBelow = 1.2f, FastAbove = 5.2f; // carrying: regular cradle below and above these, the high cradle between
        const float FullWindFirst = 16f, FullWindTop = 40f, FullAimTop = 47f; // source frames of the charged wind-up
        const float QuickWindTop = 19f;                  // and of the quick one
        const float FullFollow = 0.6f, QuickFollow = 0.45f; // seconds of follow-through after the ball is gone
        const float ReleaseBlend = 0.14f;                // the pocket starts from where the ball left and eases back onto the study
        const float GuideSecs = 0.18f;                   // the free hand leaving the stick, or coming back to it

        FieldStickV3 study;
        FieldStickV3.Move studyMove;
        float studyFrame, aimSince = -1f;
        bool studyOn;            // the stick is showing a study this frame
        float studyReleaseAt = -9f;
        FieldStickV3.Move studyReleaseMove;
        Vector3 studyReleaseSpot;   // where the ball left from, in the stick's right-hand body terms
        float guideOut;             // 0 = both hands on the stick, 1 = bottom hand free
        int guideFrame = -1;

        /// <summary>The stick head is whipping through a throw right now (see StickSwoosh).</summary>
        internal bool WhippingStick
        {
            get
            {
                if (!hasStick || Stunned) return false;
                if (Time.time - lastReleaseAt < 0.14f) return true;
                return HasBall && (pendingThrow || shotPhase == ShotPhase.Aiming) && ShotLeavesIn < 0.09f;
            }
        }

        /// <summary>A throw just left the stick: follow it through with the matching motion. Call before the shot's release type is cleared.</summary>
        void NoteRelease(Ball.ThrowKind kind)
        {
            if (kind == Ball.ThrowKind.Shot && (release == ShotRelease.Sidearm || release == ShotRelease.BetweenLegs)) return;
            if (kind == Ball.ThrowKind.Shot && carryShoot != null && !isGoalie) { FollowV41(shotQuick || !isControlled); return; }
            if (kind == Ball.ThrowKind.Pass && carryShoot != null && !isGoalie) { FollowV41(true, true); return; }
            shotFollows = false;
            studyReleaseAt = Time.time;
            SnapStickToBall();
            studyReleaseMove = kind == Ball.ThrowKind.Shot && !shotQuick && isControlled ? FieldStickV3.Move.Full : FieldStickV3.Move.Quick;
        }

        /// <summary>The ball has just been put at its release spot: put the stick head there in this same frame, not the next.</summary>
        void SnapStickToBall()
        {
            if (isGoalie) return;
            Vector3 at = facingRoot.InverseTransformPoint(match.ball.transform.position);
            at.x *= handT >= 0f ? 1f : -1f;          // the stick's own right-hand terms
            studyReleaseSpot = at;
            Vector3 c, d;
            float roll, rate;
            if (!StudyPose(0f, out c, out d, out roll, out rate)) return;
            stickC = at - d * RigPocket.magnitude;
            stickD = d;
            stickRoll = roll;
            ApplyStick();
            PresentStudy();
        }

        /// <summary>Pick the motion for this frame. False = none fits, keep the game's own pose.</summary>
        bool PickStudy(float speed, out float rate)
        {
            rate = 20f;
            if (isGoalie || drawSet || !hasStick || Stunned) return false;
            float t = Time.time - checkStartAt;
            if (t >= 0f && t < 0.28f) return false;

            if (shotPhase != ShotPhase.None)
            {
                if (release == ShotRelease.Sidearm || release == ShotRelease.BetweenLegs) return false;
                if (shotPhase == ShotPhase.Winding)
                {
                    aimSince = -1f;
                    studyMove = FieldStickV3.Move.Full;
                    studyFrame = Mathf.Lerp(FullWindFirst, FullWindTop, charge);
                    return true;
                }
                if (aimSince < 0f) aimSince = Time.time;
                float aimed = (Time.time - aimSince) * 60f;
                if (shotQuick) { studyMove = FieldStickV3.Move.Quick; studyFrame = Mathf.Min(QuickWindTop, aimed * 2.3f); rate = 40f; }
                else { studyMove = FieldStickV3.Move.Full; studyFrame = Mathf.Min(FullAimTop, FullWindTop + aimed * 0.5f); }
                return true;
            }
            aimSince = -1f;

            if (pendingThrow)
            {
                if (pKind == Ball.ThrowKind.Pass) { studyMove = FieldStickV3.Move.Feed; studyFrame = 0f; rate = 40f; }
                else { studyMove = FieldStickV3.Move.Quick; studyFrame = QuickWindTop; rate = 40f; }
                return true;
            }

            float since = Time.time - studyReleaseAt;
            bool full = studyReleaseMove == FieldStickV3.Move.Full;
            if (since < (full ? FullFollow : QuickFollow) && pickupTime < studyReleaseAt)
            {
                studyMove = studyReleaseMove;
                studyFrame = (full ? 52f : 22f) + since * 60f; // the release frame is the moment the ball left
                rate = 45f;
                return true;
            }

            if (!HasBall || stance || sticksUp || DragShowing || FaceDodging || Spinning || Time.time < pressuredUntil) return false;
            if (Time.time - pickupTime < 0.18f) return false; // the give with the catch
            // one hand only while the sprint button is down; at a middling pace the game's own high cradle
            if (!Sprinting && speed > StillBelow && speed < FastAbove) return false;
            studyMove = Sprinting ? FieldStickV3.Move.Sprint : FieldStickV3.Move.Cradle;
            studyFrame = (Time.time + index * 0.11f) * 60f; // the carries loop
            rate = 16f;
            return true;
        }

        /// <summary>The stick pose of the chosen motion, in the stick's own right-hand terms (ApplyStick mirrors it for a lefty).</summary>
        bool StudyPose(float speed, out Vector3 c, out Vector3 d, out float roll, out float rate)
        {
            c = d = Vector3.zero;
            roll = 0f;
            studyOn = false;
            if (!PickStudy(speed, out rate)) return false;
            if (study == null) study = facingRoot.GetComponentInChildren<FieldStickV3>();
            FieldStickV3.Sample s;
            if (study == null || !study.TrySample(studyMove, studyFrame, true, out s)) return false;
            d = s.shaft;
            Vector3 pocketAt = s.pocket;
            float since = Time.time - studyReleaseAt;
            if (since < ReleaseBlend && pickupTime < studyReleaseAt && shotPhase == ShotPhase.None && !pendingThrow)
            {
                // the ball left from here: put the pocket there at that moment, then ease back onto the study
                pocketAt = Vector3.Lerp(studyReleaseSpot, pocketAt, since / ReleaseBlend);
                if (since <= 0f) rate = 1000f;
            }
            c = pocketAt - d * RigPocket.magnitude;
            Vector3 face = Quaternion.FromToRotation(RigShaft, d) * RigFace;
            roll = Vector3.SignedAngle(face, Vector3.ProjectOnPlane(s.face, d), d);
            if (Mathf.Abs(roll) > 90f) roll -= 180f * Mathf.Sign(roll); // either side of the head will do
            studyOn = true;
            return true;
        }

        static readonly Vector3 RigPocket = new Vector3(0f, 0.43f, 0.61f);    // pocket from the middle of the shaft
        static readonly Vector3 RigFace = new Vector3(0f, -0.819f, 0.574f);   // the way the head's flat side looks

        /// <summary>Tell the art which hands go where. Every frame, or it falls back to its plain two-hand grip.</summary>
        void PresentStudy()
        {
            if (Out) { PresentBoxIdle(); return; }
            ShowGrab();
            PresentCarryShoot();
            PresentDefense();
            if (PresentFaceoff() | PresentScoop()) { guideOut = 0f; return; }
            if (v41On || defenseOn) { guideOut = 0f; return; }
            // the free hand travels off the stick and back instead of jumping
            bool mayFree = HasBall && !charging && shotPhase == ShotPhase.None;
            if (guideFrame != Time.frameCount)
            {
                guideFrame = Time.frameCount;
                bool wantFree = studyOn && studyMove == FieldStickV3.Move.Sprint;
                guideOut = mayFree ? Mathf.MoveTowards(guideOut, wantFree ? 1f : 0f, Time.deltaTime / GuideSecs) : 0f;
            }
            bool free = guideOut > 0f && mayFree;
            if (study == null || (!studyOn && !free)) return;

            bool right = stickRig.localScale.x > 0f;
            FieldStickV3.Sample s;
            if (!free) { if (study.TrySample(studyMove, studyFrame, right, out s)) study.Present(s); return; }
            if (!study.TrySample(FieldStickV3.Move.Sprint, (Time.time + index * 0.11f) * 60f, right, out s)) return;

            float k = Mathf.SmoothStep(0f, 1f, guideOut);
            Vector3 forward = facingRoot.forward;
            forward.y = 0f;
            if (k < 1f && forward.sqrMagnitude > 0.001f)
            {
                Vector3 shaft = (stickRig.rotation * RigShaft).normalized;
                Vector3 grip = Quaternion.Inverse(Quaternion.LookRotation(forward)) * (pocket.position - shaft * GuideGripDepth - transform.position);
                Vector3 wrist = s.guideWrist - s.guide;
                s.guide = Vector3.Lerp(grip, s.guide, k);
                s.guideWrist = Vector3.Lerp(grip + wrist, s.guideWrist, k);
                s.guideElbow = Vector3.Lerp((grip + s.guideElbow) * 0.5f, s.guideElbow, k);
            }
            study.Present(s);
        }

        const float GuideGripDepth = 1.05f;   // pocket to the bottom hand, as the art holds it
    }
}
