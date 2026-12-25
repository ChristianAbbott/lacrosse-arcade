using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Defense with the Defender V1 clips: L1 raises the stick, L1 + a flick of the right stick picks a check, R1 bumps, and L2
    /// shuffles through all of it. Which check is thrown changes how it looks, not its odds, reach, timing or cooldown.
    /// </summary>
    public partial class Athlete
    {
        const float AfterThrow = 0.35f; // a throw finishes its swing before the stick goes to defense

        DefenderMotion defenderArt;
        DefensePoser poser;
        FieldStickV3.Sample defenseSample;
        bool defenseOn;                 // the stick is on a defender pose this frame
        Vector3 defenseLastPos;
        float defenseLastYaw;

        /// <summary>The other team has the ball, or it is loose and was not just passed by one of ours.</summary>
        public bool Defending
        {
            get
            {
                if (isGoalie || Out || match == null || match.ball == null) return false;
                Ball b = match.ball;
                if (b.holder != null) return b.holder.team != team;
                return !(b.lastKind == Ball.ThrowKind.Pass && b.lastThrower != null && b.lastThrower.team == team);
            }
        }

        /// <summary>L1 / V is down on defense: the right stick throws checks and leaves the camera alone.</summary>
        public bool DefenseModifier
        {
            get { return isControlled && hasStick && Defending && match.phase == LacrosseMatch.Phase.Playing && Controls.UpHeld(); }
        }

        float flickCheckAt = -9f;
        /// <summary>He has just thrown a check with a flick (for the tutorial).</summary>
        public bool FlickChecked { get { return Time.time - flickCheckAt < 0.2f; } }

        /// <summary>Up = poke, down = lift, left and right = a slap that sweeps that way on the screen.</summary>
        void FlickCheck(Vector2 flick)
        {
            DefenderV1.Move move;
            if (Mathf.Abs(flick.y) >= Mathf.Abs(flick.x)) move = flick.y > 0f ? DefenderV1.Move.Poke : DefenderV1.Move.Lift;
            else
            {
                Vector3 way = match.cam != null ? match.cam.ToWorld(new Vector2(flick.x, 0f)) : new Vector3(flick.x, 0f, 0f);
                move = SlapToward(Vector3.Dot(way, Vector3.Cross(Vector3.up, facing)));
            }
            if (TryStickCheck(facing, false, move)) flickCheckAt = Time.time;
        }

        /// <summary>A slap sweeping to his own right (positive) or left.</summary>
        DefenderV1.Move SlapToward(float side) { return side < 0f == rightHanded ? DefenderV1.Move.SlapIn : DefenderV1.Move.SlapOut; }

        /// <summary>The check that fits where he is: a reach from behind a man who is getting away, otherwise a bump. Bots mix in the rest.</summary>
        DefenderV1.Move FittingCheck()
        {
            Athlete h = match.ball.holder;
            if (h == null || h.team == team) return DefenderV1.Move.Bump;
            Vector3 to = h.Pos - Pos;
            to.y = 0f;
            float d = to.magnitude;
            if (d > 0.9f && Vector3.Dot(to / d, h.heading) > 0.6f && Vector3.Dot(h.velocity, to / d) > 2.5f) return DefenderV1.Move.Trail;
            if (isControlled || d < 1.35f) return DefenderV1.Move.Bump;
            float r = Random.value;
            if (r < 0.35f) return DefenderV1.Move.Poke;
            if (r < 0.6f) return DefenderV1.Move.Lift;
            return SlapToward(Vector3.Dot(h.pocket.position - Pos, Vector3.Cross(Vector3.up, to)));
        }

        /// <summary>Works out this frame's defender pose. False = he is not playing defense, or the art is missing.</summary>
        bool TickDefense(float dt)
        {
            bool was = defenseOn;
            defenseOn = false;
            if (isGoalie) return false;
            if (defenderArt == null)
            {
                defenderArt = facingRoot.GetComponentInChildren<DefenderMotion>();
                if (defenderArt == null) return false;
                poser = new DefensePoser(defenderArt.Clips);
                defenseLastPos = Pos;
            }
            Quaternion yaw = LevelYaw();
            Vector3 moved = Pos - defenseLastPos;
            moved.y = 0f;
            float turned = Mathf.DeltaAngle(defenseLastYaw, yaw.eulerAngles.y);
            defenseLastPos = Pos;
            defenseLastYaw = yaw.eulerAngles.y;
            if (moved.magnitude > Mathf.Max(0.75f, dt * 25f) || dt <= 0.00001f) { moved = Vector3.zero; turned = 0f; } // put somewhere, not moved

            Athlete h = match.ball.holder;
            bool carrier = h != null && h.team != team;
            Vector3 stickAt = carrier ? h.pocket.position - Pos : Vector3.zero;
            poser.Tick(new DefensePoser.Now
            {
                dt = dt,
                velocity = dt > 0.00001f ? Quaternion.Inverse(yaw) * moved / dt : Vector3.zero,
                allowed = carryShoot != null && hasStick && !scoopStick && !Stunned && !drawSet && !HasBall && !Airborne
                          && Time.time - lastReleaseAt >= AfterThrow && (sticksUp || !PassComingToMe()),
                stance = stance && Defending,
                raise = sticksUp,
                checkAge = Time.time - checkStartAt,
                checkLanded = checkHit,
                turnRate = dt > 0.00001f ? turned / dt : 0f,
                carrierAt = carrier ? Vector3.Distance(h.Pos, Pos) : -1f,
                carrierSide = Vector3.Dot(stickAt, yaw * Vector3.right),
                hand = handT
            });
            defenseOn = poser.On;
            if (defenseOn && !was) EnterPose(dt, poser.Checking ? 0.08f : 0.14f);
            if (was && !defenseOn) leftV41At = Time.time - dt;
            return defenseOn;
        }

        void TakeDefensePose()
        {
            defenseSample = defenderArt.StickPose(poser.Mix);
            TakeSample(defenseSample, EnteredPose);
        }

        /// <summary>The body driver reads the mix even while it is fading out, so this goes in every frame.</summary>
        void PresentDefense()
        {
            if (defenderArt == null || poser == null) return;
            defenderArt.Submit(poser.Mix);
            if (!defenseOn || v41On || study == null && (study = facingRoot.GetComponentInChildren<FieldStickV3>()) == null) return;
            study.Present(stickRig.localScale.x > 0f ? defenseSample : CarryShootV41.Mirror(defenseSample));
        }

        void ResetDefense()
        {
            if (poser != null) poser.Reset();
            defenseOn = false;
            defenseLastPos = Pos;
        }
    }
}
