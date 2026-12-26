using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// What a save costs the keeper. Every save commits his body: how low he dropped and how far he went sideways. That
    /// commitment fades as he gets back up, and until it has gone he is slower to drive the stick the other way (up after a
    /// low save, or back across after a lunge). It only changes how fast the stick and feet get going: the read, what counts
    /// as a catch, the ball and the scoring are the same as for any other shot, and a keeper who has recovered pays nothing.
    /// Also tells the art (GoalieSaveV1) which save to show and how it ended. The art never feeds back into any of this.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        const float RecoverSecs = 1.8f;        // back to ready after a full-stretch save...
        const float ShallowRecover = 0.4f;      // ...and this share of it after a tiny one
        const float CatchRecover = 1.45f, DeflectRecover = 1.18f, MissRecover = 0.83f; // recovery speed by outcome
        const float RecoverHold = 0.06f;        // share of the recovery spent planted before he starts to come up
        const float RiseCost = 0.95f;           // stick speed lost at first when he has to go up from a full drop
        const float ReverseCost = 0.75f;        // the same for coming back across from a full lunge
        const float OffSideCost = 1.2f, StickSideCost = 0.9f; // coming back across the body is harder than to the stick side
        const float MomentumCost = 0.3f;        // extra for feet still sliding the wrong way
        const float DriveBuild = 1.6f;          // how fast he gets that speed back once he is moving (share per second)
        const float FootingCost = 0.5f;         // foot acceleration lost when pushing back off a full lunge
        const float GuardReturn = 4f, StickReach = 13f; // stick speed back to the guard, and to a shot (m/s)

        const float ReadSoonest = 0.19f, ReadLatest = 0.39f; // seconds after a shot is let go before he has read where it goes, picked per shot
        const float StepSoonest = 0.07f, StepLatest = 0.16f; // ...but he steps toward it, stick on its way, this soon
        const float StepLow = 0.95f, StepHigh = 0.5f; // the most of the way the stick goes before he has read it: for a shot at his feet, and for one over his shoulder
        const float StepLeast = 0.62f;          // ...the least, as a share of that, picked per shot
        const float StepStick = 0.85f;          // ...and this share of it on the stick side, where it has less far to go
        const float StepSure = 0.55f;           // ...but never less than this: only the head of the stick stops a ball, so half way there is nowhere
        const float StickSideMiss = 0.55f, OffSideMiss = 1.4f; // how far off his read is: tight on the stick side, loose across the body
        const float DropDrive = 1.8f;           // stick speed on the way down to a low shot, against any other way
        const float BounceDropSoonest = 0.22f, BounceDropLatest = 0.26f; // seconds after a bounce shot is let go before the stick starts down to the grass, picked per shot
        const float BounceReadExtra = 0.12f;    // extra seconds before he reads which side it comes up on

        // which save shows, by the height the shot crosses him (metres)
        const float LowSaveHeight = 0.75f, HighSaveHeight = 1.45f, FiveHoleHeight = 1.1f;

        const float ReachIn = 0.05f, ReachOut = 0.02f;  // s: the stick gathers speed, and slows into the spot, over about this long
        const float MaskClear = 0.5f;           // m: the farthest out in front the stick goes to get round his mask
        const float ClearOut = 7f, ClearIn = 2.5f; // m/s: how fast it goes out there, and comes back
        static readonly Vector3 MaskMiddle = new Vector3(0f, 1.78f, 0.14f), MaskSize = new Vector3(0.42f, 0.47f, 0.5f); // his helmet, standing: middle and half size
        const float CatchReach = 0.16f;         // s: after a catch the stick goes on to meet the ball this long, then gives
        const float StandEase = 0.16f;          // s: how softly his spot in the goal moves with the ball
        const float SlideEase = 0.32f;          // s: the same while the other team swings the ball: a quick pass across the cage leaves him behind it
        const float SlideSecs = 0.9f;           // s after the pass is thrown that he is still catching up
        const float PipeFrom = 54f, PipeFull = 68f; // degrees off the middle: from playing the angle to hugging the pipe

        const float MeetAhead = 0.8f;           // m out in front of him where he meets a shot...
        const float MeetLeast = 0.6f;           // ...and the nearest his pocket is held to do it
        const float HeadMouth = 0.16f;           // m from the pocket out to the mouth of the head

        // a loose ball in his crease: he gets his stick down in front of it, then pushes the head through it
        const float LooseSlow = 9f;             // m/s: faster than this he leaves it alone
        const float LooseReach = 0.95f;         // m past the edge of where he may stand
        const float LooseSetUp = 1.2f, LoosePush = 0.5f; // m from the ball he stands to put the stick down, and to push through

        // from the catch to the clear
        const float ClearWind = 0.36f;          // s from the start of the wind-up to the ball leaving
        const float ClearWhip = 0.08f;          // ...the last of it the stick is coming through
        const float CradleTurn = 24f, CradlePace = 8f, CradleSway = 0.045f; // the two-hand cradle: degrees round the shaft, speed, metres side to side
        const float CradleIn = 0.35f;           // s it takes to get going

        const float SaveTurn = 45f;             // how far he may turn from square toward a save (degrees)

        /// <summary>One direction of commitment: how far he went, which throw made him, and how much of the recovery is done.</summary>
        struct Commitment
        {
            public float peak;      // 0..1 (sideways: -1 = his left, +1 = his right)
            public int throwId;
            float done;             // 0..1 of the recovery

            public float Now
            {
                get { return done >= 1f ? 0f : peak * (1f - Mathf.SmoothStep(0f, 1f, (done - RecoverHold) / (1f - RecoverHold))); }
            }

            /// <summary>He is this far into a save right now. Only counts if it is further than what is left of the last one.</summary>
            public void Reach(float to, int id)
            {
                if (Mathf.Abs(to) < 0.02f || Mathf.Abs(to) < Mathf.Abs(Now)) return;
                peak = to;
                throwId = id;
                done = 0f;
            }

            public void Recover(float dt, float speed)
            {
                if (done >= 1f) return;
                done += dt * speed / (RecoverSecs * Mathf.Lerp(ShallowRecover, 1f, Mathf.Abs(peak)));
            }

            public void Clear() { peak = 0f; done = 1f; }
        }

        Commitment lowSave, sideSave;
        float recoverSpeed = 1f;
        float riseDrive = 1f, sideDrive = 1f, sideDriveFrom; // 1 = full stick speed; sideDriveFrom = the side he is coming back from
        int driveThrow = -1;    // the shot he is moving for
        int commitThrow = -1;   // the last shot he went for
        bool saveOpen;          // ...and its outcome is still to come
        bool saveTouched;
        GoalieSaveV1 saveArt;

        /// <summary>Commitment left from an earlier shot. The shot he is playing now never counts against itself, however it hops.</summary>
        float PriorLow { get { return lowSave.throwId != match.ball.throwId ? lowSave.Now : 0f; } }
        float PriorSide { get { return sideSave.throwId != match.ball.throwId ? sideSave.Now : 0f; } }

        /// <summary>He has started to move for this shot: work out what the last save costs him, once, from where his body is now.</summary>
        void StartDrive(int throwId)
        {
            driveThrow = throwId;
            float low = PriorLow, side = PriorSide;
            riseDrive = 1f - RiseCost * low;

            float left = Mathf.Max(low, Mathf.Abs(side)); // nothing left of the last save: no cost, whatever his feet are doing
            sideDriveFrom = Mathf.Abs(side) > 0.02f ? Mathf.Sign(side) : 0f;
            float slide = Mathf.Clamp01(Vector3.Dot(velocity, facingRoot.right) * sideDriveFrom / 6.2f);
            float load = Mathf.Abs(side) + MomentumCost * slide * Mathf.Clamp01(left * 2f);
            // he comes back the other way: from his right means going left
            bool toStick = sideDriveFrom < 0f == rightHanded;
            load *= toStick ? StickSideCost : OffSideCost;
            sideDrive = 1f - ReverseCost * Mathf.Clamp01(load);
        }

        // ---------------------------------------------------------------- the stick

        // Body space, with x toward his stick side. The guard is the stick straight up over the stick-side shoulder, face flat to the shooter.
        const float HandsToPocket = 0.746f;     // middle of the two hands to the middle of the head, along the shaft
        const float HeadBelowPocket = 0.45f;    // how far the head goes on past that
        static readonly Vector3 GuardHands = new Vector3(0.46f, 1.28f, 0.48f);
        const float GuardTilt = 10f;            // degrees the head tips to the shooter, off his mask
        const float Steepest = 128f;            // degrees round the shaft may go: past this the butt end would come up into his mask
        static readonly Quaternion RigUpright = Quaternion.Euler(-55f, 0f, 0f); // undoes the lean the stick is built with

        Vector3 gOff;                           // the pocket's reach away from the guard
        Vector3 gHands = GuardHands;            // where his hands hold the stick
        float gSwing, gTilt;                    // the shaft: degrees round from straight up (+ = down the stick side), and tipped forward
        float lowSide = 1f; int lowThrow = -1;  // which way round the head goes for a low shot (+ = the stick side), and for which shot
        float gClear;                           // how far the stick is held out in front on its way back
        float gSpeed;                           // how fast the pocket is going (m/s)
        Vector3 catchSpot;                      // where the ball was when he caught it
        Vector3 standAt, standVel; bool standSet; // his spot in the goal, eased
        float shownSide, shownLow, shownSideVel, shownLowVel; // the lean and drop you see
        bool guardLost = true;                  // the stick was somewhere else (a clear, a restart): pick it up from there

        /// <summary>
        /// The keeper's stick. His hands stay in front of his body and the head swings to the ball: down and out for a low shot,
        /// across for the off side, up for a high one. The pocket ends up on the save target; hands and swing get there with it.
        /// </summary>
        void GoalieStick(float dt)
        {
            float sgn = handT >= 0f ? 1f : -1f;
            Vector3 guard = GuardHands + Vector3.up * (0.1f * goalieSet);
            Vector3 guardPocket = guard + GuardShaft * HandsToPocket;
            if (guardLost)
            {
                guardLost = false;
                gHands = stickC;
                gSwing = Mathf.Atan2(stickD.x, stickD.y) * Mathf.Rad2Deg;
                gTilt = Mathf.Asin(Mathf.Clamp(stickD.z, -1f, 1f)) * Mathf.Rad2Deg;
                gOff = Mirror(gHands + Shaft() * HandsToPocket - guardPocket, sgn);
            }

            Vector3 hands = guard, want = Vector3.zero;
            float swing = 0f, tilt = GuardTilt;
            bool meeting = !goalieStickActive && HasBall && Time.time - pickupTime < CatchReach;
            if (goalieStickActive || meeting)
            {
                Vector3 spot = goalieStickActive ? goalieStickTarget : catchSpot;
                Vector3 pocketAt = Mirror(facingRoot.InverseTransformPoint(spot), sgn);
                want = Mirror(pocketAt - guardPocket, sgn);
                AimStick(pocketAt, spot.y, out hands, out swing, out tilt);
            }
            bool smother = meeting && catchSpot.y < LowSaveHeight; // a low one he keeps down on the grass for a moment
            if (smother) want = gOff;
            float before = (want - gOff).magnitude;
            ReachStick(want, dt);
            // hands and swing cover the same share of their way as the pocket does, so all of it arrives together
            float share = before > 0.001f ? 1f - (want - gOff).magnitude / before : smother ? 0f : 1f - Mathf.Exp(-14f * dt);
            gHands = Vector3.Lerp(gHands, hands, share);
            gSwing = Mathf.Lerp(gSwing, swing, share);
            gTilt = Mathf.Lerp(gTilt, tilt, share);

            Vector3 d = Mirror(Shaft(), sgn);
            // the face stays turned to the shooter all the way round
            Quaternion rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, d), d) * RigUpright;
            // he has it and the stick is back up: a calm cradle in both hands until he throws
            gCradle = Mathf.MoveTowards(gCradle, HasBall && Gathered ? 1f : 0f, dt / CradleIn);
            gCradleAt = gCradle > 0f ? gCradleAt + CradlePace * dt : 0f;
            float rock = Mathf.Sin(gCradleAt) * gCradle;
            rot = Quaternion.AngleAxis(rock * CradleTurn * sgn, d) * rot;
            stickRig.localRotation = rot;
            // on the way across, there and back, he carries the stick round in front of his mask, not through it
            Vector3 centre = Mirror(gHands, sgn) + Vector3.right * (rock * CradleSway * sgn);
            float clear = MaskRoom(centre, rot);
            gClear = clear > gClear ? Mathf.MoveTowards(gClear, clear, ClearOut * dt) : Mathf.MoveTowards(gClear, clear, ClearIn * dt);
            stickRig.localPosition = (centre + Vector3.forward * gClear) - rot * Vector3.Scale(stickRig.localScale, RigCentre);
            SyncStick();
        }

        float gCradle, gCradleAt;

        /// <summary>He has the ball and has brought the stick back up from the save.</summary>
        bool Gathered { get { return Time.time - pickupTime > CatchReach && (gOff.magnitude < 0.2f || Time.time - pickupTime > 1.5f); } }

        /// <summary>A slow ball lies or rolls where he can get at it: stick down in front of it, then through it. False = leave it.</summary>
        bool GoForLoose(Ball b, Vector3 gc, Vector3 inward, out Vector3 move)
        {
            move = Vector3.zero;
            if (b.holder != null || !hasStick || match.Recouping || match.AwardActive && match.ballAward != this || Time.time < cantPickupUntil) return false;
            Vector3 v = b.Velocity, at = b.transform.position + v * 0.1f;
            if (v.magnitude > LooseSlow || at.y > 1.1f) return false;
            if (b.lastKind == Ball.ThrowKind.Pass && !b.grounded) return false; // somebody else's pass
            at.y = 0f;
            Vector3 off = at - gc;
            off.y = 0f;
            float most = LacrosseMatch.CreaseR - 0.4f;
            if (Vector3.Dot(off, inward) < -0.5f || off.magnitude > most + LooseReach) return false;
            if (off.magnitude > LacrosseMatch.CreaseR) // out there others may play it: only if it is his
                foreach (var o in match.athletes)
                    if (o != this && !o.Out && !o.Stunned && (o.Pos - at).magnitude < (Pos - at).magnitude) return false;

            Vector3 back = Pos - at;
            back.y = 0f;
            float far = back.magnitude;
            back = far > 0.05f ? back / far : -inward;
            facing = -back;
            if (driveThrow != b.throwId) StartDrive(b.throwId);
            Vector3 spot = facingRoot.InverseTransformPoint(new Vector3(at.x, 0.24f, at.z));
            spot.x = Mathf.Clamp(spot.x, -0.6f, 0.6f);
            spot.z = MeetLeast;
            goalieStickTarget = facingRoot.TransformPoint(spot);
            goalieStickTarget.y = 0.24f;
            goalieStickActive = true;
            bool down = Mathf.Abs(pocket.position.y - 0.24f) < 0.15f && Vector3.Dot(facingRoot.forward, -back) > 0.9f;
            bool behindIt = facingRoot.InverseTransformPoint(at).z > MeetLeast + HeadMouth;
            float stand = down && behindIt ? LoosePush : LooseSetUp;
            // the nearest side of the ball where he is allowed to stand
            Vector3 best = at + back * stand;
            for (int i = 0; i < 13; i++)
            {
                Vector3 p = at + Quaternion.AngleAxis(((i & 1) == 0 ? 1f : -1f) * 15f * ((i + 1) / 2), Vector3.up) * back * stand, d = p - gc;
                if (Vector3.Dot(d, inward) < 0.5f || d.magnitude > most) continue;
                best = p;
                break;
            }
            best -= Pos;
            best.y = 0f;
            move = Vector3.ClampMagnitude(best * 2f, 1f);
            return true;
        }

        /// <summary>How far out in front the stick has to be so no part of it goes through his mask.</summary>
        float MaskRoom(Vector3 hands, Quaternion rot)
        {
            Vector3 along = rot * RigShaft, wide = rot * Vector3.right;
            float room = 0f;
            for (int i = 0; i < 14; i++)
            {
                Vector3 p;
                if (i < 6) p = hands + along * Mathf.Lerp(-0.7f, 0.4f, i / 5f); // the shaft
                else
                {
                    float a = i * Mathf.PI / 4f; // round the rim of the head
                    p = hands + along * (HandsToPocket + 0.08f + 0.36f * Mathf.Cos(a)) + wide * (0.33f * Mathf.Sin(a));
                }
                Vector3 d = p - MaskMiddle;
                float share = 1f - d.x * d.x / (MaskSize.x * MaskSize.x) - d.y * d.y / (MaskSize.y * MaskSize.y);
                if (share > 0f) room = Mathf.Max(room, MaskSize.z * Mathf.Sqrt(share) - d.z);
            }
            return Mathf.Min(room, MaskClear);
        }

        static readonly Vector3 GuardShaft = Quaternion.AngleAxis(GuardTilt, Vector3.right) * Vector3.up;

        static Vector3 Mirror(Vector3 v, float sgn) { return new Vector3(v.x * sgn, v.y, v.z); }

        Vector3 Shaft() { return Quaternion.AngleAxis(-gSwing, Vector3.forward) * Quaternion.AngleAxis(gTilt, Vector3.right) * Vector3.up; }

        /// <summary>How to hold the stick with its pocket at this spot.</summary>
        void AimStick(Vector3 pocketAt, float height, out Vector3 hands, out float swing, out float tilt)
        {
            float low = Mathf.Clamp01((1.6f - pocketAt.y) / 1.2f);
            Vector3 hold = new Vector3(Mathf.Lerp(0.3f, 0.12f, low), Mathf.Lerp(1.3f, 1.05f, low), 0.42f); // hands drop and come to the middle
            Vector3 d = pocketAt - hold;
            swing = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            // the head lies along the grass rather than digging into it: the lower the ball, the flatter the shaft
            float steepest = Mathf.Min(Steepest, 180f - Mathf.Acos(Mathf.Clamp((height - 0.04f) / HeadBelowPocket, 0f, 1f)) * Mathf.Rad2Deg);
            if (Mathf.Abs(swing) > 100f)
            {
                // down low he picks the side the head goes round once a shot, the stick side for the middle, and sticks with it
                if (lowThrow != match.ball.throwId) { lowThrow = match.ball.throwId; lowSide = pocketAt.x > -0.3f ? 1f : -1f; }
                if (swing * lowSide < 0f && Mathf.Abs(pocketAt.x) < 0.6f) swing = 180f * lowSide;
            }
            swing = Mathf.Clamp(swing, -steepest, steepest);
            tilt = Mathf.Clamp(Mathf.Atan2(d.z, 0.75f) * Mathf.Rad2Deg, 0f, 28f);
            hands = pocketAt - Quaternion.AngleAxis(-swing, Vector3.forward) * (Quaternion.AngleAxis(tilt, Vector3.right) * Vector3.up) * HandsToPocket;
        }

        /// <summary>Move the stick's reach toward the save (or back to the guard). Full speed unless he is fighting his last save.</summary>
        void ReachStick(Vector3 wantOff, float dt)
        {
            if (dt <= 0f) return;
            float speed;
            if (goalieStickActive)
            {
                float rise = riseDrive, side = sideDrive;
                riseDrive = Mathf.Min(1f, riseDrive + DriveBuild * dt);
                sideDrive = Mathf.Min(1f, sideDrive + DriveBuild * dt);
                Vector3 way = (wantOff - gOff).normalized;
                float up = Mathf.Max(0f, way.y), back = Mathf.Max(0f, -way.x * sideDriveFrom);
                // the mean over the step, so the frame rate does not change how far he gets
                float lost = up * (1f - 0.5f * (rise + riseDrive)) + back * (1f - 0.5f * (side + sideDrive));
                speed = StickReach * Mathf.Clamp(1f - lost, 0.15f, 1f) * Mathf.Lerp(1f, DropDrive, -way.y);
            }
            else speed = GuardReturn * (1f - 0.65f * Mathf.Max(lowSave.Now, Mathf.Abs(sideSave.Now))); // the stick comes up with the body
            // gather speed and slow into the spot instead of starting and stopping dead
            float left = (wantOff - gOff).magnitude, before = gSpeed;
            gSpeed = Mathf.Min(speed, gSpeed + Mathf.Max(speed, StickReach) / ReachIn * dt);
            float step = Mathf.Min(0.5f * (Mathf.Min(before, gSpeed) + gSpeed) * dt, left * (1f - Mathf.Exp(-dt / (goalieStickActive ? ReachOut : 0.12f))));
            gSpeed = step / dt;
            gOff = Vector3.MoveTowards(gOff, wantOff, step);
        }

        /// <summary>The lean and drop you see follow the save without starting and stopping dead.</summary>
        void EaseSaveBody(float dt)
        {
            if (dt <= 0f) return;
            float secs = goalieStickActive ? 0.03f : 0.12f;
            shownSide = Mathf.SmoothDamp(shownSide, saveSide, ref shownSideVel, secs, Mathf.Infinity, dt);
            shownLow = Mathf.SmoothDamp(shownLow, saveLow, ref shownLowVel, secs, Mathf.Infinity, dt);
        }

        bool Sliding
        {
            get
            {
                Ball b = match.ball;
                return b.lastKind == Ball.ThrowKind.Pass && b.lastThrower != null && b.lastThrower.team != team && Time.time - b.releasedAt < SlideSecs;
            }
        }

        /// <summary>His spot moves softly with the ball, so a pass across does not send him off in jerks.</summary>
        Vector3 EaseStand(Vector3 want)
        {
            if (!standSet || (standAt - want).sqrMagnitude > 16f) { standSet = true; standAt = want; standVel = Vector3.zero; }
            standAt = Vector3.SmoothDamp(standAt, want, ref standVel, Sliding ? SlideEase : StandEase);
            return standAt;
        }

        /// <summary>1 = sure feet. Less while he pushes back against his last lunge.</summary>
        float GoalieFooting(Vector3 desired)
        {
            float side = PriorSide;
            float against = Mathf.Max(0f, -Vector3.Dot(desired, facingRoot.right) * Mathf.Sign(side));
            return 1f - FootingCost * Mathf.Abs(side) * Mathf.Clamp01(against);
        }

        // ---------------------------------------------------------------- one save, start to finish

        float goalieDropAt, goalieStepAt, goalieStepShare;

        /// <summary>A bounce shot is on its way: the stick goes down to the grass at once, before he has read where the ball comes up.</summary>
        void DropForBounce(Ball b, Vector3 gc, Vector3 inward)
        {
            Vector3 spot = facingRoot.TransformPoint(new Vector3(0f, 0f, 0.6f)); // in front of his feet, either side still open
            spot.y = 0.35f;
            goalieStickTarget = spot;
            goalieStickActive = true;
            if (driveThrow != b.throwId) StartDrive(b.throwId);
            // the body goes down with the stick
            Vector3 cross; float tc;
            if (b.lastKind == Ball.ThrowKind.Shot && b.lastThrower != null && b.lastThrower.team != team && GoalieForecast(b, gc, inward, out cross, out tc))
                CommitToSave(b, cross, tc);
        }

        /// <summary>A shot is on its way: he steps to its side at once and starts the stick toward it, before he has read the exact spot.</summary>
        void StepToShot(Ball b, Vector3 gc, Vector3 inward)
        {
            if (b.lastKind != Ball.ThrowKind.Shot || b.lastThrower == null || b.lastThrower.team == team) return;
            Vector3 cross; float tc;
            if (!GoalieForecast(b, gc, inward, out cross, out tc)) return;
            Vector3 guard = GuardHands + Vector3.up * (0.1f * goalieSet) + GuardShaft * HandsToPocket;
            Vector3 from = Pos + yawRot * Mirror(guard, rightHanded ? 1f : -1f); // level, without his lean, or the lean would feed itself
            float share = Mathf.Lerp(StepHigh, StepLow, Mathf.InverseLerp(HighSaveHeight + 0.2f, LowSaveHeight, cross.y));
            Vector3 right = yawRot * Vector3.right;
            bool dom = Vector3.Dot(cross - Pos, right) > 0f == rightHanded;
            share *= dom ? goalieStepShare * StepStick : goalieStepShare;
            share = Mathf.Lerp(StepSure, 1f, share);
            Vector3 guess = cross - yawRot * Vector3.forward * HeadMouth + right * (goalieNoiseStickX * (dom ? StickSideMiss : OffSideMiss)) + Vector3.up * goalieNoiseStickY;
            guess.y = Mathf.Max(guess.y, 0.2f);
            goalieStickTarget = Vector3.Lerp(from, guess, share);
            goalieStickActive = true;
            if (driveThrow != b.throwId) StartDrive(b.throwId);
            CommitToSave(b, cross, tc);
        }

        /// <summary>The keeper has read this shot and goes for it. Called every frame of the save; the art is told once per shot.</summary>
        void CommitToSave(Ball b, Vector3 cross, float secsToBall)
        {
            if (commitThrow == b.throwId) return;
            commitThrow = b.throwId;
            saveOpen = true;
            saveTouched = false;
            recoverSpeed = 1f;

            if (saveArt == null || Mathf.Abs(cross.x) > FieldBuilder.GoalHalfW + 0.6f) return; // going well wide: no dive for it
            Vector3 rel = Quaternion.Inverse(yawRot) * (cross - Pos);
            float across = Mathf.Abs(rel.x), low = Mathf.Clamp01((1.35f - rel.y) / 1.1f);
            float stretch = Mathf.Lerp(0.65f, 1f, Mathf.Max(low, Mathf.Clamp01(across / 1.1f)));
            int side = across < 0.05f ? (rightHanded ? 1 : -1) : (rel.x > 0f ? 1 : -1);
            bool skips = b.bounceShot && !b.hasBounced;
            if (skips) saveArt.Begin(GoalieSaveV1.Save.Bounce, side, secsToBall, stretch);
            else if (rel.y < FiveHoleHeight && across < 0.3f) saveArt.Begin(GoalieSaveV1.Save.FiveHole, side, secsToBall, stretch);
            else if (rel.y < LowSaveHeight) saveArt.Begin(side > 0 == rightHanded ? GoalieSaveV1.Save.Low : GoalieSaveV1.Save.LowOff, side, secsToBall, stretch);
            else
            {
                bool stickSide = side > 0 == rightHanded;
                if (rel.y >= HighSaveHeight && PriorLow > 0.15f) saveArt.Begin(GoalieSaveV1.Save.Rise, side, secsToBall, 1f);
                else if (rel.y >= HighSaveHeight) saveArt.Begin(stickSide ? GoalieSaveV1.Save.HighStick : GoalieSaveV1.Save.HighOff, side, secsToBall, stretch);
                else saveArt.Begin(stickSide ? GoalieSaveV1.Save.HipStick : GoalieSaveV1.Save.HipOff, side, secsToBall, stretch);
            }
        }

        /// <summary>The ball came off the keeper (called by the ball).</summary>
        public void TouchedByShot(int throwId) { if (throwId == commitThrow) saveTouched = true; }

        void EndSave(GoalieSaveV1.Result how)
        {
            saveOpen = false;
            recoverSpeed = how == GoalieSaveV1.Result.Catch ? CatchRecover : how == GoalieSaveV1.Result.Deflection ? DeflectRecover : MissRecover;
            if (saveArt != null) saveArt.Finish(how);
        }

        /// <summary>Every frame, whistle or not: how far he is committed, how the last save ended, and getting back up from it.</summary>
        void TickSave(float dt)
        {
            Ball b = match.ball;
            if (goalieStickActive && b.throwId == commitThrow)
            {
                lowSave.Reach(Mathf.Max(0f, saveLow), b.throwId);
                sideSave.Reach(saveSide, b.throwId);
            }
            lowSave.Recover(dt, recoverSpeed);
            sideSave.Recover(dt, recoverSpeed);

            if (!saveOpen) return;
            if (!hasStick || Stunned)
            {
                saveOpen = false;
                recoverSpeed = MissRecover;
                if (saveArt != null) saveArt.Cancel();
                return;
            }
            if (b.holder == this) { EndSave(GoalieSaveV1.Result.Catch); return; }
            if (saveTouched) { EndSave(GoalieSaveV1.Result.Deflection); return; }
            Vector3 inward = team == 0 ? Vector3.forward : Vector3.back;
            bool past = Vector3.Dot(b.transform.position - Pos, inward) < -0.3f;
            if (past || b.throwId != commitThrow || b.holder != null || match.phase != LacrosseMatch.Phase.Playing) EndSave(GoalieSaveV1.Result.Miss);
        }

        /// <summary>A whistle, a restart or a new line-up: he starts fresh.</summary>
        void ResetSave()
        {
            lowSave.Clear();
            sideSave.Clear();
            recoverSpeed = riseDrive = sideDrive = 1f;
            driveThrow = commitThrow = -1;
            saveOpen = saveTouched = false;
            goalieStickActive = false;
            goalieReactAt = 0f;
            standSet = false;
            gSpeed = 0f;
            saveSide = saveLow = 0f;
            if (saveArt != null) saveArt.Cancel();
        }
    }
}
