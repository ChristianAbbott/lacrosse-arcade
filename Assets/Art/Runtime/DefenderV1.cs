using System;
using UnityEngine;

namespace Crosse
{
    /// <summary>In-place visual poses. The caller owns the clock, transitions and live stick.
    /// Load once for the team. Sampling never submits a pose or resolves a check.</summary>
    public sealed class DefenderV1
    {
        public enum Move
        {
            Guard, Close, ShuffleRight, ShuffleLeft, DropRight, DropLeft,
            Raise, Deny, Lower, Bump, Poke, Lift, SlapIn, SlapOut, Trail
        }
        public const int Fps = 60;
        const int StickWidth = 33, BodyWidth = 70;

        [Serializable] sealed class Entry
        {
            public string name = "";
            public int count = 0, contact = -1;
            public bool loop = false;
            public float[] stick = Array.Empty<float>(), body = Array.Empty<float>();
        }

        [Serializable] sealed class Data
        {
            public int version = 0, fps = 0;
            public Entry[] clips = Array.Empty<Entry>();
            public string[] bones = Array.Empty<string>();
        }

        readonly Entry[] clips;
        DefenderV1(Data d) { clips = d.clips; }

        static bool Valid(float[] values, int length)
        {
            if (values == null || values.Length != length) return false;
            foreach (float x in values) if (float.IsNaN(x) || float.IsInfinity(x)) return false;
            return true;
        }

        public static DefenderV1 Load()
        {
            var asset = Resources.Load<TextAsset>("Art/DefenderV1");
            if (asset == null) return null;
            Data d;
            try { d = JsonUtility.FromJson<Data>(asset.text); }
            catch (ArgumentException) { return null; }
            if (d == null || d.version != 1 || d.fps != Fps || d.clips == null ||
                d.clips.Length != (int)Move.Trail + 1 || d.bones == null || string.Join(",", d.bones) !=
                "Pelvis,Spine,Neck,Head,Thigh_L,Shin_L,Foot_L,Thigh_R,Shin_R,Foot_R") return null;
            for (int i = 0; i < d.clips.Length; ++i)
            {
                var c = d.clips[i];
                if (c == null || c.name != ((Move)i).ToString() || c.count < 2 || c.count > 240 ||
                    c.contact < -1 || c.contact >= c.count || !Valid(c.stick, c.count * StickWidth) ||
                    !Valid(c.body, c.count * BodyWidth)) return null;
            }
            return new DefenderV1(d);
        }

        public int Count(Move move) => clips[(int)move].count;
        public bool Loops(Move move) => clips[(int)move].loop;
        /// <summary>Zero-based visual contact cue, or -1. Has no effect on live timing.</summary>
        public int Contact(Move move) => clips[(int)move].contact;

        // Footwork names refer to the player's direction regardless of grip.
        Entry Locate(Move move, float frame, bool right, out int a, out int b, out float t)
        {
            if (!right)
            {
                switch (move)
                {
                    case Move.DropRight: move = Move.DropLeft; break;
                    case Move.DropLeft: move = Move.DropRight; break;
                    case Move.ShuffleRight: move = Move.ShuffleLeft; break;
                    case Move.ShuffleLeft: move = Move.ShuffleRight; break;
                }
            }
            Entry c = clips[(int)move];
            frame = c.loop ? Mathf.Repeat(frame, c.count) : Mathf.Clamp(frame, 0f, c.count - 1);
            a = Mathf.Min(c.count - 1, Mathf.FloorToInt(frame));
            b = a + 1 < c.count ? a + 1 : c.loop ? 0 : a;
            t = frame - a;
            return c;
        }

        /// <summary>Fractional source frame. Level facing space, metres, +Z forward.</summary>
        public FieldStickV3.Sample Stick(Move move, float frame, bool right)
        {
            var v = Locate(move, frame, right, out int a, out int b, out float t).stick;
            Vector3 Read(int sample, int channel)
            {
                int j = sample * StickWidth + channel * 3;
                return new Vector3(right ? v[j] : -v[j], v[j + 1], v[j + 2]);
            }
            Vector3 At(int channel) => Vector3.Lerp(Read(a, channel), Read(b, channel), t);
            // Reconstruct both hands from one rigid shaft even between samples.
            Vector3 guide = At(4), shaft = At(1).normalized;
            float Depth(int k) => Mathf.Lerp(Vector3.Dot(Read(a, k) - Read(a, 4), Read(a, 1)),
                Vector3.Dot(Read(b, k) - Read(b, 4), Read(b, 1)), t);
            Vector3 face = Vector3.ProjectOnPlane(At(2), shaft).normalized;
            // The mesh pocket is offset slightly behind the shaft centreline.
            float setback = Mathf.Lerp(Vector3.Dot(Read(a, 4) - Read(a, 0), Read(a, 2)),
                Vector3.Dot(Read(b, 4) - Read(b, 0), Read(b, 2)), t);
            return new FieldStickV3.Sample
            {
                guide = guide, shaft = shaft, face = face,
                pocket = guide + shaft * Depth(0) - face * setback,
                top = guide + shaft * Depth(3), rightHanded = right,
                topElbow = At(5), guideElbow = At(6), topWrist = At(7), guideWrist = At(8),
                topPalm = Vector3.ProjectOnPlane(At(9), shaft).normalized,
                guidePalm = Vector3.ProjectOnPlane(At(10), shaft).normalized
            };
        }

        /// <summary>Full rest-relative V4.1 body channels, in fractions of height.
        /// Pass the same sourceSide as the field locomotion driver.</summary>
        public void Body(Move move, float frame, bool right, int bone, float sourceSide, out Vector3 p, out Quaternion q)
        {
            if ((uint)bone >= 10) throw new ArgumentOutOfRangeException(nameof(bone));
            var v = Locate(move, frame, right, out int a, out int b, out float t).body;
            if (!right && bone > 3) bone = bone < 7 ? bone + 3 : bone - 3;
            int i = a * BodyWidth + bone * 7, j = b * BodyWidth + bone * 7;
            p = Vector3.Lerp(new Vector3(v[i], v[i+1], v[i+2]), new Vector3(v[j], v[j+1], v[j+2]), t);
            q = Quaternion.Slerp(new Quaternion(v[i+3], v[i+4], v[i+5], v[i+6]),
                new Quaternion(v[j+3], v[j+4], v[j+5], v[j+6]), t);
            bool mirror = !right;
            if ((sourceSide < 0f) != mirror) { p.x = -p.x; q.y = -q.y; q.z = -q.z; }
        }
    }
}
