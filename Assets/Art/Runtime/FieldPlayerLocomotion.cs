using System;
using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>Art-only baked poses from the approved Blender forward cycles and the V6 ready and shuffle poses.
    /// Uses the actual athlete velocity; never writes to gameplay transforms or state.</summary>
    internal sealed partial class FieldPlayerLocomotion
    {
        static readonly string[] Names = { "Pelvis", "Spine", "Neck", "Head",
            "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R" };
        const int Stride = 7;
        public const string Preference = "LacrosseAuthoredLocomotionV1"; // existing opt-out
        public const string VersionPreference = "LacrosseAuthoredLocomotionVersion";

        [Serializable] public sealed class Data
        {
            public int version;
            public string[] bones;
            public Clip run, sprint, shuffle, ready;
        }
        [Serializable] public sealed class Clip
        {
            public int count;
            public float duration;
            public float[] values;

            public bool Valid()
            {
                if (count < 2 || count > 240 || !(duration > 0f) || float.IsInfinity(duration) ||
                    values == null || values.Length != (count + 1) * Names.Length * Stride)
                    return false;
                foreach (float v in values)
                    if (float.IsNaN(v) || float.IsInfinity(v)) return false;
                return true;
            }

            public void Sample(float phase, int bone, out Vector3 p, out Quaternion q)
            {
                float frame = Mathf.Repeat(phase, 1f) * count;
                int a = Mathf.Min(count - 1, Mathf.FloorToInt(frame));
                float t = frame - a;
                int i = (a * Names.Length + bone) * Stride;
                int j = i + Names.Length * Stride;
                p = Vector3.Lerp(Pos(i), Pos(j), t);
                q = Quaternion.Slerp(Rot(i), Rot(j), t);
            }

            Vector3 Pos(int i) => new Vector3(values[i], values[i+1], values[i+2]);
            Quaternion Rot(int i) => new Quaternion(values[i+3], values[i+4], values[i+5], values[i+6]);
        }

        public static Data Load()
        {
            // V7 replaces only forward cycles. V6 stays intact for comparison and rollback.
            int preferred = PlayerPrefs.GetInt(VersionPreference, 7);
            if (preferred == 1) return LoadVersion(1);
            if (preferred != 2)
            {
                var v6 = LoadVersion(6);
                if (v6 != null)
                {
                    if (preferred != 6) LoadForward(v6);
                    return v6;
                }
            }
            return LoadVersion(2) ?? LoadVersion(1);
        }

        static void LoadForward(Data d)
        {
            var file = Resources.Load<TextAsset>("Art/ForwardV7");
            if (file == null) return;
            Data forward;
            try { forward = JsonUtility.FromJson<Data>(file.text); }
            catch (ArgumentException) { return; }
            if (forward == null || forward.version != 7 || forward.bones == null ||
                forward.bones.Length != Names.Length || forward.run == null || !forward.run.Valid() ||
                forward.sprint == null || !forward.sprint.Valid()) return;
            for (int i = 0; i < Names.Length; i++) if (forward.bones[i] != Names[i]) return;
            d.run = forward.run;
            d.sprint = forward.sprint;
            d.version = 7;
        }

        static Data LoadVersion(int version)
        {
            var asset = Resources.Load<TextAsset>("Art/LocomotionV" + version);
            if (asset == null) return null;
            try
            {
                var d = JsonUtility.FromJson<Data>(asset.text);
                if (d != null && d.version == version && d.bones != null &&
                    d.bones.Length == Names.Length && d.run != null && d.run.Valid() &&
                    d.shuffle != null && d.shuffle.Valid() &&
                    (version < 6 || (d.sprint != null && d.sprint.Valid() &&
                        d.ready != null && d.ready.Valid())))
                {
                    for (int i = 0; i < Names.Length; i++)
                        if (d.bones[i] != Names[i]) return null;
                    return d;
                }
            }
            catch (Exception) { /* Optional art asset: retain legacy visuals. */ }
            Debug.Log("Authored locomotion: invalid pose data; using procedural motion.");
            return null;
        }

        readonly Data data;
        readonly Transform facing;
        readonly float height, side;
        readonly RunStyle style = RunStyle.Next();
        readonly AthleticMotion athletic = new AthleticMotion();
        readonly HeadLook gaze = new HeadLook();
        readonly Transform[] bones = new Transform[Names.Length];
        readonly Vector3[] bindPos = new Vector3[Names.Length], localPos = new Vector3[Names.Length],
            legacyPos = new Vector3[Names.Length];
        readonly Quaternion[] bindRot = new Quaternion[Names.Length], localRot = new Quaternion[Names.Length],
            legacyRot = new Quaternion[Names.Length];
        readonly ShuffleFeet feet = new ShuffleFeet();
        float steps, legsOwned, sink; // how much of his legs his own steps have, and how far his hips are down for them
        bool stepping, runningOn;
        float phase, weight, shuffleMix, mirrorMix, stanceMix, sprintMix;
        Vector3 filteredVelocity;
        bool hasVelocity;
        Vector3 lastPosition;
        bool hasLastPosition;
        /// <summary>What the arms hang from.</summary>
        public Transform Chest => shoulders != null ? shoulders : bones[1];
        Transform shoulders;
        Transform[] back;    // joints from waist to neck, above Spine; null = an older model with a stiff back
        Vector3[] backRest;
        internal float ScoopCurl { get; private set; }
        float elbowWeight;

        // The reach solver can pull a padded elbow into the ribs, especially when
        // sprinting. Ease toward the clip's elbow only if it buys outward clearance.
        // The visual hand and fitted stick are still pinned by the live grip solver.
        internal Vector3 ClearElbow(Vector3 elbow, Vector3 authored, bool free = false)
        {
            if (elbowWeight <= .001f) return elbow;
            return AthleticMotion.ClearElbow(elbow, authored, bones[1].position,
                bones[2].position, height, elbowWeight, free);
        }

        public void BindBack(Dictionary<string, Transform> nodes)
        {
            var found = new Transform[ToonPlayerModel.BackJoints];
            for (int i = 0; i < found.Length; i++)
                if (!nodes.TryGetValue(ToonPlayerModel.BackName(i + 1), out found[i])) return;
            if (!nodes.TryGetValue(ToonPlayerModel.Shoulders, out shoulders)) return;
            back = found;
            backRest = Array.ConvertAll(found, t => t.localPosition);
        }
        // the pose being built this frame, in world space
        readonly Vector3[] pos = new Vector3[Names.Length], restPos = new Vector3[Names.Length];
        readonly Quaternion[] rot = new Quaternion[Names.Length], restTurn = new Quaternion[Names.Length];
        float slant;       // how far a defender's own steps are turned from straight across, degrees (ahead is positive)
        float legYaw;      // while shooting on the run the feet keep going the way he runs, degrees from the body
        bool legsBack;     // ... and backpedal once that is well behind him

        FieldPlayerLocomotion(Data d, Dictionary<string, Transform> nodes, Transform face, bool sourceRIsRight, float modelHeight)
        {
            data = d; facing = face; height = modelHeight;
            side = sourceRIsRight ? 1f : -1f;
            for (int i = 0; i < Names.Length; i++)
            {
                var b = bones[i] = nodes[Names[i]];
                localPos[i] = b.localPosition; localRot[i] = b.localRotation;
                bindPos[i] = facing.InverseTransformPoint(b.position);
                bindRot[i] = Quaternion.Inverse(facing.rotation) * b.rotation;
            }
        }

        public static FieldPlayerLocomotion TryBind(Data d, Dictionary<string, Transform> nodes,
            Transform facing, bool sourceRIsRight, float height)
        {
            if (d == null) return null;
            foreach (string n in Names)
                if (!nodes.TryGetValue(n, out var t) || t == null) return null;
            return new FieldPlayerLocomotion(d, nodes, facing, sourceRIsRight, height);
        }

        public void Reset()
        {
            ScoopCurl = elbowWeight = drawn = 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localPosition = localPos[i];
                bones[i].localRotation = localRot[i];
            }
            if (back == null) return;
            shoulders.localPosition = Vector3.zero; shoulders.localRotation = Quaternion.identity;
            for (int i = 0; i < back.Length; i++) { back[i].localPosition = backRest[i]; back[i].localRotation = Quaternion.identity; }
        }

        // Reflect around the sagittal plane by swapping leg channels and reflecting the
        // position and axial quaternion vector. Torso channels keep their own names.
        static int MirrorBone(int i) => i < 4 ? i : (i < 7 ? i + 3 : i - 3);
        static void Reflect(ref Vector3 p, ref Quaternion q)
        {
            p.x = -p.x;
            q.y = -q.y; q.z = -q.z;
        }

        // Frame-rate-independent easing, with separate reaction and settling time constants.
        static float Ease(float from, float to, float dt, float seconds) =>
            Mathf.Lerp(from, to, 1f - Mathf.Exp(-dt / seconds));
        // ---- the stance and the shuffle (see TUNING.md)
        const float FeetWide = 0.25f, FeetWideDefending = 0.27f; // m each foot from the middle
        const float SquatDown = 0.035f, SquatDefending = 0.06f;  // m his hips sink into it
        const float ChestUp = 4f, ChestUpDefending = 8f;         // degrees his chest comes up from the lean of the clips
        const float LandSink = 0.06f, LandFold = 4f;             // m his hips drop and degrees his chest gives as he lands a side step
        const float SinkMost = .2f;                              // of his leg: as low as he goes to reach a far foot
        const float HipsOpen = 16f;                              // degrees the hips open to the way he shuffles
        const float RunOutOfIt = 3.6f;                           // m/s ahead: from here he runs instead of shuffling
        const float RunOutClose = 5.5f, CloseIn = 2.2f;         // the same within this many metres of the man with the ball
        const float ModeSecs = .35f;                             // running or shuffling, he stays with it at least this long
        const float StrideFrom = 2.2f, StrideUntil = 1.6f;      // m/s sideways in the stance: past this his hips open and his legs run that way. His legs are too short to shuffle faster without dragging a foot
        const float CutSecs = .15f;                             // slower than that for only this long is a cut: he stays in his stride
        const float ShortStride = .7f, FullStrideAt = 5f;       // the share of his stride he takes at StrideFrom, and m/s where it is all of it
        const float StanceBounce = .014f;                       // m his body rises and falls with that stride
        float modeHeld, slowFor;
        const float TwistMost = 42f, TwistToHips = 0.6f;         // degrees the shoulders may turn from the hips, and who gives way
        const float HipsWithLegs = .62f, ChestWithLegs = .2f;    // running sideways in the stance: of the turn of his legs, how much hips and chest go along
        const float WaistSlack = .014f;                          // of his height: as far as his waist may be from where his hips have it; the forward run has that much
        const float ShotLegsMost = 75f;                          // degrees his legs may turn from the shot he is taking on the run
        // ---- the stride at speed (see TUNING.md)
        const float LongStrideFrom = 6.2f, LongStrideAt = 9.5f; // m/s: the stride starts to open up, and is fully open
        const float LongStride = 0.28f;                         // how much longer it gets; the feet turn over that much slower
        const float SteadyBody = 0.65f;                         // how much of the side-to-side sway and roll a run loses

        static float Ramp(float lo, float hi, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lo, hi, value));
        void ClearBlend(bool head = true)
        {
            athletic.Reset(); if (head) gaze.Reset();
            legYaw = slant = steps = sink = slowFor = 0f; legsBack = stepping = runningOn = false;
            phase = weight = shuffleMix = sprintMix = stanceMix = mirrorMix = 0f;
            filteredVelocity = Vector3.zero; hasVelocity = false;
            armPace = Mathf.MoveTowards(armPace, 0f, 4f * Time.deltaTime); // his arms drop
        }

        public void Apply(Athlete a, CarryShootV41 carryShoot = null, DefenderMotion defender = null)
        {
            CarryShootV41.Mix mix = default;
            bool layered = carryShoot != null && carryShoot.ReadThisFrame(out mix) && (mix.shot > .001f || mix.carryBody > .001f);
            // a running shot keeps the distance-driven stride, turned to the way he is really going
            // (and so does a carrier who has turned his chest away from a check)
            float warp = Mathf.Max(layered ? mix.shot * (1f - mix.plant) : 0f, a.GuardTurn);
            DefenderMotion.Mix def = default;
            bool defending = defender != null && defender.ReadThisFrame(out def) && def.body > .001f;
            // a defender keeps his chest on his man too: past the pace of his own short steps the hips open and the legs run
            // or backpedal the way he is going
            // Use actual world displacement, not requested velocity (which can remain nonzero
            // against another player or a boundary). This also follows acceleration and braking.
            float dt = Time.deltaTime;
            Vector3 position = a.transform.position;
            Vector3 travel = hasLastPosition ? Vector3.ProjectOnPlane(position - lastPosition, Vector3.up) : Vector3.zero;
            Vector3 worldVelocity = hasLastPosition && dt > .00001f
                ? travel / dt : Vector3.ProjectOnPlane(a.velocity, Vector3.up);
            lastPosition = position;
            hasLastPosition = true;
            // Ignore face-off/respawn teleports rather than jump the animation phase.
            if (travel.magnitude > Mathf.Max(.75f, dt * 25f))
            {
                ClearBlend();
                return;
            }
            // Preserve knockdowns and optional legacy view.
            if (PlayerPrefs.GetInt(Preference, 1) == 0 || a.Stunned ||
                Vector3.Dot(facing.up, Vector3.up) < .86f)
            {
                ClearBlend(false);
                if (gaze.Turned) LetHeadGo(dt);
                return;
            }
            Vector3 forward = Vector3.ProjectOnPlane(facing.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) { ClearBlend(); return; }
            Quaternion yaw = Quaternion.LookRotation(forward.normalized, Vector3.up);
            // Filter measured travel lightly; the gameplay movement itself is never delayed.
            if (!hasVelocity) { filteredVelocity = worldVelocity; hasVelocity = true; }
            float speedTau = worldVelocity.sqrMagnitude > filteredVelocity.sqrMagnitude ? .055f : .075f;
            filteredVelocity = Vector3.Lerp(filteredVelocity, worldVelocity, 1f - Mathf.Exp(-dt / speedTau));
            Vector3 v = Quaternion.Inverse(yaw) * filteredVelocity;
            float speed = v.magnitude;
            // in his stance he takes his own steps, unless he goes ahead fast enough to run
            // Up on the carrier it takes real speed to break into a run, and either way of moving is kept for a moment: a man
            // bumping into him stops and starts many times a second, and his legs must not.
            var theirs = defending && a.match != null && a.match.ball != null ? a.match.ball.holder : null;
            float ahead = theirs != null && theirs.team != a.team && (theirs.Pos - a.Pos).sqrMagnitude < CloseIn * CloseIn ? RunOutClose : RunOutOfIt;
            bool run = v.z > (runningOn ? ahead - .6f : ahead) && v.z > speed * (runningOn ? .55f : .7f);
            run |= a.SideRunning && speed > 2.5f;
            bool across = Mathf.Abs(v.x) > speed * (runningOn ? .35f : .5f);
            slowFor = across && speed > StrideUntil ? 0f : slowFor + dt;
            run |= across && speed > StrideFrom || runningOn && slowFor < CutSecs;
            modeHeld = a.stance ? modeHeld + dt : ModeSecs;
            if (run != runningOn && modeHeld >= ModeSecs) { runningOn = run; modeHeld = 0f; }
            stepping = a.stance && !a.Dashing && !a.Airborne && !runningOn && speed < 9f;
            running = Mathf.MoveTowards(running, a.stance && runningOn ? 1f : 0f, dt / .12f);
            float open = Mathf.Max(defending ? def.guard : 0f, stanceMix) * running, turnLegs = Mathf.Max(warp, open);
            float lateral = Mathf.Abs(v.x) / Mathf.Max(speed, .15f) * (1f - warp);
            float forwardFraction = Mathf.Lerp(v.z / Mathf.Max(speed, .15f), 1f, warp);
            if (turnLegs > .001f && speed > .6f)
            {
                float going = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(going) > 115f) legsBack = true;
                else if (Mathf.Abs(going) < 95f) legsBack = false;
                if (legsBack) going -= 180f * Mathf.Sign(going);
                if (warp > open) going = Mathf.Clamp(going, -ShotLegsMost, ShotLegsMost);
                legYaw = Mathf.MoveTowards(legYaw, going, 720f * dt);
            }
            else if (turnLegs <= .001f) { legYaw = 0f; legsBack = false; }
            float turnedLegs = legYaw * turnLegs;
            if (!defending || def.right + def.left < .01f) slant = 0f;
            else if (speed > .15f)
            {
                float turn = Mathf.Atan2(v.z, v.x * def.lead) * Mathf.Rad2Deg;
                slant = def.right + def.left < .1f ? turn : Mathf.MoveTowardsAngle(slant, turn, 500f * dt);
            }
            stanceMix = Ease(stanceMix, a.stance ? 1f : 0f, dt, .080f);
            float desiredShuffle = (stepping ? 0f : stanceMix) * (1f - open) * Ramp(.32f, .88f, lateral) * Ramp(.10f, .75f, speed);
            // In the defensive stance, do not leak the forward-leaning run into the shuffle.
            float runEligible = (1f - stanceMix) * Ramp(.02f, .65f, forwardFraction);
            float forwardBurst = (1f - stanceMix) * Ramp(.25f, .75f, forwardFraction);
            if (open > 0f)
            {
                runEligible = Mathf.Max(runEligible, open);
                if (!legsBack) forwardBurst = Mathf.Max(forwardBurst, open);
            }
            float stretch = Ramp(LongStrideFrom, LongStrideAt, speed) * forwardBurst;
            longer = data.version == 7 ? 1f + LongStride * stretch : 1f;
            // his own running: how long he strides, a little different from one moment to the next
            float own = data.version == 7 ? forwardBurst * (1f - open) * (1f - warp) * Ramp(2f, 5f, speed) : 0f;
            style.Tick(dt);
            longer *= 1f + style.Stride * own;
            if (data.version == 7) longer *= Mathf.Lerp(1f, Mathf.Lerp(ShortStride, 1f, Mathf.InverseLerp(StrideFrom, FullStrideAt, speed)), open);
            float forwardMix = data.version == 7 ? Ramp(5.35f, 7.65f, speed) : Ramp(7.8f, 13.5f, speed);
            float sprintTarget = data.sprint != null ? forwardBurst * forwardMix : 0f;
            sprintMix = Ease(sprintMix, sprintTarget, dt, sprintTarget > sprintMix ? .065f : .10f);
            // Non-forward dashes/backpedals retain the procedural fallback; blend into it
            // rather than hard-switching on a button press.
            float eligibility = Mathf.Max(runEligible, desiredShuffle);
            if (a.Dashing) eligibility *= forwardBurst;
            float target = Ramp(.12f, Mathf.Lerp(3.25f, StrideFrom, open), speed) * eligibility; // in the stance all of it at once: half a stride drags its feet
            weight = Ease(weight, target, dt, target > weight ? .055f : .105f);
            shuffleMix = Ease(shuffleMix, desiredShuffle, dt, .082f);
            // A signed input ramp gives a stable left/right transition around zero.
            float desiredMirror = 1f - Ramp(-.38f, .38f, v.x * side);
            if (Mathf.Abs(v.x) > .07f)
                mirrorMix = Ease(mirrorMix, desiredMirror, dt, .075f);
            if (weight < .002f && speed < .18f)
            {
                weight = 0f; phase = style.firstFoot; // next start at a contact frame, not a frozen airborne pose; not everyone leads with the same foot
            }
            // Keep applying the planted ready pose with L2 held, even at zero travel.
            bool moving = weight > .001f || (data.ready != null && stanceMix > .001f);
            bool connected = data.version == 7 && !a.Airborne &&
                PlayerPrefs.GetInt(AthleticMotion.Preference, 1) != 0;
            if (!connected) athletic.Reset();
            if (!moving && !layered && !defending && !connected && !gaze.Turned) { if (carryShoot != null) carryShoot.Step = phase; return; }
            float runDuration = data.sprint == null ? data.run.duration :
                Mathf.Lerp(data.run.duration, data.sprint.duration, sprintMix);
            float duration = Mathf.Lerp(runDuration, data.shuffle.duration, shuffleMix);
            float nominal = Mathf.Lerp(Mathf.Lerp(7.8f, 13.5f, sprintMix), 5.9f, shuffleMix);
            float maxRate = data.version >= 2 ? 1.35f : 1.7f;
            // Let the last step settle while easing to idle; do not stall a full-weight foot
            // in mid-air. The phase remains shared across all movement clips.
            float cadence = Mathf.Max(speed / nominal, .22f * weight);
            if (weight > .001f)
            {
                float advance = dt / duration * Mathf.Clamp(cadence, 0f, maxRate);
                if (data.version == 7)
                {
                    // The baked contact rolls back by these metres per cycle. Filter
                    // the pose blend, never the distance covered by a planted foot.
                    float stride = Mathf.Lerp(5.35f * data.run.duration, 7.8f * data.sprint.duration, sprintMix) * longer;
                    float distance = Vector3.Dot(travel, yaw * Quaternion.Euler(0f, turnedLegs, 0f) * Vector3.forward);
                    if (!(legsBack && (warp > .5f || open > .5f))) distance = Mathf.Max(0f, distance); // backpedalling runs the stride backwards
                    advance = Mathf.Lerp(distance / stride, advance, shuffleMix);
                }
                phase = Mathf.Repeat(phase + advance, 1f);
            }
            if (carryShoot != null) carryShoot.Step = phase;
            Vector3 ground = a.Ground;
            // Forward/backward footwork still uses the procedural legs. Remove the legacy
            // rigid facingRoot tilt from their visual pose, without changing its gameplay transform.
            float nonLateralMotion = Ramp(.35f, 2.0f, speed) * (1f - Ramp(.2f, .8f, lateral));
            float readyBlend = data.ready == null ? 0f : stanceMix * (stepping ? 1f : 1f - nonLateralMotion);
            float uprightBlend = data.ready == null ? 0f : stanceMix;
            Quaternion flatten = yaw * Quaternion.Inverse(facing.rotation);

            // Capture the complete procedural pose before changing any parent. At full weight
            // use the flat body heading and ground origin: do not double-apply legacy bob/lean.
            for (int i = 0; i < bones.Length; i++)
            {
                legacyPos[i] = bones[i].position;
                legacyRot[i] = bones[i].rotation;
                pos[i] = legacyPos[i]; rot[i] = legacyRot[i];
            }
            // running sideways his whole body comes round a little less from legs to hips to chest; his eyes stay where they were
            float chestTurn = legYaw * open * ChestWithLegs;
            Quaternion chestWay = yaw * Quaternion.Euler(0f, chestTurn, 0f);
            Vector3 hipsOff = Vector3.zero, hipsRun = Vector3.zero;
            for (int i = 0; moving && i < bones.Length; i++)
            {
                data.run.Sample(phase, i, out var rp, out var rq);
                if (data.sprint != null)
                {
                    data.sprint.Sample(phase, i, out var bp, out var bq);
                    rp = Vector3.Lerp(rp, bp, sprintMix); rq = Quaternion.Slerp(rq, bq, sprintMix);
                }
                if (i > 0 && i < 4) Steady(ref rp, ref rq);
                // Authored run starts with right-foot contact; align the shuffle's
                // support step, including the reflected direction, to that same phase.
                data.shuffle.Sample(phase + .5f, i, out var sp, out var sq);
                if (mirrorMix > 0f)
                {
                    data.shuffle.Sample(phase, MirrorBone(i), out var mp, out var mq);
                    Reflect(ref mp, ref mq);
                    sp = Vector3.Lerp(sp, mp, mirrorMix); sq = Quaternion.Slerp(sq, mq, mirrorMix);
                }
                Vector3 offset = Vector3.Lerp(rp, sp, shuffleMix);
                Quaternion delta = Quaternion.Slerp(rq, sq, shuffleMix);
                if (side < 0f) Reflect(ref offset, ref delta);
                Quaternion way = turnedLegs == 0f ? yaw : i == 0 || i > 3 ? yaw * Quaternion.Euler(0f, i == 0 ? turnedLegs * HipsWithLegs : turnedLegs, 0f)
                    : i == 3 ? yaw : i == 2 ? yaw * Quaternion.Euler(0f, chestTurn * .5f, 0f) : chestWay;
                Vector3 runPos = ground + way * (bindPos[i] + offset * height);
                // the upper body sits on the hips wherever they have gone
                if (i == 0) { hipsOff = bindPos[0] + offset * height; hipsRun = runPos; }
                else if (i < 4) runPos = hipsRun + chestWay * (bindPos[i] + offset * height - hipsOff);
                Quaternion runRot = way * delta * bindRot[i];
                // Base pose: flatten the legacy stance around the physical root, then
                // cross-fade to the independently grounded, bent-knee ready pose.
                Vector3 basePos = legacyPos[i];
                Quaternion baseRot = legacyRot[i];
                if (uprightBlend > .001f)
                {
                    Vector3 flatPos = ground + yaw * facing.InverseTransformPoint(legacyPos[i]);
                    Quaternion flatRot = flatten * legacyRot[i];
                    basePos = Vector3.Lerp(basePos, flatPos, uprightBlend);
                    baseRot = Quaternion.Slerp(baseRot, flatRot, uprightBlend);
                }
                if (readyBlend > .001f)
                {
                    data.ready.Sample(0f, i, out var dp, out var dq);
                    if (side < 0f) Reflect(ref dp, ref dq);
                    Vector3 readyPos = ground + yaw * (bindPos[i] + dp * height);
                    Quaternion readyRot = yaw * dq * bindRot[i];
                    basePos = Vector3.Lerp(basePos, readyPos, readyBlend);
                    baseRot = Quaternion.Slerp(baseRot, readyRot, readyBlend);
                }
                pos[i] = Vector3.Lerp(basePos, runPos, weight);
                rot[i] = Quaternion.Slerp(baseRot, runRot, weight);
            }
            if (moving && Mathf.Abs(longer - 1f) > .001f) Lengthen(yaw * Quaternion.Euler(0f, turnedLegs, 0f) * Vector3.forward, ground, (longer - 1f) * weight * (1f - shuffleMix));
            if (moving && own * weight > .001f) Own(yaw, own * weight * (1f - shuffleMix));
            if (defending) Defend(defender, def, yaw, ground, turnedLegs, chestTurn);
            if (layered) Layer(carryShoot, mix, yaw, ground);
            if (open * weight > .001f)
            {
                Vector3 lift = Vector3.up * (Mathf.Cos(phase * Mathf.PI * 4f) * StanceBounce * open * weight);
                for (int i = 0; i < 4; i++) pos[i] += lift;
                Leg(4); Leg(7);
            }
            if (layered) Jump(a, mix, yaw, ground, Quaternion.Inverse(yaw) * filteredVelocity);
            Untwist();
            Shuffle(a, yaw, ground, v, defending ? def.guard : 0f, dt);
            Pump(a, yaw, speed, dt);
            float action = layered ? mix.shot : 0f;
            if (defending) action = Mathf.Max(action, Mathf.Max(def.checkIn, def.up) * def.body);
            if (connected)
            {
                // Keep authored contact poses exact. Faceoffs and scoops overlay this
                // pose later, including their original helmet, grip and reach targets.
                float amount = 1f - Mathf.SmoothStep(0f, 1f, action);
                elbowWeight = amount * Mathf.Max(layered ? mix.carryBody : 0f, defending ? def.body : 0f);
                Vector3 pocket = a.pocket != null ? a.pocket.position : Vector3.zero;
                Vector3 shaft = a.stickRig != null && a.pocket != null
                    ? a.stickRig.TransformDirection(Athlete.RigShaft).normalized : Vector3.zero;
                if (athletic.Apply(dt, yaw, filteredVelocity, height, ground, amount,
                    open, pocket, shaft, pos, rot, bindRot))
                {
                    Leg(4); Leg(7);
                }
            }
            gaze.Apply(a, dt, yaw, filteredVelocity, a.stance, a.Airborne || a.PickingUpStick ? 0f : 1f - Mathf.SmoothStep(0f, 1f, action), height, pos, rot, bindRot);
            for (int i = 0; i < bones.Length; i++) bones[i].SetPositionAndRotation(pos[i], rot[i]);
        }

        /// <summary>Hit while he looks aside: his head comes back quickly, it does not snap.</summary>
        void LetHeadGo(float dt)
        {
            for (int i = 0; i < 4; i++) { pos[i] = bones[i].position; rot[i] = bones[i].rotation; }
            gaze.LetGo(dt, facing.rotation, pos, rot, bindRot);
            bones[2].SetPositionAndRotation(pos[2], rot[2]);
            bones[3].SetPositionAndRotation(pos[3], rot[3]);
        }

        float running; // 1 = running ahead out of the stance

        /// <summary>Which way a bone faces, seen from above, degrees.</summary>
        float Heading(int i)
        {
            Vector3 f = rot[i] * (Quaternion.Inverse(bindRot[i]) * Vector3.forward);
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        /// <summary>Nobody's shoulders turn right round over his hips. Past the most a back can twist, the hips come round to
        /// the shoulders and the shoulders give a little to the hips. The feet stay where they are.</summary>
        void Untwist()
        {
            // and his waist never comes off his hips, whatever poses are mixed: past the slack everything above goes along
            Vector3 apart = pos[0] + rot[0] * (Quaternion.Inverse(bindRot[0]) * (bindPos[1] - bindPos[0])) - pos[1];
            float loose = apart.magnitude, slack = WaistSlack * height;
            if (loose > slack) for (int i = 1; i < 4; i++) pos[i] += apart * (1f - slack / loose);
            float twist = Mathf.DeltaAngle(Heading(0), Heading(1)), over = Mathf.Abs(twist) - TwistMost;
            if (over <= 0f) return;
            over *= Mathf.Sign(twist);
            rot[0] = Quaternion.AngleAxis(over * TwistToHips, Vector3.up) * rot[0];
            Turn(Quaternion.AngleAxis(-over * (1f - TwistToHips), Vector3.up), pos[1], false);
            Leg(4); Leg(7);
        }

        /// <summary>Turn chest, neck and head about a point; the head keeps looking where it was.</summary>
        void Turn(Quaternion by, Vector3 about, bool head)
        {
            for (int i = 1; i < 4; i++)
            {
                pos[i] = about + by * (pos[i] - about);
                if (i < 3 || head) rot[i] = by * rot[i];
            }
        }

        /// <summary>The stance: knees bent, chest up, feet wide, and steps that stay where they are put (ShuffleFeet).</summary>
        void Shuffle(Athlete a, Quaternion yaw, Vector3 ground, Vector3 v, float guard, float dt)
        {
            bool own = stepping;
            steps = Mathf.MoveTowards(steps, own ? 1f : 0f, dt / .16f); // out of a run his feet come across, they never jump
            float set = stanceMix * steps;
            int First(int i) => (i == 1) == (side > 0f) ? 7 : 4; // his left leg, his right leg
            float level = yaw.eulerAngles.y;
            if (steps <= 0f)
            {
                sink = 0f;
                for (int i = 0; i < 2; i++)
                {
                    int f = First(i) + 2;
                    Vector3 toe = rot[f] * (Quaternion.Inverse(bindRot[f]) * Vector3.forward);
                    feet.Put(i, pos[f], pos[f].y - ground.y - bindPos[f].y, Vector3.ProjectOnPlane(toe, Vector3.up).sqrMagnitude > .05f ? Mathf.Atan2(toe.x, toe.z) * Mathf.Rad2Deg : level);
                }
                return;
            }
            float leg = Vector3.Distance(bindPos[4], bindPos[5]) + Vector3.Distance(bindPos[5], bindPos[6]);
            feet.Tick(ground, level, yaw * v, Mathf.Lerp(FeetWide, FeetWideDefending, guard), leg * .5f, dt);

            // chest up, hips a little open to the way he goes
            float going = v.magnitude < .3f ? 0f : v.x / Mathf.Max(v.magnitude, 1.5f);
            Turn(Quaternion.AngleAxis((LandFold * feet.Weight - Mathf.Lerp(ChestUp, ChestUpDefending, guard)) * set, yaw * Vector3.right), pos[0], false);
            if (feet.Bite >= 0) FootDust.Puff(feet.At(feet.Bite)); // he pushes off this one
            rot[0] = Quaternion.AngleAxis(HipsOpen * going * set, Vector3.up) * rot[0];

            // sit into it, and lower if a foot would not reach the grass otherwise
            float down = Mathf.Lerp(SquatDown, SquatDefending, guard) + LandSink * feet.Weight;
            for (int i = 0; i < 2; i++)
            {
                int thigh = First(i);
                Vector3 hip = pos[0] + rot[0] * (Quaternion.Inverse(bindRot[0]) * (bindPos[thigh] - bindPos[0])), to = feet.At(i) + Vector3.up * (ground.y + bindPos[thigh + 2].y);
                float flat = Vector3.ProjectOnPlane(hip - to, Vector3.up).magnitude, most = leg * .985f;
                down = Mathf.Max(down, hip.y - to.y - Mathf.Sqrt(Mathf.Max(.01f, most * most - flat * flat)));
            }
            sink = Mathf.Lerp(sink, Mathf.Min(down, leg * SinkMost), 1f - Mathf.Exp(-dt / .035f));
            for (int i = 0; i < 4; i++) pos[i] += Vector3.down * (sink * set);

            for (int i = 0; i < 2; i++)
            {
                int thigh = First(i), foot = thigh + 2;
                Vector3 to = feet.At(i) + Vector3.up * (ground.y + bindPos[foot].y);
                // never longer than his leg is
                Vector3 hip = pos[0] + rot[0] * (Quaternion.Inverse(bindRot[0]) * (bindPos[thigh] - bindPos[0])), flatWay = Vector3.ProjectOnPlane(to - hip, Vector3.up);
                float high = hip.y - to.y, room = Mathf.Sqrt(Mathf.Max(.01f, leg * leg * .98f - high * high));
                if (flatWay.magnitude > room) to -= flatWay * (1f - room / flatWay.magnitude);
                Vector3 knee = yaw * new Vector3((i == 0 ? -1f : 1f) * .4f, 0f, 1f).normalized;
                Quaternion flat = Quaternion.Euler(18f * feet.Step(i), feet.Yaw(i), 0f) * bindRot[foot], was = rot[foot];
                Leg(thigh, Vector3.Lerp(pos[foot], to, steps), knee * (.85f * steps));
                rot[foot] = Quaternion.Slerp(was, flat, steps);
            }
        }

        float longer = 1f; // this frame's stride against the authored one

        /// <summary>What makes him run like himself: more or less lean, shoulder and bounce.</summary>
        void Own(Quaternion yaw, float w)
        {
            Vector3 hips = pos[0], across = yaw * Vector3.right;
            // shoulders swing with the stride, a different amount on everyone; the lean comes from the hips
            float swing = Mathf.Sin(phase * Mathf.PI * 2f) * style.Shoulders;
            Quaternion lean = Quaternion.AngleAxis(style.Lean * w, across);
            Quaternion body = lean * Quaternion.AngleAxis(swing * w, Vector3.up) * Quaternion.AngleAxis(style.Tilt * w, yaw * Vector3.forward);
            Vector3 lift = Vector3.up * (Mathf.Cos(phase * Mathf.PI * 4f) * style.Bounce * w);

            for (int i = 0; i < 4; i++)
            {
                if (i > 0)
                {
                    pos[i] = hips + body * (pos[i] - hips);
                    rot[i] = (i < 3 ? body : Quaternion.AngleAxis(style.Lean * .4f * w, across)) * rot[i]; // the head stays level
                }
                pos[i] += lift;
            }
            Leg(4); Leg(7); // the feet stay where the stride put them
        }

        /// <summary>Take the sway out of the upper body: less sliding side to side and less rolling, the same lean and drive.</summary>
        static void Steady(ref Vector3 p, ref Quaternion q)
        {
            p.x *= 1f - SteadyBody;
            Vector3 e = q.eulerAngles;
            q = Quaternion.Euler(e.x, Mathf.DeltaAngle(0f, e.y) * (1f - SteadyBody * .5f), Mathf.DeltaAngle(0f, e.z) * (1f - SteadyBody));
        }

        /// <summary>Reach farther ahead and push off farther behind. The ground covered in a cycle grows by the same share, so a
        /// planted foot still stays where it is.</summary>
        void Lengthen(Vector3 ahead, Vector3 ground, float more)
        {
            for (int thigh = 4; thigh < bones.Length; thigh += 3)
            {
                float z = Vector3.Dot(pos[thigh + 2] - ground, ahead) - (bindPos[thigh + 2].z + .02f * height);
                Leg(thigh, pos[thigh + 2] + ahead * (z * more));
            }
        }

        // ---------------------------------------------------------------- Defender V1 over the stride

        /// <summary>The defender's hips, chest and head, with the feet his clips give him when he stands or steps slowly and the
        /// stride's feet when he covers ground.</summary>
        void Defend(DefenderMotion clips, in DefenderMotion.Mix m, Quaternion yaw, Vector3 ground, float turnedLegs, float chestTurn)
        {
            for (int i = 0; i < 4; i++)
            {
                float turn = i == 0 ? turnedLegs * HipsWithLegs : i == 1 ? chestTurn : i == 2 ? chestTurn * .5f : 0f;
                To(i, m.body, m, yaw * Quaternion.Euler(0f, turn * (1f - m.turnIn), 0f), yaw);
            }
            if (chestTurn != 0f)
            {
                // neck and head go round with the chest, about the hips
                Quaternion round = Quaternion.AngleAxis(chestTurn * (1f - m.turnIn) * m.body, Vector3.up);
                for (int i = 1; i < 4; i++) pos[i] += round * (pos[i] - pos[0]) - (pos[i] - pos[0]);
            }
            float feet = m.body * m.feet;
            if (feet > .001f) for (int i = 4; i < bones.Length; i++) To(i, feet, m, yaw, yaw);
            // the clips step straight across: turn the steps the way he is really going, so a planted foot stays planted
            float turned = feet * Mathf.Clamp01(m.right + m.left) * (1f - m.turnIn);
            if (turned > .001f && slant != 0f)
            {
                float ahead = Mathf.Sin(slant * Mathf.Deg2Rad) * (m.right - m.left) / (m.right + m.left), across = Mathf.Cos(slant * Mathf.Deg2Rad);
                var guard = new DefenderMotion.Mix { hand = m.hand };
                for (int foot = 6; foot < bones.Length; foot += 3)
                {
                    clips.Body(guard, foot, side, out var home, out _);
                    float step = (Quaternion.Inverse(yaw) * (pos[foot] - ground)).x - bindPos[foot].x - home.x * height;
                    pos[foot] += yaw * new Vector3(across - 1f, 0f, ahead) * (step * turned);
                }
            }
            Leg(4); Leg(7); // a check moves the hips over feet that stay where they are

            void To(int i, float w, in DefenderMotion.Mix at, Quaternion turn, Quaternion level)
            {
                clips.Body(at, i, side, out var dp, out var dq);
                pos[i] = Vector3.Lerp(pos[i], ground + level * (bindPos[i] + dp * height), w);
                rot[i] = Quaternion.Slerp(rot[i], turn * dq * bindRot[i], w);
            }
        }

        // ---------------------------------------------------------------- V4.1 carries and shots over the stride

        /// <summary>Lay the V4.1 body over the pose just built. Moving clips turn the hips, chest and head and leave the feet
        /// where the stride put them; the standing carry and the planted shot bring their own feet.</summary>
        void Layer(CarryShootV41 clips, in CarryShootV41.Mix m, Quaternion yaw, Vector3 ground)
        {
            for (int i = 0; i < bones.Length; i++) { restPos[i] = pos[i]; restTurn[i] = rot[i]; }
            float carry = m.carryBody, shot = m.shot;
            legsOwned = steps; // his own steps carry him: the standing clips keep only the body
            Quaternion back = Quaternion.Inverse(yaw);
            for (int i = 0; i < 4; i++)
            {
                Vector3 cp = restPos[i];
                Quaternion cq = restTurn[i];
                if (carry > .001f && shot < 1f)
                {
                    Over(CarryShootV41.Clip.Run, m.run * carry, m, i, ref cp, ref cq);
                    Over(CarryShootV41.Clip.High, m.high * carry, m, i, ref cp, ref cq);
                    Over(CarryShootV41.Clip.Sprint, m.sprint * carry, m, i, ref cp, ref cq);
                    Whole(CarryShootV41.Clip.Idle, m.idle * carry, m, i, ref cp, ref cq);
                }
                if (shot > .001f)
                {
                    Vector3 sp = restPos[i];
                    Quaternion sq = restTurn[i];
                    Over(CarryShootV41.Clip.Drive, 1f, m, i, ref sp, ref sq);
                    Whole(CarryShootV41.Clip.Plant, m.plant, m, i, ref sp, ref sq);
                    cp = Vector3.Lerp(cp, sp, shot);
                    cq = Quaternion.Slerp(cq, sq, shot);
                }
                pos[i] = cp; rot[i] = cq;
            }
            Leg(4); Leg(7);
            float idleFeet = m.idle * carry * m.still * (1f - shot) * (1f - legsOwned), plantFeet = shot * m.plant;
            for (int i = 4; i < bones.Length; i++)
            {
                Whole(CarryShootV41.Clip.Idle, idleFeet, m, i, ref pos[i], ref rot[i]);
                Whole(CarryShootV41.Clip.Plant, plantFeet, m, i, ref pos[i], ref rot[i]);
            }

            void Over(CarryShootV41.Clip clip, float w, in CarryShootV41.Mix at, int i, ref Vector3 p, ref Quaternion q)
            {
                if (w <= .001f) return;
                clips.Body(at, clip, i, side, out var dp, out var dq);
                p += yaw * (dp * (height * w));
                q = yaw * Quaternion.Slerp(Quaternion.identity, dq, w) * back * q;
            }

            void Whole(CarryShootV41.Clip clip, float w, in CarryShootV41.Mix at, int i, ref Vector3 p, ref Quaternion q)
            {
                if (w <= .001f) return;
                clips.Body(at, clip, i, side, out var dp, out var dq);
                p = Vector3.Lerp(p, ground + yaw * (bindPos[i] + dp * height), w);
                q = Quaternion.Slerp(q, yaw * dq * bindRot[i], w);
            }
        }

        // ---------------------------------------------------------------- the jump shot

        Vector3 plantedAt; // where he put his foot down to jump
        Vector3 landedAt;  // and where he came down on it again
        bool planted, landed;

        /// <summary>A jump shot over the pose just built (JumpShotPose): off one foot, side-on to the cage, then round and over.</summary>
        void Jump(Athlete a, in CarryShootV41.Mix m, Quaternion yaw, Vector3 ground, Vector3 going)
        {
            float age = a.JumpAge, w = JumpShotPose.Weight(age, a.JumpSecs) * m.shot;
            if (w <= .001f || height < .1f) { planted = landed = false; return; }
            float hand = m.hand >= 0f ? 1f : -1f, grass = a.transform.position.y;
            var key = JumpShotPose.At(m.shotFrame);
            bool rightPlants = hand < 0f;
            int plant = rightPlants == side > 0f ? 7 : 4, free = 11 - plant;
            for (int i = 0; i < bones.Length; i++) { restPos[i] = pos[i]; restTurn[i] = rot[i]; }

            // down on the planted foot, then up with him
            float push = 1f - Mathf.SmoothStep(0f, 1f, (age - a.JumpPlantSecs) / .1f);
            float down = Mathf.SmoothStep(0f, 1f, (age - a.JumpSecs + .08f) / .08f); // and his weight lands on it again
            Vector3 across = yaw * Vector3.right, hips = ground + yaw * bindPos[0] + Vector3.down * (JumpShotPose.Load * height * Mathf.Max(push, .8f * down));
            Quaternion over = Quaternion.AngleAxis(key.lean, across), chest = over * Quaternion.AngleAxis(key.chest * hand, Vector3.up);
            for (int i = 1; i < 4; i++)
            {
                pos[i] = hips + chest * (restPos[i] - restPos[0]);
                rot[i] = (i < 3 ? chest : Quaternion.AngleAxis(key.lean * .35f, across)) * rot[i]; // his eyes stay on the cage
            }
            pos[0] = hips;
            Quaternion turned = yaw * Quaternion.Euler(0f, key.hips * hand, 0f), pelvis = Quaternion.AngleAxis(key.lean * .5f, across) * turned;
            rot[0] = pelvis * bindRot[0];

            float leg = Vector3.Distance(bindPos[4], bindPos[5]) + Vector3.Distance(bindPos[5], bindPos[6]);
            if (!planted)
            {
                planted = true;
                plantedAt = a.transform.position + yaw * (going.normalized * (JumpShotPose.Reach * Mathf.Clamp01(going.magnitude / 3f)) + new Vector3(bindPos[plant].x, 0f, 0f));
                // already standing on that foot: he goes from there, it does not slide to a better spot
                Vector3 now = restPos[plant + 2];
                if (now.y < grass + bindPos[plant + 2].y + .03f && Vector3.Dot(now - ground, yaw * going.normalized) > -.05f) plantedAt = new Vector3(now.x, grass, now.z);
            }
            // coming down, knees and toes turn to where he is running: the next step goes straight ahead
            float reach = Mathf.SmoothStep(0f, 1f, (age - a.JumpSecs + JumpShotPose.ReachSecs) / JumpShotPose.ReachSecs);
            Vector3 ahead = yaw * (going.z > .5f ? going.normalized : Vector3.forward);
            Quaternion legsTo = Quaternion.Slerp(turned, Quaternion.LookRotation(ahead), reach);
            for (int thigh = 4; thigh < bones.Length; thigh += 3)
            {
                bool stands = thigh == plant;
                for (int i = thigh; i < thigh + 3; i++) { pos[i] = hips + pelvis * (bindPos[i] - bindPos[0]); rot[i] = pelvis * bindRot[i]; }
                Vector3 to = stands ? key.plant : key.free;
                to.x *= hand;
                Vector3 ankle = pos[thigh] + yaw * to * leg;
                float sole = grass + bindPos[thigh + 2].y;
                if (stands)
                {
                    Vector3 spot = plantedAt + Vector3.up * bindPos[thigh + 2].y;
                    Vector3 off = Vector3.ClampMagnitude(spot - pos[thigh], leg * .985f); // his leg is only so long: then the heel comes up
                    ankle = Vector3.Lerp(ankle, pos[thigh] + off, push);
                    // he reaches out for the grass where his stride comes down, so the foot can stay where it lands
                    Vector3 stride = restPos[thigh + 2];
                    ankle = Vector3.Lerp(ankle, new Vector3(stride.x, ankle.y, stride.z), reach);
                    ankle.y = Mathf.Lerp(ankle.y, sole, down);
                    ankle = pos[thigh] + Vector3.ClampMagnitude(ankle - pos[thigh], leg * .985f); // never longer than his leg is
                    // from the first touch it stays there
                    if (!landed && age > a.JumpSecs * .5f && ankle.y < sole + .02f) { landed = true; landedAt = new Vector3(ankle.x, sole, ankle.z); }
                    if (landed) ankle = new Vector3(landedAt.x, Mathf.Max(ankle.y, sole), landedAt.z);
                }
                ankle.y = Mathf.Max(ankle.y, sole);
                ankle = Within(thigh, ankle, leg);
                Leg(thigh, ankle, Vector3.Lerp(turned * Vector3.forward, Hinge(ankle - pos[thigh], ahead), reach).normalized);
                // toes down in the air, flat on the grass
                float high = Mathf.Clamp01((ankle.y - sole) / .2f), point = (stands ? 32f : key.toes) * high;
                Quaternion flat = legsTo * Quaternion.Euler(point, 0f, 0f) * bindRot[thigh + 2];
                // a foot kicked up behind goes with the shin
                rot[thigh + 2] = stands ? flat : Quaternion.Slerp(flat, rot[thigh + 1] * Quaternion.Inverse(bindRot[thigh + 1]) * Quaternion.Euler(key.toes, 0f, 0f) * bindRot[thigh + 2], high);
            }
            bool up = age < a.JumpSecs;
            // he comes down on the foot he left from, so the run picks up with that one just as it touches the grass
            if (up && w > .99f) phase = plant == 7 ? JumpShotPose.Touch : JumpShotPose.Touch + .5f;
            if (w >= 1f) return;
            // in and out of the run. Each leg is put together again from his hips down, bone by bone at its own length, with the
            // knee ahead and the foot on the end of the shin: mixing two poses joint by joint pulls a leg apart
            if (!up && !landed) { landed = true; landedAt = new Vector3(pos[plant + 2].x, grass + bindPos[plant + 2].y, pos[plant + 2].z); }
            for (int i = 0; i < bones.Length; i++) { jumpPos[i] = pos[i]; jumpTurn[i] = rot[i]; }
            for (int i = 0; i < 4; i++) { pos[i] = Vector3.Lerp(restPos[i], pos[i], w); rot[i] = Quaternion.Slerp(restTurn[i], rot[i], w); }
            float since = age - a.JumpSecs, past = Vector3.Dot(ground - landedAt, yaw * going.normalized);
            float lift = Mathf.Max((since - JumpShotPose.HoldSecs) / JumpShotPose.LiftSecs, (past - JumpShotPose.HoldPast) / JumpShotPose.LiftPast);
            // he holds the spot he landed on while he goes over it. The free leg takes the next step at once
            float stand = up ? w : 1f - Mathf.SmoothStep(0f, 1f, lift), kick = up ? w : 1f - Mathf.SmoothStep(0f, 1f, since / JumpShotPose.SwingSecs);
            Blend(plant, up ? jumpPos[plant + 2] : landedAt, stand, leg, up ? Vector3.zero : ahead, w);
            Vector3 swing = jumpPos[free + 2];
            if (!up)
            {
                // it comes in under his hips first, so it goes past the other leg and not round it
                Vector3 side = Vector3.Cross(Vector3.up, ahead);
                swing += side * (Vector3.Dot(restPos[free + 2] - swing, side) * Mathf.SmoothStep(0f, 1f, since / (JumpShotPose.SwingSecs * .6f)));
            }
            Blend(free, swing, kick, leg, up ? Vector3.zero : ahead, w);
        }

        readonly Vector3[] jumpPos = new Vector3[10];
        readonly Quaternion[] jumpTurn = new Quaternion[10];

        /// <summary>The same spot, but no further than the leg is long: then the heel comes up, the foot is not dragged along.</summary>
        Vector3 Within(int thigh, Vector3 ankle, float leg)
        {
            float most = leg * .985f;
            Vector3 flat = Vector3.ProjectOnPlane(ankle - pos[thigh], Vector3.up), way = flat;
            if (flat.magnitude > most * .95f) way = flat.normalized * (most * .95f);
            float room = Mathf.Sqrt(most * most - way.sqrMagnitude);
            return new Vector3(pos[thigh].x + way.x, Mathf.Clamp(ankle.y, pos[thigh].y - room, pos[thigh].y + room), pos[thigh].z + way.z);
        }

        /// <summary>Which way a knee bends with the leg along this line, so that it stays over the foot and never swings out.</summary>
        static Vector3 Hinge(Vector3 line, Vector3 ahead) => Vector3.Cross(line, Vector3.Cross(Vector3.up, ahead)).normalized;

        /// <summary>One leg between the run (0) and the jump shot (1), always in one piece.</summary>
        /// <param name="ahead">Where the knee goes on the step after the landing. Zero = where it pointed in the jump.</param>
        /// <param name="straight">How firmly it goes there (0 to 1) as his stride takes over.</param>
        void Blend(int thigh, Vector3 jumpAnkle, float w, float leg, Vector3 ahead, float straight)
        {
            int shin = thigh + 1, foot = thigh + 2;
            Quaternion pelvis = rot[0] * Quaternion.Inverse(bindRot[0]);
            for (int i = thigh; i <= foot; i++) { pos[i] = pos[0] + pelvis * (bindPos[i] - bindPos[0]); rot[i] = pelvis * bindRot[i]; }
            Vector3 ankle = Within(thigh, Vector3.Lerp(restPos[foot], jumpAnkle, w), leg);
            if (ahead != Vector3.zero) ahead = Hinge(ankle - pos[thigh], ahead);
            Vector3 Knee(Vector3[] p)
            {
                Vector3 bend = Vector3.ProjectOnPlane(p[shin] - p[thigh], (p[foot] - p[thigh]).normalized);
                return Vector3.Lerp(ahead != Vector3.zero ? ahead : pelvis * Vector3.forward, bend.normalized, bend.magnitude / Mathf.Lerp(.05f, .25f, ahead != Vector3.zero ? straight : 0f)); // a straight leg has no say
            }
            Leg(thigh, ankle, Vector3.Lerp(Knee(restPos), ahead != Vector3.zero ? ahead : Knee(jumpPos), ahead != Vector3.zero ? Mathf.Max(w, straight) : w).normalized);
            // how the bones roll about their own length
            Vector3[] at = { pos[thigh], pos[shin], pos[foot] };
            for (int i = thigh; i < foot; i++)
            {
                Vector3 now = at[i - thigh + 1] - at[i - thigh];
                rot[i] = Quaternion.Slerp(Quaternion.FromToRotation(restPos[i + 1] - restPos[i], now) * restTurn[i],
                    Quaternion.FromToRotation(jumpPos[i + 1] - jumpPos[i], now) * jumpTurn[i], w);
            }
            // and the foot goes with the shin
            rot[foot] = rot[shin] * Quaternion.Slerp(Quaternion.Inverse(restTurn[shin]) * restTurn[foot], Quaternion.Inverse(jumpTurn[shin]) * jumpTurn[foot], w);
        }

        // ---------------------------------------------------------------- the draw

        /// <summary>Lay the face-off pose over whatever the body is doing now. Runs last, so running shows through as it lets go.</summary>
        public void ApplyFaceoff(Athlete a, FaceoffMotion source)
        {
            if (!source.ReadThisFrame(out var m) || (m.body <= 0f && m.legs <= 0f) || PlayerPrefs.GetInt(Preference, 1) == 0) return;
            for (int i = 0; i < bones.Length; i++) source.Body(m, i, side, out overPos[i], out overRot[i]);
            if (!LayOver(a, m.body, m.legs, m.turn)) return;
            source.Head = pos[3];
            // only as far as he is bent over: getting up, the hips come back by themselves
            drawn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(15f, 70f, Vector3.Angle(Vector3.up, pos[2] - pos[1])));
        }

        /// <summary>The same for a ground ball scoop. On the run only the hips and up come from it, and his own stride carries on under them.</summary>
        public void ApplyScoop(Athlete a, ScoopMotion source)
        {
            if (!source.ReadThisFrame(out var m) || (m.body <= 0f && m.legs <= 0f) || PlayerPrefs.GetInt(Preference, 1) == 0) return;
            for (int i = 0; i < bones.Length; i++) source.Body(m, i, side, out overPos[i], out overRot[i]);
            if (LayOver(a, m.body, m.legs, m.turn)) RoundBack(m.body * (1f - m.legs));
        }

        const float BackCurl = 100f;                      // degrees the back curls from waist to armpits, fully bent over
        const float HipTip = 22f;                         // degrees the hips tip forward on top of the pose
        const float StepLength = .6f;                     // of his running stride, fully bent over
        const float ArchFrom = 8f, ArchAt = 50f;          // bend at the waist, degrees, where that starts and is all there

        /// <summary>Bending over, the back rounds from hips to shoulders instead of tipping like a board. Waist, neck and head
        /// stay where the pose has them, so the helmet and the reach to the ball do not change.</summary>
        /// <param name="stride">How much of his own running is in the legs. Bent this low a full stride looks like the splits, so he takes shorter steps.</param>
        void RoundBack(float stride)
        {
            if (back == null) return;
            Vector3 from = pos[1], line = pos[2] - from;
            Quaternion hips = rot[0] * Quaternion.Inverse(bindRot[0]), chest = rot[1] * Quaternion.Inverse(bindRot[1]);
            Vector3 axis = Vector3.ProjectOnPlane(hips * Vector3.right, line).normalized;
            float bend = Vector3.SignedAngle(Vector3.ProjectOnPlane(hips * Vector3.up, axis), Vector3.ProjectOnPlane(chest * Vector3.up, axis), axis);
            float much = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ArchFrom, ArchAt, bend)), curl = BackCurl * much;
            if (curl < .1f || line.sqrMagnitude < 1e-6f) return;
            ScoopCurl = curl;

            rot[0] = Quaternion.AngleAxis(HipTip * much, axis) * rot[0];
            Vector3 ahead = Vector3.ProjectOnPlane(facing.forward, Vector3.up).normalized;
            for (int thigh = 4; thigh <= 7; thigh += 3)
            {
                Vector3 ankle = pos[thigh + 2];
                Leg(thigh, ankle - ahead * (Vector3.Dot(ankle - pos[0], ahead) * (1f - StepLength) * much * stride), ahead * (much * stride));
            }

            CurveBack(axis, curl, rot[1], pos[1]);
        }

        /// <summary>Bends the joints between waist and neck into one even curve. Waist, neck, head and arms stay where they are.</summary>
        void CurveBack(Vector3 axis, float curl, Quaternion chest, Vector3 chestAt)
        {
            // walk up the back in small steps, turning a little more each time, then fit the curve between waist and neck
            const int Steps = 24;
            const float Top = ToonPlayerModel.BackTop;
            Vector3 from = pos[1], line = pos[2] - from, along = line / Steps, end = Vector3.zero, up = line.normalized;
            // seen from above: the hem goes with the shorts and the turn to the shoulders is shared out over the whole back
            float twist = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(chest * Quaternion.Inverse(bindRot[1]) * Vector3.forward, up),
                Vector3.ProjectOnPlane(rot[0] * Quaternion.Inverse(bindRot[0]) * Vector3.forward, up), up), -70f, 70f);
            for (int s = 0; s < Steps; s++) end += Quaternion.AngleAxis(curl * Mathf.Min(1f, (s + .5f) / Steps / Top), axis) * along;
            float lead = Vector3.SignedAngle(end, line, axis), fit = line.magnitude / end.magnitude;
            Vector3 p = Vector3.zero;
            for (int s = 0, i = 0; s < Steps && i < back.Length; s++)
            {
                p += Quaternion.AngleAxis(lead + curl * Mathf.Min(1f, (s + .5f) / Steps / Top), axis) * along * fit;
                if (s + 1 < Mathf.RoundToInt(Steps * Top * (i + 1) / back.Length)) continue;
                backPos[i] = from + p;
                backRot[i] = Quaternion.AngleAxis(lead + curl * (i + 1f) / back.Length, axis) * Quaternion.AngleAxis(twist * (1f - (i + 1f) / back.Length), up) * chest;
                i++;
            }
            rot[1] = Quaternion.AngleAxis(lead, axis) * Quaternion.AngleAxis(twist, up) * chest;
            for (int i = 0; i < bones.Length; i++) bones[i].SetPositionAndRotation(pos[i], rot[i]);
            for (int i = 0; i < back.Length; i++) back[i].SetPositionAndRotation(backPos[i], backRot[i]);
            shoulders.SetPositionAndRotation(chestAt, chest);
        }

        // ---- posture (see TUNING.md)
        const float HipShare = .75f;                      // of the bend between hips and chest, how much the hips take
        const float BackArch = 10f, BackArchBent = 62f;   // degrees the back rounds on top of what is left: upright, bent right over
        const float DrawUp = .03f, DrawIn = .03f;         // of his height: how much higher and farther forward the hips are, down for a face-off
        const float DrawFoot = .4f;                       // and how much of the way the back foot comes up under them

        /// <summary>The clips lean the chest but leave the hips upright, so he folds at the waist: the lower back caves in and
        /// the seat sticks out. Here the hips tip along with the chest and the back is one smooth curve. Runs last, on any pose.
        /// Feet, head, arms and stick stay where the pose has them.</summary>
        public void Posture()
        {
            if (back == null) return;
            for (int i = 0; i < bones.Length; i++) { pos[i] = bones[i].position; rot[i] = bones[i].rotation; }
            Quaternion chest = shoulders.rotation;
            Vector3 chestAt = pos[1];
            float own = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 25f, ScoopCurl)); // a scoop rounds his back itself
            Vector3 line = pos[2] - pos[1], ahead = Vector3.ProjectOnPlane(line, Vector3.up).normalized;
            Vector3 sockets = (pos[4] + pos[7]) * .5f;
            if (drawn > 0f)
            {
                Vector3 shift = (Vector3.up * DrawUp + ahead * DrawIn) * (height * drawn);
                pos[0] += shift; pos[1] += shift; sockets += shift;
                line -= shift;
            }
            Vector3 axis = Vector3.ProjectOnPlane(chest * Quaternion.Inverse(bindRot[1]) * Vector3.right, line).normalized;
            if (axis.sqrMagnitude < .5f) return;
            Vector3 hipsUp = Vector3.ProjectOnPlane(rot[0] * Quaternion.Inverse(bindRot[0]) * Vector3.up, axis);
            Vector3 chestUp = Vector3.ProjectOnPlane(chest * Quaternion.Inverse(bindRot[1]) * Vector3.up, axis);
            float bend = Mathf.Max(0f, Vector3.SignedAngle(hipsUp, chestUp, axis)), tip = bend * HipShare * own;
            Quaternion over = Quaternion.AngleAxis(tip, axis);
            rot[0] = over * rot[0];
            pos[0] = sockets + over * (pos[0] - sockets); // about the hip joints, so his stride does not change
            for (int thigh = 4; thigh <= 7; thigh += 3)
            {
                Vector3 ankle = pos[thigh + 2];
                Leg(thigh, ankle + ahead * (Mathf.Max(0f, Vector3.Dot(pos[0] - ankle, ahead)) * DrawFoot * drawn), ahead * (.5f * drawn));
            }
            float bent = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 75f, Vector3.Angle(Vector3.up, line)));
            CurveBack(axis, Mathf.Max(ScoopCurl, (bend - tip + Mathf.Lerp(BackArch, BackArchBent, bent)) * own), chest, chestAt);
        }

        float drawn; // how far down he is for a face-off, 0 to 1

        readonly Vector3[] backPos = new Vector3[ToonPlayerModel.BackJoints];
        readonly Quaternion[] backRot = new Quaternion[ToonPlayerModel.BackJoints];

        readonly Vector3[] overPos = new Vector3[Names.Length];
        readonly Quaternion[] overRot = new Quaternion[Names.Length];

        bool LayOver(Athlete a, float body, float legs, float turn)
        {
            Vector3 forward = Vector3.ProjectOnPlane(facing.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) return false;
            Quaternion yaw = Quaternion.LookRotation(forward, Vector3.up);
            yaw *= Quaternion.Euler(0f, turn, 0f);
            Vector3 ground = a.Ground;
            for (int i = 0; i < bones.Length; i++)
            {
                float w = Mathf.SmoothStep(0f, 1f, i < 4 ? body : legs);
                pos[i] = Vector3.Lerp(bones[i].position, ground + yaw * (bindPos[i] + overPos[i] * height), w);
                rot[i] = Quaternion.Slerp(bones[i].rotation, yaw * overRot[i] * bindRot[i], w);
            }
            elbowWeight *= 1f - Mathf.SmoothStep(0f, 1f, body);
            if (body < 1f || legs < 1f) { Leg(4); Leg(7); }
            for (int i = 0; i < bones.Length; i++) bones[i].SetPositionAndRotation(pos[i], rot[i]);
            return true;
        }

        /// <summary>The hips have moved: hang the thigh from them again and bend the knee so the foot stays where it was.</summary>
        void Leg(int thigh) => Leg(thigh, pos[thigh + 2]);

        /// <param name="kneeTo">Which way the knee must point; the longer, the more it counts (1 = only this). Zero = where it was.</param>
        void Leg(int thigh, Vector3 ankle, Vector3 kneeTo = default)
        {
            int shin = thigh + 1, foot = thigh + 2;
            float upper = Vector3.Distance(bindPos[thigh], bindPos[shin]), lower = Vector3.Distance(bindPos[shin], bindPos[foot]);
            Vector3 hip = pos[0] + rot[0] * (Quaternion.Inverse(bindRot[0]) * (bindPos[thigh] - bindPos[0]));
            Vector3 knee0 = pos[shin], ankle0 = pos[foot], line = ankle - hip;
            float d = line.magnitude;
            if (d < .01f) return;
            Vector3 dir = line / d, bend = Vector3.ProjectOnPlane(knee0 - hip, dir), knee;
            if (kneeTo != Vector3.zero) bend = Vector3.Lerp(bend.normalized, Vector3.ProjectOnPlane(kneeTo, dir).normalized, kneeTo.magnitude);
            float cos = (upper * upper + d * d - lower * lower) / (2f * upper * d);
            if (cos >= 1f || bend.sqrMagnitude < 1e-8f) knee = hip + dir * (d * upper / (upper + lower));
            else knee = hip + dir * (upper * cos) + bend.normalized * (upper * Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos)));
            rot[thigh] = Quaternion.FromToRotation(knee0 - pos[thigh], knee - hip) * rot[thigh];
            rot[shin] = Quaternion.FromToRotation(ankle0 - knee0, ankle - knee) * rot[shin];
            pos[thigh] = hip;
            pos[shin] = knee;
            pos[foot] = ankle;
        }
    }
}
