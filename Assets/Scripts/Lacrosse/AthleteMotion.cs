using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Puts ChatGPT's five stick motion studies (FieldStickV3) into play: two-hand cradle, one-hand sprint cradle, feed, quick
    /// shot and full shot. The game picks the motion and the frame from what the player is doing, moves the stick along it and
    /// tells the art where the hands go. It changes only what you see: the ball still leaves from the same spot at the same time.
    /// Checks, dodges, protecting, sticks up, sidearm and between-the-legs keep their own poses.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        const float SprintOn = 6.0f, SprintOff = 5.4f;   // carrying: one-hand cradle above this speed, back to two hands below this
        const float FeedSpeed = 1.2f;                    // with the ball and about standing still: the feeding position
        const float FullWindFirst = 16f, FullWindTop = 40f, FullAimTop = 47f; // source frames of the charged wind-up
        const float QuickWindTop = 19f;                  // and of the quick one
        const float FullFollow = 0.6f, QuickFollow = 0.45f; // seconds of follow-through after the ball is gone

        FieldStickV3 study;
        FieldStickV3.Move studyMove;
        float studyFrame, aimSince = -1f;
        bool studyOn;            // the stick is showing a study this frame
        bool sprintCarry;
        float studyReleaseAt = -9f;
        FieldStickV3.Move studyReleaseMove;

        /// <summary>A throw just left the stick: follow it through with the matching motion. Call before the shot's release type is cleared.</summary>
        void NoteRelease(Ball.ThrowKind kind)
        {
            if (kind == Ball.ThrowKind.Shot && (release == ShotRelease.Sidearm || release == ShotRelease.BetweenLegs)) return;
            studyReleaseAt = Time.time;
            studyReleaseMove = kind == Ball.ThrowKind.Shot && !shotQuick && isControlled ? FieldStickV3.Move.Full : FieldStickV3.Move.Quick;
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
            sprintCarry = sprintCarry ? speed > SprintOff : speed > SprintOn;
            studyMove = sprintCarry ? FieldStickV3.Move.Sprint : speed < FeedSpeed ? FieldStickV3.Move.Feed : FieldStickV3.Move.Cradle;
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
            c = s.pocket - d * RigPocket.magnitude;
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
            if (!studyOn || study == null) return;
            bool right = stickRig.localScale.x > 0f;
            FieldStickV3.Sample s;
            if (study.TrySample(studyMove, studyFrame, right, out s)) study.Present(s);
        }
    }
}
