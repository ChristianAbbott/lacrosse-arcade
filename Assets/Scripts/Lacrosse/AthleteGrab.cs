using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Getting his stick back. He runs up to it, bends down, closes one hand round the shaft where it lies, and brings it up
    /// into his carry, where the other hand joins. The stick does not move before his hand is on it. It is his from that moment.
    /// The path and the timing are in StickGrab.cs; BasePlayerFieldPreview bends the arm.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        const float GrabFrom = 1.1f;                      // m: this near he goes for it, and from further off when he runs at it
        const float GrabPace = 0.75f;                     // share of his speed he keeps while he bends down for it
        const float GrabWalk = 2.4f;                      // m/s: what he steps up to it with when he was standing
        const float GrabSpot = 0.14f;                     // m his feet may be off the right spot when he takes it, and a little more every moment he is held up
        const float GrabLate = 0.35f;                     // s: held up longer than this (somebody is in the way), he tries again
        const float GrabAgain = 0.25f;
        const float GrabFadeSecs = 0.16f;

        enum GrabState { Off, Down, Up }

        GrabState grab;
        bool grabRuns;                                    // he takes it on the run
        float grabClock, grabSecs, grabReach, grabRise = 1f, nextGrabAt;
        Vector3 grabWay, grabGrip, grabShaft;             // the way he goes at it; where he takes it, and the shaft there (world)
        Vector3 grabFrom, grabGoing;                      // where the grip was in level facing space as he took it, and his speed
        Quaternion grabFromRot;
        ScoopMotion.Mix grabMix;                          // his body: the ground ball scoop's, aimed at the stick

        /// <summary>Bending down for his stick, or coming up with it.</summary>
        internal bool PickingUpStick { get { return grab != GrabState.Off || grabReach > 0f; } }
        /// <summary>How far his hand is on its way to the stick on the grass (1 = on it, or there is nothing to reach for).</summary>
        internal float GrabReach { get { return Mathf.SmoothStep(0f, 1f, grabReach); } }
        /// <summary>How far the stick is on its way up (1 = he carries it).</summary>
        internal float GrabRise { get { return grabRise; } }
        internal Vector3 GrabGrip { get { return grabGrip; } }
        internal Vector3 GrabShaft { get { return grabShaft; } }

        /// <summary>Once a frame, after he has decided where to go. True = he is stepping up to his stick and his feet are taken care of.</summary>
        bool TickGrab(Vector3 desired, float dt)
        {
            if (isGoalie) return false;
            bool may = !hasStick && droppedStick != null && !Stunned && !Out && !Dashing && Time.time >= knockdownUntil && Time.time >= stickLandsAt;
            if (grab == GrabState.Down && !may) { StopGrab(); return false; }
            if (!may || grab == GrabState.Up) return false;

            Transform lying = LooseStick;
            if (lying == null) { RestoreStick(); return false; }
            grabShaft = (lying.rotation * RigShaft).normalized;
            grabGrip = lying.TransformPoint(RigCentre) + grabShaft * (RigPocket.magnitude - StickGrab.Grip);
            Vector3 to = Flat(grabGrip - Pos);
            float speed = Flat(velocity).magnitude, hand = handT >= 0f ? 1f : -1f;
            bool wants = desired.sqrMagnitude > 0.05f;
            if (grab == GrabState.Off)
            {
                if (Time.time < nextGrabAt) return false;
                float far = to.magnitude;
                if (far > Mathf.Max(GrabFrom, speed * GrabPace * StickGrab.DownSecs + StickGrab.HandAhead)) return false;
                // running by, he leaves it; standing over it he does not have to push toward it
                if (wants && far > 0.35f && Vector3.Dot(desired.normalized, to / far) < (far > GrabFrom ? 0.5f : 0f)) return false;
                grabWay = far > 0.35f ? to / far : wants ? desired.normalized : Flat(yawRot * Vector3.forward).normalized;
                grab = GrabState.Down;
                grabClock = 0f;
                grabRuns = speed > SetBelow;
                float walk = Mathf.Max(speed * GrabPace, GrabWalk);
                grabSecs = Mathf.Clamp(Flat(GrabFeet(hand) - Pos).magnitude / walk, StickGrab.DownSecs, StickGrab.DownMost);
                grabMix = new ScoopMotion.Mix { blend = 1f, body = grabMix.body, legs = grabMix.legs, right = hand > 0f,
                    move = speed < SetBelow ? GroundBallScoopV1.Move.Stationary : GroundBallScoopV1.Move.Running };
            }
            else if (isControlled && wants && grabReach < 0.7f && Vector3.Dot(desired.normalized, grabWay) < -0.3f) // you changed your mind
            {
                StopGrab();
                nextGrabAt = Time.time + GrabAgain;
                return false;
            }

            grabClock += dt;
            if (grabClock > grabSecs + GrabLate) { StopGrab(); nextGrabAt = Time.time + GrabAgain; return false; }
            Vector3 left = Flat(GrabFeet(hand) - Pos);
            float time = Mathf.Max(grabSecs - grabClock, grabRuns ? Mathf.Max(dt, 0.001f) : 0.12f); // running he goes right through it, standing he stops at it
            Vector3 go = Vector3.ClampMagnitude(left / time, Mathf.Max(speed, GrabWalk * 1.5f));
            velocity = Vector3.MoveTowards(velocity, go, CutAccel * dt);
            heading = facing = grabWay;
            cc.Move(velocity * dt);
            return true;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>Where his feet go so that the stick is under his stick hand.</summary>
        Vector3 GrabFeet(float hand)
        {
            return grabGrip - grabWay * StickGrab.HandAhead - Vector3.Cross(Vector3.up, grabWay) * (StickGrab.HandSide * hand);
        }

        void StopGrab() { grab = GrabState.Off; if (hasStick) grabReach = 0f; grabRise = 1f; }

        void ResetGrab()
        {
            StopGrab();
            grabReach = grabMix.body = grabMix.legs = 0f;
            nextGrabAt = 0f;
        }

        /// <summary>Last thing in a frame, once he has moved and his stick is where he would carry it.</summary>
        void FinishGrab(float dt)
        {
            if (isGoalie) return;
            if (grab != GrabState.Off && (Stunned || Out || match.phase != LacrosseMatch.Phase.Playing && grab == GrabState.Down)) StopGrab();
            if (grab == GrabState.Up && !hasStick) StopGrab();
            float speed = Flat(velocity).magnitude;
            if (grab == GrabState.Down)
            {
                grabReach = Mathf.Clamp01(grabClock / grabSecs);
                if (grabReach >= 1f && Flat(GrabFeet(handT >= 0f ? 1f : -1f) - Pos).magnitude < GrabSpot + Mathf.Max(0f, grabClock - grabSecs)) TakeStick();
            }
            else if (grab == GrabState.Off) grabReach = hasStick ? 0f : Mathf.MoveTowards(grabReach, 0f, dt / GrabFadeSecs);

            if (grab == GrabState.Up)
            {
                // he needs the stick for something else now: up with it in a hurry
                bool hurry = HasBall || Swinging || scoopStick || Dashing || Spinning || drawSet;
                grabRise = Mathf.MoveTowards(grabRise, 1f, dt / StickGrab.UpSecs * (hurry ? 4f : 1f));
                LiftStick();
                if (grabRise >= 1f) StopGrab();
            }
            GrabBody(speed, dt);
            ShowGrab();
        }

        /// <summary>His hand closes on it: it is his, still lying exactly where it was.</summary>
        void TakeStick()
        {
            Transform lying = LooseStick;
            Quaternion back = Quaternion.Inverse(LevelYaw());
            grabFrom = back * (grabGrip - Pos);
            grabFromRot = back * lying.rotation;
            grabGoing = back * Flat(velocity);
            RestoreStick(); // (this forgets a pickup that is going on)
            grab = GrabState.Up;
            grabReach = 1f;
            grabRise = 0f;
            cantPickupUntil = Mathf.Max(cantPickupUntil, Time.time + StickGrab.UpSecs * 0.7f); // the head has to come off the grass first
            Sfx.Play(Sfx.StickDrop, isControlled ? 0.45f : 0.2f);
        }

        /// <summary>Puts the stick between the grass and his carry. The carry underneath is the live one, so nothing jumps at the end.</summary>
        void LiftStick()
        {
            Quaternion yaw = LevelYaw(), back = Quaternion.Inverse(yaw);
            Vector3 centre = Vector3.Scale(RigCentre, stickRig.localScale);
            float along = RigPocket.magnitude - StickGrab.Grip;
            Quaternion toRot = back * stickRig.rotation;
            Vector3 toGrip = back * (stickRig.position - Pos) + toRot * (centre + RigShaft * along);
            StickGrab.Path(grabFrom, grabFromRot, toGrip, toRot, RigShaft, handT >= 0f ? 1f : -1f, grabGoing, grabRise, out Vector3 grip, out Quaternion rot);
            stickRig.SetPositionAndRotation(Pos + yaw * (grip - rot * (centre + RigShaft * along)), yaw * rot);
        }

        /// <summary>His body bends down for it and straightens up again: the scoop's, on the run over his own stride.</summary>
        void GrabBody(float speed, float dt)
        {
            if (Scoops == null) return;
            bool down = grab == GrabState.Down, up = grab == GrabState.Up;
            int contact = Scoops.Contact(grabMix.move), last = Scoops.Count(grabMix.move) - 1;
            if (down) grabMix.frame = contact * grabReach;
            else if (up) grabMix.frame = Mathf.Lerp(contact, last, Mathf.Clamp01(grabRise * 1.15f));
            bool on = down || up && grabRise < 0.7f;
            grabMix.body = Mathf.MoveTowards(grabMix.body, on ? 1f : 0f, dt / (on ? ScoopInSecs : GrabFadeSecs));
            float feet = !on ? 0f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 3f, speed));
            grabMix.legs = Mathf.MoveTowards(grabMix.legs, feet, dt / 0.15f);
            grabMix.turn = 0f;
        }

        /// <summary>Every frame, for the body.</summary>
        void ShowGrab()
        {
            if (isGoalie || grabMix.body <= 0f || scoopMix.body > 0f) return;
            if (scoopArt == null) scoopArt = facingRoot.GetComponentInChildren<ScoopMotion>();
            if (scoopArt != null) scoopArt.Submit(grabMix);
        }
    }
}
