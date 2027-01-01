using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Shows a big hit: the player's body goes loose (RagdollBody), is thrown the way he was hit, then gets back to its feet.
    /// It only moves the visible body, after the art has posed it for the frame; where the player really is, how long he is
    /// down and who has the ball stay with Athlete. Without the player model there is nothing to throw, and Athlete tips the
    /// simple body over instead.
    /// </summary>
    [DefaultExecutionOrder(2100)] // after BasePlayerFieldPreview (2000) has posed the bones
    public sealed class Tumble : MonoBehaviour
    {
        // ---- tuning
        const float GetUpSecs = 1f;         // from lying down to standing
        const float UpAfter = 0.2f;         // he is all the way up this long after he can move again
        const float SoftLift = 1.6f, HardLift = 3.0f; // how much a hit takes him off his feet, m/s
        const float MaxTwist = 2.2f;        // how much he can be spun round by it, radians per second

        Athlete player;
        readonly RagdollBody body = new RagdollBody();
        readonly Vector3[] stand = new Vector3[RagdollBody.Count];
        float upAt;
        bool landed;                        // this fall has been heard
        const float LandHeight = 0.45f;     // his hips are on the grass, metres
        bool holdsStick;

        /// <summary>The loose body is showing instead of the normal pose.</summary>
        public bool Active { get; private set; }

        public static Tumble Attach(Athlete a)
        {
            var t = a.gameObject.AddComponent<Tumble>();
            t.player = a;
            return t;
        }

        // ---------------------------------------------------------------- the model's bones

        sealed class Limb
        {
            public Transform upper, lower, end, grip; // grip: the middle of the glove (arms only)
            public int axisU, axisL;
            public float stretchU, stretchL;          // what the art had stretched them to when the hit landed
            public float restU, restL;                // normal lengths
            public Vector3 scaleU, scaleL;            // normal scales
            public Quaternion rotU, rotL, rotE;       // how they are turned now
            public Vector3 dirU, dirL;
        }

        Transform model, pelvis, spine, neck, head, crown, front;
        Transform closedL, closedR, openL, openR; // the art's gloves closed round the stick, and the open ones
        readonly Limb armL = new Limb(), armR = new Limb(), legL = new Limb(), legR = new Limb();
        readonly Transform[] trunk = new Transform[4];
        readonly Vector3[] trunkPos = new Vector3[4];
        readonly Quaternion[] trunkRot = new Quaternion[4];
        Quaternion pelvisRel, spineRel, headRot, neckRot, stickRot, chestWas, pelvisWas;
        Vector3 headDir, stickDir;

        bool Bind()
        {
            if (model != null) return true;
            var nodes = new Dictionary<string, Transform>();
            foreach (Transform child in player.facingRoot)
            {
                if (child == player.stickRig) continue;
                nodes.Clear();
                foreach (var t in child.GetComponentsInChildren<Transform>(true))
                    if (!nodes.ContainsKey(t.name)) nodes.Add(t.name, t);
                if (nodes.TryGetValue("Pelvis", out pelvis) && nodes.TryGetValue("Spine", out spine) && nodes.TryGetValue("Neck", out neck) &&
                    nodes.TryGetValue("Head", out head) && nodes.TryGetValue("CrownMarker", out crown) &&
                    nodes.TryGetValue("UpperArm_L", out var l) && nodes.TryGetValue("UpperArm_R", out var r))
                {
                    // sides by where they are, not by name: importing can mirror the model
                    bool same = player.facingRoot.InverseTransformPoint(r.position).x > player.facingRoot.InverseTransformPoint(l.position).x;
                    string left = same ? "_L" : "_R", right = same ? "_R" : "_L";
                    if (!Bind(armL, nodes, left, true) || !Bind(armR, nodes, right, true) || !Bind(legL, nodes, left, false) || !Bind(legR, nodes, right, false))
                        return false;
                    trunk[0] = pelvis; trunk[1] = spine; trunk[2] = neck; trunk[3] = head;
                    nodes.TryGetValue("FrontMarker", out front);
                    nodes.TryGetValue("Closed left", out closedL); nodes.TryGetValue("Closed right", out closedR);
                    nodes.TryGetValue("Left glove", out openL); nodes.TryGetValue("Right glove", out openR);
                    model = child;
                    return true;
                }
            }
            return false;
        }

        static bool Bind(Limb limb, Dictionary<string, Transform> nodes, string side, bool arm)
        {
            if (!nodes.TryGetValue((arm ? "UpperArm" : "Thigh") + side, out limb.upper) || !nodes.TryGetValue((arm ? "Forearm" : "Shin") + side, out limb.lower) ||
                !nodes.TryGetValue((arm ? "Hand" : "Foot") + side, out limb.end)) return false;
            limb.grip = null;
            return !arm || nodes.TryGetValue("Grip" + side, out limb.grip);
        }

        /// <summary>The art stretches the arms along one axis so both hands reach the stick; find that axis and by how much.</summary>
        static void Unstretch(Transform bone, float length, out int axis, out float stretch, out float rest, out Vector3 scale)
        {
            Vector3 s = bone.localScale;
            axis = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            float normal = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
            stretch = Mathf.Max(1f, s[axis] / normal);
            rest = length / stretch;
            scale = Vector3.one * normal;
        }

        // ---------------------------------------------------------------- where the helmet is

        Vector3 helmetOffset; // middle of the helmet in the head bone's own space, measured once while he stands
        bool helmetKnown;

        /// <summary>Tell him where his drawn helmet is, so a reaching stick can keep clear of it. Before anything here tips the body.</summary>
        void ReadHelmet()
        {
            if (!helmetKnown)
            {
                if (!player.StandsSquare || push.sqrMagnitude > 0.25f) return;
                // not while he looks aside (HeadLook)
                if (front != null && Vector3.Angle(Vector3.ProjectOnPlane(front.position - head.position, Vector3.up), player.facingRoot.forward) > 12f) return;
                helmetOffset = Quaternion.Inverse(head.rotation) * (player.UprightHelmet - head.position);
                helmetKnown = true;
            }
            player.SeeHelmet(head.position + head.rotation * helmetOffset);
        }

        // ---------------------------------------------------------------- the hit

        /// <summary>Throw him. Call it as the hit lands, while the body still shows the last frame. False = no model to throw.</summary>
        /// <param name="away">The way he was hit, flat.</param>
        /// <param name="speed">How fast he slides off, m/s.</param>
        /// <param name="hard">0 = just enough to put him down, 1 = as hard as it gets.</param>
        public bool Throw(Vector3 away, float speed, float hard, Vector3 wasMoving, bool keepsStick)
        {
            if (!Bind()) return false;
            if (!Active)
                for (int i = 0; i < trunk.Length; i++) { trunkPos[i] = trunk[i].localPosition; trunkRot[i] = trunk[i].localRotation; }

            holdsStick = keepsStick;
            Read(stand);
            Remember();

            wasMoving.y = 0f;
            Vector3 twist = Vector3.up * Random.Range(-MaxTwist, MaxTwist);
            body.Begin(stand, player.Pos, keepsStick, new Vector2(armL.stretchU, armR.stretchU), wasMoving * 0.15f, away * speed, Mathf.Lerp(SoftLift, HardLift, hard), twist);
            landed = false;
            Active = true;
            return true;
        }

        /// <summary>There is a player model to bend and throw.</summary>
        public bool HasModel { get { return model != null; } }

        /// <summary>Find the model now, so a stumble can bend it.</summary>
        public bool Ready() { return Bind(); }

        const float HeadLag = 0.05f, HeadWhip = 0.6f; // the head is left behind by a hit, then snaps after the chest

        // A stumble: he folds at the waist with the hit, stick and arms along with his chest, and the head whips after it.
        void Bend()
        {
            Quaternion turn = player.ReelTurn(0.9f);
            Vector3 waist = spine.position;
            Quaternion headTurn = player.ReelTurn(HeadWhip, HeadLag) * Quaternion.Inverse(player.ReelTurn(HeadWhip * 0.5f));
            Vector3 pocketWas = player.pocket.position;
            spine.rotation = turn * spine.rotation;
            head.rotation = headTurn * head.rotation;
            foreach (var arm in new[] { armL, armR }) { Carry(arm.upper, waist, turn); Carry(arm.lower, waist, turn); Carry(arm.end, waist, turn); }
            Carry(player.stickRig, waist, turn);
            if (closedL != null) Carry(closedL, waist, turn);
            if (closedR != null) Carry(closedR, waist, turn);
            if (player.HasBall) player.match.ball.transform.position += player.pocket.position - pocketWas; // the ball stays in the pocket
        }

        static void Carry(Transform t, Vector3 about, Quaternion turn)
        {
            t.SetPositionAndRotation(about + turn * (t.position - about), turn * t.rotation);
        }

        // ---------------------------------------------------------------- the cut: lean into it, dip on the plant

        const float LeanPerAccel = 0.3f, MaxLean = 16f;    // degrees of lean per m/s2 of turning or driving off, and the most
        const float LeanEase = 0.07f;                      // seconds for the lean to follow
        const float StanceLean = 0.25f;                    // the share of it he keeps in his stance
        const float PlantAccel = 28f, PlantSpeed = 3.5f;   // a sideways push this hard at this speed is a planted foot
        const float PlantSecs = 0.22f, PlantDip = 14f;     // how long he dips into it, and how far he folds
        const float PlantAgain = 0.35f;                    // no second plant sooner than this

        Vector3 lastVelocity, push;
        float setFeet;
        float plantAt = -10f;

        /// <summary>Visual only: the whole body tips into the change of direction, and dips as the foot plants.</summary>
        void Cut()
        {
            float dt = Time.deltaTime;
            if (dt < 0.0001f) return;
            Vector3 v = player.velocity; v.y = 0f;
            Vector3 accel = Vector3.ClampMagnitude((v - lastVelocity) / dt, 80f);
            lastVelocity = v;
            push = Vector3.Lerp(push, accel, 1f - Mathf.Exp(-dt / LeanEase));

            Vector3 side = v.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, v.normalized) : Vector3.zero;
            if (v.magnitude > PlantSpeed && Mathf.Abs(Vector3.Dot(accel, side)) > PlantAccel && Time.time - plantAt > PlantAgain)
            {
                plantAt = Time.time;
                FootDust.Puff(player.Pos - push.normalized * 0.35f); // where the outside foot bites
            }

            Kick(legL.end, 0, v, dt);
            Kick(legR.end, 1, v, dt);

            // a scoop is posed on the grass already: leaning it would put the stick in the ground. While he catches he stays
            // upright too, so the stick is drawn where the ball meets it
            float upright = (1f - player.ScoopShown) * (1f - player.ReachShown);
            // in his stance his feet are set wide on the grass: tipping all of him would put one of them in it
            setFeet = Mathf.MoveTowards(setFeet, player.stance ? 1f : 0f, dt / 0.12f);
            float lean = Mathf.Min(MaxLean, push.magnitude * LeanPerAccel) * upright * Mathf.Lerp(1f, StanceLean, setFeet);
            float t = (Time.time - plantAt) / PlantSecs;
            float dip = t >= 0f && t < 1f ? PlantDip * Mathf.Sin(t * Mathf.PI) * upright : 0f;
            if (lean < 0.5f && dip < 0.5f) return;

            Vector3 pocketWas = player.pocket.position;
            if (lean >= 0.5f) Tip(player.Pos, Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, push.normalized)), true);
            if (dip >= 0.5f) Tip(spine.position, Quaternion.AngleAxis(dip, player.facingRoot.right), false);
            if (player.HasBall) player.match.ball.transform.position += player.pocket.position - pocketWas;
        }

        readonly Vector3[] footWas = new Vector3[2];
        readonly bool[] footDown = new bool[2];

        /// <summary>Sprinting: a cloud of dust each time a foot comes down and stops going forward.</summary>
        void Kick(Transform foot, int i, Vector3 v, float dt)
        {
            Vector3 step = (foot.position - footWas[i]) / dt;
            footWas[i] = foot.position;
            float speed = v.magnitude;
            if (speed < 5f) { footDown[i] = true; return; } // no puff for the first step out of a stand
            float going = Vector3.Dot(step, v) / (speed * speed); // 0 = planted, over 1 = swinging through
            if (going > 0.8f) footDown[i] = false;
            else if (going < 0.4f && !footDown[i])
            {
                footDown[i] = true;
                if (player.Sprinting) FootDust.Kick(foot.position, v / speed, Mathf.InverseLerp(6f, 10f, speed));
            }
        }

        /// <summary>Turn the whole body (or only from the waist up) about a point, stick and all. A bone that hangs from another one listed is left to it.</summary>
        void Tip(Vector3 about, Quaternion turn, bool legsToo)
        {
            tipped.Clear();
            if (legsToo) { tipped.Add(pelvis); tipped.Add(legL.upper); tipped.Add(legR.upper); }
            tipped.Add(spine);
            foreach (var arm in new[] { armL, armR }) { tipped.Add(arm.upper); tipped.Add(arm.lower); tipped.Add(arm.end); }
            tipped.Add(player.stickRig);
            if (closedL != null) tipped.Add(closedL);
            if (closedR != null) tipped.Add(closedR);
            moving.Clear();
            foreach (var b in tipped)
            {
                bool carried = false;
                for (var up = b.parent; up != null && !carried; up = up.parent) carried = tipped.Contains(up);
                if (!carried) moving.Add(b);
            }
            foreach (var b in moving) Carry(b, about, turn);
        }

        readonly List<Transform> tipped = new List<Transform>(), moving = new List<Transform>();

        /// <summary>He is standing again by the time he can move.</summary>
        public void UpBy(float time) { upAt = time + UpAfter; }

        /// <summary>Straight back to the normal pose (whistle, new face-off).</summary>
        public void Cancel()
        {
            if (!Active) return;
            Active = false;
            if (model != null) RestoreTrunk();
        }

        // The art resets these on field players; a goalie's trunk it leaves alone, so put it back ourselves.
        void RestoreTrunk()
        {
            for (int i = 0; i < trunk.Length; i++) { trunk[i].localPosition = trunkPos[i]; trunk[i].localRotation = trunkRot[i]; }
        }

        void Update()
        {
            if (Active && model != null && !player.match.Paused) RestoreTrunk();
        }

        void LateUpdate()
        {
            if (player.match.Paused) return;
            if (!Active)
            {
                if (Ready() && model.gameObject.activeInHierarchy) ReadHelmet();
                if (model != null && player.Reeling && !player.isGoalie) Bend();
                else if (Ready() && !player.isGoalie && !player.Stunned && !player.Out) Cut();
                return;
            }
            if (model == null || !model.gameObject.activeInHierarchy) { Active = false; return; }

            float left = upAt - Time.time;
            if (left <= 0f) { Active = false; return; } // the art has just posed him normally
            float getUp = Mathf.Clamp01(1f - left / GetUpSecs);
            Read(stand);
            body.Tick(Time.deltaTime, player.Pos, stand, getUp);
            Show(getUp);
            if (!landed && pelvis.position.y < LandHeight) { landed = true; Sfx.Play(Sfx.Knockdown); }
        }

        // ---------------------------------------------------------------- bones to points

        static Vector3 ShaftPoint(Athlete a, float along)
        {
            return a.stickRig.TransformPoint(Athlete.RigCentre + Athlete.RigShaft * along);
        }

        void Read(Vector3[] p)
        {
            p[RagdollBody.Pelvis] = pelvis.position;
            p[RagdollBody.Neck] = neck.position;
            p[RagdollBody.Head] = 0.5f * (head.position + crown.position);
            p[RagdollBody.ShoulderL] = armL.upper.position; p[RagdollBody.ShoulderR] = armR.upper.position;
            p[RagdollBody.ElbowL] = armL.lower.position; p[RagdollBody.ElbowR] = armR.lower.position;
            p[RagdollBody.WristL] = armL.grip.position; p[RagdollBody.WristR] = armR.grip.position;
            p[RagdollBody.HipL] = legL.upper.position; p[RagdollBody.HipR] = legR.upper.position;
            p[RagdollBody.KneeL] = legL.lower.position; p[RagdollBody.KneeR] = legR.lower.position;
            p[RagdollBody.AnkleL] = legL.end.position; p[RagdollBody.AnkleR] = legR.end.position;
            p[RagdollBody.Butt] = ShaftPoint(player, -0.75f);
            p[RagdollBody.Tip] = ShaftPoint(player, 0.95f);
        }

        static Quaternion Frame(Vector3 left, Vector3 right, Vector3 low, Vector3 high)
        {
            Vector3 up = high - low;
            return Quaternion.LookRotation(Vector3.Cross(right - left, up), up);
        }

        Quaternion PelvisFrame(Vector3[] p) { return Frame(p[RagdollBody.HipL], p[RagdollBody.HipR], p[RagdollBody.Pelvis], p[RagdollBody.Neck]); }
        Quaternion ChestFrame(Vector3[] p) { return Frame(p[RagdollBody.ShoulderL], p[RagdollBody.ShoulderR], p[RagdollBody.Pelvis], p[RagdollBody.Neck]); }

        void Remember()
        {
            pelvisWas = PelvisFrame(stand);
            chestWas = ChestFrame(stand);
            pelvisRel = Quaternion.Inverse(pelvisWas) * pelvis.rotation;
            spineRel = Quaternion.Inverse(chestWas) * spine.rotation;
            neckRot = neck.rotation;
            headRot = head.rotation;
            headDir = stand[RagdollBody.Head] - stand[RagdollBody.Neck];
            stickRot = player.stickRig.rotation;
            stickDir = stand[RagdollBody.Tip] - stand[RagdollBody.Butt];
            Remember(armL); Remember(armR); Remember(legL); Remember(legR);
        }

        static void Remember(Limb l)
        {
            l.dirU = l.lower.position - l.upper.position;
            l.dirL = l.end.position - l.lower.position;
            l.rotU = l.upper.rotation; l.rotL = l.lower.rotation; l.rotE = l.end.rotation;
            if (l.grip == null) return;
            Unstretch(l.upper, l.dirU.magnitude, out l.axisU, out l.stretchU, out l.restU, out l.scaleU);
            Unstretch(l.lower, l.dirL.magnitude, out l.axisL, out l.stretchL, out l.restL, out l.scaleL);
        }

        // ---------------------------------------------------------------- points back to bones

        /// <summary>Turn a bone with the part it hangs from, then swing it onto its new line, so it never flips or winds up.</summary>
        static void Swing(ref Quaternion rot, ref Vector3 dir, Quaternion parentTurn, Vector3 to, Vector3 normalDir, Quaternion normalRot, float settle)
        {
            rot = Quaternion.FromToRotation(parentTurn * dir, to) * parentTurn * rot;
            if (settle > 0f) rot = Quaternion.Slerp(rot, Quaternion.FromToRotation(normalDir, to) * normalRot, settle); // let any leftover twist out while he gets up
            dir = to;
        }

        // the fitted gloves are not on the arm bones: while he is loose, show the ones that are
        static void OpenHand(Transform closed, Transform open)
        {
            if (closed == null || open == null || !closed.gameObject.activeSelf) return;
            closed.gameObject.SetActive(false);
            open.gameObject.SetActive(true);
        }

        void Show(float getUp)
        {
            OpenHand(closedL, openL);
            OpenHand(closedR, openR);
            Vector3[] p = body.P;
            float ease = Mathf.SmoothStep(0f, 1f, (getUp - 0.62f) / 0.38f);           // the end of getting up hands over to the normal pose
            float settle = getUp <= 0f ? 0f : 1f - Mathf.Exp(-10f * getUp * Time.deltaTime);

            // the normal pose, before anything is moved
            Vector3 pelvisN = pelvis.position, neckN = neck.position;
            Quaternion pelvisRN = pelvis.rotation, spineRN = spine.rotation, neckRN = neck.rotation, headRN = head.rotation;
            Vector3 headDirN = stand[RagdollBody.Head] - stand[RagdollBody.Neck];
            var la = new Normal(armL); var ra = new Normal(armR); var ll = new Normal(legL); var rl = new Normal(legR);

            Quaternion hips = PelvisFrame(p), chest = ChestFrame(p);
            Quaternion hipTurn = hips * Quaternion.Inverse(pelvisWas), chestTurn = chest * Quaternion.Inverse(chestWas);
            pelvisWas = hips;
            chestWas = chest;

            pelvis.SetPositionAndRotation(Vector3.Lerp(p[RagdollBody.Pelvis], pelvisN, ease), Quaternion.Slerp(hips * pelvisRel, pelvisRN, ease));
            spine.rotation = Quaternion.Slerp(chest * spineRel, spineRN, ease);
            neckRot = chestTurn * neckRot;
            Swing(ref headRot, ref headDir, chestTurn, p[RagdollBody.Head] - p[RagdollBody.Neck], headDirN, headRN, settle);
            neck.SetPositionAndRotation(Vector3.Lerp(p[RagdollBody.Neck], neckN, ease), Quaternion.Slerp(Quaternion.Slerp(neckRot, headRot, 0.5f), neckRN, ease));
            head.rotation = Quaternion.Slerp(headRot, headRN, ease);

            ShowLimb(legL, ll, hipTurn, p[RagdollBody.HipL], p[RagdollBody.KneeL], p[RagdollBody.AnkleL], ease, settle);
            ShowLimb(legR, rl, hipTurn, p[RagdollBody.HipR], p[RagdollBody.KneeR], p[RagdollBody.AnkleR], ease, settle);
            ShowLimb(armL, la, chestTurn, p[RagdollBody.ShoulderL], p[RagdollBody.ElbowL], p[RagdollBody.WristL], ease, settle);
            ShowLimb(armR, ra, chestTurn, p[RagdollBody.ShoulderR], p[RagdollBody.ElbowR], p[RagdollBody.WristR], ease, settle);
            if (holdsStick && player.hasStick) ShowStick(p, ease);
        }

        // a limb as the art posed it this frame
        struct Normal
        {
            public Vector3 upper, lower, end, scaleU, scaleL, dirU, dirL;
            public Quaternion rotU, rotL, rotE;

            public Normal(Limb l)
            {
                upper = l.upper.position; lower = l.lower.position; end = l.end.position;
                scaleU = l.upper.localScale; scaleL = l.lower.localScale;
                dirU = lower - upper; dirL = end - lower;
                rotU = l.upper.rotation; rotL = l.lower.rotation; rotE = l.end.rotation;
            }
        }

        static void ShowLimb(Limb l, Normal n, Quaternion parentTurn, Vector3 top, Vector3 middle, Vector3 tip, float ease, float settle)
        {
            Quaternion before = l.rotU;
            Swing(ref l.rotU, ref l.dirU, parentTurn, middle - top, n.dirU, n.rotU, settle);
            Quaternion turn = l.rotU * Quaternion.Inverse(before);
            before = l.rotL;

            Vector3 end = tip;
            if (l.grip != null)
            {
                // the glove's grip lands on the tip; the wrist is a little short of it
                Vector3 hand = l.end.InverseTransformPoint(l.grip.position);
                end = tip - (tip - middle).normalized * Vector3.Scale(hand, l.end.lossyScale).magnitude;
            }
            Swing(ref l.rotL, ref l.dirL, turn, end - middle, n.dirL, n.rotL, settle);
            l.rotE = l.rotL * Quaternion.Inverse(before) * l.rotE;
            if (settle > 0f) l.rotE = Quaternion.Slerp(l.rotE, n.rotE, settle); // feet flat, gloves back round the stick

            // parent first, then child: legs hang from each other, arms do not
            l.upper.SetPositionAndRotation(Vector3.Lerp(top, n.upper, ease), Quaternion.Slerp(l.rotU, n.rotU, ease));
            if (l.grip != null) l.upper.localScale = Vector3.Lerp(Stretched(l.scaleU, l.axisU, l.dirU.magnitude / l.restU), n.scaleU, ease);
            l.lower.SetPositionAndRotation(Vector3.Lerp(middle, n.lower, ease), Quaternion.Slerp(l.rotL, n.rotL, ease));
            if (l.grip != null) l.lower.localScale = Vector3.Lerp(Stretched(l.scaleL, l.axisL, l.dirL.magnitude / l.restL), n.scaleL, ease);
            l.end.SetPositionAndRotation(Vector3.Lerp(end, n.end, ease), Quaternion.Slerp(l.rotE, n.rotE, ease));
        }

        static Vector3 Stretched(Vector3 scale, int axis, float by)
        {
            scale[axis] *= by;
            return scale;
        }

        // the stick stays in his top hand; Athlete puts it back in place every frame, this only shows where it is
        void ShowStick(Vector3[] p, float ease)
        {
            Transform rig = player.stickRig;
            Vector3 dir = p[RagdollBody.Tip] - p[RagdollBody.Butt];
            stickRot = Quaternion.FromToRotation(stickDir, dir) * stickRot;
            stickDir = dir;
            Vector3 middle = p[RagdollBody.Butt] + dir * (0.75f / 1.7f);
            Vector3 centreN = ShaftPoint(player, 0f);
            Quaternion rot = Quaternion.Slerp(stickRot, rig.rotation, ease);
            Vector3 centre = Vector3.Lerp(middle, centreN, ease);
            rig.SetPositionAndRotation(centre - rot * Vector3.Scale(rig.localScale, Athlete.RigCentre), rot);
        }
    }
}
