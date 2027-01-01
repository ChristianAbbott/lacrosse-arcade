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
        const float StickFast = 17f, StickForce = 330f; // the head of his stick on the way to a save: top speed (m/s) and how hard he can move it (m/s per second)
        const float GuardPull = 9f;             // how quickly the stick comes back to the guard (higher = quicker)
        const float GoSooner = 0.05f, GoShare = 1.7f; // he waits, then goes this long (s) before he has to, plus this many times the trip at top speed
        const float WaitShare = 0.18f;          // how much of the way the stick drifts while he waits
        const float PunchOut = 2.2f;            // m/s: how fast the stick is going out at the ball as they meet
        const float GivePush = 0.09f, GiveFar = 0.009f, GivePull = 22f; // the stick goes back with a caught ball: share of its speed, how far (s of its flight), how firmly he stops it

        const float ReadSoonest = 0.13f, ReadLatest = 0.26f; // seconds after a shot is let go before he has read where it goes, picked per shot
        const float StepSoonest = 0.06f, StepLatest = 0.12f; // ...but he steps toward it, stick on its way, this soon
        const float StepLow = 0.8f, StepHigh = 0.4f; // the most of the way the stick goes before he has read it: for a shot at his feet, and for one over his shoulder
        const float StepLeast = 0.62f;          // ...the least, as a share of that, picked per shot
        const float StepStick = 0.85f;          // ...and this share of it on the stick side, where it has less far to go
        const float StickSideMiss = 0.55f, OffSideMiss = 1.4f; // how far off his read is: tight on the stick side, loose across the body
        const float DropDrive = 1.8f;           // stick speed on the way down to a low shot, against any other way
        const float BounceDropSoonest = 0.22f, BounceDropLatest = 0.26f; // seconds after a bounce shot is let go before the stick starts down to the grass, picked per shot
        const float BounceReadExtra = 0.12f;    // extra seconds before he reads which side it comes up on

        // which save shows, by the height the shot crosses him (metres)
        const float LowSaveHeight = 0.75f, HighSaveHeight = 1.45f, FiveHoleHeight = 1.1f;

        const float MaskClear = 0.5f;           // m: the farthest out in front the stick goes to get round his mask
        const float ClearOut = 7f, ClearIn = 2.5f; // m/s: how fast it goes out there, and comes back
        static readonly Vector3 MaskMiddle = new Vector3(0f, 1.78f, 0.14f), MaskSize = new Vector3(0.42f, 0.47f, 0.5f); // his helmet, standing: middle and half size
        const float CatchReach = 0.18f;         // s: after a catch the stick gives with the ball this long, then comes up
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
        const float CradleTurn = 24f, CradleBeat = 8f, CradleSway = 0.045f; // the two-hand cradle: degrees round the shaft, speed, metres side to side
        const float CradleIn = 0.35f;           // s it takes to get going

        const float SaveSink = 0.38f, SaveRise = 0.12f; // m: how far he sinks into his knees for a low shot, and comes up on his toes for one under the bar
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
        const float HandsHighest = 1.22f;       // m: as high as his hands go when the head of the stick is below them
        static readonly Quaternion RigUpright = Quaternion.Euler(-55f, 0f, 0f); // undoes the lean the stick is built with

        Vector3 gHands = GuardHands;            // where his hands hold the stick
        float gSwing, gTilt;                    // the shaft: degrees round from straight up (+ = down the stick side), and tipped forward
        float lowSide = 1f; int lowThrow = -1;  // which way round the head goes for a low shot (+ = the stick side), and for which shot
        float gClear;                           // how far the stick is held out in front on its way back
        Vector3 gHandsV; float gSwingV, gTiltV; // how fast each of them is going
        float meetIn;                           // seconds until the ball is where he wants to meet it
        bool goNow;                             // no reason to wait: a loose ball, or a bounce shot he has to be down for
        bool gDriving; int gDriveThrow = -1;    // he has gone for this shot: no more waiting
        float gFar;                             // how far the head of the stick is from the guard (m)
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
            if (guardLost)
            {
                guardLost = false;
                gHands = stickC;
                gSwing = Mathf.Atan2(stickD.x, stickD.y) * Mathf.Rad2Deg;
                gTilt = Mathf.Asin(Mathf.Clamp(stickD.z, -1f, 1f)) * Mathf.Rad2Deg;
                gHandsV = Vector3.zero;
                gSwingV = gTiltV = 0f;
            }

            Vector3 hands = guard;
            float swing = 0f, tilt = GuardTilt;
            bool meeting = !goalieStickActive && HasBall && Time.time - pickupTime < CatchReach;
            if (goalieStickActive)
            {
                AimStick(Mirror(facingRoot.InverseTransformPoint(goalieStickTarget), sgn), goalieStickTarget.y, out hands, out swing, out tilt);
                DriveStick(hands, swing, tilt, dt);
            }
            else
            {
                gDriving = false;
                float pull = meeting ? GivePull : GuardPull * (1f - 0.5f * Mathf.Max(lowSave.Now, Mathf.Abs(sideSave.Now))); // the stick comes up with the body
                if (meeting) { hands = giveHands; swing = giveSwing; tilt = giveTilt; } // it rides back with the ball, then comes up
                EaseStick(hands, swing, tilt, pull, dt);
            }
            gFar = StickApart(guard - gHands, -gSwing, GuardTilt - gTilt);

            Vector3 d = Mirror(Shaft(), sgn);
            // the face stays turned to the shooter all the way round
            Quaternion rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, d), d) * RigUpright;
            // he has it and the stick is back up: a calm cradle in both hands until he throws
            gCradle = Mathf.MoveTowards(gCradle, HasBall && Gathered ? 1f : 0f, dt / CradleIn);
            gCradleAt = gCradle > 0f ? gCradleAt + CradleBeat * dt : 0f;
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
        bool Gathered { get { return Time.time - pickupTime > CatchReach && (gFar < 0.25f || Time.time - pickupTime > 1.5f); } }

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
            meetIn = 0.16f;
            goNow = true;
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

        static Vector3 ShaftAt(float swing, float tilt) { return Quaternion.AngleAxis(-swing, Vector3.forward) * (Quaternion.AngleAxis(tilt, Vector3.right) * Vector3.up); }
        Vector3 Shaft() { return ShaftAt(gSwing, gTilt); }

        /// <summary>How to hold the stick with its pocket at this spot.</summary>
        void AimStick(Vector3 pocketAt, float height, out Vector3 hands, out float swing, out float tilt)
        {
            float low = Mathf.Clamp01((1.6f - pocketAt.y) / 1.2f);
            Vector3 hold = new Vector3(Mathf.Lerp(0.3f, 0.12f, low), Mathf.Lerp(1.3f, 1.05f, low), 0.42f); // hands drop and come to the middle
            Vector3 d = pocketAt - hold;
            swing = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            // the head lies along the grass rather than digging into it: the lower the ball, the flatter the shaft
            float steepest = Mathf.Min(Steepest, 180f - Mathf.Acos(Mathf.Clamp((height - 0.04f) / HeadBelowPocket, 0f, 1f)) * Mathf.Rad2Deg);
            // his hands stay under his chin: sunk into his knees, he lays the shaft flatter instead of poking the butt end at his mask
            steepest = Mathf.Min(steepest, 180f - Mathf.Acos(Mathf.Clamp((HandsHighest - pocketAt.y) / HandsToPocket, 0f, 1f)) * Mathf.Rad2Deg);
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

        /// <summary>How far the head of the stick has to go for this much change of the hands and the shaft (metres).</summary>
        static float StickApart(Vector3 hands, float swing, float tilt)
        {
            float s = swing * HeadPerDegree, t = tilt * HeadPerDegree;
            return Mathf.Sqrt(hands.sqrMagnitude + s * s + t * t);
        }

        const float HeadPerDegree = 0.9f * Mathf.Deg2Rad; // m the middle of the head moves for a degree round the hands

        /// <summary>
        /// Go and meet the ball. He holds his ground while there is time, then drives the stick so that it gets there together
        /// with the ball, pushing out at it. The stick has weight: from too far away, or read too late, it does not get there.
        /// </summary>
        void DriveStick(Vector3 hands, float swing, float tilt, float dt)
        {
            if (dt <= 0f) return;
            float rise = riseDrive, side = sideDrive;
            riseDrive = Mathf.Min(1f, riseDrive + DriveBuild * dt);
            sideDrive = Mathf.Min(1f, sideDrive + DriveBuild * dt);
            Vector3 way = (hands + ShaftAt(swing, tilt) * HandsToPocket - gHands - Shaft() * HandsToPocket).normalized;
            float up = Mathf.Max(0f, way.y), back = Mathf.Max(0f, -way.x * sideDriveFrom * HandSign);
            // the mean over the step, so the frame rate does not change how far he gets
            float lost = up * (1f - 0.5f * (rise + riseDrive)) + back * (1f - 0.5f * (side + sideDrive));
            float drive = Mathf.Clamp(1f - lost, 0.15f, 1f) * Mathf.Lerp(1f, DropDrive, -way.y);

            if (gDriveThrow != match.ball.throwId) { gDriveThrow = match.ball.throwId; gDriving = false; }
            float far = StickApart(hands - gHands, swing - gSwing, tilt - gTilt);
            if (!gDriving && !goNow && meetIn > GoSooner + GoShare * far / (StickFast * drive))
            {
                // not yet: he shows a little of where he is going and stays loaded
                Vector3 guard = GuardHands + Vector3.up * (0.1f * goalieSet);
                EaseStick(Vector3.Lerp(guard, hands, WaitShare), swing * WaitShare, Mathf.Lerp(GuardTilt, tilt, WaitShare), GuardPull, dt);
                return;
            }
            gDriving = true;

            const float Step = 0.004f;
            int n = Mathf.Max(1, Mathf.CeilToInt(dt / Step));
            float h = dt / n, most = StickForce * drive, fast = StickFast * drive;
            float punch = goalieReactAt > 0f ? PunchOut : 0f; // only at a ball that is flying at him
            for (int i = 0; i < n; i++)
            {
                // the smoothest way there in the time that is left, arriving with a push at the ball
                float left = Mathf.Max(meetIn - i * h, 0.03f), a = 6f / (left * left), b = 4f / left, c = 2f / left;
                Vector3 ah = (hands - gHands) * a - gHandsV * b - Vector3.forward * (meetIn > i * h ? punch * c : 0f);
                float asw = (swing - gSwing) * a - gSwingV * b, at = (tilt - gTilt) * a - gTiltV * b;
                float cut = Mathf.Min(1f, most / Mathf.Max(StickApart(ah, asw, at), 1e-4f));
                gHandsV += ah * (cut * h); gSwingV += asw * cut * h; gTiltV += at * cut * h;
                cut = Mathf.Min(1f, fast / Mathf.Max(StickApart(gHandsV, gSwingV, gTiltV), 1e-4f));
                gHandsV *= cut; gSwingV *= cut; gTiltV *= cut;
                gHands += gHandsV * h; gSwing += gSwingV * h; gTilt += gTiltV * h;
            }
        }

        /// <summary>Bring the stick there softly, carrying on from however it is moving now.</summary>
        void EaseStick(Vector3 hands, float swing, float tilt, float pull, float dt)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.004f));
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                gHandsV += ((hands - gHands) * (pull * pull) - gHandsV * (2f * pull)) * h;
                gSwingV += ((swing - gSwing) * (pull * pull) - gSwingV * (2f * pull)) * h;
                gTiltV += ((tilt - gTilt) * (pull * pull) - gTiltV * (2f * pull)) * h;
                gHands += gHandsV * h; gSwing += gSwingV * h; gTilt += gTiltV * h;
            }
        }

        Vector3 giveHands; float giveSwing, giveTilt;

        /// <summary>He has just caught it: the ball takes the stick back with it a little way.</summary>
        void GiveWithBall(Vector3 going)
        {
            Vector3 back = Mirror(facingRoot.InverseTransformDirection(going), HandSign);
            gHandsV = Vector3.ClampMagnitude(gHandsV, 2f) + back * GivePush;
            gSwingV *= 0.35f;
            gTiltV *= 0.35f;
            giveHands = gHands + Vector3.ClampMagnitude(back * GiveFar, 0.2f);
            giveHands.z = Mathf.Max(giveHands.z, 0.42f);
            giveSwing = gSwing;
            giveTilt = gTilt;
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
            meetIn = 0.16f;
            goNow = true;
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
            Vector3 guard = GuardHands + Vector3.up * (0.1f * goalieSet - SquatDeep * Squat) + GuardShaft * HandsToPocket;
            Vector3 from = Pos + yawRot * Mirror(guard, rightHanded ? 1f : -1f); // level, without his lean, or the lean would feed itself
            float share = Mathf.Lerp(StepHigh, StepLow, Mathf.InverseLerp(HighSaveHeight + 0.2f, LowSaveHeight, cross.y));
            Vector3 right = yawRot * Vector3.right;
            bool dom = Vector3.Dot(cross - Pos, right) > 0f == rightHanded;
            share *= dom ? goalieStepShare * StepStick : goalieStepShare;
            Vector3 guess = cross - yawRot * Vector3.forward * HeadMouth + right * (goalieNoiseStickX * (dom ? StickSideMiss : OffSideMiss)) + Vector3.up * goalieNoiseStickY;
            guess.y = Mathf.Max(guess.y, 0.2f);
            goalieStickTarget = Vector3.Lerp(from, guess, share);
            meetIn = Mathf.Max(tc, 0.14f);
            goNow = cross.y < FiveHoleHeight; // a low one: down at once, the stick has the farthest to go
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
            gDriving = false;
            saveSide = saveLow = 0f;
            if (saveArt != null) saveArt.Cancel();
        }
    }
}
