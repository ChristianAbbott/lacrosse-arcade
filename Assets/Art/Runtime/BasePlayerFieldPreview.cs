using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Art-only field experiment. Retargets the existing runtime-generated athlete's visual
    /// motion onto the authored v1.1 skeleton. Does not change movement, hitboxes, controls,
    /// the stick/pocket transforms, goalie logic or scoring. If the model or expected
    /// transforms are absent, the original renderers remain visible.
    /// </summary>
    [DefaultExecutionOrder(2000)] // Athlete.LateUpdate has already solved both hands.
    public sealed class BasePlayerFieldPreview : MonoBehaviour
    {
        const string ModelPath = "Art/BasePlayer_v1_1";
        const float PreviewHeight = 2.12f; // match the legacy helmet-top silhouette, not collider size.
        const float MaxArmStretch = 2.2f;
        const float KneesMost = .34f;                 // m he gets lower at most, for a stick on the grass
        // ---- how field players hold the stick (see TUNING.md)
        internal const float ArmShoulder = .075f;     // m the shoulder gives toward a hand that is far away
        internal const float ArmHand = .141f;         // m from the wrist to the middle of the shaft, in the closed glove
        internal const float ArmTopSlide = .22f, ArmLowSlide = .25f; // m a hand may slide along the shaft to where the arm reaches it
        internal const float ArmGloves = .24f;        // m between the two hands, at least
        internal const float ArmWrist = 30f;          // degrees a wrist bends before the elbow moves to help
        internal const float ArmSwing = 75f;          // degrees the elbow may swing round the arm for that, either way
        internal const float ArmLean = 24f;           // degrees the fist may lean on the shaft
        internal const int ArmTries = 4;              // how finely that is looked for
        internal const float ArmLetGo = .2f;          // s an arm takes from the stick to its swing, when he loses it
        readonly Dictionary<Athlete, Visual> visuals = new Dictionary<Athlete, Visual>();
        readonly List<Athlete> stale = new List<Athlete>();
        readonly HashSet<Athlete> rejected = new HashSet<Athlete>();
        LacrosseMatch lastMatch;
        GameObject model;
        ToonPlayerModel toon; // current look; null = Base Player v1.1
        GameObject helmetPrefab;
        FieldPlayerLocomotion.Data locomotion;
        CarryShootV41.Library carryShoot; // null = the earlier stick studies
        FaceoffV1 faceoff;                // null = the game's own crouch
        DefenderV1 defender;              // null = the game's own defensive poses
        float nextScan;

        // A scene-local match may be reconstructed by Bootstrap on every scene reload.
        // One art-side driver lives across those reloads; it only observes the current match.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<BasePlayerFieldPreview>() != null) return;
            var go = new GameObject("Authored player visual preview");
            DontDestroyOnLoad(go);
            go.AddComponent<BasePlayerFieldPreview>();
        }

        void Awake()
        {
            if (PlayerPrefs.GetInt(ToonPlayerModel.Preference, 3) != 1) toon = ToonPlayerModel.Load();
            model = toon != null ? toon.Prefab : Resources.Load<GameObject>(ModelPath);
            helmetPrefab = Resources.Load<GameObject>(FieldPlayerHelmetPreview.ResourcePath);
            locomotion = FieldPlayerLocomotion.Load();
            carryShoot = CarryShootV41.Load();
            faceoff = FaceoffV1.Load();
            if (carryShoot != null) defender = DefenderV1.Load();
            if (carryShoot == null) Debug.Log("V4.1 carries and shots unavailable; using the earlier stick motions.");
            if (model == null) Debug.Log("Base player art preview: model unavailable; keeping original players.");
        }

        void LateUpdate()
        {
            if (model == null) return; // optional resource; original primitives are the fallback.

            // Developer opt-out for comparing the two looks without touching gameplay.
            // Set PlayerPrefs "LacrosseAuthoredPlayerPreview" to 0 to show primitives on this branch.
            if (PlayerPrefs.GetInt("LacrosseAuthoredPlayerPreview", 1) == 0)
            {
                RestoreAll();
                return;
            }

            bool showHelmet = PlayerPrefs.GetInt(FieldPlayerHelmetPreview.Preference, 1) != 0;
            stale.Clear();
            foreach (var pair in visuals)
            {
                if (pair.Key == null || pair.Value.Model == null)
                    stale.Add(pair.Key);
                else
                    pair.Value.Pose(showHelmet);
            }
            foreach (var athlete in stale)
            {
                visuals[athlete].Restore();
                visuals.Remove(athlete);
            }

            // Athlete.Create runs during match Awake; do not depend on callback order or poll
            // every player in the scene every frame. Practice and scene reloads use the same path.
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.3f;
            var match = FindAnyObjectByType<LacrosseMatch>();
            if (match == null) return;
            if (match != lastMatch) { rejected.Clear(); lastMatch = match; }
            foreach (var athlete in match.athletes)
            {
                if (athlete == null || (athlete.isGoalie && !GoalieLook(toon)) || athlete.facingRoot == null ||
                    athlete.stickRig == null || visuals.ContainsKey(athlete) || rejected.Contains(athlete))
                    continue;
                Visual visual = null;
                try { visual = Visual.TryCreate(athlete, model, helmetPrefab, locomotion, toon, carryShoot, defender); }
                catch (System.Exception e) { Debug.LogWarning("Player art failed on " + athlete.name + ": " + e.Message); }
                if (visual == null)
                {
                    rejected.Add(athlete);
                    Debug.Log("Base player art preview: could not bind " + athlete.name + "; keeping primitives.");
                    continue;
                }
                visual.SetFaceoff(faceoff);
                visual.SetScoop(match.Scoops);
                visuals.Add(athlete, visual);
                visual.Pose(showHelmet);
                if (match.Loading) { nextScan = 0f; return; } // one player a frame, so the loading bar moves
            }
        }

        /// <summary>A match was just built: dress it this frame instead of at the next 0.3 s scan.</summary>
        internal void ScanNow() { nextScan = 0f; }

        /// <summary>Loading progress: players dressed, or settled on the original look.</summary>
        internal void CountReady(LacrosseMatch match, ref int done, ref int total)
        {
            bool off = model == null || PlayerPrefs.GetInt("LacrosseAuthoredPlayerPreview", 1) == 0;
            foreach (var a in match.athletes)
            {
                total++;
                if (off || a == null || (a.isGoalie && !GoalieLook(toon)) || visuals.ContainsKey(a) || (match == lastMatch && rejected.Contains(a))) done++;
            }
        }

        /// <summary>Goalies take the new look only with the chest protector; LacrosseGoaliePreview = 0 keeps the primitives.</summary>
        internal static bool GoalieLook(ToonPlayerModel m) => m != null && m.HasGoalie && PlayerPrefs.GetInt("LacrosseGoaliePreview", 1) != 0;

        // Read the final authored cleat sole samples, not the hidden primitive swing legs.
        // The woodland driver is visual-only and samples these after the pose has been applied.
        internal bool TrySolePoints(Athlete a, out Vector3 lh, out Vector3 lt, out Vector3 rh, out Vector3 rt)
        {
            lh = lt = rh = rt = default;
            if (!visuals.TryGetValue(a, out var v) || v.Model == null || !v.Model.activeInHierarchy) return false;
            v.SolePoints(out lh, out lt, out rh, out rt);
            return true;
        }

        void OnDestroy() => RestoreAll();

        void RestoreAll()
        {
            foreach (var pair in visuals) pair.Value.Restore();
            visuals.Clear();
            rejected.Clear();
            lastMatch = null;
            nextScan = 0f;
        }

        sealed class BoneRest
        {
            public readonly Transform Bone;
            readonly Vector3 position, scale;
            readonly Quaternion rotation;

            public BoneRest(Transform bone)
            {
                Bone = bone;
                position = bone.localPosition;
                rotation = bone.localRotation;
                scale = bone.localScale;
            }

            public void Reset()
            {
                Bone.localPosition = position;
                Bone.localRotation = rotation;
                Bone.localScale = scale;
            }

            public void ScaleLength(int axis, float factor)
            {
                Vector3 s = scale;
                s[axis] *= factor;
                Bone.localScale = s;
            }
        }

        sealed class Arm
        {
            readonly BoneRest upper, fore, hand;
            readonly Transform grip, legacyGlove, legacyElbow, facing;
            readonly int upperAxis, foreAxis;
            readonly float side;

            public Arm(Transform u, Transform f, Transform h, Transform g,
                Transform oldElbow, Transform oldGlove, Transform face, float sign, Transform modelRoot)
            {
                // On the runtime clone only, keep arm deformation transforms independent.
                // This permits visual-only axial stretch without inherited scale/shear.
                // Skin bind matrices stay intact; the Blender/FBX source has a normal hierarchy.
                u.SetParent(modelRoot, true);
                f.SetParent(modelRoot, true);
                h.SetParent(modelRoot, true);
                upper = new BoneRest(u);
                fore = new BoneRest(f);
                hand = new BoneRest(h);
                grip = g;
                legacyElbow = oldElbow;
                legacyGlove = oldGlove;
                facing = face;
                side = sign;
                upperAxis = LengthAxis(u, f.position - u.position);
                foreAxis = LengthAxis(f, h.position - f.position);
            }

            static int LengthAxis(Transform bone, Vector3 delta)
            {
                var d = bone.InverseTransformDirection(delta).normalized;
                var x = Mathf.Abs(d.x);
                var y = Mathf.Abs(d.y);
                var z = Mathf.Abs(d.z);
                return x >= y && x >= z ? 0 : y >= z ? 1 : 2;
            }

            static void FollowChest(Transform bone, Vector3 before, Vector3 after, Quaternion turn)
            {
                bone.SetPositionAndRotation(after + turn * (bone.position - before), turn * bone.rotation);
            }

            /// <summary>Where the shoulder is once the chest has moved.</summary>
            public Vector3 Shoulder(Vector3 before, Vector3 after, Quaternion turn)
            {
                upper.Reset(); fore.Reset(); hand.Reset();
                return after + turn * (upper.Bone.position - before);
            }

            /// <summary>How far along the shaft (+ = to the head) a hand has to slide for the arm to reach it, its length as it is.</summary>
            public float Slide(Vector3 shoulder, Vector3 contact, Vector3 shaft)
            {
                float reach = ((fore.Bone.position - upper.Bone.position).magnitude + (hand.Bone.position - fore.Bone.position).magnitude) * .96f;
                Vector3 d = shoulder - contact;
                float along = Vector3.Dot(d, shaft), off = Mathf.Max(0f, (d - shaft * along).magnitude - ArmHand);
                float room = Mathf.Sqrt(Mathf.Max(0f, reach * reach - off * off));
                return along - Mathf.Clamp(along, -room, room);
            }

            /// <summary>Two bones of their real length from shoulder to wrist, the elbow on the side of the pole. Far away the
            /// shoulder gives first, then the arm a very little.</summary>
            static Vector3 Elbow(ref Vector3 shoulder, Vector3 wrist, Vector3 pole, float l1, float l2)
            {
                Vector3 line = wrist - shoulder;
                float far = line.magnitude, most = (l1 + l2) * .99f;
                if (far > most)
                {
                    shoulder += line / far * Mathf.Min(far - most, ArmShoulder);
                    line = wrist - shoulder; far = line.magnitude;
                    float longer = Mathf.Max(1f, far / most);
                    l1 *= longer; l2 *= longer;
                }
                if (far < .001f) return shoulder;
                Vector3 way = line / far, side = Vector3.ProjectOnPlane(pole - shoulder, way).normalized;
                far = Mathf.Max(far, Mathf.Abs(l1 - l2) + .005f);
                float cos = Mathf.Clamp((l1 * l1 + far * far - l2 * l2) / (2f * l1 * far), -1f, 1f);
                return shoulder + way * (l1 * cos) + side * (l1 * Mathf.Sqrt(1f - cos * cos));
            }

            /// <summary>A field player's arm on the stick. The glove stays closed round the shaft and turns about it, so the hand
            /// goes on from the forearm. Where that is not enough the elbow swings a little up or down round the arm: what matters
            /// is that no wrist folds back.</summary>
            void Hold(Vector3 shoulder, Vector3 contact, Vector3 shaft, Vector3 palm, Vector3 pole, Transform closed, FieldPlayerLocomotion motion,
                float l1, float l2, out Vector3 at, out Vector3 elbow, out Vector3 wrist)
            {
                palm = Vector3.ProjectOnPlane(palm, shaft).normalized;
                Vector3 line = (contact - shoulder).normalized;
                float sum = 0f, swing = 0f, best = float.MaxValue;
                for (int i = -ArmTries; i <= ArmTries; i++)
                {
                    Try(ArmSwing * i / ArmTries, out _, out _, out _, out _, out float bend);
                    float over = Mathf.Max(0f, bend - ArmWrist) / 20f, off = (float)i / ArmTries;
                    swingCost[i + ArmTries] = over * over + off * off;
                    best = Mathf.Min(best, swingCost[i + ArmTries]);
                }
                // the weight of all of them and not the best one, so an elbow never jumps from one side to the other
                for (int i = -ArmTries; i <= ArmTries; i++)
                {
                    float w = Mathf.Exp((best - swingCost[i + ArmTries]) * 3f);
                    sum += w; swing += w * ArmSwing * i / ArmTries;
                }
                Try(swing / sum, out at, out elbow, out wrist, out Quaternion frame, out _);
                if (motion != null)
                {
                    // off his ribs, without making the arm any longer
                    Vector3 clear = motion.ClearElbow(elbow, pole);
                    if ((clear - elbow).sqrMagnitude > 1e-8f) { at = shoulder; elbow = Elbow(ref at, wrist, clear, l1, l2); }
                }
                closed.SetPositionAndRotation(contact, frame);

                void Try(float turn, out Vector3 from, out Vector3 bent, out Vector3 joint, out Quaternion grip, out float fold)
                {
                    Vector3 to = shoulder + Quaternion.AngleAxis(turn, line) * (pole - shoulder), hold = line;
                    from = shoulder; bent = to; joint = contact; grip = Quaternion.identity;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 across = (Vector3.ProjectOnPlane(hold, shaft) + palm * .2f).normalized;
                        if (across.sqrMagnitude < .5f) across = Vector3.ProjectOnPlane(facing.forward, shaft).normalized;
                        // a fist is not quite square on what it holds
                        float lean = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(Vector3.Dot(hold, shaft), -1f, 1f)) * Mathf.Rad2Deg * .5f, -ArmLean, ArmLean);
                        grip = Quaternion.AngleAxis(lean, Vector3.Cross(across, shaft)) * Quaternion.LookRotation(shaft, Vector3.Cross(shaft, across));
                        joint = contact + grip * new Vector3(-ArmHand, .015f * side, -.012f);
                        from = shoulder;
                        bent = Elbow(ref from, joint, to, l1, l2);
                        hold = (joint - bent).normalized;
                    }
                    fold = Vector3.Angle(hold, contact - joint);
                }
            }

            readonly float[] swingCost = new float[2 * ArmTries + 1];

            /// <summary>How far this arm gets from the shoulder to what it holds.</summary>
            public float Length { get { upper.Reset(); fore.Reset(); hand.Reset();
                return (fore.Bone.position - upper.Bone.position).magnitude + (hand.Bone.position - fore.Bone.position).magnitude + ArmHand * .9f; } }

            Vector3 letElbow, letWrist;  // where the arm was when it had nothing to hold any more, from the chest
            Quaternion letHand;
            float letGo = 1f;            // and how far it is from there to its swing
            bool holding;

            /// <summary>An arm with nothing in its hand hangs and swings with the run. Call after Pose.</summary>
            /// <param name="upperWay">The way the upper arm and the forearm point.</param>
            /// <param name="w">1 = all of it, 0 = the arm stays where Pose put it.</param>
            /// <param name="lift">How far above what it reaches for the hand still is.</param>
            public void Swing(Vector3 chestBefore, Vector3 chestAfter, Quaternion chestTurn, Vector3 upperWay, Vector3 foreWay, float w, Vector3 lift, float dt)
            {
                Transform u = upper.Bone, f = fore.Bone, h = hand.Bone;
                Vector3 elbow1 = f.position, wrist1 = h.position + lift;
                Quaternion hand1 = h.rotation;
                upper.Reset(); fore.Reset(); hand.Reset();
                FollowChest(u, chestBefore, chestAfter, chestTurn);
                FollowChest(f, chestBefore, chestAfter, chestTurn);
                FollowChest(h, chestBefore, chestAfter, chestTurn);
                Vector3 shoulder = u.position, upperRest = f.position - shoulder, foreRest = h.position - f.position;
                float l1 = upperRest.magnitude, lf = foreRest.magnitude;
                if (l1 < .001f || lf < .001f) return;
                Vector3 elbow = shoulder + upperWay * l1, wrist = elbow + foreWay * lf;
                Quaternion loose = Quaternion.FromToRotation(foreRest, foreWay) * h.rotation;
                // from wherever the stick left it, not in one jump
                if (holding) { holding = false; letGo = 0f; }
                letGo = Mathf.MoveTowards(letGo, 1f, dt / ArmLetGo);
                if (letGo < 1f)
                {
                    float k = Mathf.SmoothStep(0f, 1f, letGo);
                    elbow = Vector3.Lerp(chestAfter + facing.rotation * letElbow, elbow, k);
                    wrist = Vector3.Lerp(chestAfter + facing.rotation * letWrist, wrist, k);
                    loose = Quaternion.Slerp(facing.rotation * letHand, loose, k);
                }
                elbow = Vector3.Lerp(elbow1, elbow, w);
                wrist = Vector3.Lerp(wrist1, wrist, w);
                elbow = Elbow(ref shoulder, wrist, elbow, l1, lf);
                Quaternion u0 = u.rotation, f0 = f.rotation;
                u.position = shoulder;
                u.rotation = Quaternion.FromToRotation(upperRest, elbow - shoulder) * u0;
                upper.ScaleLength(upperAxis, (elbow - shoulder).magnitude / l1);
                f.position = elbow;
                f.rotation = Quaternion.FromToRotation(foreRest, wrist - elbow) * f0;
                fore.ScaleLength(foreAxis, (wrist - elbow).magnitude / lf);
                h.position = wrist;
                h.rotation = Quaternion.Slerp(hand1, loose, w);
            }

            /// <summary>Remembers where a hand on the stick is, for when he loses it.</summary>
            public void Held(Vector3 chest)
            {
                holding = true;
                Quaternion back = Quaternion.Inverse(facing.rotation);
                letElbow = back * (fore.Bone.position - chest);
                letWrist = back * (hand.Bone.position - chest);
                letHand = back * hand.Bone.rotation;
            }

            public void Pose(bool holdingStick, Vector3 chestBefore, Vector3 chestAfter, Quaternion chestTurn,
                Transform closed, Vector3 contact, Vector3 shaft, Vector3 palm, Vector3 elbowHint,
                bool free, Vector3 freeWrist, FieldPlayerLocomotion motion, GoalieBodyV1 goalie = null, bool physicalRight = false, bool topHand = false)
            {
                upper.Reset();
                fore.Reset();
                hand.Reset();
                // Arms are independent runtime bones; follow the animated chest before grip IK.
                FollowChest(upper.Bone, chestBefore, chestAfter, chestTurn);
                FollowChest(fore.Bone, chestBefore, chestAfter, chestTurn);
                FollowChest(hand.Bone, chestBefore, chestAfter, chestTurn);
                if (!holdingStick) return; // approved neutral gloves when the stick is dropped.
                var u = upper.Bone;
                var f = fore.Bone;
                var h = hand.Bone;
                Vector3 shoulder = u.position;
                Vector3 elbow0 = f.position;
                Vector3 wrist0 = h.position;
                Vector3 grip0 = grip.position;
                Quaternion u0 = u.rotation, f0 = f.rotation, h0 = h.rotation;
                Vector3 upperRest = elbow0 - shoulder;
                Vector3 foreRest = wrist0 - elbow0;
                Vector3 handRest = grip0 - wrist0;
                Vector3 lowerRest = grip0 - elbow0;
                float l1 = upperRest.magnitude;
                float lf = foreRest.magnitude;
                float l2 = lowerRest.magnitude;
                if (l1 < .001f || lf < .001f || l2 < .001f) return;

                // Match the existing solved glove position (including its existing reach clamp).
                // Model's compact arms need a little elastic reach for the old, large stick pose.
                bool attached = closed != null;
                Vector3 d = (attached || free ? contact : legacyGlove.position) - shoulder;
                float distance = d.magnitude;
                if (distance < .015f) return;
                Vector3 direction = d / distance;
                float handLength = Mathf.Max(0f, l2 - lf);
                float stretch = Mathf.Clamp((distance / .96f - handLength) / (l1 + lf), 1f, MaxArmStretch);
                float a = l1 * stretch;
                float b = lf * stretch + handLength;
                float reached = Mathf.Clamp(distance, Mathf.Abs(a - b) + .005f, (a + b) * .985f);
                Vector3 target = shoulder + direction * reached;
                float cosA = Mathf.Clamp((a * a + reached * reached - b * b) / (2f * a * reached), -1f, 1f);
                float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));

                // Reuse the legacy IK elbow as the pole. If collinear, use the outward/down direction.
                Vector3 pole = elbowHint.sqrMagnitude > .00001f
                    ? elbowHint - shoulder : legacyElbow.position - shoulder;
                Vector3 perp = pole - direction * Vector3.Dot(pole, direction);
                if (perp.sqrMagnitude < .0001f)
                {
                    pole = facing.right * side - facing.up;
                    perp = pole - direction * Vector3.Dot(pole, direction);
                }
                if (perp.sqrMagnitude < .0001f) return;
                Vector3 elbow = shoulder + direction * (a * cosA) + perp.normalized * (a * sinA);
                if (attached && motion != null && elbowHint.sqrMagnitude > .00001f)
                    elbow = motion.ClearElbow(elbow, elbowHint);
                if (goalie == null && attached)
                {
                    Hold(shoulder, contact, shaft, palm, shoulder + (perp.normalized + direction * .2f) * l1, closed, elbowHint.sqrMagnitude > .00001f ? motion : null,
                        l1, lf, out Vector3 at, out elbow, out Vector3 joint);
                    u.position = shoulder = at;
                    Lay(elbow, joint, Quaternion.FromToRotation(handRest, contact - joint));
                    return;
                }
                if (goalie == null && free)
                {
                    // the hand that is off the stick: the same swing, no further out than his arm is long
                    Vector3 hint = motion != null ? motion.ClearElbow(elbowHint, elbowHint, true) : elbowHint;
                    elbow = Elbow(ref shoulder, freeWrist, hint, l1, lf);
                    u.position = shoulder;
                    Lay(elbow, freeWrist, Quaternion.FromToRotation(handRest, contact - freeWrist));
                    return;
                }
                // The live fitted shaft takes precedence over the reach proxy. The visual
                // forearm can stretch, but never displaces a grip, stick, pocket or collider.
                if (attached || free) target = contact;
                Quaternion lowerTurn = Quaternion.FromToRotation(lowerRest, target - elbow);
                // Keep the glove rigid while putting its authored grip marker on the target.
                Vector3 wrist = target - lowerTurn * handRest;
                if (attached)
                {
                    Vector3 across = Vector3.ProjectOnPlane(palm.sqrMagnitude > .001f ? palm : contact - elbow, shaft);
                    if (across.sqrMagnitude < .0001f) across = Vector3.ProjectOnPlane(facing.forward, shaft);
                    if (across.sqrMagnitude < .0001f) across = Vector3.ProjectOnPlane(facing.right, shaft);
                    Quaternion frame = Quaternion.LookRotation(shaft, Vector3.Cross(shaft, across));
                    closed.SetPositionAndRotation(contact, frame);
                    wrist = contact + frame * new Vector3(-.141f, .015f * side, -.012f);
                }
                else if (free)
                {
                    elbow = motion != null ? motion.ClearElbow(elbowHint, elbowHint, true) : elbowHint;
                    wrist = freeWrist;
                }
                if (attached && goalie != null)
                {
                    float grow = Mathf.Clamp((wrist - shoulder).magnitude / ((l1 + lf) * .97f), 1f, MaxArmStretch);
                    elbow = goalie.Elbow(physicalRight, topHand, shoulder, wrist, l1 * grow, lf * grow);
                }
                if (attached || free) lowerTurn = Quaternion.FromToRotation(handRest, target - wrist);

                u.rotation = Quaternion.FromToRotation(upperRest, elbow - shoulder) * u0;
                upper.ScaleLength(upperAxis, (elbow - shoulder).magnitude / l1);
                f.position = elbow;
                f.rotation = Quaternion.FromToRotation(foreRest, wrist - elbow) * f0;
                fore.ScaleLength(foreAxis, (wrist - elbow).magnitude / lf);
                h.position = wrist;
                h.rotation = lowerTurn * h0;

                void Lay(Vector3 bend, Vector3 end, Quaternion palmTurn)
                {
                    u.rotation = Quaternion.FromToRotation(upperRest, bend - shoulder) * u0;
                    upper.ScaleLength(upperAxis, (bend - shoulder).magnitude / l1);
                    f.position = bend;
                    f.rotation = Quaternion.FromToRotation(foreRest, end - bend) * f0;
                    fore.ScaleLength(foreAxis, (end - bend).magnitude / lf);
                    h.position = end;
                    h.rotation = palmTurn * h0;
                }
            }
        }

        sealed class Leg
        {
            readonly BoneRest thigh, shin, foot;
            readonly Transform proxy, facing;
            readonly Vector3 soleHeel, soleToe;

            public void SolePoints(out Vector3 heel, out Vector3 toe)
            {
                heel = foot.Bone.TransformPoint(soleHeel);
                toe = foot.Bone.TransformPoint(soleToe);
            }

            public Leg(Transform t, Transform s, Transform f, Transform oldLeg, Transform face)
            {
                thigh = new BoneRest(t);
                shin = new BoneRest(s);
                foot = new BoneRest(f);
                proxy = oldLeg;
                facing = face;
                // Calibrate the offset in the unposed, scaled visual rig. Following the foot
                // bone keeps toe-off and goalie steps aligned regardless of FBX orientation.
                Vector3 at = face.InverseTransformPoint(f.position);
                float sole = Mathf.Clamp(at.y, .035f, .28f);
                soleHeel = f.InverseTransformPoint(face.TransformPoint(at + new Vector3(0, -sole, -.07f)));
                soleToe = f.InverseTransformPoint(face.TransformPoint(at + new Vector3(0, -sole, .19f)));
            }

            /// <param name="sit">Knee bend for a goalie sitting back on his heels, in degrees (0 = none).</param>
            public void Pose(float sit = 0f)
            {
                thigh.Reset();
                shin.Reset();
                foot.Reset();
                Quaternion swing = Quaternion.Slerp(Quaternion.identity, proxy.localRotation, .9f);
                Quaternion worldSwing = facing.rotation * swing * Quaternion.Inverse(facing.rotation);
                thigh.Bone.rotation = worldSwing * thigh.Bone.rotation;
                // Subtle knee flex and foot counter-rotation from the procedural leg swing.
                // This is an art-only preview, not a foot-plant animation system.
                float pitch = Mathf.DeltaAngle(0f, proxy.localEulerAngles.x);
                float bend = Mathf.Min(28f, Mathf.Abs(pitch) * .38f);
                shin.Bone.rotation = Quaternion.AngleAxis(bend, facing.right) * shin.Bone.rotation;
                foot.Bone.rotation = Quaternion.AngleAxis(-bend * .6f, facing.right) * foot.Bone.rotation;
                if (sit <= 0f) return;
                // knees forward, shins angled back under the hips, feet flat
                Quaternion flat = foot.Bone.rotation;
                thigh.Bone.rotation = Quaternion.AngleAxis(-sit, facing.right) * thigh.Bone.rotation;
                shin.Bone.rotation = Quaternion.AngleAxis(sit * 1.7f, facing.right) * shin.Bone.rotation;
                foot.Bone.rotation = flat;
            }
        }

        sealed class Visual
        {
            public readonly GameObject Model;
            readonly Athlete athlete;
            readonly List<Renderer> legacy;
            readonly Arm leftArm, rightArm;
            readonly Leg leftLeg, rightLeg;
            readonly FieldPlayerHelmetPreview helmet;
            readonly ToonPlayerModel.Look look;
            readonly FieldPlayerLocomotion motion;
            readonly GoaliePoseV1 saves;
            GoalieBodyV1 keeper; // goalie only: his body fits itself to the stick
            readonly FieldStickV3 reference;
            readonly CarryShootV41 carryShoot;
            FaceoffMotion faceoff;
            ScoopMotion scoop;
            readonly DefenderMotion defense;
            Transform fitted;
            ToonPlayerModel.BackShape backShape;

            Visual(Athlete a, GameObject instance, List<Renderer> old,
                Arm la, Arm ra, Leg ll, Leg rl, FieldPlayerHelmetPreview equippedHelmet, ToonPlayerModel.Look toonLook, FieldPlayerLocomotion authoredMotion, GoaliePoseV1 goalieMotion, CarryShootV41.Library v41 = null, DefenderV1 defender = null)
            {
                athlete = a;
                Model = instance;
                legacy = old;
                leftArm = la; rightArm = ra;
                leftLeg = ll; rightLeg = rl;
                helmet = equippedHelmet;
                look = toonLook;
                motion = authoredMotion;
                saves = goalieMotion;
                if (!a.isGoalie && look != null && look.closedL != null)
                {
                    reference = instance.AddComponent<FieldStickV3>();
                    if (v41 != null && motion != null) (carryShoot = instance.AddComponent<CarryShootV41>()).library = v41;
                    if (carryShoot != null && defender != null) (defense = instance.AddComponent<DefenderMotion>()).clips = defender;
                }
            }

            public void SolePoints(out Vector3 lh, out Vector3 lt, out Vector3 rh, out Vector3 rt)
            {
                leftLeg.SolePoints(out lh, out lt);
                rightLeg.SolePoints(out rh, out rt);
            }

            public void SetFaceoff(FaceoffV1 clips)
            {
                if (clips != null && motion != null && reference != null) (faceoff = Model.AddComponent<FaceoffMotion>()).clips = clips;
            }

            public void SetScoop(GroundBallScoopV1 clips)
            {
                if (clips != null && motion != null && reference != null) (scoop = Model.AddComponent<ScoopMotion>()).clips = clips;
            }

            static Transform Node(Dictionary<string, Transform> nodes, string name)
                => nodes.TryGetValue(name, out var t) ? t : null;

            // Only hide the known renderer names created by Athlete.Create. In particular do
            // not deactivate limb transforms, sticks, pockets, the selection ring or colliders.
            static bool IsLegacyBody(string name)
            {
                switch (name)
                {
                    case "Body": case "ChestPad": case "GoalieChest": case "ShoulderL": case "ShoulderR":
                    case "Belt": case "Neck": case "LegLMesh": case "LegRMesh":
                    case "Shorts": case "Cleat": case "ArmLMesh": case "ArmRMesh":
                    case "ForeLMesh": case "ForeRMesh": case "GloveL": case "GloveR":
                    case "Helmet": case "HelmetStripe": case "Cage0": case "Cage1":
                    case "Cage2": case "CageL": case "CageR": case "Face":
                        return true;
                    default: return false;
                }
            }

            public static Visual TryCreate(Athlete a, GameObject prefab, GameObject helmetPrefab, FieldPlayerLocomotion.Data locomotion, ToonPlayerModel toon, CarryShootV41.Library v41, DefenderV1 defender)
            {
                Transform facing = a.facingRoot;
                Transform proxyArmL = facing.Find("ArmL");
                Transform proxyArmR = facing.Find("ArmR");
                Transform proxyForeL = proxyArmL != null ? proxyArmL.Find("ForeL") : null;
                Transform proxyForeR = proxyArmR != null ? proxyArmR.Find("ForeR") : null;
                Transform proxyGloveL = proxyForeL != null ? proxyForeL.Find("GloveL") : null;
                Transform proxyGloveR = proxyForeR != null ? proxyForeR.Find("GloveR") : null;
                Transform proxyLegL = facing.Find("LegL");
                Transform proxyLegR = facing.Find("LegR");
                if (proxyGloveL == null || proxyGloveR == null || proxyLegL == null || proxyLegR == null)
                    return null;

                var old = new List<Renderer>();
                foreach (var r in facing.GetComponentsInChildren<Renderer>(true))
                    if (!r.transform.IsChildOf(a.stickRig) && r.enabled && IsLegacyBody(r.name))
                        old.Add(r);
                if (old.Count == 0) return null;

                var instance = UnityEngine.Object.Instantiate(prefab, facing, false);
                instance.name = toon != null ? "LaxPlayer_v3_Visual" : "BasePlayer_v1_1_Visual";
                instance.SetActive(false); // validate before the fallback is hidden.
                Transform modelRoot = instance.transform;
                var nodes = new Dictionary<string, Transform>();
                foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                    if (!nodes.ContainsKey(t.name)) nodes.Add(t.name, t);

                var skin = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Transform origin = Node(nodes, "Root");
                Transform crown = Node(nodes, "CrownMarker");
                Transform head = Node(nodes, "Head");
                Transform front = Node(nodes, "FrontMarker");
                string[] required = {
                    "UpperArm_L", "Forearm_L", "Hand_L", "Grip_L",
                    "UpperArm_R", "Forearm_R", "Hand_R", "Grip_R",
                    "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R"
                };
                bool valid = skin.Length > 0 && origin != null && crown != null && head != null && front != null;
                foreach (string n in required) valid &= Node(nodes, n) != null;
                if (!valid)
                {
                    UnityEngine.Object.Destroy(instance);
                    return null;
                }

                // Use exported markers, not assumed Blender/FBX conventions or import scale.
                Vector3 up = facing.InverseTransformVector(crown.position - origin.position);
                Vector3 forward = facing.InverseTransformVector(front.position - head.position);
                forward.y = 0f;
                if (up.y <= .001f || up.normalized.y < .85f || forward.sqrMagnitude < .000001f)
                {
                    UnityEngine.Object.Destroy(instance);
                    return null;
                }
                modelRoot.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(forward, Vector3.forward, Vector3.up), Vector3.up)
                    * modelRoot.localRotation;
                modelRoot.localScale *= PreviewHeight / up.y;
                modelRoot.localPosition -= facing.InverseTransformPoint(origin.position);

                // Match the physical side after FBX handedness conversion, not a naming convention.
                bool sourceRIsRight = facing.InverseTransformPoint(Node(nodes, "UpperArm_R").position).x >
                                      facing.InverseTransformPoint(Node(nodes, "UpperArm_L").position).x;
                string right = sourceRIsRight ? "R" : "L";
                string left = sourceRIsRight ? "L" : "R";
                Arm la = new Arm(Node(nodes, "UpperArm_" + left), Node(nodes, "Forearm_" + left),
                    Node(nodes, "Hand_" + left), Node(nodes, "Grip_" + left),
                    proxyForeL, proxyGloveL, facing, -1f, modelRoot);
                Arm ra = new Arm(Node(nodes, "UpperArm_" + right), Node(nodes, "Forearm_" + right),
                    Node(nodes, "Hand_" + right), Node(nodes, "Grip_" + right),
                    proxyForeR, proxyGloveR, facing, 1f, modelRoot);
                Leg ll = new Leg(Node(nodes, "Thigh_" + left), Node(nodes, "Shin_" + left),
                    Node(nodes, "Foot_" + left), proxyLegL, facing);
                Leg rl = new Leg(Node(nodes, "Thigh_" + right), Node(nodes, "Shin_" + right),
                    Node(nodes, "Foot_" + right), proxyLegR, facing);

                // The goalie's lean, steps and saves come from the game itself; field run and shuffle clips stay off him.
                var motion = a.isGoalie ? null : FieldPlayerLocomotion.TryBind(locomotion, nodes, facing, sourceRIsRight, PreviewHeight);

                var goalieMotion = a.isGoalie && toon != null
                    ? GoaliePoseV1.Bind(nodes, facing, sourceRIsRight, PreviewHeight) : null;
                var keeper = goalieMotion != null ? GoalieBodyV1.Bind(nodes, facing, left, right) : null;
                Color team = a.team == 0 ? Mats.Blue : Mats.Orange;
                if (toon != null)
                {
                    foreach (var anim in instance.GetComponentsInChildren<Animator>(true)) anim.enabled = false;
                    var look = toon.Dress(instance, nodes, ToonPlayerModel.Kit.For(a.team, a.index, a.isGoalie), a.isGoalie, true, sourceRIsRight);
                    if (look == null)
                    {
                        UnityEngine.Object.Destroy(instance);
                        return null;
                    }
                    motion?.BindBack(nodes);
                    foreach (var r in old) r.enabled = false;
                    instance.SetActive(true);
                    return new Visual(a, instance, old, la, ra, ll, rl, null, look, motion, goalieMotion, v41, defender)
                    { backShape = ToonPlayerModel.BackShape.Bind(nodes, facing), keeper = keeper };
                }
                foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var mat = mats[i];
                        Color color = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                            : mat != null && mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.gray;
                        string n = mat != null ? mat.name : "";
                        if (n.StartsWith("Jersey") || r.name.StartsWith("Jersey"))
                        {
                            color = n.Contains("trim") ? Color.Lerp(team, Color.white, .25f)
                                : n.Contains("hem") || n.Contains("interior") ? Color.Lerp(team, Color.black, .22f)
                                : team;
                        }
                        else if (n.StartsWith("Shorts") || r.name.StartsWith("Shorts"))
                            color = Color.Lerp(team, new Color(.08f, .08f, .10f), .75f);
                        mats[i] = Mats.Get(color, .22f);
                    }
                    r.sharedMaterials = mats;
                }
                foreach (var anim in instance.GetComponentsInChildren<Animator>(true)) anim.enabled = false;
                foreach (var r in skin) r.updateWhenOffscreen = true; // prototype bounds include stretched arms.
                var helmet = FieldPlayerHelmetPreview.TryAttach(helmetPrefab, modelRoot, head, crown, front);
                if (helmetPrefab != null && helmet == null)
                    Debug.Log("Helmet art preview could not bind " + a.name + "; leaving the authored head visible.");
                foreach (var r in old) r.enabled = false;
                instance.SetActive(true);
                return new Visual(a, instance, old, la, ra, ll, rl, helmet, null, motion, null);
            }

            public void Pose(bool showHelmet)
            {
                if (athlete == null || Model == null) return;
                helmet?.SetVisible(showHelmet);
                look?.ShowHelmet(showHelmet);
                backShape?.Reset();
                keeper?.Reset();
                motion?.Reset();
                saves?.Reset();
                float sit = athlete.isGoalie ? 22f + 10f * athlete.goalieSet : 0f;
                leftLeg.Pose(sit); rightLeg.Pose(sit);
                Transform chest = motion != null ? motion.Chest : saves?.Spine;
                Vector3 before = chest != null ? chest.position : Vector3.zero;
                Quaternion beforeTurn = chest != null ? chest.rotation : Quaternion.identity;
                motion?.Apply(athlete, carryShoot, defense);
                if (faceoff != null) motion.ApplyFaceoff(athlete, faceoff);
                if (scoop != null) motion.ApplyScoop(athlete, scoop);
                saves?.Apply(athlete);
                if (keeper != null && fitted == null && athlete.stickRig != null) fitted = athlete.stickRig.Find("Goalie stick V2");
                bool keeping = keeper != null && look != null && look.closedL != null && fitted != null && athlete.hasStick &&
                    fitted.gameObject.activeInHierarchy;
                float lowGrip = 0f;
                if (keeping) keeper.Fit(fitted, athlete.stickRig.localScale.x > 0f, out lowGrip);
                keeper?.Walk(athlete, saves != null && saves.Saving);
                if (keeper != null && !athlete.Stunned) keeper.Stand(athlete.Ground.y);
                if (motion == null) { if (!athlete.Stunned) backShape?.Apply(0f, athlete.isGoalie); }
                else if (!athlete.Stunned && PlayerPrefs.GetInt(FieldPlayerLocomotion.Preference, 1) != 0) motion.Posture();
                Vector3 after = before;
                Quaternion turn = Quaternion.identity;
                Settled();
                // no stick in his hands, or one hand just picking it up
                bool empty = motion != null && !athlete.isGoalie && (!athlete.hasStick || athlete.PickingUpStick);
                bool stickRight = athlete.stickRig != null && athlete.stickRig.localScale.x > 0f;
                float reach = !empty ? 0f : athlete.hasStick ? 1f : athlete.GrabReach, rise = athlete.GrabRise;
                // Resolve after StickFitPreview has attached the loaded mesh. Keep the
                // proxy solution for the goalie, older models and a dropped stick.
                if (reference != null && fitted == null && athlete.stickRig != null)
                    fitted = athlete.stickRig.Find("Approved stick V4");
                bool ready = keeping || (reference != null && fitted != null && athlete.hasStick && fitted.gameObject.activeInHierarchy);
                bool right = (ready || empty) && stickRight;
                if (reach > 0f && !athlete.Stunned) GetDown();
                FieldStickV3.Sample sample = default;
                bool authored = ready && !keeping && reference.ReadThisFrame(right, out sample);
                // A stale carry request must never free a hand during a shot.
                if (authored && sample.freeGuide && !sample.handBack && ((!athlete.HasBall && !athlete.ChasingOneHanded) || athlete.charging ||
                    athlete.shotPhase != Athlete.ShotPhase.None)) authored = false;
                bool one = authored && sample.freeGuide;
                float other = !empty ? 1f : !athlete.hasStick ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StickGrab.OtherHandFrom, 1f, rise));
                bool lowHand = ready && !one && other > .98f;
                look?.SetHands(ready && (right ? lowHand : true), ready && (right ? true : lowHand));
                Vector3 shaft = ready ? fitted.up : Vector3.up;
                Quaternion yaw = Quaternion.identity;
                Vector3 origin = athlete.Ground;
                if (authored)
                {
                    Vector3 forward = Vector3.ProjectOnPlane(athlete.facingRoot.forward, Vector3.up);
                    if (forward.sqrMagnitude > .001f) yaw = Quaternion.LookRotation(forward);
                }
                // V6 mesh centreline is 15 mm forward of the pocket's local Y axis.
                float topDepth = .6f, lowDepth = 1.05f;
                if (authored)
                {
                    topDepth = Mathf.Clamp(Vector3.Dot(sample.pocket - sample.top, sample.shaft), .33f, 1.05f);
                    lowDepth = Mathf.Clamp(Vector3.Dot(sample.pocket - sample.guide, sample.shaft), .33f, 1.05f);
                }
                // the hand that picked it up keeps its spot on the shaft, then goes to where he carries it
                if (empty && ready) topDepth = Mathf.Lerp(StickGrab.Grip, topDepth, Mathf.SmoothStep(0f, 1f, rise));
                if (ready && !keeping) SlideHands();
                ApplyArm(leftArm, false);
                ApplyArm(rightArm, true);
                if (keeper != null) keeper.Report(athlete);

                void Settled()
                {
                    if (chest == null) return;
                    after = chest.position;
                    turn = chest.rotation * Quaternion.Inverse(beforeTurn);
                }

                // bends his knees until the hand gets to the stick
                void GetDown()
                {
                    Arm arm = stickRight ? rightArm : leftArm;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 to = (ready ? fitted.TransformPoint(0f, -StickGrab.Grip, .015f) : athlete.GrabGrip) - arm.Shoulder(before, after, turn);
                        float gap = to.magnitude - arm.Length;
                        if (gap < .002f) return;
                        Vector3 way = (to.normalized * .4f + Vector3.down).normalized;
                        motion.Lower(way * (Mathf.Min(gap / Mathf.Max(.5f, Vector3.Dot(way, to.normalized)), KneesMost) * reach));
                        Settled();
                        if (reach < 1f) return;
                    }
                }

                // the stick is where the play has it. A hand that is out of reach slides along the shaft, the arm does not grow
                void SlideHands()
                {
                    Arm topArm = right ? rightArm : leftArm, lowArm = right ? leftArm : rightArm;
                    float Reach(Arm arm, float depth, float up, float down) => Mathf.Clamp(depth - Mathf.Clamp(
                        arm.Slide(arm.Shoulder(before, after, turn), fitted.TransformPoint(0f, -depth, .015f), shaft), -down, up), .33f, 1.05f);
                    topDepth = Reach(topArm, topDepth, .05f, ArmTopSlide);
                    if (one) return;
                    lowDepth = Reach(lowArm, lowDepth, ArmLowSlide, .05f);
                    float close = ArmGloves - (lowDepth - topDepth);
                    if (close <= 0f) return;
                    lowDepth = Mathf.Min(1.05f, lowDepth + close * .5f);
                    topDepth = lowDepth - ArmGloves;
                }

                void ApplyArm(Arm arm, bool physicalRight)
                {
                    bool top = physicalRight == right;
                    bool free = one && !top;
                    Vector3 palm = Vector3.zero, elbow = Vector3.zero, wrist = Vector3.zero;
                    Vector3 contact = Vector3.zero;
                    Transform closed = null;
                    if (ready)
                    {
                        if (authored)
                        {
                            palm = yaw * (top ? sample.topPalm : sample.guidePalm);
                            elbow = origin + yaw * (top ? sample.topElbow : sample.guideElbow);
                            wrist = origin + yaw * (top ? sample.topWrist : sample.guideWrist);
                        }
                        if (free) contact = origin + yaw * sample.guide;
                        else
                        {
                            closed = physicalRight ? look.closedR : look.closedL;
                            contact = fitted.TransformPoint(0f, -(top ? topDepth : lowDepth), .015f);
                            if (keeping) contact = fitted.TransformPoint(0f, -(top ? GoalieBodyV1.TopGrip : lowGrip), 0f);
                        }
                    }
                    bool reaching = empty && top && !ready && reach > 0f && look != null && look.closedL != null;
                    if (empty && top && (ready || reaching))
                    {
                        // down onto the shaft from above, the elbow out behind him; then as he carries it
                        float k = ready ? Mathf.SmoothStep(0f, 1f, rise) : 0f;
                        Transform f = athlete.facingRoot;
                        Vector3 bent = arm.Shoulder(before, after, turn) + (f.right * (physicalRight ? .6f : -.6f) - f.forward * .5f + Vector3.up * .1f) * .3f;
                        palm = Vector3.Slerp(Vector3.down, palm.sqrMagnitude > .001f ? palm : Vector3.down, k);
                        elbow = Vector3.Lerp(bent, elbow.sqrMagnitude > .00001f ? elbow : bent, k);
                        if (reaching)
                        {
                            closed = physicalRight ? look.closedR : look.closedL; // (not shown yet: his hand is still open)
                            contact = athlete.GrabGrip;
                            shaft = athlete.GrabShaft;
                        }
                    }
                    arm.Pose(athlete.hasStick || reaching, before, after, turn, closed, contact, shaft, palm, elbow, free, wrist, authored ? motion : null, keeping ? keeper : null, physicalRight, top);
                    if (motion == null) return;
                    float swing = !empty ? 0f : top ? 1f - reach : 1f - other;
                    if (swing > 0f)
                    {
                        motion.FreeArm(physicalRight, out Vector3 upperWay, out Vector3 foreWay);
                        arm.Swing(before, after, turn, upperWay, foreWay, swing, Vector3.up * (top && reaching ? StickGrab.Hover * (1f - reach) : 0f), Time.deltaTime);
                    }
                    else if (athlete.hasStick) arm.Held(after);
                }
            }

            public void Restore()
            {
                foreach (var r in legacy)
                    if (r != null) r.enabled = true;
                if (Model != null) UnityEngine.Object.Destroy(Model);
            }
        }
    }
}
