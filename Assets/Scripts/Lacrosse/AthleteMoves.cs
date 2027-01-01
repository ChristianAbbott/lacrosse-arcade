using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The carrier's stick handling, NHL "skill stick" style. Hold L1 and use the right stick:
    ///   forward = face dodge, left / right = split dodge, back at an angle = roll dodge, straight back = toe drag,
    ///   click it (R3) near the cage = between-the-legs shot.
    /// Also here: protecting the stick (L2), the overhand / sidearm release and the jump shot.
    /// </summary>
    public partial class Athlete
    {
        // ---- feel
        const float FaceSecs = 0.46f;       // the whole sweep across the face and back
        const float DragSecs = 0.55f;       // toe drag: checks that land in this window miss
        const float DragPoseSecs = 0.75f;   // reach, drag, pull back up: the stick takes this long
        const float FakeChain = 0.8f;       // after a shot fake a dodge is ready at once, and works better, for this long
        const float AirSecs = 0.6f, JumpShootBy = 0.3f, JumpRelease = 0.46f, JumpHeight = 0.7f;
        const float PlantSecs = 0.1f, JumpSoonest = 0.3f; // s on the planted foot before he leaves the grass, and the soonest the ball leaves: he has to turn first
        const float TrickRange = 9f, TrickAimSecs = 0.28f;
        const float ProtectTurnMax = 75f, ProtectTurnRate = 240f; // shoulder defend: how far and how fast the body turns
        const float GuardTurnMax = 34f, GuardBackRate = 130f;    // carrying with a defender on him: a smaller turn, and how fast it comes back
        const float GuardHold = 0.3f, GuardReach = 2.6f;         // s it stays after the danger, and how near a swinging stick counts (m)
        const float FaceTurn = 30f;         // shoulders turn with a face dodge, degrees
        const float ProtectCover = 0.25f;   // how far round toward the stick side the body covers (-0.3 normally)

        /// <summary>How the ball leaves the stick. Each starts at a different height, which is what the keeper has to read.</summary>
        public enum ShotRelease { Overhand, Sidearm, Jump, BetweenLegs }
        [System.NonSerialized] public ShotRelease release;

        float faceFrom = -9f, dragFrom = -9f, jumpFrom = -9f;
        float fakeChainUntil, nextFakeChainAt;
        float dodgeShotUntil;   // just out of a dodge: a shot or a jump shot comes straight off it
        bool dodgeModifier;     // L1 is still down from the dodge: it does not make that shot a bounce shot
        const float DodgeShotSecs = 0.9f, DodgeJumpCharge = 0.35f, DodgeJumpRunMost = 7f;
        const float CageAngle = 65f, CageFar = 28f; // a dodge near enough the cage goes no farther off the line to it than this (degrees)
        bool stickLock;     // the right stick must come back to the middle before it can start a shot
        bool gestureReady = true;
        Vector2 gestureFrom; // where the stick was resting when a fake freed it
        float protectSince = -1f;

        public bool FaceDodging { get { return Time.time < faceFrom + FaceSecs; } }
        public bool ToeDragging { get { return Time.time < dragFrom + DragSecs; } }
        // the stick animation of a toe drag runs on a little after checks stop missing
        bool DragShowing { get { return Time.time < dragFrom + DragPoseSecs; } }
        // 0 at both ends of a face dodge, 1 with the stick right across
        float FaceSweep { get { return FaceDodging ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((Time.time - faceFrom) / FaceSecs)) : 0f; } }
        /// <summary>For the art: seconds since he planted to jump, and how long the jump and the plant take.</summary>
        public float JumpAge { get { return Time.time - jumpFrom; } }
        public float JumpSecs { get { return AirSecs; } }
        public float JumpPlantSecs { get { return PlantSecs; } }

        public bool Airborne { get { return Time.time < jumpFrom + AirSecs; } }
        /// <summary>Holding L2 with the ball: the body is between the stick and the defender. No shooting until it is let go.</summary>
        public bool Protecting { get { return stance && HasBall && isControlled && shotPhase == ShotPhase.None; } }
        /// <summary>Protecting long enough that a defender should give up on the front and go round to the stick.</summary>
        public bool ProtectingLong { get { return Protecting && protectSince >= 0f && Time.time - protectSince > 0.7f; } }

        // the way he is going: in the shuffle the body, otherwise the run
        Vector3 Along { get { return stance ? facing : heading; } }

        /// <summary>Which side a check has to come from to reach the stick: pulled across the face, it is on the other side.</summary>
        Vector3 ExposedSide { get { return FaceDodging ? -StickSide : StickSide; } }

        /// <summary>In the middle of a move with the ball: burst, split, roll or face dodge.</summary>
        public bool Dodging { get { return HasBall && (Spinning || FaceDodging || Dashing); } }

        /// <summary>
        /// Can a check from there reach the head of his stick? In a dodge this is the whole protection: keep the stick on the
        /// far side of your body from the defender and it cannot be touched, show it to him and it can.
        /// </summary>
        public bool StickShowingTo(Vector3 from)
        {
            Vector3 stick = pocket.position - Pos, to = from - Pos;
            stick.y = 0f;
            to.y = 0f;
            if (stick.sqrMagnitude < 0.04f || to.sqrMagnitude < 0.01f) return false; // pulled in tight
            return Vector3.Dot(stick.normalized, to.normalized) > ShowingDot;
        }

        const float ShowingDot = 0.3f;
        float nextDodgeReadAt;

        // ---------------------------------------------------------------- how the moves look

        float protectYaw; // extra body turn while protecting or guarding, degrees
        float guardUntil;

        /// <summary>How much his chest is turned off the way he runs to keep the stick from a defender, 0 to 1. The legs keep
        /// running where he is going.</summary>
        public float GuardTurn { get { return stance ? 0f : Mathf.Clamp01(Mathf.Abs(protectYaw + openYaw) / 20f); } }

        /// <summary>Carrying the ball with a defender in his face, or with a check on its way in or just landed.</summary>
        bool Guarding(Athlete nearest, float distance)
        {
            if (!HasBall || isGoalie || Stunned || shotPhase != ShotPhase.None || pendingThrow || Spinning || FaceDodging || DragShowing) return false;
            if (Time.time < pressuredUntil || nearest != null && nearest.Swinging && distance < GuardReach) guardUntil = Time.time + GuardHold;
            return Time.time < guardUntil;
        }

        /// <summary>
        /// Shoulder defend: turn the off-stick shoulder into the nearest defender so the stick is on the far side, all the way
        /// while protecting (L2) and a little whenever he is pressured or checked. The arms stay in the cradle and go round with
        /// the chest. The turn is capped and takes a moment, so a defender who gets round behind it can still reach the stick.
        /// </summary>
        float ProtectTurn(float dt)
        {
            float want = 0f;
            if (HasBall && !isGoalie)
            {
                Vector3 toD = Vector3.zero;
                Athlete nearest = null;
                float best = 4.5f;
                foreach (var o in match.athletes)
                {
                    if (o.team == team || o.isGoalie || o.Out) continue;
                    Vector3 to = o.Pos - Pos;
                    to.y = 0f;
                    float d = to.magnitude;
                    if (d < best && d > 0.01f) { best = d; toD = to / d; nearest = o; }
                }
                float most = Protecting ? ProtectTurnMax : Guarding(nearest, best) ? GuardTurnMax : 0f;
                if (nearest != null && most > 0f)
                {
                    Vector3 right = -toD * (rightHanded ? 1f : -1f);
                    Vector3 fwd = Vector3.Cross(right, Vector3.up);
                    float angle = Vector3.SignedAngle(yawRot * Vector3.forward, fwd, Vector3.up);
                    // a man right on the stick side: either way round is as good, so stay with the one he has begun
                    if (Mathf.Abs(angle) > 130f && Mathf.Abs(protectYaw) > 1f) angle = Mathf.Abs(angle) * Mathf.Sign(protectYaw);
                    want = Mathf.Clamp(angle, -most, most);
                }
            }
            bool easing = !Protecting && Mathf.Abs(want) < Mathf.Abs(protectYaw);
            protectYaw = Mathf.MoveTowards(protectYaw, want, (easing ? GuardBackRate : ProtectTurnRate) * dt);
            return protectYaw;
        }
        /// <summary>Toe drag: out in front, low, dragged back and out to the side, then pulled up into the cradle.</summary>
        void ToeDragPose(Vector3 cradleC, Vector3 cradleD, out Vector3 c, out Vector3 d)
        {
            float t = Time.time - dragFrom;
            Vector3 reachC = new Vector3(0.3f, 1.06f, 0.74f), reachD = new Vector3(0.05f, 0.12f, 0.99f);
            Vector3 dragC = new Vector3(0.54f, 1.02f, 0.18f), dragD = new Vector3(0.6f, 0.12f, 0.79f);
            Vector3 pullC = new Vector3(0.5f, 1.24f, -0.06f), pullD = new Vector3(0.38f, 0.8f, -0.46f);
            if (t < 0.22f) Blend(cradleC, cradleD, reachC, reachD, t / 0.22f, out c, out d);
            else if (t < 0.45f) Blend(reachC, reachD, dragC, dragD, (t - 0.22f) / 0.23f, out c, out d);
            else if (t < 0.62f) Blend(dragC, dragD, pullC, pullD, (t - 0.45f) / 0.17f, out c, out d);
            else Blend(pullC, pullD, cradleC, cradleD, (t - 0.62f) / (DragPoseSecs - 0.62f), out c, out d);
        }

        static void Blend(Vector3 c0, Vector3 d0, Vector3 c1, Vector3 d1, float t, out Vector3 c, out Vector3 d)
        {
            t = Mathf.Clamp01(t);
            t = t * t * (3f - 2f * t); // ease in and out
            c = Vector3.Lerp(c0, c1, t);
            d = Vector3.Slerp(d0.normalized, d1.normalized, t);
        }

        // ---------------------------------------------------------------- stick moves (L1 + right stick)

        const float MoveBuffer = 0.25f; // a move asked for this long before it is ready fires as soon as it is
        Vector2 queuedFlick;
        float queuedUntil;

        /// <summary>Reads the L1 moves. Returns true while L1 owns the right stick (so it neither shoots nor turns the camera).</summary>
        bool StickMoves(Vector2 rs)
        {
            float mag = rs.magnitude;
            if (mag < 0.35f) { gestureReady = true; stickLock = false; }
            // straight out of a fake the stick is still pulled back: a new direction counts without returning to the middle
            else if (Time.time < fakeChainUntil && gestureFrom.sqrMagnitude > 0.1f && Vector2.Angle(rs, gestureFrom) > 50f) gestureReady = true;

            if (shotPhase != ShotPhase.None || !Controls.ModifierHeld()) return false;
            // straight back right after a dodge is the shot, even with L1 still down (no other dodge is ready yet anyway)
            if (DodgeShotOpen && !stickLock && Time.time < dashReadyAt && rs.y < -0.45f && Mathf.Abs(rs.x) < 0.5f) return false;
            if (mag >= 0.35f) stickLock = true;

            if (Controls.TrickPressed()) { TrickShot(); return true; }

            Vector2 flick = mag > 0.75f && gestureReady ? rs : Controls.KeyFlick();
            if (flick.sqrMagnitude < 0.5f)
            {
                if (Time.time > queuedUntil || Time.time < dashReadyAt) return true;
                flick = queuedFlick; // the move asked for a moment ago, now that he can
            }
            else
            {
                gestureReady = false;
                gestureFrom = Vector2.zero;
                if (Time.time < dashReadyAt)
                {
                    if (dashReadyAt - Time.time <= MoveBuffer) { queuedFlick = flick; queuedUntil = dashReadyAt + 0.1f; }
                    return true;
                }
            }
            queuedUntil = 0f;

            float a = Vector2.Angle(Vector2.up, flick); // 0 = forward, 180 = straight back
            float side = flick.x >= 0f ? 1f : -1f;
            // left and right are the screen's, carried along the way you are already running
            Vector3 across = ToWorld(new Vector2(side, 0f));
            if (a < 35f) FaceDodge();
            else if (a < 112f) SplitDodge((across + Along * 0.5f).normalized);
            else if (a < 155f) RollDodge((across + Along * 0.3f).normalized, side);
            else ToeDrag();
            return true;
        }

        bool DodgeShotOpen { get { return Time.time < dodgeShotUntil; } }

        /// <summary>A shot straight out of a dodge: the burst itself ends, but he keeps its speed (KeepRunning). True if there was one.</summary>
        bool ShootOutOfDodge()
        {
            dodgeModifier = DodgeShotOpen && Controls.ModifierHeld();
            if (!DodgeShotOpen) return false;
            dashUntil = Mathf.Min(dashUntil, Time.time);
            dodgeShotUntil = 0f;
            return true;
        }

        /// <summary>Cross again right after a dodge: up and shooting, no wind-up to start first.</summary>
        void DodgeJumpShot()
        {
            if (stance || !hasStick) return;
            ShootOutOfDodge();
            shotPhase = ShotPhase.Winding;
            windByStick = true; // the right stick can let it go early; left alone it goes on its own
            shotBounce = false;
            charging = true;
            charge = DodgeJumpCharge;
            shotTarget = new Vector2(0f, 0.5f);
            JumpShot();
        }

        /// <summary>Stick pulled across the face to the other side, same hands. Beats a man who is rushing at you worst of all.</summary>
        void FaceDodge()
        {
            Vector3 dir = (Along - StickSide * 0.75f).normalized;
            faceFrom = Time.time;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Stunned) continue;
                Vector3 to = Pos - o.Pos;
                to.y = 0f;
                float d = to.magnitude;
                if (d > 3.6f || d < 0.01f) continue;
                bool rushing = Vector3.Dot(o.velocity, to / d) > 3.5f || o.Swinging;
                if (rushing) { o.beatenUntil = Mathf.Max(o.beatenUntil, Time.time + 1.0f); o.velocity *= 0.5f; }
            }
            Burst(dir, 0.28f, 1.7f);
            match.Tell(this, "FACE DODGE", 0.6f);
        }

        /// <summary>Show him the stick, then pull it back: a check thrown at it misses and leaves him a step behind.</summary>
        void ToeDrag()
        {
            dragFrom = Time.time;
            dashReadyAt = dodgeReadyAt = Time.time + 1.4f;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.isControlled || !o.hasStick || o.Out) continue;
                Vector3 to = Pos - o.Pos;
                to.y = 0f;
                // good defenders are harder to bait. The swing is a real one: the drag is what makes it miss.
                if (to.magnitude < 2.8f && Random.value < 0.8f - 0.35f * match.botSkill) o.TryStickCheck(to);
            }
            match.Tell(this, "TOE DRAG", 0.6f);
        }

        /// <summary>A check thrown at a toe drag finds nothing.</summary>
        void MissedTheDrag()
        {
            checkResolved = true;
            beatenUntil = Mathf.Max(beatenUntil, Time.time + 0.9f);
        }

        /// <summary>A trick shot from in close: it comes out low from between the legs, hard to read and hard to place.</summary>
        void TrickShot()
        {
            Vector3 g = match.GoalPos(1 - team) - Pos;
            g.y = 0f;
            if (stance) return;
            if (g.magnitude > TrickRange) { match.Tell(this, "GET CLOSER FOR THAT ONE", 0.9f); return; }
            BeginAim(0.15f, true, Controls.Move());
            aimEndAt = Time.time + TrickAimSecs;
            shotBounce = false;
            release = ShotRelease.BetweenLegs;
        }

        // ---------------------------------------------------------------- shots

        /// <summary>Back toward your stick side = sidearm, straight back = overhand. Read while the stick is held back.</summary>
        void ReadRelease(Vector2 rs, bool pulled)
        {
            if (release == ShotRelease.Jump) return;
            if (windByStick) { if (pulled) release = rs.x * (rightHanded ? 1f : -1f) > 0.42f ? ShotRelease.Sidearm : ShotRelease.Overhand; }
            else release = Controls.SidearmHeld() ? ShotRelease.Sidearm : ShotRelease.Overhand;
        }

        /// <summary>Leave the ground in the middle of a wind-up. From here the shot is coming: no dodge, no pass, no fake.</summary>
        void JumpShot()
        {
            jumpFrom = Time.time;
            release = ShotRelease.Jump;
            // the leap carries him toward the cage, not off to wherever a dodge was taking him
            Vector3 g = match.GoalPos(1 - team) - Pos;
            g.y = 0f;
            float pace = Mathf.Min(new Vector2(velocity.x, velocity.z).magnitude, DodgeJumpRunMost);
            Vector3 lean = velocity.normalized + g.normalized;
            if (pace > 0.5f && lean.sqrMagnitude > 0.01f) velocity = lean.normalized * pace;
            match.Tell(this, "JUMP SHOT", 0.6f);
        }

        /// <summary>0 on the ground, 1 at the top of a jump.</summary>
        float JumpT
        {
            get
            {
                if (!Airborne) return 0f;
                float t = Mathf.Clamp01((Time.time - jumpFrom - PlantSecs) / (AirSecs - PlantSecs));
                return 4f * t * (1f - t);
            }
        }

        /// <summary>Where the ball leaves the stick, for this release: up (metres) and out to the stick side.</summary>
        void ReleaseSpot(ShotRelease r, out float up, out float side, out float ahead)
        {
            up = 1.9f; side = 0.4f; ahead = 0.45f;
            if (r == ShotRelease.Sidearm) { up = 0.9f; side = 0.85f; }
            else if (r == ShotRelease.Jump) up = 2.6f;
            else if (r == ShotRelease.BetweenLegs) { up = 0.45f; side = 0f; ahead = 0.5f; }
        }

        /// <summary>Extra error (metres at the goal) for the kind of shot.</summary>
        float ReleaseError(float dist)
        {
            if (release == ShotRelease.Sidearm) return 0.10f;
            if (release == ShotRelease.Jump) return 0.12f;
            if (release == ShotRelease.BetweenLegs) return 0.18f;
            return shotTarget.y < 0.35f ? -0.05f : 0f; // overhand and low is the truest shot there is
        }

        /// <summary>
        /// Seconds a keeper loses reading this shot: one that changes height on the way (low to high or high to low) is
        /// harder than one that stays level.
        /// </summary>
        float ReadDelay(float targetHeight)
        {
            float up, side, ahead;
            ReleaseSpot(release, out up, out side, out ahead);
            float d = 0.10f * Mathf.InverseLerp(0.5f, 1.6f, Mathf.Abs(targetHeight - up));
            return release == ShotRelease.BetweenLegs ? d + 0.08f : d;
        }
    }
}
