using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// One lacrosse player. Driven either by the human (isControlled) or by simple bot AI.
    /// Core skill loop: aim independently of movement, hold shoot to charge, release in the sweet spot.
    /// </summary>
    public partial class Athlete : MonoBehaviour
    {

        public int team;
        public int index;
        public LacrosseMatch match;
        public CharacterController cc;
        public Transform facingRoot;
        public Transform pocket;
        public GameObject ring;

        // ---- screens (picks) ----
        /// <summary>Set by the controls / AI each frame: this player is planting to set a screen.</summary>
        public bool screening;
        bool wasScreening;
        float screenSince;
        public float screenedUntil;           // a defender who just ran into a screen
        GameObject screenDisc;
        // bot screener state
        Athlete screenTarget;
        bool screenActive;
        float screenEndAt, screenCooldownAt;
        public float rollUntil;               // after a screen the screener rolls to the cage
        public bool IsScreen { get { return screening && Time.time - screenSince > 0.25f; } }
        /// <summary>Setting a screen or rolling off one: the offense brain leaves this player to the screen code.</summary>
        public bool Busy { get { return screenActive || Time.time < rollUntil; } }
        public bool Screened { get { return Time.time < screenedUntil; } }

        public Transform stickRig;
        public bool rightHanded = true;
        float handT = 1f;
        float nextHandSwitchAt;
        float nextHandAiAt;

        // knockdowns / "yard sale"
        public bool hasStick = true;
        float knockdownUntil;
        float dazeUntil;
        float fallT;
        Vector3 fallDir = Vector3.forward;
        Quaternion yawRot = Quaternion.identity;
        GameObject droppedStick;
        bool holdUsed;
        float goalieReactAt;
        float goalieNoise;
        float goalieNoiseStickX, goalieNoiseStickY;
        bool goalieStickActive;
        Vector3 goalieStickTarget;
        Vector3 gOff;
        float gPitch = -38f;

        // defence / dodging
        public bool stance;
        bool stancePrev;
        Vector3 stanceFace = Vector3.forward;
        public bool sticksUp;
        float sticksUpT;
        float stanceT;
        public float pressuredUntil;
        /// <summary>Set when a carrier's dodge gets past this defender: he is a step behind (slower, cannot check or body-block) for a moment.</summary>
        public float beatenUntil;
        Vector3 trackPos;
        bool trackInit;
        float blockReadyAt;
        float scoopUntil;
        float contestUntil = -1f;

        // manual stick check
        float checkStartAt = -9f;
        float checkReadyAt;
        bool checkResolved = true;
        bool checkHit;
        Vector3 checkDir = Vector3.forward;
        public bool Swinging { get { return Time.time < checkStartAt + 0.28f; } }

        // limbs
        Transform legL, legR, armL, armR, foreL, foreR; // arms are two segments (upper + forearm) solved onto the stick
        const float UpperLen = 0.55f, ForeLen = 0.6f;
        float walkPhase;
        float dodgeReadyAt;
        bool dashIsDodge;
        bool dashHit;
        Vector3 laneDir = Vector3.forward;
        bool aimActive;
        Vector3 heading = Vector3.forward; // the way the body is pointing/running; it turns at a limited rate

        public bool isControlled;
        public bool isGoalie;
        float shootDist = 10f;
        public Vector3 homePos;
        public Vector3 facing = Vector3.forward;
        public Vector3 velocity;

        public float charge;
        public bool charging;
        public float stunUntil;
        public float cantPickupUntil;
        public float dashUntil;
        public float dashReadyAt;
        public float pickupTime;
        public Athlete receivedFrom;
        float passHold = 1.0f, probeSideUntil;
        float probeSide = 1f;
        float nextDecisionAt;
        Vector3 dashDir;

        public Vector3 Pos { get { return transform.position; } }
        public bool HasBall { get { return match != null && match.ball != null && match.ball.holder == this; } }
        public bool Stunned { get { return Time.time < stunUntil; } }
        public bool Dashing { get { return Time.time < dashUntil; } }
        public Vector3 AttackDir { get { return team == 0 ? Vector3.forward : Vector3.back; } }

        // ---------------------------------------------------------------- creation

        public static Athlete Create(LacrosseMatch m, Transform parent, int team, int index, Vector3 pos, bool goalie = false)
        {
            var root = new GameObject((team == 0 ? "Blue_" : "Orange_") + (goalie ? "Goalie" : index.ToString()));
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var a = root.AddComponent<Athlete>();
            a.match = m;
            a.team = team;
            a.index = index;
            a.isGoalie = goalie;
            a.homePos = pos;
            if (goalie) a.rightHanded = Random.value < 0.8f; // a goalie keeps one dominant hand for the whole game
            // your own player starts with the stick hand picked on the TEAM & PLAYER screen
            if (team == 0 && index == 0 && !goalie)
            {
                a.rightHanded = !TeamSetup.LeftHanded;
                if (!LacrosseMatch.Sim) a.ApplyBuild(TeamSetup.Build);
            }
            a.facing = a.AttackDir;
            a.heading = a.AttackDir;

            a.cc = root.AddComponent<CharacterController>();
            a.cc.height = 1.8f;
            a.cc.radius = 0.45f;
            a.cc.center = new Vector3(0f, 0.9f, 0f);
            a.cc.stepOffset = 0.1f;

            Color tc = team == 0 ? Mats.Blue : Mats.Orange;
            if (goalie) tc = new Color(tc.r * 0.55f, tc.g * 0.55f, tc.b * 0.55f);
            var fr = new GameObject("Facing").transform;
            fr.SetParent(root.transform, false);
            a.facingRoot = fr;

            Color light = new Color(Mathf.Min(1f, tc.r * 1.15f + 0.05f), Mathf.Min(1f, tc.g * 1.15f + 0.05f), Mathf.Min(1f, tc.b * 1.15f + 0.05f));
            Color skin = Mats.Skin;
            Color pants = new Color(tc.r * 0.4f, tc.g * 0.4f, tc.b * 0.4f);
            Color sock = new Color(0.92f, 0.92f, 0.9f);
            Color glove = new Color(0.1f, 0.1f, 0.12f);
            Color cage = new Color(0.16f, 0.16f, 0.18f);

            // torso: jersey with a taper, shoulder pads and a belt
            Mats.Prim(PrimitiveType.Capsule, fr, "Body", new Vector3(0f, 1.22f, 0f), new Vector3(0.78f, 0.5f, 0.6f), tc, false);
            Mats.Prim(PrimitiveType.Sphere, fr, "ChestPad", new Vector3(0f, 1.48f, 0.02f), new Vector3(0.86f, 0.42f, 0.56f), tc, false);
            Mats.Prim(PrimitiveType.Sphere, fr, "ShoulderL", new Vector3(-0.44f, 1.6f, 0f), Vector3.one * 0.3f, light, false);
            Mats.Prim(PrimitiveType.Sphere, fr, "ShoulderR", new Vector3(0.44f, 1.6f, 0f), Vector3.one * 0.3f, light, false);
            Mats.Prim(PrimitiveType.Cube, fr, "Belt", new Vector3(0f, 0.86f, 0f), new Vector3(0.6f, 0.07f, 0.44f), glove, false);
            Mats.Prim(PrimitiveType.Cylinder, fr, "Neck", new Vector3(0f, 1.72f, 0f), new Vector3(0.18f, 0.06f, 0.18f), skin, false);

            // legs: socks, shorts over the thighs, cleats
            a.legL = LimbPivot(fr, "LegL", new Vector3(-0.2f, 0.8f, 0f), 0.8f, 0.24f, sock);
            a.legR = LimbPivot(fr, "LegR", new Vector3(0.2f, 0.8f, 0f), 0.8f, 0.24f, sock);
            foreach (var leg in new[] { a.legL, a.legR })
            {
                Mats.Prim(PrimitiveType.Cylinder, leg, "Shorts", new Vector3(0f, -0.2f, 0f), new Vector3(0.33f, 0.21f, 0.33f), pants, false);
                Mats.Prim(PrimitiveType.Cube, leg, "Cleat", new Vector3(0f, -0.78f, 0.08f), new Vector3(0.22f, 0.1f, 0.4f), glove, false);
            }

            // arms: team-coloured sleeves, big gloves
            a.armL = LimbPivot(fr, "ArmL", new Vector3(-0.42f, 1.6f, 0f), UpperLen, 0.17f, tc);
            a.armR = LimbPivot(fr, "ArmR", new Vector3(0.42f, 1.6f, 0f), UpperLen, 0.17f, tc);
            a.foreL = LimbPivot(a.armL, "ForeL", new Vector3(0f, -UpperLen, 0f), ForeLen, 0.15f, skin);
            a.foreR = LimbPivot(a.armR, "ForeR", new Vector3(0f, -UpperLen, 0f), ForeLen, 0.15f, skin);
            Mats.Prim(PrimitiveType.Sphere, a.foreL, "GloveL", new Vector3(0f, -ForeLen, 0f), new Vector3(0.26f, 0.26f, 0.3f), glove, false);
            Mats.Prim(PrimitiveType.Sphere, a.foreR, "GloveR", new Vector3(0f, -ForeLen, 0f), new Vector3(0.26f, 0.26f, 0.3f), glove, false);

            // helmet: shell, team-coloured stripe and a face cage
            Mats.Prim(PrimitiveType.Sphere, fr, "Helmet", new Vector3(0f, 1.87f, 0f), new Vector3(0.52f, 0.5f, 0.54f), Color.white, false);
            Mats.Prim(PrimitiveType.Cube, fr, "HelmetStripe", new Vector3(0f, 2.11f, 0f), new Vector3(0.07f, 0.04f, 0.46f), tc, false);
            for (int bi = 0; bi < 3; bi++)
                Mats.Prim(PrimitiveType.Cube, fr, "Cage" + bi, new Vector3(0f, 1.8f + bi * 0.065f, 0.3f), new Vector3(0.36f - bi * 0.02f, 0.025f, 0.03f), cage, false);
            Mats.Prim(PrimitiveType.Cube, fr, "CageL", new Vector3(-0.15f, 1.86f, 0.29f), new Vector3(0.025f, 0.22f, 0.03f), cage, false);
            Mats.Prim(PrimitiveType.Cube, fr, "CageR", new Vector3(0.15f, 1.86f, 0.29f), new Vector3(0.025f, 0.22f, 0.03f), cage, false);
            Mats.Prim(PrimitiveType.Cube, fr, "Face", new Vector3(0f, 1.85f, 0.255f), new Vector3(0.26f, 0.18f, 0.05f), skin, false);

            var rig = new GameObject("StickRig").transform;
            rig.SetParent(fr, false);
            a.stickRig = rig;

            var shaft = Mats.Prim(PrimitiveType.Cylinder, rig, "StickShaft", new Vector3(0.5f, 1.0f, 0.4f), new Vector3(0.06f, 0.75f, 0.06f), Mats.Stick, false);
            shaft.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
            // stick head: built in its own frame, rotated so its flat face contains the shaft axis (like a real stick).
            // With the shaft held vertical the face looks straight at the shooter.
            var head = new GameObject("Head").transform;
            head.SetParent(rig, false);
            head.localPosition = new Vector3(0.5f, 1.43f, 1.01f);   // the tip of the shaft = the pocket
            head.localRotation = Quaternion.Euler(55f, 0f, 0f);
            Color netc = goalie ? new Color(0.86f, 0.87f, 0.9f) : new Color(0.2f, 0.2f, 0.22f);
            float hw2 = goalie ? 0.27f : 0.14f;      // half-width of the head at the top
            float hh = goalie ? 0.62f : 0.34f;       // height of the head
            float hy = goalie ? 0.14f : 0f;          // goalie head extends further up the shaft axis
            float lean = goalie ? 10f : 0f;          // rails taper inward toward the throat
            var rl = Mats.Prim(PrimitiveType.Cube, head, "HeadL", new Vector3(-hw2 * (goalie ? 0.82f : 1f), hy, 0f), new Vector3(0.04f, hh, 0.06f), Mats.Stick, false);
            var rr = Mats.Prim(PrimitiveType.Cube, head, "HeadR", new Vector3(hw2 * (goalie ? 0.82f : 1f), hy, 0f), new Vector3(0.04f, hh, 0.06f), Mats.Stick, false);
            rl.transform.localRotation = Quaternion.Euler(0f, 0f, lean);
            rr.transform.localRotation = Quaternion.Euler(0f, 0f, -lean);
            Mats.Prim(PrimitiveType.Cube, head, "HeadTop", new Vector3(0f, hy + hh * 0.5f, 0f), new Vector3(hw2 * 2f + 0.04f, 0.045f, 0.06f), Mats.Stick, false);
            Mats.Prim(PrimitiveType.Cube, head, "HeadNet", new Vector3(0f, hy, 0f), new Vector3(hw2 * (goalie ? 1.65f : 2f) - 0.03f, hh - 0.04f, 0.012f), netc, false);
            if (goalie)
            {
                Mats.Prim(PrimitiveType.Cube, head, "HeadBottom", new Vector3(0f, hy - hh * 0.5f, 0f), new Vector3(hw2 * 1.1f, 0.045f, 0.06f), Mats.Stick, false);
                // goalie gear: a big chest protector
                Mats.Prim(PrimitiveType.Sphere, fr, "GoalieChest", new Vector3(0f, 1.38f, 0.08f), new Vector3(0.9f, 0.6f, 0.64f), new Color(0.82f, 0.83f, 0.86f), false);
            }

            var pk = new GameObject("Pocket").transform;
            pk.SetParent(rig, false);
            pk.localPosition = new Vector3(0.5f, 1.43f, 1.01f);
            a.pocket = pk;

            var ring = Mats.Prim(PrimitiveType.Cylinder, root.transform, "ControlRing", new Vector3(0f, 0.03f, 0f), new Vector3(1.6f, 0.01f, 1.6f), new Color(1f, 0.92f, 0.2f), false);
            ring.SetActive(false);
            a.ring = ring;
            var disc = Mats.Prim(PrimitiveType.Cylinder, root.transform, "ScreenDisc", new Vector3(0f, 0.04f, 0f), new Vector3(2.2f, 0.01f, 2.2f), new Color(0.3f, 0.9f, 1f), false);
            disc.SetActive(false);
            a.screenDisc = disc;
            return a;
        }

        static Transform LimbPivot(Transform parent, string name, Vector3 pivotPos, float length, float thick, Color c)
        {
            var pv = new GameObject(name).transform;
            pv.SetParent(parent, false);
            pv.localPosition = pivotPos;
            // capsule height = 2 x its Y scale, hanging straight down from the pivot
            Mats.Prim(PrimitiveType.Capsule, pv, name + "Mesh", new Vector3(0f, -length * 0.5f, 0f), new Vector3(thick, length * 0.5f, thick), c, false);
            return pv;
        }

        public void Teleport(Vector3 pos, Vector3 face)
        {
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            velocity = Vector3.zero;
            facing = face;
            heading = face;
            yawRot = Quaternion.LookRotation(face);
            facingRoot.rotation = yawRot;
            fallT = 0f;
            knockdownUntil = 0f;
            dazeUntil = 0f;
            RestoreStick();
            charge = 0f;
            charging = false;
            stunUntil = 0f;
            dashUntil = 0f;
            cantPickupUntil = 0f;
            checkStartAt = -9f;
            checkResolved = true;
            pressuredUntil = 0f;
        }

        // ---------------------------------------------------------------- update

        // box score, and the multipliers from your player's build (1 = normal)
        [System.NonSerialized] public int statGoals, statAssists, statSaves, statGroundBalls;
        float runMul = 1f, stanceMul = 1f, shotPowerMul = 1f, shotErrMul = 1f, checkMul = 1f;
        public void ClearStats() { statGoals = statAssists = statSaves = statGroundBalls = 0; receivedFrom = null; }

        void ApplyBuild(int build)
        {
            if (build == 1) { runMul = 1.08f; shotPowerMul = 0.93f; }                                   // speedster
            else if (build == 2) { shotPowerMul = 1.08f; shotErrMul = 0.7f; runMul = 0.96f; }           // shooter
            else if (build == 3) { checkMul = 1.25f; stanceMul = 1.1f; shotErrMul = 1.25f; }            // defender
        }

        float callUntil; // you asked for the ball and are waiting on your carrier

        /// <summary>A bot carrier looks for your call: he throws it if the lane to you is open, so get free first.</summary>
        bool TryAnswerCall()
        {
            Athlete me = match.controlled;
            if (me == null || me.Out || !me.hasStick || me == this || me.team != team || Time.time > me.callUntil || pendingThrow) return false;
            if (Time.time - pickupTime < 0.3f) return false;
            if (match.PassWouldBeOverAndBack(team, Pos, me.Pos) || !CallLaneClear(Pos, me.Pos)) return false;
            me.callUntil = 0f;
            PassTo(me);
            return true;
        }

        void Update()
        {
            if (match.Paused) return;
            float dt = Time.deltaTime;
            if (match.Loading) // settle into the ready pose behind the loading screen
            {
                velocity = Vector3.zero;
                AnimateHand(dt);
                AnimateLimbs(dt);
                ApplyFacing(dt);
                return;
            }
            if (Out)
            {
                // serving time: stand in the box. The clock only runs while the ball is live.
                velocity = Vector3.zero;
                if (match.phase == LacrosseMatch.Phase.Playing && !match.Recouping)
                {
                    penaltyLeft -= dt;
                    if (penaltyLeft <= 0f) { penaltyLeft = 0.001f; LeaveBox(); }
                }
                AnimateHand(dt);
                AnimateLimbs(dt);
                ApplyFacing(dt);
                return;
            }
            AnimateHand(dt);
            AnimateLimbs(dt);
            if (match.phase != LacrosseMatch.Phase.Playing)
            {
                velocity = Vector3.zero;
                ApplyFacing(dt);
                return;
            }

            stance = false; // set again below by the human's LT, or by the bot's defensive AI
            sticksUp = false;
            screening = false;
            Vector3 desired;
            if (Stunned) { desired = Vector3.zero; charge = 0f; charging = false; shotPhase = ShotPhase.None; }
            else if (isGoalie) desired = AiGoalie();
            else if (isControlled) desired = HumanControl(dt);
            else desired = AiControl();

            if (pendingThrow)
            {
                if (!HasBall || Stunned) pendingThrow = false;
                else if (Time.time >= pendingAt) { pendingThrow = false; ThrowNow(pDir, pSpeed, pDist, pHeight, pKind); }
            }
            Locomote(desired, dt);
            if (screening && !wasScreening) screenSince = Time.time;
            wasScreening = screening;
            if (screenDisc != null && screenDisc.activeSelf != IsScreen) screenDisc.SetActive(IsScreen);
            EnforceCrease();
            TryPickup();
            TryRetrieveStick();
            StanceCheck(dt);
            ResolveStickCheck();
            BlockBalls();
            CheckStrip();
            ApplyFacing(dt);
        }

        // ---------------------------------------------------------------- stick hand

        /// <summary>World direction of the side the stick (and ball) is on.</summary>
        public Vector3 StickSide { get { return facingRoot.right * (rightHanded ? 1f : -1f); } }

        public void SwitchHand()
        {
            if (Time.time < nextHandSwitchAt) return;
            rightHanded = !rightHanded;
            nextHandSwitchAt = Time.time + 0.3f;
        }

        void AnimateHand(float dt)
        {
            handT = Mathf.MoveTowards(handT, rightHanded ? 1f : -1f, dt * 10f);
            float sx = Mathf.Abs(handT) < 0.05f ? (handT < 0f ? -0.05f : 0.05f) : handT;
            stickRig.localScale = new Vector3(sx, 1f, 1f); // mirrors the stick (and pocket) to the other side
        }

        float bob;

        void AnimateLimbs(float dt)
        {
            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            walkPhase += speed * dt * 1.5f;
            float amp = Mathf.Clamp01(speed / 6f);
            bob = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.075f * amp + Mathf.Sin(Time.time * 2.2f + index) * 0.008f * (1f - amp); // run bounce + idle breathing
            float swing = Mathf.Sin(walkPhase) * (35f + 25f * amp) * amp;

            sticksUpT = Mathf.MoveTowards(sticksUpT, sticksUp ? 1f : 0f, dt * 9f);
            float st = Mathf.Clamp01(stanceT);
            float sgn = handT >= 0f ? 1f : -1f;

            if (legL != null)
            {
                if (isGoalie)
                {
                    // goalie: feet about shoulder width, slight knee bend, on the balls of the feet
                    float stepL = Mathf.Max(0f, -saveSide), stepR = Mathf.Max(0f, saveSide);
                    legL.localRotation = Quaternion.Euler(swing * 0.5f, 0f, -3f - 28f * stepL);
                    legR.localRotation = Quaternion.Euler(-swing * 0.5f, 0f, 3f + 28f * stepR);
                }
                else
                {
                    legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
                    legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                }

            }

            // throwing motion: cock the stick back over the shoulder while winding up / just before a pass, then whip it forward and follow through
            float ctgt, crate;
            if (pendingThrow || shotPhase != ShotPhase.None) { ctgt = shotPhase != ShotPhase.None ? 0.3f + 0.7f * charge : 1f; crate = 9f; }
            else if (Time.time - lastReleaseAt < 0.16f) { ctgt = -0.8f; crate = 26f; }
            else { ctgt = 0f; crate = 4.5f; }
            cock = Mathf.MoveTowards(cock, ctgt, crate * dt);
            if (!isGoalie || pendingThrow || Time.time - lastReleaseAt < 0.36f)
            {
                PoseStick(dt, speed); // the keeper uses the same throwing motion for his clears
                return;
            }
            if (isGoalie)
            {
                // the goalie's stick reaches out to the ball's line: move the pocket toward the save target
                Vector3 pocketLocal = facingRoot.InverseTransformPoint(pocket.position);
                Vector3 wantOff = goalieStickActive ? facingRoot.InverseTransformPoint(goalieStickTarget) - (pocketLocal - gOff) : Vector3.zero;
                gOff = Vector3.MoveTowards(gOff, wantOff, (goalieStickActive ? 11f : 4f) * dt);
                // (gOff is applied to the guard-pose target below)
            }
            if (isGoalie)
            {
                // Guard stance (per the goalie tutorial): stick straight up (no "ramp"), face flat to the shooter, held right
                // above the stick-side shoulder, top hand at shoulder height with the bottom hand ~14 inches below it.
                // When reaching low the stick tips forward so the hands can still hold it.
                float lowT = goalieStickActive ? Mathf.Clamp01((1.6f - goalieStickTarget.y) / 1.3f) : 0f;
                gPitch = Mathf.MoveTowards(gPitch, Mathf.Lerp(-55f, 15f, lowT), 170f * dt);
                Quaternion grd = Quaternion.AngleAxis(gPitch, Vector3.right);
                Vector3 gc0 = new Vector3(0.5f * sgn, 1.0f, 0.4f);               // centre of the shaft in rig space (mirrored for lefties)
                Vector3 gTarget = new Vector3(0.46f * sgn, 1.28f + 0.1f * goalieSet, 0.40f) + gOff; // clear of the helmet, up a little when set // where that centre should be, in body space
                Quaternion rot = grd;
                stickRig.localPosition = gTarget - rot * Vector3.Scale(gc0, new Vector3(1f, 1f, 1f));
                stickRig.localRotation = rot;
                SyncStick();
            }
        }

        // Both hands stay on the stick (one-handed play is illegal): top hand = stick-side arm, bottom hand = the other arm.
        void LateUpdate()
        {
            if (armL == null) return;
            if (!hasStick)
            {
                armL.localRotation = Quaternion.identity;
                armR.localRotation = Quaternion.identity;
                foreL.localRotation = Quaternion.Euler(-20f, 0f, 0f);
                foreR.localRotation = Quaternion.Euler(-20f, 0f, 0f);
                return;
            }
            float sgn = handT >= 0f ? 1f : -1f;
            Vector3 centre = new Vector3(0.5f, 1.0f, 0.4f);
            Vector3 dir = new Vector3(0f, 0.574f, 0.819f); // shaft direction in the stick rig
            float topOff = isGoalie ? 0.14f : 0.15f, botOff = isGoalie ? 0.22f : 0.30f; // goalie: hands ~14 inches apart
            Vector3 topHand = stickRig.TransformPoint(centre + dir * topOff);
            Vector3 botHand = stickRig.TransformPoint(centre - dir * botOff);
            bool right = sgn > 0f;
            SolveArm(armR, foreR, right ? topHand : botHand, 1f);
            SolveArm(armL, foreL, right ? botHand : topHand, -1f);
        }

        void SolveArm(Transform upper, Transform fore, Vector3 target, float side)
        {
            Vector3 sh = upper.position;
            Vector3 d = target - sh;
            float L = d.magnitude;
            float reach = UpperLen + ForeLen - 0.02f;
            if (L < 0.12f) return;
            Vector3 dn = d / L;
            L = Mathf.Min(L, reach);
            float cosA = Mathf.Clamp((UpperLen * UpperLen + L * L - ForeLen * ForeLen) / (2f * UpperLen * L), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            // elbow points out and down
            Vector3 pole = facingRoot.right * side * 0.7f + Vector3.down * 0.7f;
            Vector3 perp = pole - dn * Vector3.Dot(pole, dn);
            perp = perp.sqrMagnitude > 0.0001f ? perp.normalized : Vector3.down;
            Vector3 elbow = sh + dn * (UpperLen * cosA) + perp * (UpperLen * sinA);
            upper.rotation = Quaternion.FromToRotation(Vector3.down, elbow - sh);
            fore.rotation = Quaternion.FromToRotation(Vector3.down, (sh + dn * L) - elbow);
        }

        /// <summary>Bots keep the stick on the side away from the nearest defender.</summary>
        void ShieldHandAi()
        {
            if (Time.time < nextHandAiAt) return;
            nextHandAiAt = Time.time + 0.35f;
            Athlete near = null;
            float nd = 7f;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out) continue;
                float dd = Vector3.Distance(Pos, o.Pos);
                if (dd < nd) { nd = dd; near = o; }
            }
            if (near == null) return;
            Vector3 to = near.Pos - Pos;
            to.y = 0f;
            float side = Vector3.Dot(to.normalized, facingRoot.right); // + = defender on my right
            if (side > 0.3f && rightHanded) SwitchHand();
            else if (side < -0.3f && !rightHanded) SwitchHand();
        }

        void Locomote(Vector3 desired, float dt)
        {
            float speed = HasBall ? 6.6f : (isGoalie ? 6.2f : 7.8f);
            if (charging) speed *= 1f - 0.35f * charge;
            if (Time.time < dazeUntil) speed *= 0.55f; // dazed after a big hit
            float accel = 30f;
            bool omni = stance || isGoalie; // the stance (and the goalie) can shuffle in any direction
            if (stance)
            {
                // two hands on the stick, facing the carrier: back-pedal and side shuffle are slower than stepping forward
                // facing direction = normal speed; side shuffle = slower; back-pedal = slowest. Planted feet also mean slower
                // direction changes, so a fast carrier can beat a defender who stays in the stance.
                float fd = desired.sqrMagnitude > 0.01f ? Vector3.Dot(desired.normalized, facing) : 1f;
                speed = fd < -0.3f ? 5.0f : (fd < 0.3f ? 5.9f : 7.8f);
                Athlete bh = match.ball.holder;
                if (bh == null || bh.team == team) speed = Mathf.Min(speed, 6f); // on offense it is a controlled shuffle, not a run
                if (HasBall) speed *= 0.9f; // shuffling with the ball is slower than carrying it
                accel = 50f;
            }
            else if (isGoalie) accel = 45f;
            if (sticksUp) speed *= 0.8f;
            if (screening) speed *= 0.25f; // planted: a screen is a wall, not a runner
            speed *= runMul * (stance ? stanceMul : 1f);
            Vector3 screenPush = Vector3.zero;
            if (!isGoalie)
            {
                foreach (var o in match.athletes)
                {
                    if (o.team == team || !o.IsScreen) continue;
                    Vector3 toS = o.Pos - Pos; toS.y = 0f;
                    float ds = toS.magnitude;
                    if (ds > 1.5f || ds < 0.01f) continue;
                    // running into a set screen: slowed, can't go through him, and the defender is flagged as screened
                    speed *= 0.45f;
                    screenedUntil = Time.time + 0.7f;
                    screenPush = toS / ds;
                }
            }
            if (HasBall && Time.time < pressuredUntil && !Dashing) speed *= 0.9f; // a defender in your face with two hands on his stick
            if (Time.time < scoopUntil) speed *= 0.5f;
            if (Time.time < beatenUntil) speed *= 0.5f; // beaten: a step behind
            float tc = Time.time - checkStartAt;
            if (tc >= 0f && tc < 0.28f) speed *= 0.6f;                 // committed to a swing
            else if (tc >= 0.28f && tc < 0.7f && !checkHit) speed *= 0.7f; // whiffed: out of position for a moment
            Vector3 target = desired * speed;
            if (screenPush.sqrMagnitude > 0.01f && Vector3.Dot(target, screenPush) > 0f) target -= Vector3.Project(target, screenPush) * 0.9f;
            if (!omni)
            {
                // Run the way you're facing: the body turns toward the stick direction at a limited rate (slower the
                // faster you run), and you only get full speed once you're lined up. No changing direction on a dime.
                float mag = Mathf.Clamp01(desired.magnitude);
                if (mag > 0.1f && !Dashing && !Stunned)
                {
                    Vector3 dn = desired.normalized;
                    float spd = new Vector3(velocity.x, 0f, velocity.z).magnitude;
                    float turnRate = Mathf.Lerp(520f, 210f, Mathf.Clamp01(spd / 7f)); // degrees per second
                    heading = Vector3.RotateTowards(heading, dn, turnRate * Mathf.Deg2Rad * dt, 0f);
                    float align = Mathf.Clamp01(Vector3.Dot(heading, dn));
                    target = heading * speed * mag * Mathf.Lerp(0.2f, 1f, align);
                }
                else target = Vector3.zero;
            }
            if (Dashing)
            {
                float ds = Spinning ? 9f : (dashIsDodge ? 12f : 16f);
                if (HasBall && Time.time < pressuredUntil) ds *= 0.92f; // pressure ruins the dodge
                target = dashDir * ds;
                accel = 220f;
            }
            if (Stunned) { target = Vector3.zero; accel = 20f; }

            velocity = Vector3.MoveTowards(velocity, target, accel * dt);
            cc.Move(velocity * dt);

            Vector3 p = transform.position;
            float cx = Mathf.Clamp(p.x, -LacrosseMatch.HalfWid - 2f, LacrosseMatch.HalfWid + 2f);
            float cz = Mathf.Clamp(p.z, -LacrosseMatch.HalfLen - 2f, LacrosseMatch.HalfLen + 2f);
            if (Mathf.Abs(p.y) > 0.001f || cx != p.x || cz != p.z)
            {
                cc.enabled = false;
                p.x = cx;
                p.z = cz;
                p.y = 0f;
                transform.position = p;
                cc.enabled = true;
            }
        }

        void ApplyFacing(float dt)
        {
            if (facing.sqrMagnitude < 0.001f) facing = AttackDir;
            float runSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            bool aimBody = stance || isGoalie || charging || Swinging || runSpeed < 1.2f || Stunned || (isControlled && aimActive && HasBall);
            Vector3 look = aimBody ? facing : heading;
            if (look.sqrMagnitude < 0.001f) look = facing;
            Quaternion t = Quaternion.LookRotation(new Vector3(look.x, 0f, look.z));
            yawRot = Quaternion.Slerp(yawRot, t, 1f - Mathf.Exp(-18f * dt));

            // fall over (fast) when knocked down, get back up (slower) afterwards
            float target = Time.time < knockdownUntil ? 1f : 0f;
            fallT = Mathf.MoveTowards(fallT, target, dt * (target > fallT ? 9f : 2.5f));
            Quaternion fall = fallT > 0.001f
                ? Quaternion.AngleAxis(85f * fallT, Vector3.Cross(Vector3.up, fallDir))
                : Quaternion.identity;
            stanceT = Mathf.MoveTowards(stanceT, stance ? 1f : 0f, dt * 8f);
            float goalieCrouch = isGoalie ? 1f : 0f;
            if (isGoalie) UpdateSaveBody(dt);
            // the keeper stays tall through the chest, weight back over his heels; he does not tip forward when he steps
            float runLean = isGoalie ? -3f : (stance ? 0f : Mathf.Clamp01(runSpeed / 7.8f) * 9f) + (Dashing ? 10f : 0f); // lean into the run
            if (isGoalie) UpdateGoalieSet(dt);
            Quaternion lean = Quaternion.AngleAxis(16f * stanceT + runLean, Vector3.right); // crouch forward in the stance
            Quaternion twist = Quaternion.AngleAxis(-14f * cock * (handT >= 0f ? 1f : -1f), Vector3.up); // rotate the body into the throw
            Quaternion spin = Spinning ? Quaternion.AngleAxis(360f * spinSign * Mathf.Clamp01((Time.time - spinFrom) / SpinSecs), Vector3.up) : Quaternion.identity;
            Quaternion reach = Quaternion.AngleAxis(-15f * saveSide, Vector3.forward);
            if (drawSet) lean = Quaternion.AngleAxis(34f, Vector3.right);
            facingRoot.rotation = fall * yawRot * spin * reach * twist * lean;
            float drop = drawSet ? 0.28f : 0.3f * Mathf.Max(0f, saveLow) - 0.1f * Mathf.Max(0f, -saveLow);
            facingRoot.localPosition = new Vector3(0f, bob * (1f - stanceT) - 0.08f * stanceT - 0.08f * goalieCrouch - drop, 0f); // bounce while running, sink in the stance
        }

        // ---------------------------------------------------------------- human control

        // ---- NHL-style shooting state ----
        public enum ShotPhase { None, Winding, Aiming }
        public ShotPhase shotPhase = ShotPhase.None;
        public bool ShotQuick { get { return shotQuick; } }
        /// <summary>Where in the goal the shot is headed: u = -1..1 across the mouth (screen right = +), v = 0..1 up from the ground.</summary>
        public Vector2 shotTarget = new Vector2(0f, 0.5f);
        float aimEndAt;
        bool shotQuick;
        bool shotBounce; // L1 / V pressed at any point of this shot
        bool windByStick;
        float lastNeutralAt;
        float lastPullAt;
        float prevRsY;

        Vector3 HumanControl(float dt)
        {
            Vector2 m = Controls.Move();
            Vector3 dir = match.cam != null ? match.cam.ToWorld(m) : new Vector3(m.x, 0f, m.y); // stick is relative to the camera view

            // passes go where the left stick points (like the NHL games); with no stick input, the way you're running.
            // Keyboard + mouse: the cursor aims passes.
            Vector3 aim;
            aimActive = Controls.TryGetAim(match.cam.Cam, Pos, out aim);
            if (aimActive) facing = aim;
            else if (dir.sqrMagnitude > 0.09f) facing = dir.normalized;
            else facing = heading;

            if (Controls.HandSwitchPressed()) SwitchHand();

            // shuffle (hold L2 / Ctrl): two hands on the stick, side-step and back-pedal while keeping your eyes on the man you're guarding.
            // On offense you can shuffle too, with or without the ball: you face the nearest defender and your stick stays up.
            Vector3 passDir = facing; // where passes go (the left stick / aim), even while the body is turned to a defender
            stance = Controls.DefenseHeld() && hasStick;
            if (stance)
            {
                Athlete bh = match.ball.holder;
                bool defending = bh != null && bh.team != team;
                if (defending)
                {
                    // defense: ASSISTED, not locked. The body turns toward the carrier at a limited rate, so a defender who is
                    // positioned well stays square, but a quick cut leaves him a step behind (and his side-step speed suffers).
                    Athlete tgt = StanceTarget();
                    Vector3 cur = stancePrev ? stanceFace : (heading.sqrMagnitude > 0.01f ? heading : facing);
                    stanceFace = cur;
                    if (tgt != null)
                    {
                        Vector3 f = tgt.Pos - Pos;
                        f.y = 0f;
                        if (f.sqrMagnitude > 0.01f)
                        {
                            float rate = f.magnitude < 4.5f ? 200f : 110f; // degrees per second: quicker when he is close
                            stanceFace = Vector3.RotateTowards(cur, f.normalized, rate * Mathf.Deg2Rad * dt, 0f);
                        }
                    }
                    facing = stanceFace;
                }
                else
                {
                    // offense (with or without the ball): free. In the behind-player view you face where the camera looks, and the
                    // right stick turns the camera (so it turns you). In the broadcast view you keep facing the cage. Either way you
                    // can side-step and back-pedal any direction without being turned to a defender.
                    if (match.cam != null && match.cam.Behind)
                    {
                        Vector3 cf = match.cam.ToWorld(Vector2.up);
                        cf.y = 0f;
                        if (cf.sqrMagnitude > 0.01f) stanceFace = cf.normalized;
                    }
                    else
                    {
                        // keep squared to the cage as you move around it
                        Vector3 g = match.GoalPos(1 - team) - Pos;
                        g.y = 0f;
                        if (!stancePrev) stanceFace = heading.sqrMagnitude > 0.01f ? heading : facing;
                        if (g.magnitude > 3f) stanceFace = Vector3.RotateTowards(stanceFace, g.normalized, 540f * Mathf.Deg2Rad * dt, 0f);
                    }
                    facing = stanceFace;
                }
            }
            stancePrev = stance;

            bool teamHasBall = match.ball.holder != null && match.ball.holder.team == team && !HasBall;
            screening = Controls.UpHeld() && teamHasBall && hasStick;           // L1 / V while your team has the ball = set a screen
            sticksUp = Controls.UpHeld() && !HasBall && hasStick && !stance && !teamHasBall; // ... and on defense it's sticks up
            if (Controls.CheckPressed() && !HasBall && hasStick) TryStickCheck(facing);

            // ---------------- shooting: right stick (pull back = wind up, push forward = shoot) or hold left click ----------------
            Vector2 rs = Controls.SkillStick();
            bool padPull = rs.y < -0.45f;
            bool padPush = rs.y > 0.5f;
            bool btnHeld = Controls.ShootHeld();
            if (!btnHeld) holdUsed = false;
            if (rs.magnitude < 0.3f) lastNeutralAt = Time.time;
            if (padPull) lastPullAt = Time.time;

            if (!HasBall)
            {
                CancelShot(false);
                Athlete carrier = match.ball.holder;
                if (carrier != null && carrier.team == team && Controls.CallPressed())
                {
                    if (hasStick)
                    {
                        callUntil = Time.time + 3f;
                        match.Flash("CALLING FOR IT", 0.8f);
                    }
                    else match.Flash("PICK UP YOUR STICK FIRST", 1.0f);
                }
            }
            else
            {
                if (shotPhase != ShotPhase.None && Controls.CancelPressed()) CancelShot(true); // Circle / G = fake

                if (shotPhase == ShotPhase.None)
                {
                    bool startBtn = btnHeld && !holdUsed && Controls.HoldTime() < 0.5f;
                    if (padPull || startBtn)
                    {
                        shotPhase = ShotPhase.Winding;
                        windByStick = padPull;
                        shotBounce = false;
                        if (startBtn) holdUsed = true;
                        charging = true;
                        charge = 0f;
                        shotTarget = new Vector2(0f, 0.5f);
                    }
                    else if (rs.y > 0.75f && prevRsY <= 0.75f && Time.time - lastNeutralAt < 0.3f && Mathf.Abs(rs.x) < 0.7f)
                    {
                        shotBounce = false;
                        BeginAim(0.15f, true, m); // a quick flick forward with no wind-up = quick stick
                    }
                }
                else if (shotPhase == ShotPhase.Winding)
                {
                    // power builds while you hold it back; a deeper pull builds it faster
                    float pull = windByStick ? Mathf.Clamp01(-rs.y / 0.9f) : 1f;
                    charge = Mathf.Min(1f, charge + dt / 0.9f * Mathf.Max(0.35f, pull));
                    UpdateShotTarget(m, dt); // the target follows the left stick while you wind up, so you can line it up early

                    bool release = windByStick ? padPush : !btnHeld;
                    if (release) BeginAim(charge, charge < 0.2f, m);
                    else if (windByStick && Time.time - lastPullAt > 0.4f && rs.magnitude < 0.25f) CancelShot(false); // let it drop back to centre = abort
                }
                else // Aiming: a short window where the left stick places the shot anywhere in the goal
                {
                    UpdateShotTarget(m, dt);
                    if (Time.time >= aimEndAt) FireShot();
                }

                if (shotPhase != ShotPhase.None)
                {
                    shotBounce |= Controls.ModifierHeld();
                    Vector3 toGoal = match.GoalPos(1 - team) - Pos;
                    toGoal.y = 0f;
                    if (toGoal.sqrMagnitude > 0.01f) facing = toGoal.normalized;
                }

                if (Controls.PassPressed())
                {
                    CancelShot(false);
                    PassBest(stance ? passDir : facing);
                }
            }
            prevRsY = rs.y;

            if (shotPhase == ShotPhase.Aiming) dir = Vector3.zero; // planted while the shot is released

            if (shotPhase == ShotPhase.None && Controls.DashPressed() && Time.time >= dashReadyAt)
            {
                Vector3 go = dir.sqrMagnitude > 0.05f ? dir.normalized : facing;
                if (HasBall) StartCarrierMove(go);
                else StartDash(go);
            }

            return dir;
        }

        // shot targets are stored in world left/right; flip the stick when the camera is turned to look back the other way
        float AimSide()
        {
            return match.cam != null && match.cam.ToWorld(Vector2.right).x < 0f ? -1f : 1f;
        }

        void UpdateShotTarget(Vector2 m, float dt)
        {
            Vector2 want = new Vector2(Mathf.Clamp(m.x * AimSide(), -1f, 1f), Mathf.Clamp01(0.5f + 0.5f * m.y));
            shotTarget = Vector2.MoveTowards(shotTarget, want, 9f * dt);
        }

        void BeginAim(float c, bool quick, Vector2 m)
        {
            shotPhase = ShotPhase.Aiming;
            shotQuick = quick;
            charge = c;
            aimEndAt = Time.time + (quick ? 0.14f : Mathf.Lerp(0.2f, 0.4f, c));
            shotTarget = new Vector2(Mathf.Clamp(m.x * AimSide(), -1f, 1f), Mathf.Clamp01(0.5f + 0.5f * m.y));
        }

        /// <summary>Stop a shot. A cancel with the fake button is a deke: defenders close by may bite.</summary>
        public void CancelShot(bool fake)
        {
            bool wasShooting = shotPhase != ShotPhase.None;
            shotPhase = ShotPhase.None;
            charging = false;
            charge = 0f;
            if (fake && wasShooting) FakeBait();
        }

        void FakeBait()
        {
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.isControlled || !o.hasStick || o.Out) continue;
                Vector3 to = Pos - o.Pos;
                to.y = 0f;
                if (to.magnitude > 3.8f) continue;
                // a good defender doesn't bite as often
                if (Random.value < 0.65f - 0.35f * match.botSkill) o.TryStickCheck(to, true);
            }
            match.Flash("FAKE!", 0.6f);
        }

        /// <summary>How far off (metres, radius at the goal) a shot from here would land. Used to size the target ring.</summary>
        public float ShotErrorMeters(bool quick)
        {
            float dist = (match.GoalPos(1 - team) - Pos).magnitude;
            float err = 0.10f;
            if (quick) err += 0.20f;                                        // no time to set up
            if (Time.time < pressuredUntil) err += 0.15f;                   // a defender is in your face
            err += 0.015f * new Vector3(velocity.x, 0f, velocity.z).magnitude; // shooting on the run
            if (charge > 0.92f) err += 0.08f;                               // cranked it
            err += dist * 0.010f;                                           // farther = harder
            if (Mathf.Abs(shotTarget.x) > 0.85f || shotTarget.y > 0.85f || shotTarget.y < 0.1f) err += 0.10f; // picking a corner is risky
            return err * shotErrMul;
        }

        void FireShot()
        {
            float c = charge;
            bool quick = shotQuick;
            float err = ShotErrorMeters(quick);
            Vector2 tgt = shotTarget;
            shotPhase = ShotPhase.None;
            charging = false;
            charge = 0f;

            Vector3 gp = match.GoalPos(1 - team);
            Vector2 off = Random.insideUnitCircle * err;
            Vector3 tw = new Vector3(gp.x + tgt.x * FieldBuilder.GoalHalfW + off.x,
                                     Mathf.Max(0.08f, tgt.y * FieldBuilder.GoalHeight + off.y),
                                     gp.z);

            Vector3 dirH = tw - Pos;
            dirH.y = 0f;
            float td = Mathf.Max(2f, dirH.magnitude);
            if (dirH.sqrMagnitude < 0.01f) dirH = AttackDir;
            dirH.Normalize();

            float speed = (quick ? 19f : Mathf.Lerp(15f, 31f, c)) * shotPowerMul;
            float maxRange = quick ? 13f : Mathf.Lerp(10f, 44f, c);
            float th = tw.y;
            if (td > maxRange)
            {
                td = maxRange; // not enough on it: it dies short of the goal
                th = 0.3f;
                match.Flash("TOO FAR - WIND UP FOR DISTANCE", 1.2f);
            }
            Debug.Log("[Lacrosse] Shot: charge=" + c.ToString("F2") + " quick=" + quick + " target=(" + tgt.x.ToString("F2") + "," + tgt.y.ToString("F2") + ") err=" + err.ToString("F2") + " m");
            if ((shotBounce || Controls.ModifierHeld()) && td > 5f && td <= maxRange) ThrowBounce(dirH, speed, td, tw.y);
            else Throw(dirH, speed, td, th, Ball.ThrowKind.Shot);
        }

        // ---------------------------------------------------------------- actions

        // ---- throw: the ball leaves the stick a beat after the stick starts moving, so you see the cock-back and the whip ----
        bool pendingThrow;
        float pendingAt, lastReleaseAt = -9f, cock;
        Vector3 pDir; float pSpeed, pDist, pHeight; Ball.ThrowKind pKind;

        public void Throw(Vector3 dirH, float speed, float targetDist, float targetHeight, Ball.ThrowKind kind = Ball.ThrowKind.Pass)
        {
            if (pendingThrow) return;
            float delay = kind == Ball.ThrowKind.Pass ? (isGoalie ? 0.3f : 0.11f) : ((shotQuick || !isControlled) ? 0.07f : 0f); // charged shots are already cocked
            if (delay <= 0f) { ThrowNow(dirH, speed, targetDist, targetHeight, kind); return; }
            dirH.y = 0f;
            if (dirH.sqrMagnitude > 0.0001f) facing = dirH.normalized;
            pendingThrow = true;
            pendingAt = Time.time + delay;
            pDir = dirH; pSpeed = speed; pDist = targetDist; pHeight = targetHeight; pKind = kind;
        }

        /// <summary>
        /// Bounce shot: aimed at a spot on the grass a few metres in front of the target so it skips up and in. The bounce spot is
        /// searched so the ball arrives near the wanted height. The goalie has to read the bounce.
        /// </summary>
        public void ThrowBounce(Vector3 dirH, float speed, float targetDist, float targetHeight)
        {
            dirH.y = 0f;
            if (dirH.sqrMagnitude < 0.0001f) dirH = facing;
            dirH.Normalize();
            Ball b = match.ball;
            float td = Mathf.Max(5f, targetDist);
            MoveToReleasePoint(ref dirH, ref td);
            float y0 = b.transform.position.y;
            float g = 9.81f * b.gravityScale;
            float best = 1e9f, bestVy = 0f;
            // the hop happens in the last part of the flight, in front of the cage
            for (float d1 = Mathf.Max(2.0f, td * 0.55f); d1 <= td - 1.2f; d1 += 0.25f)
            {
                float t1 = d1 / speed;
                float vy1 = (0.2f - y0) / t1 + 0.5f * g * t1;
                float vimp = vy1 - g * t1;
                if (vimp >= 0f) continue; // has to be coming down at the bounce spot
                float vy2 = -vimp * Ball.BounceUp;
                float t2 = (td - d1) / (speed * Ball.BounceFwd);
                float yEnd = 0.2f + vy2 * t2 - 0.5f * g * t2 * t2;
                float err = Mathf.Abs(yEnd - targetHeight) + (yEnd < 0.1f ? 2f : 0f);
                if (err < best) { best = err; bestVy = vy1; }
            }
            if (best > 1e8f) { ThrowNow(dirH, speed, td, targetHeight, Ball.ThrowKind.Shot); return; } // no solution: straight shot
            lastReleaseAt = Time.time;
            cantPickupUntil = Time.time + 0.45f;
            facing = dirH;
            Sfx.Play(Sfx.Whoosh, Mathf.Clamp01(speed / 30f));
            b.Release(dirH * speed + Vector3.up * bestVy, this, Ball.ThrowKind.Shot);
            b.bounceShot = true;
            if (!isGoalie) SimStats.Shot(team, b.shotFromArc);
            match.Flash("BOUNCE SHOT", 0.7f);
        }

        // field players let go up over the stick-side shoulder, in front of the body (the stick is still coming through)
        void MoveToReleasePoint(ref Vector3 dirH, ref float targetDist)
        {
            Ball b = match.ball;
            if (isGoalie || b.holder != this) return;
            Vector3 from = Pos + Vector3.up * 1.9f + StickSide * 0.4f + dirH * 0.45f;
            Vector3 aimAt = Pos + dirH * targetDist;
            Vector3 line = new Vector3(aimAt.x - from.x, 0f, aimAt.z - from.z);
            if (targetDist > 1.5f && line.sqrMagnitude > 0.25f) { targetDist = line.magnitude; dirH = line / targetDist; }
            b.MoveTo(from);
        }

        void ThrowNow(Vector3 dirH, float speed, float targetDist, float targetHeight, Ball.ThrowKind kind)
        {
            lastReleaseAt = Time.time;
            dirH.y = 0f;
            if (dirH.sqrMagnitude < 0.0001f) dirH = facing;
            dirH.Normalize();

            Ball b = match.ball;
            MoveToReleasePoint(ref dirH, ref targetDist);
            float startY = b.transform.position.y;
            float t = Mathf.Max(0.15f, targetDist / speed);
            float g = 9.81f * b.gravityScale;
            float vy = (targetHeight - startY) / t + 0.5f * g * t;

            cantPickupUntil = Time.time + 0.45f;
            facing = dirH;
            Sfx.Play(Sfx.Whoosh, Mathf.Clamp01(speed / 30f));
            b.Release(dirH * speed + Vector3.up * vy, this, kind);
            if (kind == Ball.ThrowKind.Pass && passTarget != null && passTarget.team == team)
            {
                b.intended = passTarget;
                if (match.offense != null) match.offense[team].OnPass(passTarget); // his cut is over: he catches now
            }
            passTarget = null;
            if (kind == Ball.ThrowKind.Shot && !isGoalie) SimStats.Shot(team, b.shotFromArc);
            if (kind == Ball.ThrowKind.Pass && isGoalie) SimStats.ClearThrown(team);
        }

        /// <summary>The teammate a pass would go to if you aimed along 'aim' (null = no one in the cone).</summary>
        public Athlete FindPassTarget(Vector3 aim)
        {
            aim.y = 0f;
            aim.Normalize();
            Athlete best = null;
            float bestScore = 0.7f;
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || !o.hasStick) continue;
                Vector3 to = o.Pos - Pos;
                to.y = 0f;
                float d = to.magnitude;
                if (d < 2.5f) continue;
                float dot = Vector3.Dot(aim, to / d);
                float sc = dot - d * 0.004f;
                if (dot > 0.7f && sc > bestScore) { bestScore = sc; best = o; }
            }
            return best;
        }

        public void PassBest(Vector3 aim)
        {
            aim.y = 0f;
            aim.Normalize();
            Athlete best = FindPassTarget(aim);
            if (best != null) PassTo(best);
            else Throw(aim, 15f, 12f, 1.2f);
        }

        Athlete passTarget;

        public void PassTo(Athlete mate)
        {
            if (mate == null || !mate.hasStick) return; // nobody throws to a man without his stick
            passTarget = mate;
            if (!isGoalie) match.NotePass(team);
            Vector3 lead = mate.Pos + mate.velocity * Mathf.Clamp(Vector3.Distance(Pos, mate.Pos) / 18f, 0f, 0.8f);
            Vector3 to = lead - Pos;
            to.y = 0f;
            float dist = to.magnitude;
            // a pocket pass (set your feet first) is accurate; throwing on the run is looser
            float runSpd = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            float errDeg = Mathf.Lerp(0.5f, 3.5f, Mathf.Clamp01(runSpd / 6.5f));
            if (!isControlled) errDeg *= Mathf.Lerp(1.6f, 0.8f, match.botSkill);
            if (isGoalie && !isControlled) errDeg += Random.Range(0f, 2.5f) * (1.3f - match.botSkill); // a keeper's clear is not always on the money
            to = Quaternion.AngleAxis(Random.Range(-errDeg, errDeg), Vector3.up) * to;
            Throw(to, Mathf.Clamp(10f + dist * 0.7f, 12f, 24f), dist, 1.4f);
            if (isControlled && team == 0 && !GameSettings.StayOffBall) match.SwitchTo(mate);
        }

        public void StartDash(Vector3 dir)
        {
            dir.y = 0f;
            dashDir = dir.sqrMagnitude > 0.01f ? dir.normalized : facing;
            heading = dashDir;
            dashUntil = Time.time + 0.28f;
            dashReadyAt = Time.time + 1.5f;
            dashIsDodge = false;
            dashHit = false;
            if (HasBall) BeatNearbyDefenders(dashDir);
        }

        /// <summary>
        /// The carrier's edge: a dash or dodge that goes AROUND a defender (not straight into him, which is body-blocked) leaves
        /// that defender a step behind, so a good move actually gets you past a defender who is squared up.
        /// </summary>
        void BeatNearbyDefenders(Vector3 dir)
        {
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Stunned) continue;
                Vector3 to = o.Pos - Pos;
                to.y = 0f;
                float d = to.magnitude;
                if (d > 3.2f || d < 0.01f) continue;
                Vector3 tn = to / d;
                float into = Vector3.Dot(dir, tn);               // 1 = straight at him
                float across = Mathf.Abs(dir.x * tn.z - dir.z * tn.x); // 1 = straight across him
                if (into > 0.8f) continue;                       // straight into a set defender is still a body block
                if (across < 0.35f && into < 0f) continue;       // running directly away from him beats nobody
                o.beatenUntil = Time.time + 0.6f;
                o.velocity *= 0.6f;
            }
        }

        // ---------------------------------------------------------------- yard sale

        void DropStick(Vector3 dir)
        {
            hasStick = false;
            shotPhase = ShotPhase.None;
            charging = false;
            pendingThrow = false;
            callUntil = 0f;

            var go = new GameObject("DroppedStick");
            Vector3 p = Pos + dir * 1.6f + Vector3.Cross(Vector3.up, dir) * Random.Range(-0.8f, 0.8f);
            p.x = Mathf.Clamp(p.x, -LacrosseMatch.HalfWid + 1f, LacrosseMatch.HalfWid - 1f);
            p.z = Mathf.Clamp(p.z, -LacrosseMatch.HalfLen + 1f, LacrosseMatch.HalfLen - 1f);
            // never inside a crease: field players can't go in there to get it
            for (int t = 0; t < 2; t++)
            {
                Vector3 gc = match.GoalPos(t), off = p - gc;
                off.y = 0f;
                float min = LacrosseMatch.CreaseR + 0.9f;
                if (off.magnitude < min) p = gc + (off.sqrMagnitude > 0.01f ? off.normalized : (t == 0 ? Vector3.forward : Vector3.back)) * min;
            }
            p.y = 0f;
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            // a copy of the stick he was holding, turned so the shaft lies along the grass with its middle on the spot
            var copy = Instantiate(stickRig.gameObject, go.transform);
            copy.name = "Stick";
            copy.transform.localScale = Vector3.one;
            Quaternion flat = Quaternion.AngleAxis(35f, Vector3.right);
            copy.transform.localRotation = flat;
            copy.transform.localPosition = new Vector3(0f, 0.09f, 0f) - flat * new Vector3(0.5f, 1.0f, 0.4f);

            droppedStick = go;
            stickRig.gameObject.SetActive(false);
            StickMarker.Attach(go);
        }

        public Vector3? DroppedStickPos { get { return droppedStick != null ? droppedStick.transform.position : (Vector3?)null; } }

        void RestoreStick()
        {
            hasStick = true;
            if (stickRig != null) stickRig.gameObject.SetActive(true);
            if (droppedStick != null)
            {
                Destroy(droppedStick);
                droppedStick = null;
            }
        }

        void TryRetrieveStick()
        {
            if (hasStick || droppedStick == null || Time.time < knockdownUntil) return;
            Vector3 d = droppedStick.transform.position - Pos;
            d.y = 0f;
            if (d.magnitude < 1.1f) RestoreStick();
        }

        /// <summary>
        /// Somebody else can take this ball right now and is closer to it (the man a pass is meant for counts as closer).
        /// Without this the players that update first won every tie, so one team had the better hands all game.
        /// </summary>
        bool BetterPlaced(Ball b, float mine)
        {
            foreach (var o in match.athletes)
            {
                if (o == this || o.isGoalie || o.Out || !o.hasStick || o.Stunned || Time.time < o.cantPickupUntil) continue;
                bool his = b.intended == o && b.lastKind == Ball.ThrowKind.Pass;
                Vector3 d = b.transform.position - o.Pos;
                if (d.y > (his ? 2.7f : 2.2f)) continue;
                d.y = 0f;
                float m = d.magnitude;
                if (m < (his ? 1.8f : 1.4f) && m - (his ? 0.8f : 0f) < mine) return true;
            }
            return false;
        }

        void TryPickup()
        {
            if (isGoalie && match.ball != null && match.ball.holder == null && match.ball.lastKind == Ball.ThrowKind.Shot && !match.ball.hitIron
                && match.ball.lastThrower != null && match.ball.lastThrower.team != team)
            {
                // any contact with the keeper (body or stick, caught or not) resets the shot clock
                Vector3 bp0 = match.ball.transform.position - Pos;
                float hy = bp0.y;
                bp0.y = 0f;
                bool stickTouch = (match.ball.transform.position - pocket.position).magnitude < 0.9f;
                if ((bp0.magnitude < 0.95f && hy < 2.3f) || stickTouch) match.ShotHitIron(match.ball);
            }
            Ball b = match.ball;
            if (!hasStick || b.holder != null || Stunned || Time.time < cantPickupUntil) return;
            if (match.Recouping) return; // dead ball: nobody touches it until the recoup is over
            if (match.AwardActive && match.ballAward != this) return; // after going out of bounds only the awarded player may take it

            bool got;
            if (isGoalie)
            {
                // goalies make saves with the stick: the ball has to reach the pocket, and harder shots are harder to catch
                float sp = b.Velocity.magnitude;
                float r = sp > 18f ? 0.42f : (sp > 10f ? 0.6f : 1.0f);
                float dsd = Vector3.Dot(b.transform.position - Pos, facingRoot.right) * (rightHanded ? 1f : -1f);
                r *= dsd > 0f ? 1.2f : 0.85f; // easier to catch on the stick side than across the body
                Vector3 flat = b.transform.position - Pos;
                float horiz = new Vector2(flat.x, flat.z).magnitude;
                got = (b.transform.position - pocket.position).magnitude < r ||
                      (sp < 8f && b.transform.position.y < 0.7f && horiz < 1.4f); // scoop a slow ground ball
            }
            else
            {
                // nobody but the keeper catches a live shot out of the air: field players only stop one with their body
                if (b.lastKind == Ball.ThrowKind.Shot && b.Velocity.magnitude > 10f) return;
                bool mine = b.intended == this && b.lastKind == Ball.ThrowKind.Pass;
                Vector3 d = b.transform.position - Pos;
                if (d.y > (mine ? 2.7f : 2.2f)) return;
                d.y = 0f;
                got = d.magnitude < (mine ? 1.8f : 1.4f); // a bit of forgiveness for the man the pass was thrown to
                if (got && BetterPlaced(b, d.magnitude - (mine ? 0.8f : 0f))) got = false;

                // ground-ball scrum: with an opponent also on it, each player needs a moment to scoop, and the quicker one wins
                if (got && b.transform.position.y < 0.9f)
                {
                    bool contested = false;
                    foreach (var o in match.athletes)
                    {
                        if (o.team == team || o.isGoalie || !o.hasStick) continue;
                        Vector3 od = b.transform.position - o.Pos;
                        od.y = 0f;
                        if (od.magnitude < 1.6f) { contested = true; break; }
                    }
                    if (contested)
                    {
                        if (contestUntil < 0f) contestUntil = Time.time + Random.Range(0.12f, 0.45f);
                        if (Time.time < contestUntil) return;
                    }
                    else contestUntil = -1f;
                }
            }

            if (!got) contestUntil = -1f;
            if (got)
            {
                contestUntil = -1f;
                if (!isGoalie && b.transform.position.y < 0.6f && b.Velocity.magnitude < 7f) scoopUntil = Time.time + 0.3f; // scooping a ground ball slows you
                if (isGoalie && b.lastKind == Ball.ThrowKind.Shot) { SimStats.Save(team); statSaves++; }
                SimStats.ShotEnded();
                if (!isGoalie && b.lastKind != Ball.ThrowKind.Pass && b.transform.position.y < 0.9f) statGroundBalls++;
                receivedFrom = b.lastKind == Ball.ThrowKind.Pass ? b.lastThrower : null;
                b.Pickup(this);
                match.ClearAward();
                pickupTime = Time.time;
                shootDist = Random.Range(7f, 12f);
                passHold = Random.Range(0.7f, 1.7f);
                charging = false;
                charge = 0f;
            }
        }

        void CheckStrip()
        {
            if (!Dashing || HasBall || dashIsDodge || dashHit) return;
            foreach (var o in match.athletes)
            {
                if (o.team == team || !o.HasBall || o.isGoalie) continue;
                Vector3 d = o.Pos - Pos;
                d.y = 0f;
                if (d.magnitude < 1.6f)
                {
                    dashHit = true; // one dash = one body-check attempt
                    o.GetChecked(this, 0.18f, false);
                    break;
                }
            }
        }

        public void GetChecked(Athlete by, float baseChance = 0.18f, bool stickCheck = false)
        {
            if (Time.time < protectedUntil || match.Recouping) return;
            if (stickCheck && Spinning) return; // rolled off it: the stick is on the far side of the body
            Vector3 toChecker = by.Pos - Pos;
            toChecker.y = 0f;

            // a body check into the back is a foul: the checker is penalised, the carrier keeps the ball
            if (!stickCheck && toChecker.sqrMagnitude > 0.01f && Vector3.Dot(toChecker.normalized, heading) < -0.75f)
            {
                by.stunUntil = Time.time + 1.5f;
                by.velocity = Vector3.zero;
                by.dashUntil = 0f;
                if (!match.CallPenalty(by, this, "ILLEGAL BODY CHECK", 20f))
                {
                    match.Flash("FOUL - HIT FROM BEHIND", 1.5f);
                    Sfx.Play(Sfx.Whistle);
                }
                return;
            }

            // Shielding: a check that comes from the side opposite the stick hits the carrier's body, not the stick.
            if (toChecker.sqrMagnitude > 0.01f && Vector3.Dot(toChecker.normalized, StickSide) < -0.3f)
            {
                by.stunUntil = Time.time + 0.35f; // the checker bounces off
                by.velocity = Vector3.zero;
                by.dashUntil = 0f;
                return;
            }

            Vector3 away = Pos - by.Pos;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : by.facing;

            // How hard was the hit? Closing speed of the checker, plus me running into him (head-on is the worst).
            float impact = stickCheck ? 0f : Vector3.Dot(by.velocity, away) + Mathf.Max(0f, Vector3.Dot(velocity, -away));
            // knockdowns are rare: only the hardest, mostly head-on hits, and even those aren't certain
            bool knockdown = (impact > 21.5f && Random.value < 0.6f) || (impact > 16f && Random.value < 0.12f);

            // Players have good stick skills: most checks don't pop the ball out, and stick-side hits are the dangerous ones.
            if (!knockdown && Random.value > StripChance(by, baseChance))
            {
                if (!stickCheck) by.stunUntil = Time.time + 0.45f;   // a body check that fails: the checker bounces off
                by.velocity = by.velocity * 0.2f;
                velocity += away * 3f;              // carrier gets bumped but keeps the ball
                return;
            }

            cantPickupUntil = Time.time + 0.6f;
            charge = 0f;
            charging = false;
            Sfx.Play(stickCheck ? Sfx.Crack : Sfx.Hit);
            match.ball.Release(away * 5f + Vector3.up * 3.5f);

            // yard sale off a stick check: more likely from a defender who is set in the stance
            if (stickCheck && !isGoalie && hasStick && Random.value < (by.stance ? 0.35f : 0.22f))
            {
                stunUntil = Time.time + 0.5f;
                velocity = away * 4f;
                DropStick(away);
                match.Flash("YARD SALE!", 1.8f);
                return;
            }

            if (!knockdown)
            {
                stunUntil = Time.time + (stickCheck ? 0.4f : 0.8f);   // stumble: ball out, no fall
                velocity = away * 8f;
                return;
            }

            // BIG HIT: flattened, then dazed for a moment after getting up
            stunUntil = Time.time + 1.5f;
            knockdownUntil = stunUntil;
            dazeUntil = stunUntil + 1.2f;
            fallDir = away;
            velocity = away * 11f;
            match.cam.Shake(0.4f);

            // rarely, the stick and gloves go flying: a "yard sale"
            if (!isGoalie && hasStick && Random.value < 0.22f)
            {
                DropStick(away);
                match.Flash("YARD SALE!", 1.8f);
            }
            else
            {
                match.Flash("BIG HIT!", 1.2f);
            }
        }

        // ---------------------------------------------------------------- bot AI

        static Vector3 Arrive(Vector3 from, Vector3 spot)
        {
            Vector3 d = spot - from;
            d.y = 0f;
            float m = d.magnitude;
            if (m < 0.3f) return Vector3.zero;
            return d / m * Mathf.Clamp01(m / 2f);
        }

        // ---- shared helpers -----------------------------------------------------------------------------------

        static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = 0f;
            a.y = 0f;
            b.y = 0f;
            Vector3 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 0.0001f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2);
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>True if no opponent is close enough to the straight line from -> to to pick the pass off.</summary>
        /// <summary>You asked for it, so he takes a tighter window: only a defender right in the lane stops him.</summary>
        bool CallLaneClear(Vector3 from, Vector3 to)
        {
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out) continue;
                if (Vector3.Distance(e.Pos, from) < 1.6f) continue; // the man on the carrier: he throws around him
                if (DistToSegment(e.Pos, from, to) < 1.0f) return false;
            }
            return true;
        }

        bool LaneClear(Vector3 from, Vector3 to)
        {
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out) continue;
                if (DistToSegment(e.Pos, from, to) < 2.0f) return false;
            }
            return true;
        }

        /// <summary>How likely a stick check is to knock the ball loose. Stick-side hits are far more dangerous.</summary>
        public float StripChance(Athlete by, float baseChance)
        {
            Vector3 toChecker = by.Pos - Pos;
            toChecker.y = 0f;
            float expo = toChecker.sqrMagnitude > 0.01f
                ? Mathf.Clamp01((Vector3.Dot(toChecker.normalized, StickSide) + 1f) * 0.5f) // 0 = body side, 1 = stick side
                : 0.5f;
            float c = (baseChance + 0.35f * expo) * by.checkMul;
            if (!isControlled) c *= Mathf.Lerp(1.25f, 0.7f, match.botSkill); // skilled bots protect the ball better
            return Mathf.Clamp(c, 0.03f, 0.95f);
        }

        /// <summary>A bot's dodge: usually a split to the open side, sometimes a roll.</summary>
        void StartDodge(Vector3 dir)
        {
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : facing;
            if (!HasBall) return;
            if (Random.value < 0.3f) RollDodge(dir, Random.value < 0.5f ? -1f : 1f);
            else SplitDodge(dir);
        }

        Athlete StanceTarget()
        {
            Athlete h = match.ball.holder;
            if (h != null && h.team != team) return h;
            Athlete best = null;
            float bd = 12f;
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out) continue;
                float d = Vector3.Distance(o.Pos, Pos);
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        /// <summary>
        /// Defensive stance = two hands on the stick, squared up on the carrier. It doesn't strip the ball by itself, but a
        /// carrier with a stancing defender in his face is slower and can't dodge as hard (it breaks his rhythm).
        /// </summary>
        void StanceCheck(float dt)
        {
            if (!stance || Stunned || !hasStick || Time.time < beatenUntil) return;
            Athlete h = match.ball.holder;
            if (h == null || h.team == team || h.isGoalie) return;
            Vector3 to = h.Pos - Pos;
            to.y = 0f;
            float d = to.magnitude;
            if (d > 2.4f || d < 0.01f || Vector3.Dot(to / d, facing) < 0.3f) return;
            h.pressuredUntil = Time.time + 0.25f;

            // body block: a carrier dashing/dodging into a set defender is stopped short
            if (h.Dashing && d < 1.6f && Vector3.Dot(h.dashDir, -to / d) > 0.4f && Vector3.Dot(to / d, facing) > 0.5f)
            {
                h.dashUntil = 0f;
                h.velocity *= 0.25f;
                velocity += h.dashDir * 1.5f;
            }
        }

        // ---- manual stick check -------------------------------------------------------------------------------------

        public bool TryStickCheck(Vector3 dir, bool bait = false)
        {
            if (Time.time < checkReadyAt || Stunned || !hasStick || HasBall) return false;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = facing;
            dir.Normalize();

            checkDir = dir;
            facing = dir;
            checkStartAt = Time.time;
            checkReadyAt = Time.time + 1.0f;
            checkResolved = bait; // a bait swing plays out but can never connect (the defender bit on a fake)
            checkHit = false;
            return true;
        }

        /// <summary>The active part of a swing (after a short wind-up) hits a carrier within reach in front of the swing.</summary>
        void ResolveStickCheck()
        {
            if (checkResolved) return;
            float t = Time.time - checkStartAt;
            if (t < 0.12f) { facing = checkDir; return; }
            if (t > 0.28f) { checkResolved = true; return; }
            if (!hasStick || Stunned) { checkResolved = true; return; }

            Athlete h = match.ball.holder;
            if (h == null || h.team == team || h.isGoalie) return;
            if (h.Dashing && !stance) return; // a dodge or dash beats a loose check, but not one from a defender who is set in the stance
            Vector3 to = h.Pos - Pos;
            to.y = 0f;
            float d = to.magnitude;
            if (d > 2.3f || d < 0.01f || Vector3.Dot(to / d, checkDir) < 0.25f) return;

            checkResolved = true;
            checkHit = true;
            // hacking at a man from behind is a gamble: it can be called a slash
            if (Vector3.Dot(-to / d, h.heading) < -0.75f && !h.Spinning && Random.value < 0.15f
                && match.CallPenalty(this, h, "SLASHING", 15f)) return;
            h.GetChecked(this, stance ? 0.52f : 0.40f, true); // set in the stance = a better check
        }

        // ---- sticks up: block passes and shots thrown at head height -------------------------------------------------

        void BlockBalls()
        {
            if (!sticksUp || !hasStick || Stunned || Time.time < blockReadyAt) return;
            Ball b = match.ball;
            if (b.holder != null || b.lastKind == Ball.ThrowKind.Loose) return;
            if (b.lastThrower != null && b.lastThrower.team == team) return;
            Vector3 bp = b.transform.position;
            if (bp.y < 0.9f || bp.y > 3.5f) return;
            Vector3 flat = bp - Pos;
            flat.y = 0f;
            if (flat.magnitude > 1.5f) return;
            Vector3 bv = b.Velocity;
            if (bv.magnitude < 5f) return;

            blockReadyAt = Time.time + 0.6f;
            float chance = b.lastKind == Ball.ThrowKind.Shot ? 0.45f : 0.65f;
            if (Random.value > chance) return; // the throw gets by

            Vector3 rnd = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
            b.ResetTo(bp);
            b.Release(rnd * 4f + Vector3.up * 3f);
            cantPickupUntil = Time.time + 0.3f;
            match.Flash("BLOCKED!", 0.8f);
            Sfx.Play(Sfx.Crack);
        }

        /// <summary>Choose a running lane toward goal that stays clear of defenders.</summary>
        Vector3 PickLane(Vector3 goalDir)
        {
            Vector3 best = goalDir;
            float bestScore = -99f;
            for (int i = -2; i <= 2; i++)
            {
                float ang = i * 28f;
                Vector3 dir = Quaternion.AngleAxis(ang, Vector3.up) * goalDir;
                Vector3 end = Pos + dir * 6f;
                float clear = 4f;
                foreach (var o in match.athletes)
                {
                    if (o.team == team || o.isGoalie || o.Out) continue;
                    clear = Mathf.Min(clear, DistToSegment(o.Pos, Pos, end));
                }
                float edge = LacrosseMatch.HalfWid - Mathf.Abs(end.x);
                float score = Mathf.Cos(ang * Mathf.Deg2Rad) * 1.2f + clear * 0.6f + (edge < 2f ? -1f : 0f);
                if (score > bestScore) { bestScore = score; best = dir; }
            }
            laneDir = Vector3.Lerp(laneDir, best, 1f - Mathf.Exp(-9.75f * Time.deltaTime)); // same turn rate at any frame rate or sim speed
            return laneDir.sqrMagnitude > 0.001f ? laneDir.normalized : best;
        }

        // ---- field-player AI ------------------------------------------------------------------------------------

        Vector3 AiControl()
        {
            Ball b = match.ball;
            Athlete holder = b.holder;
            // the other team's pass is in the air: play the man it is going to instead of all running at the ball.
            // Only the man it flies right past goes for the ball itself.
            bool passAtUs = holder == null && !match.AwardActive && !match.Recouping && b.lastKind == Ball.ThrowKind.Pass && b.intended != null && !b.intended.isGoalie
                            && b.intended.team != team && b.lastThrower != null && b.Velocity.magnitude > 6f;
            if (passAtUs)
            {
                Vector3 rel = b.transform.position - Pos;
                rel.y = 0f;
                if (rel.magnitude < 5f && Vector3.Dot(b.Velocity, rel) < 0f) sticksUp = true;
                if (!(match.ChaserFor(team) == this && rel.magnitude < 3f && Time.time - b.lastThrower.lastReleaseAt > 0.2f)) holder = b.intended; // nobody reads a throw the instant it leaves the stick
            }
            Vector3 myGoal = match.GoalPos(team);
            Vector3 enemyGoal = match.GoalPos(1 - team);
            Vector3 move = Vector3.zero;
            Vector3 fwd = AttackDir;

            if (!(holder != null && holder.team == team && holder != this)) { screenActive = false; rollUntil = 0f; }
            if (match.Recouping && match.ballAward != null && match.ballAward != this && b.holder == null)
            {
                // dead ball: give the restart some room and wait for the whistle
                Vector3 off = Pos - b.transform.position;
                off.y = 0f;
                if (off.magnitude < 5f) return off.sqrMagnitude > 0.01f ? off.normalized : Vector3.right;
                return Vector3.zero;
            }
            if (!hasStick)
            {
                // yard sale: go and get the stick first
                Vector3 toStick = droppedStick != null ? droppedStick.transform.position - Pos : Vector3.zero;
                toStick.y = 0f;
                if (toStick.sqrMagnitude < 0.01f) return Vector3.zero;
                facing = toStick.normalized;
                return toStick.normalized;
            }

            if (HasBall && TryAnswerCall()) nextDecisionAt = Time.time + 0.5f; // your call comes before his own plan

            if (HasBall)
            {
                Vector3 toGoal = enemyGoal - Pos;
                toGoal.y = 0f;
                float dGoal = toGoal.magnitude;
                if (match.possTeam == team && match.shotClock < 7f) shootDist = Mathf.Max(shootDist, 16f); // shot clock running down: let it fly
                Vector3 goalDir = toGoal.normalized;

                // nearest defender ahead, and anyone lunging at me with a check
                Athlete threat = null;
                float threatDist = 99f;
                Athlete lunger = null;
                foreach (var o in match.athletes)
                {
                    if (o.team == team || o.Out) continue;
                    Vector3 to = o.Pos - Pos;
                    to.y = 0f;
                    float dd = to.magnitude;
                    if (dd < 0.01f) continue;
                    if (dd < 6f && Vector3.Dot(to / dd, goalDir) > 0f && dd < threatDist) { threatDist = dd; threat = o; }
                    if (o.Dashing && !o.dashIsDodge && dd < 4.5f && Vector3.Dot(o.dashDir, -to / dd) > 0.6f) lunger = o;
                    else if (o.Swinging && dd < 3.2f) lunger = o;
                }

                // the playbook tells him where to be and who gets the next pass; without orders he goes to the cage on his own
                SetOffense sets = match.offense != null ? match.offense[team].sets : null;
                SetOffense.Orders orders = default(SetOffense.Orders);
                if (sets != null) { sets.Tick(this); orders = sets.ForCarrier(this); }

                move = PickLane(goalDir);
                facing = goalDir;
                ShieldHandAi();

                // use a set screen: drive off the far shoulder of the screener, away from my defender
                Athlete roller = null;
                foreach (var o in match.athletes)
                {
                    if (o.team != team || o == this || o.isGoalie || !o.hasStick) continue;
                    if (o.IsScreen && threat != null && Vector3.Distance(o.Pos, Pos) < 6f && Vector3.Distance(o.Pos, threat.Pos) < 3.2f)
                    {
                        Vector3 away = o.Pos - threat.Pos; away.y = 0f;
                        Vector3 tgt = o.Pos + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right) * 1.2f + goalDir * 3.5f;
                        move = (tgt - Pos).normalized;
                    }
                    if (Time.time < o.rollUntil && Vector3.Distance(o.Pos, enemyGoal) < 14f) roller = o;
                }

                // work the ball: only shoot after a few passes (or when the clock is running down, or the look is wide open)
                float heldFor = Time.time - pickupTime;
                bool clockLow = match.possTeam == team && match.shotClock < 10f;
                bool patient = clockLow || (sets != null && sets.Active) || heldFor > 4.0f || match.passesThisPoss >= match.wantPasses;
                if (!patient && dGoal < shootDist + 7f)
                {
                    // shuffle along the arc and wait for a teammate to come open instead of driving at the cage
                    if (Time.time >= probeSideUntil) { probeSide = Random.value < 0.5f ? -1f : 1f; probeSideUntil = Time.time + Random.Range(0.8f, 1.6f); }
                    Vector3 plat = Vector3.Cross(Vector3.up, goalDir) * probeSide;
                    if (Mathf.Abs(Pos.x) > LacrosseMatch.HalfWid - 4f && Mathf.Sign(plat.x) == Mathf.Sign(Pos.x)) { probeSide = -probeSide; plat = -plat; }
                    move = (plat * 0.9f - goalDir * (dGoal < shootDist + 2f ? 0.5f : 0f)).normalized * 0.75f;
                }

                if (orders.active)
                {
                    Vector3 toSpot = orders.spot - Pos;
                    toSpot.y = 0f;
                    if (orders.drive) move = toSpot.magnitude > 0.5f ? toSpot.normalized : Vector3.zero;
                    else if (toSpot.magnitude > 5f) move = PickLane(toSpot.normalized);
                    else
                    {
                        // on his spot with the ball: keep it moving a little, away from whoever is on him
                        move = Arrive(Pos, orders.spot);
                        if (threat != null && threatDist < 2.4f && toSpot.magnitude < 3f) move += (Pos - threat.Pos).normalized * 0.6f;
                        Vector3 free = sets.ClearHands(this, orders);
                        if (free != Vector3.zero) move = free;
                    }
                }

                // sidestep a defender who is lunging in
                if (lunger != null && Time.time >= dodgeReadyAt && Random.value < 0.35f + 0.55f * match.botSkill)
                {
                    Vector3 lat = Vector3.Cross(Vector3.up, lunger.dashDir);
                    float s = Vector3.Dot(Pos - lunger.Pos, lat);
                    if (Mathf.Abs(s) < 0.05f) s = Random.value < 0.5f ? -1f : 1f;
                    StartDodge(lat * Mathf.Sign(s) + goalDir * 0.3f);
                }

                bool inFront = Vector3.Dot(enemyGoal - Pos, fwd) > 1.5f; // never shoot at the back of the net
                if (orders.active)
                {
                    if (Time.time >= nextDecisionAt && heldFor > 0.35f) RunPlayWithBall(sets, orders, enemyGoal, dGoal, inFront);
                }
                else if (Time.time >= nextDecisionAt && heldFor > (patient && dGoal < 11f ? 0.25f : 0.55f))
                {
                    // end of a play: nobody on him and a clean look, he shoots; his man (or the slide) is on him, he finds the free man
                    // in front; no shots into a defender's body, and a covered one from far out only when the clock is short
                    bool setPlay = sets != null && sets.Active;
                    float onMe = 99f;
                    foreach (var o in match.athletes)
                        if (o.team != team && !o.isGoalie && !o.Out) onMe = Mathf.Min(onMe, Vector3.Distance(o.Pos, Pos));
                    Athlete free = setPlay && onMe < 3f ? sets.FreeInFront(this) : null;
                    bool forced = setPlay && ((!clockLow && dGoal > 6.5f && onMe < 1.9f) || (dGoal > 4f && match.shotClock > 3f && !LaneClearToCage(enemyGoal)));
                    Athlete cutter = match.offense != null ? match.offense[team].CutterOpen(this) : null;
                    Athlete swing; // picked once: the score has a random part, so asking twice can give nobody
                    if (free != null && Vector3.Distance(free.Pos, enemyGoal) < dGoal + 2f)
                    {
                        PassTo(free);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (setPlay && inFront && dGoal < 11f && onMe > 2.8f && LaneClearToCage(enemyGoal))
                    {
                        AiShoot(enemyGoal);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (!forced && inFront && dGoal < shootDist && Mathf.Abs(Pos.x) < 9f && (patient || (dGoal < 7f && threatDist > 3.2f)))
                    {
                        AiShoot(enemyGoal);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (cutter != null && Random.value < 0.85f && !match.PassWouldBeOverAndBack(team, Pos, cutter.Pos))
                    {
                        PassTo(cutter); // a teammate has cut open: hit him in stride
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (roller != null && Random.value < 0.8f && LaneOpenTo(roller) && !match.PassWouldBeOverAndBack(team, Pos, roller.Pos))
                    {
                        PassTo(roller); // the screener rolled to the cage: hit him
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (!patient && heldFor > passHold && Random.value < 0.75f && (swing = BestSwingMate()) != null)
                    {
                        PassTo(swing); // ball movement: make the defense move
                        nextDecisionAt = Time.time + 0.5f;
                    }
                    else if (threat != null && threatDist < 3.0f)
                    {
                        Athlete mate = BestOpenMate();
                        if (Random.value < 0.45f && Time.time >= dodgeReadyAt)
                        {
                            Vector3 lat = Vector3.Cross(Vector3.up, goalDir);
                            float s = -Mathf.Sign(Vector3.Dot(threat.Pos - Pos, lat) + 0.001f); // go the other way
                            StartDodge(lat * s + goalDir * 0.4f);
                        }
                        else if (mate != null) PassTo(mate);
                        nextDecisionAt = Time.time + 0.5f;
                    }
                }
            }
            else if (holder != null && holder.team == team)
            {
                // support the carrier
                Vector3 c = holder.Pos;
                Vector3 spot;
                bool sprint = false;
                if (holder.isGoalie && match.offense != null)
                {
                    // our keeper has the ball: get open for the clear (outlets, breakers, line holders)
                    OffenseBrain.Job cj = match.offense[team].ClearJob(this, holder);
                    spot = cj.spot;
                    sprint = cj.sprint;
                }
                else if (holder.isGoalie)
                {
                    // the goalie has the ball: spread wide and get open as an outlet
                    float lateral = (index % 2 == 0 ? -1f : 1f) * (6f + (index / 2) * 2.5f);
                    float depthOut = 9f + (index % 3) * 3.5f;
                    spot = myGoal + fwd * depthOut + Vector3.right * lateral;
                    foreach (var o in match.athletes)
                    {
                        if (o.team == team || o.isGoalie || o.Out) continue;
                        if (Vector3.Distance(o.Pos, spot) < 3f)
                        {
                            Vector3 push = spot - o.Pos;
                            push.y = 0f;
                            spot += push.normalized * 3f;
                        }
                    }
                }
                else if (match.offense != null && RunPlayOffBall(match.offense[team].sets, holder, out spot, out sprint)) { }
                else if (AiScreenWork(holder, enemyGoal, fwd, out spot)) { }
                else if (match.offense != null)
                {
                    // team offense: hold a spot around the cage, or run a cut (V-cut, backdoor, clear-out)
                    OffenseBrain.Job job = match.offense[team].Get(this, holder);
                    spot = job.spot;
                    sprint = job.sprint;
                }
                else
                {
                    // spread around the carrier: alternate sides, each next one a bit deeper and wider. The third man takes the far side.
                    int ring = index / 2;
                    float side = index % 2 == 0 ? -1f : 1f;
                    if (index == 2) side = c.x >= 0f ? -1f : 1f;
                    spot = c + fwd * (4.5f + ring * 3.5f + (index % 2) * 2.5f) + Vector3.right * side * (5.5f + ring * 1.8f);
                    float lim = Mathf.Abs(enemyGoal.z) - 5f;
                    spot.z = Mathf.Clamp(spot.z, -lim, lim);
                }
                spot.x = Mathf.Clamp(spot.x, -(LacrosseMatch.HalfWid - 3f), LacrosseMatch.HalfWid - 3f);
                spot.z = Mathf.Clamp(spot.z, -(LacrosseMatch.HalfLen - 1.5f), LacrosseMatch.HalfLen - 1.5f);
                if (sprint)
                {
                    Vector3 toSpot = spot - Pos;
                    toSpot.y = 0f;
                    move = toSpot.sqrMagnitude > 0.09f ? toSpot.normalized : Vector3.zero; // cutting: full speed
                }
                else move = Arrive(Pos, spot);
                if (move.sqrMagnitude > 0.15f) facing = move.normalized;
                else
                {
                    // set on my spot: turn to the ball carrier, stick out, ready for the pass
                    Vector3 tc = holder.Pos - Pos;
                    tc.y = 0f;
                    if (tc.sqrMagnitude > 0.01f) facing = tc.normalized;
                }
            }
            else if (holder != null)
            {
                // defend: the nearest man pressures the carrier (jockeying, not charging in), the rest drop back
                Vector3 hp = holder.Pos;
                var role = match.defense[team].Get(this, holder);
                if (!trackInit || (trackPos - hp).sqrMagnitude > 100f) { trackPos = hp; trackInit = true; }
                // the defender reads the carrier with a little lag (a good cut leaves him a step behind), less for skilled bots
                trackPos = Vector3.Lerp(trackPos, hp, 1f - Mathf.Exp(-Time.deltaTime / Mathf.Lerp(0.30f, 0.14f, match.botSkill)));
                if (role.onBall)
                {
                    hp = trackPos;
                    Vector3 toH = hp + holder.velocity * 0.12f - Pos;
                    toH.y = 0f;
                    float dh = toH.magnitude;
                    if (holder.isGoalie)
                    {
                        // can't enter the crease: stand off it and cover the outlets
                        stance = true;
                        move = Arrive(Pos, hp - fwd * 3.8f);
                        facing = (hp - Pos).sqrMagnitude > 0.01f ? (hp - Pos).normalized : facing;
                    }
                    else if (dh > (role.mode == TeamDefense.Mode.Soft ? 7f : 4.5f))
                    {
                        move = toH.normalized;                      // close the gap at full speed
                        if (move.sqrMagnitude > 0.01f) facing = move.normalized;
                    }
                    else
                    {
                        // get goal-side of the carrier and shuffle with him, poking at the stick
                        stance = true;
                        Vector3 gd = (myGoal - hp).normalized;
                        float gap = role.mode == TeamDefense.Mode.Press ? 1.4f : (role.mode == TeamDefense.Mode.Force ? 1.9f : 3.6f);
                        Vector3 spot = hp + gd * gap;
                        // force: take away the inside shoulder so the only lane is toward the sideline
                        if (role.mode == TeamDefense.Mode.Force) spot += Vector3.right * (-role.forceX) * 1.1f;
                        if (role.sliding) // the slider comes from the side he is already on, not on top of his teammate
                        {
                            Vector3 lat = new Vector3(-gd.z, 0f, gd.x); // flips with the end being defended, so pick the sign against it
                            spot = hp + gd * 1.5f + lat * (Vector3.Dot(Pos - hp, lat) >= 0f ? 1.3f : -1.3f);
                        }
                        move = Arrive(Pos, spot);
                        if (toH.sqrMagnitude > 0.01f)
                            facing = Vector3.RotateTowards(facing, toH.normalized, Mathf.Lerp(160f, 330f, match.botSkill) * Mathf.Deg2Rad * Time.deltaTime, 0f); // reads him, but not instantly

                        // stick checks when close (skilled bots time them better), and an occasional body lunge when he pulls away
                        if (Time.time >= nextDecisionAt && holder.HasBall)
                        {
                            float checkP = role.mode == TeamDefense.Mode.Press ? 0.42f : (role.mode == TeamDefense.Mode.Force ? 0.26f : 0.05f);
                            bool lunges = role.mode != TeamDefense.Mode.Soft;
                            if (Time.time < beatenUntil) { }
                            else if (dh < 2.1f && Random.value < checkP * (0.5f + match.botSkill)) TryStickCheck(toH);
                            else if (lunges && dh < 3.2f && Time.time >= dashReadyAt && Vector3.Dot(holder.velocity, toH) > 2f
                                     && Vector3.Dot((Pos - hp).normalized, holder.velocity.normalized) > -0.4f
                                     && Vector3.Dot((Pos - hp).normalized, holder.heading) > -0.3f // never lunge into his back
                                     && Random.value < 0.25f * (0.5f + match.botSkill)) StartDash(toH);
                            nextDecisionAt = Time.time + 0.55f;
                        }
                    }
                }
                else
                {
                    // off the ball: cover my man goal-side, sag toward the cage when he is far away, rotate when a teammate slides
                    Vector3 spot = role.spot;
                    float ds = Vector3.Distance(Pos, spot);
                    move = Arrive(Pos, spot);
                    if (ds < 2.5f)
                    {
                        stance = true; // set: shuffle with the man, eyes on him and the ball
                        Vector3 look = (role.man != null ? role.man.Pos : hp) - Pos;
                        look.y = 0f;
                        if (look.sqrMagnitude > 0.01f) facing = look.normalized;
                    }
                    else if (move.sqrMagnitude > 0.01f) facing = move.normalized;
                }
            }
            else
            {
                // loose ball (or an awarded ball after going out of bounds: only the awarded player may take it)
                // a throw is coming at me: stick up to block it
                if (b.lastKind != Ball.ThrowKind.Loose && b.lastThrower != null && b.lastThrower.team != team && !isGoalie)
                {
                    Vector3 rel = b.transform.position - Pos;
                    rel.y = 0f;
                    if (rel.magnitude < 5f && Vector3.Dot(b.Velocity, rel) < 0f) sticksUp = true;
                }
                bool myPass = !isGoalie && b.lastKind == Ball.ThrowKind.Pass && b.lastThrower != null && b.lastThrower.team == team && b.intended != null;
                bool faceBall = false;
                bool iChase = match.AwardActive ? match.ballAward == this : match.ChaserFor(team) == this;
                if (myPass && b.intended == this)
                {
                    // the pass is coming to me: get to where it will be, square up to it and catch it
                    Vector3 rp = ReceivePoint(b) - Pos;
                    rp.y = 0f;
                    move = rp.magnitude > 0.45f ? rp.normalized : Vector3.zero;
                    faceBall = true;
                }
                else if (myPass && match.offense != null && RunPlayOffBall(match.offense[team].sets, null, out Vector3 playSpot, out bool playSprint))
                {
                    // the play goes on while the ball is in the air
                    Vector3 ps = playSpot - Pos;
                    ps.y = 0f;
                    move = playSprint && ps.magnitude > 0.6f ? ps.normalized : Arrive(Pos, playSpot);
                    faceBall = move.sqrMagnitude < 0.1f;
                }
                else if (myPass && b.lastThrower == this)
                {
                    // give-and-go: after passing, cut toward the cage looking for the return pass
                    Vector3 tg = enemyGoal - Pos;
                    tg.y = 0f;
                    move = tg.magnitude > 9f ? tg.normalized * 0.85f : Vector3.zero;
                    faceBall = true;
                }
                else if (myPass)
                {
                    // my teammate is catching it: hold my spot, turn to the ball, be ready for the next pass
                    move = Vector3.zero;
                    faceBall = true;
                }
                else if (iChase)
                {
                    Vector3 target = b.transform.position + b.Velocity * 0.3f;
                    Vector3 to = target - Pos;
                    to.y = 0f;
                    move = to.normalized;
                }
                else
                {
                    Vector3 spot = homePos + (b.transform.position - homePos) * 0.35f;
                    move = Arrive(Pos, spot);
                }
                if (faceBall)
                {
                    Vector3 tb = b.transform.position - Pos;
                    tb.y = 0f;
                    if (tb.sqrMagnitude > 0.01f) facing = tb.normalized;
                }
                else if (move.sqrMagnitude > 0.01f) facing = move.normalized;
            }
            return Vector3.ClampMagnitude(move, 1f);
        }

        /// <summary>
        /// Bot carrier inside a set play: take a good shot, find a free man in front of the cage, make the next pass of the play when
        /// it is there, or swing it to somebody else when the defense has taken it away.
        /// </summary>
        void RunPlayWithBall(SetOffense sets, SetOffense.Orders o, Vector3 enemyGoal, float dGoal, bool inFront)
        {
            if (pendingThrow) return;
            float near = 99f;
            foreach (var e in match.athletes)
                if (e.team != team && !e.isGoalie && !e.Out) near = Mathf.Min(near, Vector3.Distance(e.Pos, Pos));

            float think = Mathf.Lerp(0.3f, 0.1f, match.botSkill); // better bots read it sooner
            Athlete free;
            bool open = near > 2.6f && LaneClearToCage(enemyGoal);
            if (inFront && Mathf.Abs(Pos.x) < 9f && open && dGoal < (o.look ? shootDist : 7f))
            {
                AiShoot(enemyGoal);
                think = 0.5f;
            }
            else if ((free = sets.FreeInFront(this)) != null)
            {
                PassTo(free);
                think = 0.5f;
            }
            else if (o.passTo != null)
            {
                bool pressed = near < 1.9f;
                float ease = Mathf.Clamp01(o.waited / 2.5f); // picky at first, then takes what is there
                if ((o.waited > passHold * 0.6f || pressed) && sets.CanFeed(this, o.passTo, Mathf.Lerp(2.4f, 1.6f, ease), Mathf.Lerp(o.feed ? 1.2f : 0.6f, o.feed ? 1f : -0.1f, ease)))
                {
                    PassTo(o.passTo);
                    think = 0.5f;
                }
                else if (o.waited > 3.2f || (pressed && o.waited > 1.6f))
                {
                    Athlete swing = BestSwingMate();
                    if (swing != null && sets.CanFeed(this, swing, 2f, 0.2f)) { PassTo(swing); think = 0.5f; }
                }
            }
            nextDecisionAt = Time.time + think;
        }

        /// <summary>No defender (the keeper aside) stands in the shooting lane.</summary>
        bool LaneClearToCage(Vector3 cage)
        {
            foreach (var e in match.athletes)
                if (e.team != team && !e.isGoalie && !e.Out && DistToSegment(e.Pos, Pos, cage) < 1.0f) return false;
            return true;
        }

        /// <summary>Bot without the ball inside a set play: his spot, cut or screen. False when no set is on.</summary>
        bool RunPlayOffBall(SetOffense sets, Athlete holder, out Vector3 spot, out bool sprint)
        {
            spot = Pos;
            sprint = false;
            sets.Tick(holder);
            if (!sets.Active) return false;
            Athlete man;
            spot = sets.Job(this, holder, out sprint, out man);
            if (man != null && Vector3.Distance(Pos, spot) < 0.9f)
            {
                screening = true; // planted
                spot = Pos;
                sprint = false;
            }
            return true;
        }

        /// <summary>Where a pass thrown to me can be caught: the point on its flight (ball between knee and head height) closest to me that I can reach in time.</summary>
        Vector3 ReceivePoint(Ball b)
        {
            float g = 9.81f * b.gravityScale;
            Vector3 p = b.transform.position, v = b.Velocity;
            Vector3 best = new Vector3(p.x, 0f, p.z);
            float bestD = 1e9f;
            Vector3 land = best;
            for (int i = 1; i <= 40; i++)
            {
                float t = i * 0.05f;
                Vector3 q = new Vector3(p.x + v.x * t, p.y + v.y * t - 0.5f * g * t * t, p.z + v.z * t);
                if (q.y < 0.2f) break;
                land = new Vector3(q.x, 0f, q.z);
                if (q.y < 0.5f || q.y > 2.3f) continue;
                float fd = new Vector2(q.x - Pos.x, q.z - Pos.z).magnitude;
                if (fd <= 7.8f * t + 1.0f && fd < bestD) { bestD = fd; best = land; }
            }
            return bestD < 1e8f ? best : land; // can't reach it in time: run to where it comes down
        }

        bool LaneOpenTo(Athlete mate)
        {
            foreach (var o in match.athletes)
            {
                if (o.team == team || o.isGoalie || o.Out) continue;
                if (DistToSegment(o.Pos, Pos, mate.Pos) < 1.3f) return false;
            }
            return true;
        }

        /// <summary>
        /// Off-ball offense: the support player nearest the carrier goes and sets a screen on the carrier's defender,
        /// holds it for a couple of seconds, then rolls to the cage looking for the pass.
        /// Returns true (with the spot to stand on) while this player is busy with it.
        /// </summary>
        bool AiScreenWork(Athlete holder, Vector3 enemyGoal, Vector3 fwd, out Vector3 spot)
        {
            spot = Pos;
            if (Time.time < rollUntil)
            {
                // roll: cut to the front of the cage on the side away from the ball
                float side = holder.Pos.x >= 0f ? -1f : 1f;
                spot = enemyGoal - fwd * 4.2f + Vector3.right * side * 2.0f;
                return true;
            }
            if (screenActive)
            {
                if (screenTarget == null || Time.time >= screenEndAt)
                {
                    screenActive = false;
                    rollUntil = Time.time + 1.8f;
                    screenCooldownAt = Time.time + 5f;
                    return false;
                }
                // plant just goal-side of the defender, on the side I'm already on
                Vector3 d = screenTarget.Pos;
                Vector3 toGoal = (enemyGoal - d); toGoal.y = 0f; toGoal.Normalize();
                Vector3 lat = new Vector3(-toGoal.z, 0f, toGoal.x);
                float sgn = Vector3.Dot(Pos - d, lat) >= 0f ? 1f : -1f;
                spot = d + toGoal * 0.6f + lat * sgn * 1.0f;
                if (Vector3.Distance(Pos, spot) < 0.8f) { screening = true; spot = Pos; }
                return true;
            }
            if (Time.time < screenCooldownAt || holder.isGoalie) return false;

            // am I the nearest support player? is there a defender worth screening, in the attacking half?
            if (Vector3.Distance(holder.Pos, enemyGoal) > 24f || Vector3.Distance(holder.Pos, enemyGoal) < 6f) return false;
            foreach (var o in match.athletes)
            {
                if (o.team != team || o == this || o == holder || o.isGoalie) continue;
                if (o.screenActive || Time.time < o.rollUntil) return false;
                if (Vector3.Distance(o.Pos, holder.Pos) < Vector3.Distance(Pos, holder.Pos)) return false;
            }
            Athlete tgt = null; float td = 7.5f;
            foreach (var e in match.athletes)
            {
                if (e.team == team || e.isGoalie || e.Out) continue;
                float dd = Vector3.Distance(e.Pos, holder.Pos);
                bool ahead = Vector3.Dot(e.Pos - holder.Pos, enemyGoal - holder.Pos) > 0f;
                if (ahead && dd < td) { td = dd; tgt = e; }
            }
            if (tgt == null) return false;
            screenTarget = tgt;
            screenActive = true;
            screenEndAt = Time.time + 3.2f;
            return true;
        }

        void AiShoot(Vector3 goal)
        {
            Vector3 target = goal + Vector3.right * Random.Range(-0.6f, 0.6f);
            Vector3 d = target - Pos;
            d.y = 0f;
            float dist = d.magnitude;
            float err = Random.Range(-1f, 1f) * (1.5f + (1f - match.botSkill) * 5f);
            d = Quaternion.AngleAxis(err, Vector3.up) * d.normalized;
            if (dist > 7f && Random.value < 0.3f) ThrowBounce(d, Random.Range(24f, 29f), dist, Random.Range(0.3f, 0.9f));
            else Throw(d, Random.Range(24f, 29f), dist, Random.Range(0.4f, 1.5f), Ball.ThrowKind.Shot);
        }

        /// <summary>Goalie: stays inside the crease, tracks the ball / incoming shot, then clears the ball upfield.</summary>
        /// <summary>Simulates the ball forward (gravity, drag, bounces) to where it crosses the goalie's line.</summary>
        bool GoalieForecast(Ball b, Vector3 gc, Vector3 inward, out Vector3 cross, out float tc)
        {
            cross = b.transform.position;
            tc = 0f;
            float g = 9.81f * b.gravityScale;
            float zPlane = gc.z + inward.z * 1.2f;
            Vector3 p = b.transform.position, v = b.Velocity;
            bool bounced = b.hasBounced;
            const float dt = 0.02f;
            for (int i = 0; i < 120; i++)
            {
                Vector3 pn = p + v * dt;
                v.y -= g * dt;
                v *= 1f - 0.12f * dt;
                if (pn.y <= 0.2f && v.y < 0f)
                {
                    pn.y = 0.2f;
                    if (b.bounceShot && !bounced) { bounced = true; v = new Vector3(v.x * Ball.BounceFwd, -v.y * Ball.BounceUp, v.z * Ball.BounceFwd); }
                    else v = new Vector3(v.x * 0.8f, -v.y * 0.32f, v.z * 0.8f);
                }
                if ((p.z - zPlane) * (pn.z - zPlane) <= 0f && Mathf.Abs(pn.z - p.z) > 0.0001f)
                {
                    float f = (zPlane - p.z) / (pn.z - p.z);
                    cross = Vector3.Lerp(p, pn, f);
                    tc = (i + f) * dt;
                    return true;
                }
                p = pn;
            }
            return false;
        }

        Vector3 AiGoalie()
        {
            Ball b = match.ball;
            Vector3 gc = match.GoalPos(team);
            Vector3 inward = team == 0 ? Vector3.forward : Vector3.back;

            if (HasBall)
            {
                float held = Time.time - pickupTime;

                // find open space inside the crease: slide away from any attackers hanging around the edge
                Vector3 away = Vector3.zero;
                foreach (var o in match.athletes)
                {
                    if (o.team == team || o.isGoalie || o.Out) continue;
                    Vector3 off = Pos - o.Pos;
                    off.y = 0f;
                    float od = off.magnitude;
                    if (od > 0.01f && od < 7f) away += off / od * (1f - od / 7f);
                }
                Vector3 spot = gc + inward * 1.7f + Vector3.right * Mathf.Clamp(away.x * 1.5f, -1.3f, 1.3f);

                facing = inward;
                // throw only when a teammate is open with a clear lane (a long wait forces the clear, like the real 4-second rule)
                Athlete outlet = BestOpenMate();
                if (outlet == null && held > 2.8f)
                {
                    float bestOpen = -1f;
                    foreach (var m in match.athletes)
                    {
                        if (m.team != team || m.isGoalie || m.Out || !m.hasStick) continue;
                        float open = 99f;
                        foreach (var e in match.athletes)
                        {
                            if (e.team == team || e.isGoalie || e.Out) continue;
                            open = Mathf.Min(open, Vector3.Distance(e.Pos, m.Pos));
                        }
                        if (open > bestOpen) { bestOpen = open; outlet = m; }
                    }
                }
                if (pendingThrow) { } // already winding up the clear
                else if (TryAnswerCall()) { } // your call for the clear comes first
                else if (outlet != null)
                {
                    Vector3 toO = outlet.Pos - Pos;
                    toO.y = 0f;
                    if (toO.sqrMagnitude > 0.01f) facing = toO.normalized;
                    if (held > 0.5f) PassTo(outlet);
                }
                return Arrive(Pos, spot);
            }

            Vector3 bp = b.transform.position;
            Vector3 aimPt = bp;
            Vector3 bv = b.Velocity;
            bool incoming = b.holder == null && Vector3.Dot(bv, inward) < -3f && bv.magnitude > 10f;
            goalieStickActive = false;
            if (incoming)
            {
                if (goalieReactAt <= 0f)
                {
                    // a keeper needs a moment to read the shot, and never reads it perfectly. Bounce shots take longer to read.
                    float bounceExtra = b.bounceShot ? 0.12f : 0f;
                    goalieReactAt = Time.time + Random.Range(0.2f, 0.42f) + bounceExtra;
                    float sk = 1f - match.botSkill;
                    goalieNoise = Random.Range(-1f, 1f) * (0.35f + sk * 0.7f);
                    goalieNoiseStickX = Random.Range(-1f, 1f) * (0.2f + sk * 0.45f);
                    goalieNoiseStickY = Random.Range(-1f, 1f) * (0.25f + sk * 0.5f) * (b.bounceShot ? 1.7f : 1f);
                }
                if (Time.time >= goalieReactAt)
                {
                    Vector3 cross; float tc;
                    if (GoalieForecast(b, gc, inward, out cross, out tc))
                    {
                        aimPt = cross;
                        aimPt.x += goalieNoise;

                        // the stick goes to where the ball will cross the goalie. Dominant-hand side = tighter and longer reach,
                        // off-hand side (across the body) = sloppier and shorter. High shots need the stick raised overhead.
                        float sgnH = rightHanded ? 1f : -1f;
                        float lateral = Vector3.Dot(cross - Pos, facingRoot.right) * sgnH; // + = stick side
                        bool dom = lateral > 0f;
                        float nx = goalieNoiseStickX * (dom ? 0.55f : 1.4f);
                        float ny = goalieNoiseStickY * (cross.y > 1.9f ? 1.3f : 1f);
                        Vector3 want = cross + facingRoot.right * nx + Vector3.up * ny;
                        Vector3 loc = facingRoot.InverseTransformPoint(want);
                        float lx = loc.x * sgnH;                 // + = stick side
                        lx = Mathf.Clamp(lx, -1.3f, 1.9f);       // longer reach on the stick side, shorter across the body
                        loc.x = lx * sgnH;
                        loc.y = Mathf.Clamp(loc.y, 0.2f, 2.7f);
                        loc.z = Mathf.Clamp(loc.z, 0.35f, 1.3f);
                        goalieStickTarget = facingRoot.TransformPoint(loc);
                        goalieStickActive = true;
                    }
                }
            }
            else
            {
                goalieReactAt = 0f;
            }

            Vector3 dir = aimPt - gc;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = inward;
            dir.Normalize();
            if (Vector3.Dot(dir, inward) < 0.3f) dir = (dir + inward).normalized;

            // always square to the ball, with the stick up. No hand switching: the stick stays on his dominant side.
            Vector3 toBall = (incoming ? aimPt : bp) - Pos;
            toBall.y = 0f;
            facing = toBall.sqrMagnitude > 0.01f ? toBall.normalized : dir;

            // positioning: on the line between the ball and the middle of the goal, stepping out a bit as the ball gets closer
            // to cut down the angle (never too far out, never flat on the line). From a sharp angle he plays the pipe: stand
            // tight to the post on that side so the stick covers the pipe and the body covers the rest of the net.
            Vector3 ballLocal = bp - gc;
            float fwdB = Vector3.Dot(ballLocal, inward);
            float latB = ballLocal.x;
            float ballDist = new Vector2(ballLocal.x, ballLocal.z).magnitude;
            float angle = Mathf.Atan2(Mathf.Abs(latB), Mathf.Max(0.01f, fwdB)) * Mathf.Rad2Deg;
            Vector3 stand;
            if (fwdB < 2.5f || angle > 62f)
                stand = gc + inward * 0.7f + Vector3.right * Mathf.Sign(latB == 0f ? 1f : latB) * (FieldBuilder.GoalHalfW - 0.4f);
            else
            {
                float outD = Mathf.Lerp(0.9f, 2.0f, Mathf.Clamp01(1f - ballDist / 20f));
                stand = gc + dir * outD;
            }
            return Arrive(Pos, stand);
        }

        /// <summary>Crease rule: field players may not enter either crease. The goalie must stay in his own.</summary>
        void EnforceCrease()
        {
            float r = LacrosseMatch.CreaseR;
            if (isGoalie)
            {
                Vector3 gc = match.GoalPos(team);
                Vector3 inward = team == 0 ? Vector3.forward : Vector3.back;
                Vector3 d = Pos - gc;
                d.y = 0f;
                float maxR = r - 0.4f;
                if (d.magnitude > maxR) cc.Move(-d.normalized * (d.magnitude - maxR));
                float front = Vector3.Dot(d, inward);
                if (front < 0.5f) cc.Move(inward * (0.5f - front));
                return;
            }

            for (int t = 0; t < 2; t++)
            {
                Vector3 gc = match.GoalPos(t);
                Vector3 d = Pos - gc;
                d.y = 0f;
                float min = r + 0.35f;
                float m = d.magnitude;
                if (m < min)
                {
                    Vector3 n = m > 0.001f ? d / m : (t == 0 ? Vector3.forward : Vector3.back);
                    cc.Move(n * (min - m));
                }
            }
        }

        /// <summary>A teammate to move the ball to: open, clean lane, prefers a better look at the cage (not just whoever is furthest upfield).</summary>
        Athlete BestSwingMate()
        {
            Athlete best = null;
            float bestScore = 0.2f;
            Vector3 G = match.GoalPos(1 - team);
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || !o.hasStick) continue;
                float d = Vector3.Distance(Pos, o.Pos);
                if (d < 4f || d > 24f) continue;
                if (match.PassWouldBeOverAndBack(team, Pos, o.Pos)) continue;
                float open = 6f;
                foreach (var e in match.athletes)
                {
                    if (e.team == team || e.Out) continue;
                    open = Mathf.Min(open, Vector3.Distance(e.Pos, o.Pos));
                }
                if (open < 2.6f) continue;
                if (!LaneClear(Pos, o.Pos)) continue;
                float look = Mathf.Clamp01((22f - Vector3.Distance(o.Pos, G)) / 16f);
                float sc = open * 0.12f + look * 0.6f + Random.Range(0f, 0.25f) - (o == receivedFrom ? 0.2f : 0f);
                if (sc > bestScore) { bestScore = sc; best = o; }
            }
            return best;
        }

        Athlete BestOpenMate()
        {
            Athlete best = null;
            float bestScore = 0.5f;
            foreach (var o in match.athletes)
            {
                if (o == this || o.team != team || o.isGoalie || o.Out || !o.hasStick) continue;
                float d = Vector3.Distance(Pos, o.Pos);
                if (d < 5f || d > 22f) continue;
                float progress = (o.Pos.z - Pos.z) * AttackDir.z;
                float open = 6f;
                foreach (var e in match.athletes)
                {
                    if (e.team == team || e.Out) continue;
                    open = Mathf.Min(open, Vector3.Distance(e.Pos, o.Pos));
                }
                if (open < 3f) continue;
                if (match.PassWouldBeOverAndBack(team, Pos, o.Pos)) continue;
                if (!LaneClear(Pos, o.Pos)) continue; // a defender sits on the passing line
                float sc = progress * 0.1f + open * 0.1f;
                if (sc > bestScore) { bestScore = sc; best = o; }
            }
            return best;
        }
    }
}
