using System;
using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    // Optional visual command receiver. Gameplay installs one on the goalie Athlete.
    // Never moves the stick, pocket, ball, facing transform or physical root.
    [DisallowMultipleComponent]
    public sealed class GoalieSaveV1 : MonoBehaviour
    {
        public enum Save { Low, FiveHole, Bounce, Rise, HighStick, HighOff, HipStick, HipOff, LowOff }
        public enum Result { Catch, Deflection, Miss }
        public const string Preference = "LacrosseGoalieSavesV1";
        internal Save kind;
        internal int side, serial;
        internal float start, duration, depth, blend, delay;
        float ended;
        Result result;
        bool active, resolved;

        public bool Available => isActiveAndEnabled && PlayerPrefs.GetInt(Preference, 1) != 0;
        internal float Age => Time.time - start;
        internal float SinceHit => Age - duration;
        internal float Speed => !resolved ? 1f : result == Result.Catch ? 1.45f :
            result == Result.Deflection ? 1.18f : .83f;
        internal float Tail(float seconds)
        {
            if (!resolved || seconds <= ended) return seconds;
            return ended + (seconds - ended) * Speed;
        }
        internal bool Playing => active && Available && Tail(SinceHit) < .92f;
        static float Smooth(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
        float carriedLow, carriedStep;
        float Carry => 1f - Smooth((Age - delay) / blend);
        float Load(float release)
        {
            if (SinceHit >= 0) return 1f - Smooth((Tail(SinceHit) - .055f) / release);
            return Smooth((Age - delay) / Mathf.Max(.001f, duration - delay));
        }
        // Presentation diagnostics only. A bad skip belongs to the original shot.
        public float LowLoad => !Playing ? 0f : Mathf.Max(carriedLow * Carry,
            IsHigh(kind) ? 0f :
            (kind == Save.HipStick || kind == Save.HipOff) ? .45f * depth * Load(.30f) :
            kind == Save.Bounce ?
            depth * Smooth(Age / (.75f * duration)) * (1f - Smooth((Age / duration - .75f) / .25f)) :
            depth * Load(kind == Save.FiveHole ? .42f : .35f));
        static bool IsHigh(Save k) => k == Save.Rise || k == Save.HighStick || k == Save.HighOff;
        public float LateralLoad => !Playing ? 0f : Mathf.Lerp(
            side * depth * Load(.51f) * (kind == Save.FiveHole ? 0f : kind == Save.Rise ? .25f : 1f),
            carriedStep, Carry);

        // Call once per committed shot, with time remaining until predicted interception.
        // -1 means goalie's physical left, +1 right. For five-hole, choose closing leg.
        public void Begin(Save save, int direction, float secondsToContact, float commitment = 1f)
        {
            if (!Available || (uint)save > (uint)Save.LowOff || float.IsNaN(secondsToContact) ||
                float.IsInfinity(secondsToContact) || float.IsNaN(commitment)) return;
            float low = LowLoad, step = LateralLoad;
            side = direction < 0 ? -1 : 1;
            float opposite = Mathf.Max(0f, -side * step);
            carriedLow = low; carriedStep = step;
            float effort = Mathf.Clamp01((IsHigh(save) ? low : 0f) + .45f * opposite);
            start = Time.time; kind = save;
            duration = Mathf.Max(.02f, secondsToContact);
            // Use the existing flight window. Never delay the game event or change its result.
            delay = Mathf.Min(.12f * effort, duration * .55f);
            blend = .075f + .105f * effort;
            depth = Mathf.Clamp01(commitment);
            active = true; resolved = false; serial++;
        }
        public void Finish(Result outcome)
        {
            if (!active || resolved) return;
            result = outcome; resolved = true;
            // Re-time recovery only, preserving the current sample on late notifications.
            ended = Mathf.Max(0f, SinceHit);
        }
        public void Cancel() { active = false; }
        void OnDisable() => Cancel();
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class GoaliePoseV1
    {
        const int N = 10, Last = 64;
        static readonly string[] Names = { "Pelvis", "Spine", "Neck", "Head",
            "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R" };
        [Serializable] sealed class Library { public int version; public string[] bones; public Clip[] clips; }
        [Serializable] sealed class Clip { public int contact; public float[] values; }
        static Library library, highHip, lowOff;

        static bool Load()
        {
            if (library != null) return true;
            if (!Read("Art/GoalieSavesV1", 4, out library)) return false;
            Read("Art/HighHip", 4, out highHip);
            Read("Art/GoalieLowOff", 1, out lowOff);
            return true;
        }

        static bool Read(string path, int clips, out Library data)
        {
            data = null;
            var asset = Resources.Load<TextAsset>(path);
            if (asset == null) return false;
            Library d;
            try { d = JsonUtility.FromJson<Library>(asset.text); }
            catch (ArgumentException) { return false; }
            if (d == null || d.version != 1 || d.bones == null || d.bones.Length != N ||
                d.clips == null || d.clips.Length != clips) return false;
            for (int i = 0; i < N; i++) if (d.bones[i] != Names[i]) return false;
            foreach (var c in d.clips)
            {
                if (c == null || c.contact < 1 || c.contact >= Last ||
                    c.values == null || c.values.Length != (Last + 1) * N * 7) return false;
                foreach (float x in c.values) if (float.IsNaN(x) || float.IsInfinity(x)) return false;
            }
            data = d;
            return true;
        }
        readonly Transform[] bones = new Transform[N];
        readonly Vector3[] bind = new Vector3[N], rest = new Vector3[N], current = new Vector3[N],
            from = new Vector3[N], legacy = new Vector3[N];
        readonly Quaternion[] bindQ = new Quaternion[N], restQ = new Quaternion[N],
            currentQ = new Quaternion[N], fromQ = new Quaternion[N], legacyQ = new Quaternion[N];
        readonly Transform facing;
        readonly bool flipped;
        readonly float height;
        GoalieSaveV1 command;
        int serial;
        bool applied;
        public Transform Spine => bones[1];
        public bool Saving => applied; // a save clip has his legs

        public static GoaliePoseV1 Bind(Dictionary<string, Transform> nodes, Transform face, bool right, float h)
        {
            foreach (string n in Names) if (!nodes.TryGetValue(n, out var b) || b == null) return null;
            return Load() ? new GoaliePoseV1(nodes, face, right, h) : null;
        }
        GoaliePoseV1(Dictionary<string, Transform> nodes, Transform face, bool right, float h)
        {
            facing = face; flipped = !right; height = h;
            for (int i = 0; i < N; i++)
            {
                var b = bones[i] = nodes[Names[i]];
                rest[i] = b.localPosition; restQ[i] = b.localRotation;
                bind[i] = face.InverseTransformPoint(b.position);
                bindQ[i] = Quaternion.Inverse(face.rotation) * b.rotation;
            }
        }
        public void Reset()
        {
            if (!applied) return;
            for (int i = 0; i < N; i++) bones[i].SetLocalPositionAndRotation(rest[i], restQ[i]);
        }
        static Vector3 P(float[] v, int i) => new Vector3(v[i],v[i+1],v[i+2]);
        static Quaternion Q(float[] v, int i) => new Quaternion(v[i+3],v[i+4],v[i+5],v[i+6]);
        public void Apply(Athlete a)
        {
            if (command == null) { command = a.GetComponent<GoalieSaveV1>(); serial = -1; }
            var s = command;
            Vector3 forward = Vector3.ProjectOnPlane(facing.forward, Vector3.up);
            if (s == null || !s.Playing || !a.hasStick || forward.sqrMagnitude < .0001f)
            {
                applied = false; serial = -1; return;
            }
            Quaternion yaw = Quaternion.LookRotation(forward), inv = Quaternion.Inverse(yaw);
            Vector3 origin = a.transform.position;
            int index = (int)s.kind;
            var set = index < 4 ? library : index < 8 ? highHip : lowOff;
            if (set == null) { applied = false; serial = -1; return; }
            var c = set.clips[index % 4];
            float hit = s.SinceHit;
            float frame = hit < 0 ? c.contact * Mathf.Clamp01((s.Age - s.delay) / (s.duration - s.delay))
                : c.contact + 50f * s.Tail(hit);
            if (frame >= Last) { applied = false; serial = -1; return; }
            int k = Mathf.FloorToInt(frame);
            float t = frame - k;
            float mix = Mathf.SmoothStep(0, 1, (s.Age - s.delay) / s.blend);
            float weight = s.depth * Mathf.SmoothStep(0, 1, (Last - frame) / 13f);
            // Right-handed source moves to physical right (+X) on off-stick saves.
            bool sourcePositive = s.kind == GoalieSaveV1.Save.HighOff || s.kind == GoalieSaveV1.Save.HipOff || s.kind == GoalieSaveV1.Save.LowOff;
            bool reflect = (s.side > 0) != sourcePositive;
            bool mirror = reflect != flipped;
            for (int i = 0; i < N; i++)
            {
                legacy[i] = inv * (bones[i].position - origin);
                legacyQ[i] = inv * bones[i].rotation;
                if (serial != s.serial)
                {
                    from[i] = applied ? current[i] : legacy[i];
                    fromQ[i] = applied ? currentQ[i] : legacyQ[i];
                }
            }
            for (int i = 0; i < N; i++)
            {
                int channel = mirror && i >= 4 ? (i < 7 ? i + 3 : i - 3) : i;
                int j = (k*N + channel)*7;
                var v = c.values;
                Vector3 p = Vector3.Lerp(P(v,j), P(v,j+N*7), t);
                Quaternion q = Quaternion.Slerp(Q(v,j), Q(v,j+N*7), t);
                if (reflect) { p.x = -p.x; q.y = -q.y; q.z = -q.z; }
                var target = Vector3.Lerp(legacy[i], bind[i] + p*height, weight);
                var targetQ = Quaternion.Slerp(legacyQ[i], q*bindQ[i], weight);
                current[i] = Vector3.Lerp(from[i], target, mix);
                currentQ[i] = Quaternion.Slerp(fromQ[i], targetQ, mix);
                bones[i].SetPositionAndRotation(origin + yaw*current[i], yaw*currentQ[i]);
            }
            applied = true; serial = s.serial;
        }
    }
}
