using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Decides which of the Defender V1 clips a defender shows, on which frame and how strongly. It only follows what the game has
    /// already decided (stance, stick up, a check and when it lands) and never feeds back into play.
    /// </summary>
    public sealed class DefensePoser
    {
        // ---- tuning (see TUNING.md)
        const float StanceSecs = 0.14f, LeaveSecs = 0.16f; // into the defender's body, and back out into a run
        const float RaiseSecs = 0.2f, LowerSecs = 0.24f;   // stick up, and down again
        const float CheckInSecs = 0.09f, CheckOutSecs = 0.12f;
        public const float ContactAt = 0.12f, WindowEnds = 0.28f; // when a check can land, the same as Athlete.ResolveStickCheck
        const float CheckLead = 10f;                       // source frames shown before contact
        const float ReachSpeed = 15f, RecoverSpeed = 69f;  // source frames a second: reaching for a stick not hit yet, and after
        const float ShuffleTravel = 0.431f;                // metres one authored shuffle step covers
        const float OwnFeetBelow = 2.35f, StrideAbove = 3f; // m/s: the authored steps are short, so faster than this the stride takes over
        const float FastestStep = 6.5f;                  // authored steps a second
        const float TurnSpeed = 75f, TurnRest = 0.45f;     // drop step: source frames a second, and the wait before another
        const float CloseFrom = 5f, CloseAgain = 2.5f;     // metres from the carrier, and seconds between two close-outs

        public struct Now
        {
            public float dt;
            public Vector3 velocity;   // measured, in the player's own facing: x to his right, z ahead
            public bool allowed;       // he has a stick, no ball and nothing else to do with his hands
            public bool stance, raise; // defensive stance, stick up
            public float checkAge;     // seconds since the last check began
            public bool checkLanded;
            public float turnRate;     // how fast the body is turning, degrees a second, positive to his right
            public float carrierAt;    // metres to the carrier, negative with no carrier
            public float carrierSide;  // which side of him the carrier's stick is on
            public float hand;
        }

        readonly DefenderV1 clips;
        DefenderMotion.Mix mix;
        float stanceIn, shown, upIn, checkBlend;
        float stepSide, sideFor, sideWas, turned, turnRestUntil, closeRest, clock;
        bool checking, retreating, turning;

        public DefensePoser(DefenderV1 source) { clips = source; }

        /// <summary>The stick belongs to the defender clips this frame.</summary>
        public bool On { get; private set; }
        public DefenderMotion.Mix Mix { get { return mix; } }
        public bool Checking { get { return checking; } }

        public void Reset()
        {
            mix = default;
            stanceIn = shown = upIn = checkBlend = stepSide = sideFor = sideWas = turned = turnRestUntil = closeRest = 0f;
            checking = retreating = turning = On = false;
        }

        public void Check(DefenderV1.Move move)
        {
            mix.check = move;
            mix.checkFrame = CheckFrom(move);
            checking = true;
        }

        float CheckFrom(DefenderV1.Move move) { return Mathf.Max(0f, clips.Contact(move) - CheckLead); }

        static float Ramp(float lo, float hi, float v) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lo, hi, v)); }

        public void Tick(in Now n)
        {
            float dt = n.dt;
            clock += dt;
            if (!n.allowed) checking = false; // he has the ball, was hit or lost his stick: drop it at once

            TickCheck(n);
            TickRaise(n);

            bool stance = n.allowed && n.stance;
            stanceIn = Mathf.MoveTowards(stanceIn, stance ? 1f : 0f, dt / (stance ? StanceSecs : LeaveSecs));
            On = n.allowed && (stance || upIn > 0f || n.raise || checking);
            shown = Mathf.MoveTowards(shown, On ? 1f : 0f, dt / (checking ? CheckInSecs : On ? StanceSecs : LeaveSecs));

            float speed = new Vector2(n.velocity.x, n.velocity.z).magnitude;
            TickFeet(n, stance, speed);

            mix.body = Mathf.SmoothStep(0f, 1f, shown);
            mix.guard = Mathf.SmoothStep(0f, 1f, stanceIn);
            mix.hand = n.hand;
            mix.idleTime = Mathf.Repeat(mix.idleTime + dt, 6f); // a whole number of both loops
        }

        // the authored contact frame shows at the moment a check can first land
        void TickCheck(in Now n)
        {
            if (checking)
            {
                float contact = clips.Contact(mix.check);
                if (n.checkAge < ContactAt) mix.checkFrame = Mathf.Lerp(CheckFrom(mix.check), contact, n.checkAge / ContactAt);
                else
                {
                    mix.checkFrame = Mathf.Max(mix.checkFrame, contact);
                    mix.checkFrame += n.dt * (n.checkAge < WindowEnds && !n.checkLanded ? ReachSpeed : RecoverSpeed);
                    if (mix.checkFrame >= clips.Count(mix.check) - 1) checking = false;
                }
            }
            checkBlend = Mathf.MoveTowards(checkBlend, checking ? 1f : 0f, n.dt / (checking ? CheckInSecs : CheckOutSecs));
            mix.checkIn = Mathf.SmoothStep(0f, 1f, checkBlend);
        }

        void TickRaise(in Now n)
        {
            // a check ends in guard, so a stick still wanted up is raised from there along the authored path, outside the cage
            if (checking && checkBlend >= 1f) upIn = 0f;
            else if (!checking) upIn = Mathf.MoveTowards(upIn, n.allowed && n.raise ? 1f : 0f, n.dt / (n.raise ? RaiseSecs : LowerSecs));
            mix.up = upIn;
            mix.deny = upIn <= 0f ? 0f : Mathf.MoveTowards(mix.deny, upIn >= 1f ? 1f : 0f, n.dt / 0.1f);
        }

        void TickFeet(in Now n, bool stance, float speed)
        {
            float dt = n.dt, x = n.velocity.x, z = n.velocity.z;
            float across = Mathf.Abs(x) / Mathf.Max(speed, 0.15f);
            // slow, his short steps go any way he does (FieldPlayerLocomotion turns them); faster they are for going sideways
            float side = stanceIn * Ramp(0.1f, 0.45f, speed) * Mathf.Max(Ramp(0.45f, 0.75f, across), 1f - Ramp(OwnFeetBelow, StrideAbove, speed));
            if (across > 0.25f && speed > 0.1f || stepSide == 0f) stepSide = x < 0f ? -1f : 1f; // straight ahead he keeps leading with the same foot
            mix.lead = stepSide;
            float ease = dt / 0.12f;
            mix.right = Mathf.MoveTowards(mix.right, stepSide > 0f ? side : 0f, ease);
            mix.left = Mathf.MoveTowards(mix.left, stepSide < 0f ? side : 0f, ease);
            float shuffling = Mathf.Min(1f, mix.right + mix.left);
            if (shuffling < 0.01f) mix.step = 0f; // the next one starts on a planted foot
            else mix.step = Mathf.Repeat(mix.step + Mathf.Min(speed * dt / ShuffleTravel, FastestStep * dt), 1f);

            TickTurn(n, stance, speed);

            float still = 1f - Ramp(0.1f, 0.7f, speed);
            float own = (1f - Ramp(OwnFeetBelow, StrideAbove, speed)) * Mathf.Max(still, Mathf.Max(shuffling, mix.turnIn));
            mix.feet = Mathf.MoveTowards(mix.feet, own, dt / 0.13f); // he stops harder than legs can be seen to change
        }

        // hips open into a drop step when he has to change direction, give ground or turn to stay with his man
        void TickTurn(in Now n, bool stance, float speed)
        {
            float dt = n.dt, x = n.velocity.x, z = n.velocity.z;
            float way = Mathf.Abs(x) > 1.2f ? Mathf.Sign(x) : 0f;
            float open = 0f;
            if (way != 0f)
            {
                if (way == sideWas) sideFor += dt;
                else { if (sideWas != 0f && sideFor > 0.15f) open = way; sideWas = way; sideFor = 0f; }
            }
            bool back = z < (retreating ? -0.6f : -1.5f);
            if (back && !retreating) open = Mathf.Abs(x) > 0.4f ? Mathf.Sign(x) : n.carrierSide >= 0f ? 1f : -1f;
            retreating = back;
            turned = Mathf.Lerp(turned + n.turnRate * dt, 0f, 1f - Mathf.Exp(-dt / 0.25f)); // about the last quarter second
            if (Mathf.Abs(turned) > 35f) open = Mathf.Sign(turned);

            if (turning)
            {
                mix.turnFrame += TurnSpeed * dt;
                if (!stance || mix.turnFrame >= clips.Count(mix.turn) - 1) { turning = false; turnRestUntil = clock + TurnRest; }
            }
            else if (stance && mix.turnIn <= 0f && clock >= turnRestUntil)
            {
                if (open != 0f) StartTurn(open > 0f ? DefenderV1.Move.DropRight : DefenderV1.Move.DropLeft);
                else if (z > 2f && n.carrierAt > 1.5f && n.carrierAt < CloseFrom && clock >= closeRest)
                {
                    StartTurn(DefenderV1.Move.Close);
                    closeRest = clock + CloseAgain;
                }
            }
            mix.turnIn = Mathf.MoveTowards(mix.turnIn, turning ? 1f : 0f, dt / (turning ? 0.1f : 0.15f));
        }

        void StartTurn(DefenderV1.Move move)
        {
            mix.turn = move;
            mix.turnFrame = 0f;
            turning = true;
            turned = 0f;
        }
    }
}
