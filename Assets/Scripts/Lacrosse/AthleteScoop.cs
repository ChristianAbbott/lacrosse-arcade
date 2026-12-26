using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Ground balls. A field player wins one only when the head of his stick gets to it: he lowers the stick (Ground Ball Scoop
    /// V4) so that it arrives with the ball, the ball rolls up the head into the pocket, and he comes up into his cradle. Nothing
    /// pulls the ball to him. The scoop always uses the hand he has the stick in; it never changes hands. A lefty gets the whole
    /// thing mirrored. Balls out of the air are still caught in TryPickup, and the goalie keeps his own rule there.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        const float LowBall = 0.45f, CatchAgainAt = 0.9f; // metres up: the stick reaches down for a loose ball below this; above it, it is caught
        const float KnockedLoose = 0.1f;                  // seconds a ball that is knocked loose can't be caught: it has to clear the sticks
        const float LongestDown = 0.7f;                   // seconds the stick may take to reach the ball
        const float SetBelow = 3.5f;                   // m/s: slower than this he sets his feet for a ball at his feet
        const float SetBallBelow = 7f;                    // m/s: ... and the ball may be moving this fast: he turns with it
        const float PoseTurn = 55f, PoseTurnRate = 420f;  // how far and how fast hips and chest turn to it on the run, degrees
        const float HandsOut = 0.2f, HandsIn = 0.55f;      // metres the hands go further out, or stay nearer, than the clip
        const float SideStep = 2.2f;                      // m/s: on the run his path bends this much to bring the ball to his stick side
        const float GrassTop = 0.105f;                    // metres up: the head never goes lower
        const float StepOut = 0.5f, StepSpeed = 3.5f;     // a set player steps this far up to a ball, and this fast (m/s)
        const float HeadReach = 0.3f;                     // from the middle of the head to the middle of the ball: they touch
        const float Rake = 0.65f;                         // m: the head and throat of the stick, back toward him from the mouth: a ball under it counts
        const float HeadDrag = 0.35f;                    // the head stays on the grass this long if the ball is not there yet
        const float ScoopAgain = 0.2f;                    // after a miss
        const float BobbleChance = 0.08f;                 // how often the head gets to it and pushes it on instead
        const float BobbleAgain = 0.45f;                  // seconds before he can try again after that
        const float BobblePush = 4f, BobblePop = 1.2f;    // m/s the ball is pushed on, and up
        const float LiftMost = 0.65f;                     // metres the hands come up for a ball still in the air
        const float ScoopPace = 0.85f;                    // speed kept while the stick is on the grass
        const float ScoopInSecs = 0.12f, ScoopOutSecs = 0.2f, ScoopDropSecs = 0.12f; // into it, out of it, and out of it in a hurry

        enum ScoopState { Off, Down, Up, Empty } // stick going down to it, coming up with it, coming up without it

        ScoopState scoop;
        ScoopMotion scoopArt;
        ScoopMotion.Mix scoopMix;
        FieldStickV3.Sample scoopSample;
        bool scoopStick;            // the stick is on a scoop pose this frame
        bool scoopSet;              // feet set: he turns and steps to the ball
        bool scoopSwitch;           // R3 during a scoop: change hands when it is over
        bool scoopAsk;              // wants to scoop, but is still letting go of a face-off
        float scoopIn;              // seconds until the head should be at the ball
        float scoopDrift;           // m/s sideways, on the run
        bool scoopReaching;         // no line meets it, but it is right by him: the head goes to where it is now
        float scoopLift;            // how far the head is raised to a ball still in the air
        [System.NonSerialized] public float bobbledAt = -9f; // when he last pushed a ball on instead of scooping it
        float scoopReach, scoopHeld, scoopLost, scoopFade = ScoopOutSecs, nextScoopAt;
        float scoopGotFrame;        // the frame the ball went in on
        Vector3 scoopGotOff;        // where in the head it went in, in stick terms
        Vector3 mouthRel;           // ball from the head last frame
        bool mouthLow;
        Vector3 scoopWish;          // the way he wants to go

        GroundBallScoopV1 Scoops { get { return match.Scoops; } }

        /// <summary>The ball is in his stick but still on its way from the lip to the pocket.</summary>
        bool BallRolling { get { return scoop == ScoopState.Up && HasBall && scoopMix.frame < Scoops.Seated(scoopMix.move); } }

        /// <summary>Seconds until the ball sits in the pocket (0 = it does). A throw waits for it.</summary>
        float SeatLeft { get { return BallRolling ? (Scoops.Seated(scoopMix.move) - scoopMix.frame) / GroundBallScoopV1.Fps : 0f; } }

        /// <summary>Where the ball is, from the pocket, while it rolls in. World space.</summary>
        public Vector3 PocketRoll
        {
            get
            {
                if (!BallRolling) return Vector3.zero;
                float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(scoopGotFrame, Scoops.Seated(scoopMix.move), scoopMix.frame));
                return stickRig.rotation * (RigShaft * (GroundBallScoopV1.MouthAlongShaft * (1f - s)) + scoopGotOff * (1f - Mathf.Clamp01(s * 2f)));
            }
        }

        /// <summary>How much of his body is in a scoop right now, 0 to 1.</summary>
        internal float ScoopShown { get { return scoopMix.body; } }

        /// <summary>The middle of the head, where a ground ball goes in.</summary>
        Vector3 Mouth { get { return pocket.position + (stickRig.rotation * RigShaft).normalized * GroundBallScoopV1.MouthAlongShaft; } }

        /// <summary>
        /// A ball a field player takes with a scoop: low, rolling or still falling. A pass in flight is caught instead, and so is
        /// one lying on somebody, where the stick can't get under it.
        /// </summary>
        static bool Scoopable(Ball b)
        {
            float y = b.transform.position.y;
            if (b.lastKind == Ball.ThrowKind.Pass && !b.grounded) return false;
            return y < CatchAgainAt && !LyingOnSomebody(b);
        }

        /// <summary>Stopped, but not on the grass. A ball at the top of a little hop is slow too, so give it a moment.</summary>
        static bool LyingOnSomebody(Ball b)
        {
            return b.transform.position.y > LowBall && b.Velocity.magnitude < 0.5f && Time.time - b.releasedAt > 1f;
        }

        bool MayScoop(Ball b)
        {
            return !isGoalie && Scoops != null && b.holder == null && Scoopable(b) && hasStick && !Stunned && !Out && Time.time >= cantPickupUntil
                   && match.phase == LacrosseMatch.Phase.Playing && !Dashing && !Spinning && !Swinging && !Airborne && !screening
                   && draw != DrawState.Line && !(b.lastKind == Ball.ThrowKind.Shot && b.Velocity.magnitude > 10f)
                   && (!match.AwardActive || match.ballAward == this) && match.RecoupLeft < 0.4f;
        }

        // ---------------------------------------------------------------- deciding

        /// <summary>Once a frame after he has decided where to go. Gives back where his feet should take him.</summary>
        Vector3 TickScoop(Vector3 desired, float dt)
        {
            scoopWish = desired;
            scoopAsk = false;
            Ball b = match.ball;
            PassUnder(b);
            bool may = MayScoop(b);
            if (scoop == ScoopState.Down)
            {
                if (!may) { DropScoop(); return desired; }
                bool there = Meet(b, out scoopIn, out scoopSet);
                if (scoopSet && desired.sqrMagnitude > 0.1f && Vector3.Dot(desired.normalized, FlatTo(b).normalized) < -0.3f) { DropScoop(); return desired; } // he is leaving
                scoopLost = there ? 0f : scoopLost + dt;
                int contact = Scoops.Contact(scoopMix.move);
                float rate = Mathf.Clamp((contact - scoopMix.frame) / (GroundBallScoopV1.Fps * Mathf.Max(scoopIn, 0.01f)), 0.45f, 3f);
                scoopMix.frame = Mathf.Min(contact, scoopMix.frame + rate * GroundBallScoopV1.Fps * dt);
                if (scoopMix.frame >= contact) scoopHeld += dt;
                if (scoopLost > 0.25f || scoopHeld > HeadDrag && match.RecoupLeft <= 0f) { MissScoop(); return desired; }
            }
            else if (may && scoop != ScoopState.Up && Time.time >= nextScoopAt && Meet(b, out scoopIn, out scoopSet)
                     && (scoopSet || scoopIn <= DownSecs(PickScoop()) + 0.02f))
            {
                // coming off a face-off he lets go of that first, and a lefty gets his left hand back
                if (draw != DrawState.Off && (drawStick || drawLefty) || Mathf.Abs(handT) < 0.99f || handT > 0f != rightHanded) scoopAsk = true;
                else StartScoop(PickScoop());
            }
            if (scoop != ScoopState.Down) return desired;
            if (!scoopSet)
            {
                if (scoopLost <= 0f) cc.Move(LevelYaw() * Vector3.right * (Mathf.Clamp(scoopDrift, -SideStep, SideStep) * dt));
                return desired;
            }

            // set: up to the ball, or back off one that is under him
            heading = Vector3.ProjectOnPlane(yawRot * Vector3.forward, Vector3.up).normalized;
            Vector3 to = FlatTo(b);
            float off = to.magnitude - MouthOut(scoopMix.move);
            if (Mathf.Abs(off) > 0.04f && to.sqrMagnitude > 0.0025f)
                cc.Move(to.normalized * (Mathf.Sign(off) * Mathf.Min(Mathf.Abs(off), StepSpeed * dt)));
            return Vector3.zero;
        }

        // A field player does not kick a low loose ball with his body: it stayed a step ahead of him for as long as he ran,
        // so it could only be picked up once he stopped and it settled. Shots still hit him.
        void PassUnder(Ball b)
        {
            if (isGoalie || cc == null || !cc.enabled || b.holder != null || !b.col.enabled) return;
            bool under = b.transform.position.y < LowBall && !(b.lastKind == Ball.ThrowKind.Shot && b.Velocity.magnitude > 10f);
            Physics.IgnoreCollision(cc, b.col, under);
        }

        Vector3 FlatTo(Ball b) { Vector3 d = b.transform.position - Pos; d.y = 0f; return d; }
        float DownSecs(GroundBallScoopV1.Move m) { return Scoops.Contact(m) / (float)GroundBallScoopV1.Fps; }

        /// <summary>On the run or with his feet set. An opponent on him changes nothing (V4's contested clip is not used).</summary>
        GroundBallScoopV1.Move PickScoop()
        {
            return scoopSet || velocity.magnitude < SetBelow ? GroundBallScoopV1.Move.Stationary : GroundBallScoopV1.Move.Running;
        }

        // the head at contact, right-handed: how far out from him it is, and how far round to his stick side (degrees)
        Vector3 MouthAt(GroundBallScoopV1.Move m) { Vector3 p = GroundBallScoopV1.Mouth(Scoops.Stick(m, Scoops.Contact(m), true)); p.y = 0f; return p; }
        float MouthOut(GroundBallScoopV1.Move m) { return MouthAt(m).magnitude; }
        float MouthSide(GroundBallScoopV1.Move m) { Vector3 p = MouthAt(m); return Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg; }

        /// <summary>The way he is about to move, a little ahead of what his legs do now.</summary>
        Vector3 Going { get { return scoopWish.sqrMagnitude > 0.05f ? Vector3.Lerp(velocity, scoopWish * Mathf.Max(velocity.magnitude, 5f), 0.35f) : velocity; } }

        /// <summary>Where the ball will be this many seconds from now: falling, hopping and then slowed by the grass, the same
        /// as Ball.FixedUpdate and its bounce.</summary>
        static Vector3 BallIn(Ball b, float secs)
        {
            Vector3 p = b.transform.position, v = b.Velocity;
            float g = -Physics.gravity.y * b.gravityScale;
            for (float left = secs; left > 0.0001f; left -= 0.02f)
            {
                float h = Mathf.Min(left, 0.02f);
                if (p.y > Rest || v.y > 0f) v.y -= g * h;
                if (p.y < 0.3f && Mathf.Abs(v.y) < 2.5f)
                {
                    float sp = new Vector2(v.x, v.z).magnitude;
                    float next = Mathf.Max(0f, sp - (5.5f + sp * 1.4f) * h);
                    float keep = sp > 0.001f && next >= 0.35f ? next / sp : 0f;
                    v.x *= keep; v.z *= keep;
                }
                p += v * h;
                if (p.y < Rest)
                {
                    p.y = Rest;
                    v.y = v.y < -1f ? -v.y * Hop : 0f;
                }
            }
            return p;
        }
        const float Rest = 0.2f, Hop = 0.32f; // the ball's radius, and how much of its fall it gets back

        /// <summary>When the head can meet the ball, if he keeps going. set = he is slow and it is close: he plants his feet for it.</summary>
        bool Meet(Ball b, out float secs, out bool set)
        {
            bool down = scoop == ScoopState.Down;
            var move = down ? scoopMix.move : GroundBallScoopV1.Move.Running;
            float outAt = MouthOut(move), sideAt = MouthSide(move), hand = handT >= 0f ? 1f : -1f;
            float clipLeft = down ? (Scoops.Contact(move) - scoopMix.frame) / GroundBallScoopV1.Fps : DownSecs(move);
            Vector3 to = FlatTo(b);
            float dist = to.magnitude;
            Quaternion back = Quaternion.Inverse(LevelYaw());

            set = false;
            scoopReaching = false;
            float slow = down && scoopSet ? SetBelow + 1f : SetBelow;
            bool wantsIt = scoopWish.sqrMagnitude < 0.05f || Vector3.Dot(scoopWish.normalized, to.normalized) > 0.3f;
            float roll = Mathf.Max(0f, Vector3.Dot(b.Velocity, to.normalized));
            float along = new Vector2(b.Velocity.x, b.Velocity.z).magnitude; // falling straight down counts as still
            if (new Vector2(velocity.x, velocity.z).magnitude < slow && wantsIt && along < SetBallBelow && dist + roll * 0.2f < outAt + StepOut)
            {
                set = true;
                Vector3 at = back * to;
                float round = Mathf.Abs(Mathf.DeltaAngle(sideAt, Mathf.Atan2(at.x * hand, at.z) * Mathf.Rad2Deg));
                float step = Mathf.Max(0f, dist > outAt ? dist - outAt : outAt - HandsIn - dist);
                secs = Mathf.Max(match.RecoupLeft, clipLeft, Mathf.Max(round - 10f, 0f) / 280f, step / StepSpeed);
                return true;
            }

            float best = 1e9f;
            secs = 0f;
            Vector3 going = Going;
            for (float t = Mathf.Max(match.RecoupLeft, down ? 0f : 0.14f); t <= LongestDown; t += 0.02f)
            {
                Vector3 at = back * (BallIn(b, t) - Pos - going * t);
                at.y = 0f;
                float aside = Mathf.Clamp(at.x - MouthAt(move).x * hand, -SideStep * t, SideStep * t);
                at.x -= aside;
                float off = at.magnitude - outAt, turn = Mathf.Abs(Mathf.DeltaAngle(sideAt, Mathf.Atan2(at.x * hand, at.z) * Mathf.Rad2Deg));
                if (off > HandsOut || off < -(HandsIn + Rake) || turn > PoseTurn) continue;
                float cost = Mathf.Abs(off) + Mathf.Abs(t - clipLeft) * 0.6f + turn * 0.003f;
                if (cost < best) { best = cost; secs = t; scoopDrift = t > 0.02f ? aside / t : 0f; }
            }
            if (best < 1e8f) return true;

            // Circling it or brushing past, no prediction lines up. If it is within reach and in front of him, he reaches for it.
            if (dist > outAt + HandsOut || along > 3f || Vector3.Dot(facing, to.normalized) < 0.5f) return false;
            scoopReaching = true;
            secs = Mathf.Max(match.RecoupLeft, clipLeft);
            scoopDrift = 0f;
            return true;
        }

        void StartScoop(GroundBallScoopV1.Move move)
        {
            bool fresh = scoopMix.body <= 0f;
            scoopMix.from = scoopMix.move;
            scoopMix.fromFrame = scoopMix.frame;
            scoopMix.blend = fresh ? 1f : 0f;
            scoopMix.move = move;
            scoopMix.frame = 0f;
            scoopMix.right = handT >= 0f;
            if (!scoopStick) EnterPose(0f, ScoopInSecs);
            if (fresh) scoopMix.turn = scoopReach = scoopLift = 0f;
            scoop = ScoopState.Down;
            scoopStick = true;
            scoopHeld = scoopLost = 0f;
            mouthLow = false;
        }

        /// <summary>He got there and it was gone: the stick comes up empty.</summary>
        void MissScoop()
        {
            scoop = ScoopState.Empty;
            scoopMix.frame = Mathf.Max(scoopMix.frame, Scoops.Seated(scoopMix.move) - 2f);
            nextScoopAt = Time.time + ScoopAgain;
        }

        /// <summary>Something else needs the stick now.</summary>
        void DropScoop() { LeaveScoop(ScoopDropSecs); nextScoopAt = Time.time + 0.1f; }

        void LeaveScoop(float secs)
        {
            scoop = ScoopState.Off;
            scoopFade = secs;
            if (scoopStick) leftV41At = Time.time;
            scoopStick = false;
            if (scoopSwitch) { scoopSwitch = false; SwitchHand(); }
        }

        void ResetScoop()
        {
            scoop = ScoopState.Off;
            scoopStick = scoopSwitch = scoopAsk = false;
            scoopMix.body = scoopMix.legs = 0f;
            nextScoopAt = 0f;
        }

        // ---------------------------------------------------------------- showing it

        /// <summary>The clock on the way up, and how much of the pose shows. Every frame, also when play has stopped.</summary>
        void ScoopClock(float dt, float speed)
        {
            if (isGoalie || Scoops == null) return;
            if (scoop != ScoopState.Off)
            {
                bool cut = Stunned || !hasStick || Dashing || Spinning || FaceDodging || DragShowing || Swinging || Airborne || screening || Out
                           || scoop == ScoopState.Up && !HasBall || scoop == ScoopState.Empty && HasBall
                           || scoop == ScoopState.Down && match.phase != LacrosseMatch.Phase.Playing
                           || !BallRolling && (pendingThrow || shotPhase != ShotPhase.None); // the ball is seated first, then he may throw
                if (cut) DropScoop();
            }
            if (scoop == ScoopState.Up || scoop == ScoopState.Empty)
            {
                scoopMix.frame += dt * GroundBallScoopV1.Fps * (scoop == ScoopState.Empty ? 1.3f : 1f);
                if (scoopMix.frame >= Scoops.Count(scoopMix.move) - 1) { scoopMix.frame = Scoops.Count(scoopMix.move) - 1; LeaveScoop(ScoopOutSecs); }
            }
            bool on = scoop != ScoopState.Off;
            scoopMix.blend = Mathf.MoveTowards(scoopMix.blend, 1f, dt / 0.1f);
            scoopMix.body = Mathf.MoveTowards(scoopMix.body, on ? 1f : 0f, dt / (on ? ScoopInSecs : scoopFade));
            // on the run the stride keeps his feet; standing, the scoop brings its own
            float feet = !on ? 0f : scoop == ScoopState.Down && scoopSet ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 3f, speed));
            scoopMix.legs = Mathf.MoveTowards(scoopMix.legs, feet, dt / 0.15f);
        }

        /// <summary>Set, he turns his body so that the head comes down on the ball.</summary>
        bool ScoopFacing(out Vector3 look)
        {
            look = facing;
            if (scoop != ScoopState.Down || !scoopSet) return false;
            Vector3 to = FlatTo(match.ball);
            if (to.sqrMagnitude < 0.01f) return false;
            look = Quaternion.AngleAxis(-MouthSide(scoopMix.move) * (handT >= 0f ? 1f : -1f), Vector3.up) * to;
            return true;
        }

        /// <summary>After he has moved and turned this frame: aim the pose, put the stick on it, and see if it has the ball.</summary>
        void FinishScoop(float dt)
        {
            if (!scoopStick) return;
            float hand = handT >= 0f ? 1f : -1f;
            if (scoop == ScoopState.Down)
            {
                Ball b = match.ball;
                Vector3 at = scoopSet || scoopReaching ? FlatTo(b) : BallIn(b, scoopIn) - Pos - Going * scoopIn;
                at = Quaternion.Inverse(LevelYaw()) * at;
                if (!scoopSet && !scoopReaching) at.x -= scoopDrift * scoopIn;
                float turn = Mathf.DeltaAngle(MouthSide(scoopMix.move), Mathf.Atan2(at.x * hand, at.z) * Mathf.Rad2Deg);
                float reach = new Vector2(at.x, at.z).magnitude - MouthOut(scoopMix.move);
                if (scoopLost > 0f) { turn = scoopMix.turn * hand; reach = scoopReach; }
                // still in the air: the head comes up to meet it
                scoopLift = Mathf.MoveTowards(scoopLift, Mathf.Clamp(b.transform.position.y - 0.3f, 0f, LiftMost), 3f * dt);
                scoopMix.turn = Mathf.MoveTowards(scoopMix.turn, Mathf.Clamp(turn, -PoseTurn, PoseTurn) * hand, PoseTurnRate * dt);
                scoopReach = Mathf.MoveTowards(scoopReach, Mathf.Clamp(reach, -HandsIn, HandsOut), 3f * dt);
            }
            else if (!BallRolling)
            {
                scoopMix.turn = Mathf.MoveTowards(scoopMix.turn, 0f, 180f * dt);
                scoopReach = Mathf.MoveTowards(scoopReach, 0f, 1.5f * dt);
                scoopLift = Mathf.MoveTowards(scoopLift, 0f, 1.5f * dt);
            }
            PlaceScoop();
            PresentStudy();
            if (scoop == ScoopState.Down) TouchBall();
        }

        /// <summary>Stick and hands on the pose, right-handed terms: ApplyStick and Mirror turn it over for a lefty.</summary>
        void PlaceScoop()
        {
            var s = Scoops.Stick(scoopMix.move, scoopMix.frame, true);
            Vector3 push = MouthAt(scoopMix.move).normalized * scoopReach + Vector3.up * scoopLift;
            s.pocket += push; s.top += push; s.guide += push;
            s.topElbow += push; s.guideElbow += push; s.topWrist += push; s.guideWrist += push;
            Turn(ref s, Quaternion.AngleAxis(scoopMix.turn * (handT >= 0f ? 1f : -1f), Vector3.up));
            scoopSample = s;
            TakeSample(s, EnteredPose);
            ApplyStick();
            float under = GrassTop - Mouth.y; // swinging down from a high carry it could dip into the ground
            if (under > 0f) stickRig.position += Vector3.up * under;
        }

        /// <summary>The ball is his the moment the head, down on the grass, runs into it. Not before, and not from any distance.</summary>
        void TouchBall()
        {
            Ball b = match.ball;
            Vector3 mouth = Mouth, rel = b.transform.position - mouth, was = mouthLow ? mouthRel : rel;
            mouthRel = rel;
            bool low = mouth.y < 0.35f + scoopLift;
            mouthLow = mouth.y < 0.7f + scoopLift;
            if (!low || b.holder != null || match.Recouping || !Scoopable(b)) return;
            rel.y = was.y = 0f;
            // the head, or a ball under the head and throat: the stick has to be over it, nothing pulls it from further off
            Vector3 outward = mouth - Pos;
            outward.y = 0f;
            outward.Normalize();
            float gap = Near(was, rel);
            for (float k = 0.2f; k <= Rake; k += 0.15f) gap = Mathf.Min(gap, Near(was + outward * k, rel + outward * k));
            if (gap > HeadReach) return;
            foreach (var o in match.athletes) // two sticks on it: the nearer one has it
                if (o != this && o.scoop == ScoopState.Down && o.mouthLow && o.mouthRel.magnitude < gap) return;
            // now and then the head only clips it. Never the man a dead ball was given to
            if (!match.AwardActive && Random.value < BobbleChance) { Bobble(b); return; }

            scoop = ScoopState.Up;
            scoopGotFrame = scoopMix.frame;
            Vector3 inHead = Quaternion.Inverse(stickRig.rotation) * (b.transform.position - pocket.position);
            scoopGotOff = inHead - RigShaft * GroundBallScoopV1.MouthAlongShaft;
            WinBall(b);
        }

        /// <summary>He pushes it on instead of scooping it: it hops a little further the way he was going.</summary>
        void Bobble(Ball b)
        {
            Vector3 on = velocity;
            on.y = 0f;
            if (on.sqrMagnitude < 1f) on = FlatTo(b);
            if (on.sqrMagnitude < 0.01f) on = facing;
            on = Quaternion.AngleAxis(Random.Range(-25f, 25f), Vector3.up) * on.normalized;
            b.rb.linearVelocity = on * (BobblePush + 0.3f * velocity.magnitude) + Vector3.up * BobblePop;
            b.feel.Squash(b.rb.linearVelocity);
            MissScoop();
            nextScoopAt = Time.time + BobbleAgain;
            cantPickupUntil = Mathf.Max(cantPickupUntil, Time.time + BobbleAgain);
            bobbledAt = Time.time;
            Sfx.Play(Sfx.Oops, isControlled ? 0.9f : 0.35f);
            if (isControlled) match.Tell(this, "BOBBLED IT!", 0.9f);
        }

        /// <summary>A startled little hop after a bobble, metres up.</summary>
        float Hiccup
        {
            get
            {
                float t = Time.time - bobbledAt;
                return t < 0f || t > 0.3f ? 0f : 0.12f * Mathf.Abs(Mathf.Sin(t / 0.3f * 2f * Mathf.PI));
            }
        }

        /// <summary>Shortest distance from here to the line between two points.</summary>
        static float Near(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float k = d.sqrMagnitude > 1e-6f ? Mathf.Clamp01(-Vector3.Dot(a, d) / d.sqrMagnitude) : 0f;
            return (a + d * k).magnitude;
        }

        /// <summary>Every frame, for the body and the hands. True = the hands are on a scoop.</summary>
        bool PresentScoop()
        {
            if (isGoalie || Scoops == null || scoopMix.body <= 0f && !scoopStick) return false;
            if (scoopArt == null) scoopArt = facingRoot.GetComponentInChildren<ScoopMotion>();
            if (scoopArt != null) scoopArt.Submit(scoopMix);
            if (!scoopStick) return false;
            if (study == null) study = facingRoot.GetComponentInChildren<FieldStickV3>();
            if (study != null) study.Present(stickRig.localScale.x > 0f ? scoopSample : CarryShootV41.Mirror(scoopSample));
            return true;
        }
    }
}
