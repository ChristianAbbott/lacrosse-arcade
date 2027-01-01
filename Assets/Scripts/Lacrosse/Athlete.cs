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
            a.cc.radius = goalie ? 0.33f : 0.45f; // the keeper: as wide as he looks, or shots bounce off the air beside him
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

            a.screenDisc = PlayerRings.ScreenRing(root.transform);
            a.tumble = Tumble.Attach(a);
            StickSwoosh.Attach(a);
            FootSound.Attach(a);
            if (!goalie) SprintWind.Attach(a);
            if (goalie) a.saveArt = root.AddComponent<GoalieSaveV1>(); // body motion only; does nothing if the art is missing or switched off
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
            comingOn = false;
            EndDraw();
            ResetScoop();
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            velocity = Vector3.zero;
            facing = face;
            heading = face;
            yawRot = Quaternion.LookRotation(face);
            facingRoot.rotation = yawRot;
            ForgetHelmet();
            fallT = 0f;
            knockdownUntil = 0f;
            dazeUntil = 0f;
            ResetSprint();
            RestoreStick();
            ResetGrab();
            CancelHit();
            charge = 0f;
            charging = false;
            stunUntil = 0f;
            dashUntil = 0f;
            cantPickupUntil = 0f;
            checkStartAt = -9f;
            checkResolved = true;
            pressuredUntil = 0f;
            if (isGoalie) ResetSave();
            ResetDefense();
            shotFollows = false;
            shotIn = level = 0f;
            faceFrom = dragFrom = jumpFrom = spinFrom = -9f;
            release = ShotRelease.Overhand;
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
        bool callLob;    // ... as an arc pass
        float callAt;
        const float CallRead = 0.2f; // s before it is answered: long enough to tell a light squeeze of R2 from a full one

        /// <summary>A bot carrier looks for your call: he throws it if the lane to you is open, so get free first.</summary>
        bool TryAnswerCall()
        {
            Athlete me = match.controlled;
            if (LacrosseMatch.Online) // any of the people on his team may have called
            {
                me = null;
                foreach (var o in match.athletes)
                    if (o != this && o.isControlled && o.team == team && (me == null || o.callUntil > me.callUntil)) me = o;
            }
            if (me == null || me.Out || !me.hasStick || me == this || me.team != team || Time.time > me.callUntil || pendingThrow) return false;
            if (Time.time - pickupTime < 0.3f) return false;
            // an arc pass goes over the sticks, so it does not need the lane
            if (Time.time - me.callAt < CallRead || match.PassWouldBeOverAndBack(team, Pos, me.Pos) || me.Stunned) return false;
            bool blocked = !CallLaneClear(Pos, me.Pos);
            if (blocked && !me.callLob && !isGoalie) return false; // the keeper tosses it up and over instead
            me.callUntil = 0f;
            if (me.callLob || blocked) Lob((me.Pos - Pos).normalized, me);
            else PassTo(me);
            return true;
        }

        void Update()
        {
            if (seat == null) { Run(); return; }
            var was = Controls.Use(seat.input); // online: this frame is played with that person's controls
            try { Run(); }
            finally { Controls.Use(was); }
        }

        void Run()
        {
            if (match.Paused) { PresentStudy(); return; }
            float dt = Time.deltaTime;
            if (LacrosseMatch.Puppet) { PuppetUpdate(dt); return; }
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
                if (match.phase == LacrosseMatch.Phase.Penalty) // the whistle just went: he runs out of steam instead of freezing
                {
                    velocity = Vector3.MoveTowards(velocity, Vector3.zero, 14f * dt);
                    cc.Move(velocity * dt);
                }
                else velocity = Vector3.zero;
                if (isGoalie) { goalieStickActive = false; TickSave(dt); } // gets back up while everyone waits
                ApplyFacing(dt);
                FinishGrab(dt);
                return;
            }

            stance = false; // set again below by the human's LT, or by the bot's defensive AI
            sticksUp = false;
            screening = false;
            Vector3 desired;
            if (Stunned) { desired = Vector3.zero; charge = 0f; charging = false; shotPhase = ShotPhase.None; release = ShotRelease.Overhand; }
            else if (isGoalie) desired = AiGoalie();
            else if (isControlled) desired = HumanControl(dt);
            else desired = match.IsPracticeBot(this) ? PracticeControl() : AiControl();

            if (pendingThrow)
            {
                if (!HasBall || Stunned) pendingThrow = false;
                else if (Time.time >= pendingAt) ReleasePending();
            }
            if (!isControlled && !isGoalie && !Stunned) BotSprint(desired);
            UpdateSprint(desired, dt);
            desired = match.RestartSteer(this, desired);
            desired = ComeOn(desired);
            desired = TickScoop(desired, dt);
            if (!TickGrab(desired, dt)) Locomote(desired, dt);
            if (screening && !wasScreening) screenSince = Time.time;
            wasScreening = screening;
            if (screenDisc != null && screenDisc.activeSelf != IsScreen) screenDisc.SetActive(IsScreen);
            EnforceCrease(dt);
            if (!isGoalie) TryPickup();
            else TickSave(dt);
            StanceCheck(dt);
            ResolveStickCheck();
            BlockBalls();
            CheckStrip();
            TickCrowd(dt);
            ApplyFacing(dt);
            if (isGoalie) GoalieContact(); // his stick is in place for this frame
            FinishScoop(dt);
            FinishGrab(dt);
            ShowTired();
        }

        // ---------------------------------------------------------------- stick hand

        /// <summary>World direction of the side the stick (and ball) is on.</summary>
        public Vector3 StickSide
        {
            get
            {
                Vector3 side = facingRoot.right * (rightHanded ? 1f : -1f);
                // the small turn away from pressure is only for show: which checks his body covers does not change with it
                return Protecting || protectYaw == 0f ? side : Quaternion.AngleAxis(-protectYaw, Vector3.up) * side;
            }
        }

        public void SwitchHand()
        {
            if (scoopStick) { scoopSwitch = isControlled; return; } // no changing hands in the middle of a scoop: right after it
            if (reachOn && !isControlled) return; // a bot does not change hands on a ball he is going for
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
            if (isGoalie) bob *= 0.4f; // he stays low and level when he steps
            float swing = Mathf.Sin(walkPhase) * (35f + 25f * amp) * amp;

            sticksUpT = Mathf.MoveTowards(sticksUpT, sticksUp ? 1f : 0f, dt * 9f);
            float st = Mathf.Clamp01(stanceT);
            float sgn = handT >= 0f ? 1f : -1f;

            if (legL != null)
            {
                if (isGoalie)
                {
                    // goalie: feet about shoulder width, slight knee bend, on the balls of the feet
                    float stepL = Mathf.Max(0f, -shownSide), stepR = Mathf.Max(0f, shownSide);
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
            if (v41Shooting) { ctgt = 0f; crate = 9f; } // the authored shot turns the hips and shoulders itself
            else if (pendingThrow || shotPhase != ShotPhase.None) { ctgt = shotPhase != ShotPhase.None ? 0.3f + 0.7f * charge : 1f; crate = 9f; }
            else if (Time.time - lastReleaseAt < 0.16f) { ctgt = -0.8f; crate = 26f; }
            else { ctgt = 0f; crate = 4.5f; }
            cock = Mathf.MoveTowards(cock, ctgt, crate * dt);
            if (!isGoalie || pendingThrow || Time.time - lastReleaseAt < 0.36f)
            {
                guardLost = true;
                PoseStick(dt, speed); // the keeper uses the same throwing motion for his clears
                PresentStudy();
                return;
            }
            GoalieStick(dt); // the guard, and the reach to a save
        }

        // Both hands stay on the stick (one-handed play is illegal): top hand = stick-side arm, bottom hand = the other arm.
        void LateUpdate()
        {
            if (armL == null) return;
            if (!hasStick || Out) // (in the box the art holds the stick one-handed; these plain arms just hang)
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

        // ---- movement tuning (see TUNING.md)
        const float TurnRateStill = 540f, TurnRateRunning = 310f; // degrees per second: a half turn at full speed takes about 0.5 s
        const float BodyTurn = 420f, KeeperTurn = 300f;           // the fastest the body itself comes round (shots, throws and dodges are not held back)
        const float TurnSpeedKept = 0.55f;                        // share of speed he still drives for while facing the wrong way
        const float SlowSlide = 2.8f, FastSlide = 5.3f, SlowTilt = 0.8f; // a defender's two shuffles, m/s, and the stick tilt under which it is the slow one
        /// <summary>A defender running in his stance: legs going the way he runs, eyes still on his man.</summary>
        public bool SideRunning { get { return stance && Sprinting; } }
        const float SideHop = 5.9f, SideCut = 75f;                // the offense's side shuffle: m/s (a tenth less with the ball), and how hard he cuts back
        const float RunAccel = 32f, CutAccel = 50f;               // m/s per second: lined up, and in a hard cut

        /// <summary>Nobody spins like a top: after turning one way, a big turn back unwinds instead of completing the circle.</summary>
        struct Wind
        {
            const float Most = 250f, Forget = 1.2f; // degrees one way before he unwinds, and seconds to forget them
            float wound;

            /// <summary>The way to turn: the short one, unless that would take him right round and the long one is nearly as short.</summary>
            public float Way(float angle, float longWay)
            {
                return Mathf.Abs(angle) > longWay && Mathf.Abs(wound + angle) > Most && wound * angle > 0f ? angle - 360f * Mathf.Sign(angle) : angle;
            }

            public void Turned(float by, float dt) { wound = wound * Mathf.Exp(-dt / Forget) + by; }

            /// <summary>0 = running normally, 1 = going round and round.</summary>
            public float Circling { get { return Mathf.InverseLerp(170f, 300f, Mathf.Abs(wound)); } }
        }

        const float CircleSlow = 0.65f;
        Wind headWind, bodyWind;
        float LongWay { get { return isControlled ? 165f : 125f; } } // only a turn at least this big may go the other way round

        bool slowSlide; // you are easing along in the slow shuffle: a thumb resting on the limit does not flip between the two

        void Locomote(Vector3 desired, float dt)
        {
            float speed = HasBall ? 6.6f : (isGoalie ? 6.2f : 7.8f);
            if (charging) speed *= 1f - WindSlow * charge;
            if (Time.time < dazeUntil) speed *= 0.55f; // dazed after a big hit
            float accel = RunAccel;
            bool slow = false;
            bool omni = stance || isGoalie; // the stance (and the goalie) can shuffle in any direction
            if (stance)
            {
                // two hands on the stick, facing the carrier: back-pedal and side shuffle are slower than stepping forward
                // facing direction = normal speed; side shuffle = slower; back-pedal = slowest. Planted feet also mean slower
                // direction changes, so a fast carrier can beat a defender who stays in the stance.
                float fd = desired.sqrMagnitude > 0.01f ? Vector3.Dot(desired.normalized, facing) : 1f;
                speed = fd < -0.3f ? 5.0f : Mathf.Lerp(FastSlide, 7.8f, Mathf.InverseLerp(0.15f, 0.45f, fd)); // no jump in pace as his man turns him. L3 makes it a side run (SprintMul)
                Athlete bh = match.ball.holder;
                bool attacking = bh == null || bh.team == team;
                if (attacking) speed = Mathf.Abs(fd) < 0.5f ? SideHop : Mathf.Min(speed, 6f); // on offense it is a controlled shuffle, not a run
                if (HasBall) speed *= Protecting ? 0.8f : 0.9f; // shuffling with the ball is slower than carrying it
                accel = attacking ? SideCut : 50f;
                // you, on defense: tilt the stick only part of the way for the slow shuffle
                if (!attacking && isControlled && !Sprinting && desired.sqrMagnitude > 0.01f && desired.magnitude < SlowTilt + (slowSlide ? 0.05f : -0.05f))
                {
                    slow = true;
                    speed = Mathf.Min(speed, SlowSlide);
                    desired.Normalize();
                }
            }
            slowSlide = slow;
            if (!stance && isGoalie) accel = (goalieStickActive ? 45f : 20f) * GoalieFooting(desired); // no shot on its way: he glides into place
            if (sticksUp) speed *= 0.8f;
            if (screening) speed *= 0.25f; // planted: a screen is a wall, not a runner
            speed *= runMul * (stance ? stanceMul : 1f) * SprintMul * BotPace();
            if (shotPhase != ShotPhase.None && Time.time < shotPaceUntil) speed = Mathf.Max(speed, shotPace); // shooting on the run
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
            if ((scoop == ScoopState.Down || BallRolling) && !Sprinting) speed *= ScoopPace; // a sprinter scoops at full tilt
            if (Time.time < beatenUntil) speed *= 0.5f; // beaten: a step behind
            float tc = Time.time - checkStartAt;
            if (tc >= 0f && tc < 0.28f) { if (!checkDrives) speed *= 0.6f; }                // committed to a swing
            else if (tc >= 0.28f && tc < 0.7f && !checkHit) speed *= 0.7f; // whiffed: out of position for a moment
            bool burst = Dashing && (dashIsDodge || Spinning); // only dodges burst; a body check is thrown at the speed you have
            Vector3 target = desired * speed;
            if (screenPush.sqrMagnitude > 0.01f && Vector3.Dot(target, screenPush) > 0f) target -= Vector3.Project(target, screenPush) * 0.9f;
            if (!omni)
            {
                // Run the way you're facing: the body turns toward the stick direction at a limited rate (slower the
                // faster you run), and you lose some speed until you're lined up. Quick, but never instant.
                float mag = Mathf.Clamp01(desired.magnitude);
                if (mag > 0.1f && !burst && !Stunned)
                {
                    Vector3 dn = desired.normalized;
                    float spd = new Vector3(velocity.x, 0f, velocity.z).magnitude;
                    float turnRate = Mathf.Lerp(TurnRateStill, TurnRateRunning, Mathf.Clamp01(spd / 7f)); // degrees per second
                    float way = headWind.Way(Vector3.SignedAngle(heading, dn, Vector3.up), LongWay);
                    float turned = Mathf.Clamp(way, -turnRate * dt, turnRate * dt);
                    heading = Mathf.Abs(way) <= turnRate * dt ? dn : Quaternion.AngleAxis(turned, Vector3.up) * heading;
                    headWind.Turned(turned, dt);
                    float align = Mathf.Clamp01(Vector3.Dot(heading, dn));
                    target = heading * speed * mag * Mathf.Lerp(TurnSpeedKept, 1f, align);
                    accel = Mathf.Lerp(CutAccel, RunAccel, align); // the feet bite harder the sharper he is cutting
                    // a bot whose spot is inside his turning circle would run laps around it: he shortens his steps and turns onto it
                    if (!isControlled) target *= 1f - CircleSlow * headWind.Circling;
                }
                else target = Vector3.zero;
            }
            if (burst)
            {
                float ds = Spinning ? 8f : 9.5f;
                if (HasBall && Time.time < pressuredUntil) ds *= 0.92f; // pressure ruins the dodge
                target = dashDir * ds;
                accel = 220f;
            }
            if (ToeDragging && !Dashing) target *= 0.6f;
            if (Airborne) { target = velocity; accel = 0f; } // in the air you go where you were going
            if (Stunned) { target = Vector3.zero; accel = 20f; }
            else if (Time.time < shovedUntil && !burst) accel = ShoveGrip; // knocked back: his feet are not under him yet

            velocity = Vector3.MoveTowards(velocity, target, accel * dt);
            cc.Move(velocity * dt);
            // the stance moves him without turning his heading: keep it with him, or leaving the stance he would swing
            // round to wherever he was heading before it, and run that way until the turn came round
            if (stance && !burst)
            {
                Vector3 going = new Vector3(velocity.x, 0f, velocity.z);
                Vector3 now = going.sqrMagnitude > 1.44f ? going : new Vector3(facing.x, 0f, facing.z);
                if (now.sqrMagnitude > 0.001f) heading = now.normalized;
            }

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
            bool aimBody = stance || isGoalie || charging || Swinging || runSpeed < 1.2f || Stunned;
            Vector3 look = aimBody ? facing : heading;
            if (ShotFacing(out Vector3 cage)) look = cage;
            if (ScoopFacing(out Vector3 ground)) look = ground;
            if (grab == GrabState.Down) look = grabWay;
            if (look.sqrMagnitude < 0.001f) look = facing;
            Quaternion t = Quaternion.LookRotation(new Vector3(look.x, 0f, look.z));
            float turn = 1f - Mathf.Exp(-18f * dt);
            // square to the cage by the time the ball leaves, however far round he had to come
            if (v41Shooting && HasBall && (pendingThrow || shotPhase == ShotPhase.Aiming)) turn = Mathf.Max(turn, dt / (ShotLeavesIn + dt));
            Quaternion eased = Quaternion.Slerp(yawRot, t, isGoalie ? 1f - Mathf.Exp(-10f * dt) : turn);
            bool free = Swinging || pendingThrow || shotPhase != ShotPhase.None || Dashing || Spinning || Time.time - v41ReleaseAt < LookAfterShot || match.phase != LacrosseMatch.Phase.Playing;
            float had = yawRot.eulerAngles.y;
            if (isGoalie) yawRot = free || goalieStickActive ? Quaternion.Slerp(yawRot, t, turn) : Quaternion.RotateTowards(yawRot, eased, KeeperTurn * dt);
            else if (free) yawRot = eased;
            else
            {
                float shortWay = Mathf.DeltaAngle(had, t.eulerAngles.y);
                float way = (stance ? shortWay : bodyWind.Way(shortWay, LongWay)) * turn; // set in his stance he never goes the long way round
                yawRot = Quaternion.Euler(0f, had + Mathf.Clamp(way, -BodyTurn * dt, BodyTurn * dt), 0f);
            }
            bodyWind.Turned(Mathf.DeltaAngle(had, yawRot.eulerAngles.y), dt);

            // fall over (fast) when knocked down, get back up (slower) afterwards
            float target = Time.time < knockdownUntil && !tumble.Active ? 1f : 0f; // (the loose body does it when there is one)
            fallT = Mathf.MoveTowards(fallT, target, dt * (target > fallT ? 9f : 2.5f));
            Quaternion fall = fallT > 0.001f
                ? Quaternion.AngleAxis(85f * fallT, Vector3.Cross(Vector3.up, fallDir))
                : Quaternion.identity;
            stanceT = Mathf.MoveTowards(stanceT, stance ? 1f : 0f, dt * 8f);
            float goalieCrouch = isGoalie ? 1f : 0f;
            if (isGoalie) UpdateSaveBody(dt);
            // the keeper stays tall through the chest, weight back over his heels; he does not tip forward when he steps
            float runLean = isGoalie ? -3f - Jolt + SquatLean * Squat : (stance ? 0f : Mathf.Clamp01(runSpeed / 7.8f) * 9f) + (Dashing ? 10f : 0f); // lean into the run
            if (isGoalie) UpdateGoalieSet(dt);
            Quaternion lean = Quaternion.AngleAxis(16f * stanceT + runLean, Vector3.right); // crouch forward in the stance
            Quaternion twist = Quaternion.AngleAxis(-14f * cock * (handT >= 0f ? 1f : -1f), Vector3.up); // rotate the body into the throw
            Quaternion spin = Spinning ? Quaternion.AngleAxis(360f * spinSign * Mathf.Clamp01((Time.time - spinFrom) / SpinSecs), Vector3.up) : Quaternion.identity;
            if (isGoalie) EaseSaveBody(dt);
            Quaternion reach = Quaternion.AngleAxis(-15f * shownSide, Vector3.forward);
            bool plainDraw = drawSet && !FaceoffArt; // the authored clips bring their own crouch
            if (plainDraw) lean = Quaternion.AngleAxis(34f, Vector3.right);
            // shoulders: round with a face dodge, and into the defender while protecting
            Quaternion shoulders = Quaternion.AngleAxis(ProtectTurn(dt) + CatchTurn(dt) - FaceTurn * FaceSweep * (handT >= 0f ? 1f : -1f), Vector3.up);
            facingRoot.rotation = fall * ReelTilt() * yawRot * shoulders * spin * reach * twist * lean;
            float drop = plainDraw ? 0.28f : SaveSink * Mathf.Max(0f, shownLow) - SaveRise * Mathf.Max(0f, -shownLow) / 0.6f + SquatDeep * Squat;
            facingRoot.localPosition = new Vector3(0f, bob * (1f - stanceT) + Hiccup - 0.08f * stanceT - 0.08f * goalieCrouch - drop + JumpHeight * JumpT, 0f); // bounce while running, sink in the stance
            if (draw != DrawState.Off) { TurnDraw(); PresentFaceoff(); }
            if (level > 0f) ApplyStick(); // the body has moved under a stick that is posed level
        }
    }
}
