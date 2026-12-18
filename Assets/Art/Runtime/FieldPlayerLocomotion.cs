using System;
using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>Art-only baked poses from the approved Blender Run and Shuffle actions (V3 default).
    /// Uses the actual athlete velocity; never writes to gameplay transforms or state.</summary>
    internal sealed class FieldPlayerLocomotion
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
            public Clip run, shuffle;
        }
        [Serializable] public sealed class Clip
        {
            public int count;
            public float duration;
            public float[] values;

            public bool Valid()
            {
                if (count < 2 || count > 240 || !(duration > 0f) ||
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
            // Keep older clips selectable for comparisons and as safe fallbacks.
            int preferred = PlayerPrefs.GetInt(VersionPreference, 3);
            if (preferred != 1 && preferred != 2)
            {
                var v3 = LoadVersion(3);
                if (v3 != null) return v3;
            }
            if (preferred != 1)
            {
                var v2 = LoadVersion(2);
                if (v2 != null) return v2;
            }
            return LoadVersion(1);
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
                    d.shuffle != null && d.shuffle.Valid())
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
        readonly Transform[] bones = new Transform[Names.Length];
        readonly Vector3[] bindPos = new Vector3[Names.Length], localPos = new Vector3[Names.Length],
            legacyPos = new Vector3[Names.Length];
        readonly Quaternion[] bindRot = new Quaternion[Names.Length], localRot = new Quaternion[Names.Length],
            legacyRot = new Quaternion[Names.Length];
        float phase, weight, shuffleMix, mirrorMix;
        Vector3 lastPosition;
        bool hasLastPosition;
        public Transform Spine => bones[1];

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
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localPosition = localPos[i];
                bones[i].localRotation = localRot[i];
            }
        }

        // Reflect around the sagittal plane by swapping leg channels and reflecting the
        // position and axial quaternion vector. Torso channels keep their own names.
        static int MirrorBone(int i) => i < 4 ? i : (i < 7 ? i + 3 : i - 3);
        static void Reflect(ref Vector3 p, ref Quaternion q)
        {
            p.x = -p.x;
            q.y = -q.y; q.z = -q.z;
        }

        public void Apply(Athlete a)
        {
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
                phase = weight = 0f;
                return;
            }
            // Preserve knockdowns and optional legacy view.
            if (PlayerPrefs.GetInt(Preference, 1) == 0 || a.Stunned ||
                Vector3.Dot(facing.up, Vector3.up) < .86f)
            {
                weight = 0f;
                return;
            }
            Vector3 forward = Vector3.ProjectOnPlane(facing.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) { weight = 0f; return; }
            Quaternion yaw = Quaternion.LookRotation(forward.normalized, Vector3.up);
            Vector3 v = Quaternion.Inverse(yaw) * worldVelocity;
            float speed = v.magnitude;
            float lateral = Mathf.Abs(v.x) / Mathf.Max(speed, .01f);
            float forwardFraction = v.z / Mathf.Max(speed, .01f);
            float desiredShuffle = a.stance ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, .82f, lateral)) : 0f;
            // No authored backpedal or lateral dodge yet. Forward dash uses the faster
            // V2/V3 run, while other dash poses retain the previous gameplay-driven fallback.
            float runEligible = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.05f, .5f, forwardFraction));
            bool forwardBurst = data.version >= 2 && !a.stance && forwardFraction > .55f;
            float target = a.Dashing && !forwardBurst ? 0f : Mathf.InverseLerp(.15f, 1.8f, speed) *
                Mathf.Max(runEligible, desiredShuffle);
            weight = Mathf.MoveTowards(weight, target, dt * 7f);
            shuffleMix = Mathf.MoveTowards(shuffleMix, desiredShuffle, dt * 9f);
            if (Mathf.Abs(v.x) > .25f)
                mirrorMix = Mathf.MoveTowards(mirrorMix, v.x * side < 0f ? 1f : 0f, dt * 9f);
            if (weight <= .001f) return;

            float duration = Mathf.Lerp(data.run.duration, data.shuffle.duration, shuffleMix);
            float nominal = Mathf.Lerp(7.8f, 5.9f, shuffleMix);
            // V2/V3 play their authored cadence at nominal field speed. Cap forward burst
            // cadence to avoid cartoon windmilling at the short dash's arcade speed.
            float maxRate = data.version >= 2 ? 1.3f : 1.7f;
            phase = Mathf.Repeat(phase + dt / duration * Mathf.Clamp(speed / nominal, 0f, maxRate), 1f);

            // Capture the complete procedural pose before changing any parent. At full weight
            // use the flat body heading and ground origin: do not double-apply legacy bob/lean.
            for (int i = 0; i < bones.Length; i++)
            {
                legacyPos[i] = bones[i].position;
                legacyRot[i] = bones[i].rotation;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                data.run.Sample(phase, i, out var rp, out var rq);
                data.shuffle.Sample(phase, i, out var sp, out var sq);
                if (mirrorMix > 0f)
                {
                    data.shuffle.Sample(phase, MirrorBone(i), out var mp, out var mq);
                    Reflect(ref mp, ref mq);
                    sp = Vector3.Lerp(sp, mp, mirrorMix); sq = Quaternion.Slerp(sq, mq, mirrorMix);
                }
                Vector3 offset = Vector3.Lerp(rp, sp, shuffleMix);
                Quaternion delta = Quaternion.Slerp(rq, sq, shuffleMix);
                if (side < 0f) Reflect(ref offset, ref delta);
                Vector3 pos = a.transform.position + yaw * (bindPos[i] + offset * height);
                Quaternion rot = yaw * delta * bindRot[i];
                bones[i].SetPositionAndRotation(Vector3.Lerp(legacyPos[i], pos, weight),
                    Quaternion.Slerp(legacyRot[i], rot, weight));
            }
        }
    }
}
