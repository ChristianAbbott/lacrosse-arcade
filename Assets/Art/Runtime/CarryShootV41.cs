using System;
using UnityEngine;

namespace Crosse
{
    /// <summary>The approved V4.1 carries and shots: stick, arms and body on one 60 Hz timeline. The game owns the
    /// clocks and the weights and submits one Mix a frame; the body driver reads it back. Poses are metres in a level player
    /// frame, +Z forward, authored right-handed and reflected for a lefty. Never moves the player, the stick or the ball.</summary>
    [DisallowMultipleComponent]
    public sealed class CarryShootV41 : MonoBehaviour
    {
        public enum Clip { Idle, Run, High, Sprint, Drive, Plant }
        public const int Clips = 6, Carries = 4;
        /// <summary>The frame of both shots on which the ball leaves the pocket.</summary>
        public const float ReleaseFrame = 52f;
        const int StickWidth = 33, Bones = 10, BodyWidth = 70;

        /// <summary>What the player is doing this frame. Carry weights add up to one.</summary>
        public struct Mix
        {
            public float idle, run, high, sprint;
            public float carryBody;     // how much of the carry's body shows
            public float shot, plant;   // how much of the shot shows; 1 = feet set, 0 = on the run
            public float shotFrame, idleTime, step;
            public float still;         // 1 = standing, so the authored feet of the idle carry apply
            public float pass;          // after a pass: 0 = the release, 1 = the head stopped after the ball
            public float hand;          // 1 right-handed, -1 left-handed, between while the stick changes sides

            public float Carry(int i) => i == 0 ? idle : i == 1 ? run : i == 2 ? high : sprint;
        }

        [Serializable] internal sealed class Entry
        {
            public string name = "";
            public int count = 0, release = -1;
            public bool loop = false;
            public string over = "";
            public float[] stick = Array.Empty<float>(), body = Array.Empty<float>();
        }
        [Serializable] internal sealed class Library
        {
            public int version = 0, fps = 0;
            public Entry[] clips = Array.Empty<Entry>();
        }

        /// <summary>Null if the asset is missing or not what this code expects; the earlier studies are used then.</summary>
        internal static Library Load()
        {
            var asset = Resources.Load<TextAsset>("Art/CarryShootV41");
            if (asset == null) return null;
            Library d;
            try { d = JsonUtility.FromJson<Library>(asset.text); }
            catch (ArgumentException) { return null; }
            if (d == null || d.version != 41 || d.fps != 60 || d.clips == null || d.clips.Length != Clips) return null;
            for (int i = 0; i < Clips; i++)
            {
                var c = d.clips[i];
                if (c == null || c.name != ((Clip)i).ToString() || c.count < 2 || c.count > 240 || c.loop != i < Carries ||
                    c.stick == null || c.stick.Length != c.count * StickWidth || c.body == null ||
                    c.body.Length != c.count * BodyWidth || (i >= Carries && c.release != (int)ReleaseFrame)) return null;
                foreach (float x in c.stick) if (float.IsNaN(x) || float.IsInfinity(x)) return null;
                foreach (float x in c.body) if (float.IsNaN(x) || float.IsInfinity(x)) return null;
            }
            return d;
        }

        internal Library library;
        /// <summary>Where the feet are in their step, 0 to 1. Written by the body driver, which counts ground covered.</summary>
        public float Step { get; internal set; }

        Mix current;
        int submitted = -1;

        /// <summary>Once a frame, before the visual LateUpdate.</summary>
        public void Submit(in Mix mix) { current = mix; submitted = Time.frameCount; }

        internal bool ReadThisFrame(out Mix mix)
        {
            mix = current;
            return library != null && submitted == Time.frameCount && isActiveAndEnabled;
        }

        static void Locate(Entry c, float frame, out int a, out int b, out float t)
        {
            frame = c.loop ? Mathf.Repeat(frame, c.count) : Mathf.Clamp(frame, 0f, c.count - 1);
            a = Mathf.Min(c.count - 1, Mathf.FloorToInt(frame));
            b = a + 1 < c.count ? a + 1 : c.loop ? 0 : a;
            t = frame - a;
        }

        /// <summary>The frame a clip is on for this mix.</summary>
        float FrameOf(in Mix m, int clip, bool left)
        {
            if (clip == 0) return m.idleTime * 60f;
            if (clip >= Carries) return m.shotFrame;
            // the moving carries keep time with the feet; a lefty's cradle is the mirror image, half a cycle on
            return (m.step + (left ? .5f : 0f)) * library.clips[clip].count;
        }

        // ---------------------------------------------------------------- stick and arms

        struct Pose
        {
            public Vector3 pocket, topElbow, guideElbow, topWrist, guideWrist, topPalm, guidePalm, guide;
            public Quaternion turn;             // z along the shaft, y the way the open face looks
            public float topDepth, guideDepth;  // how far down the shaft each hand holds
        }

        Pose At(int clip, float frame)
        {
            var c = library.clips[clip];
            Locate(c, frame, out int a, out int b, out float t);
            Vector3 Read(int i, int ch)
            {
                int j = i * StickWidth + ch * 3;
                return new Vector3(c.stick[j], c.stick[j + 1], c.stick[j + 2]);
            }
            Vector3 V(int ch) => Vector3.Lerp(Read(a, ch), Read(b, ch), t);
            var p = new Pose
            {
                pocket = V(0), guide = V(4), topElbow = V(5), guideElbow = V(6), topWrist = V(7), guideWrist = V(8),
                topPalm = V(9), guidePalm = V(10),
                turn = Quaternion.Slerp(Quaternion.LookRotation(Read(a, 1), Read(a, 2)), Quaternion.LookRotation(Read(b, 1), Read(b, 2)), t)
            };
            Vector3 shaft = p.turn * Vector3.forward;
            p.topDepth = Vector3.Dot(p.pocket - V(3), shaft);
            p.guideDepth = clip == (int)Clip.Sprint ? BottomHand : Vector3.Dot(p.pocket - p.guide, shaft);
            return p;
        }

        const float BottomHand = 1.033f; // pocket to the bottom hand in every two-handed clip

        static Pose Lerp(in Pose x, in Pose y, float t) => new Pose
        {
            pocket = Vector3.Lerp(x.pocket, y.pocket, t), guide = Vector3.Lerp(x.guide, y.guide, t),
            topElbow = Vector3.Lerp(x.topElbow, y.topElbow, t), guideElbow = Vector3.Lerp(x.guideElbow, y.guideElbow, t),
            topWrist = Vector3.Lerp(x.topWrist, y.topWrist, t), guideWrist = Vector3.Lerp(x.guideWrist, y.guideWrist, t),
            topPalm = Vector3.Lerp(x.topPalm, y.topPalm, t), guidePalm = Vector3.Lerp(x.guidePalm, y.guidePalm, t),
            turn = Quaternion.Slerp(x.turn, y.turn, t),
            topDepth = Mathf.Lerp(x.topDepth, y.topDepth, t), guideDepth = Mathf.Lerp(x.guideDepth, y.guideDepth, t)
        };

        // ---- where a pass finishes (see TUNING.md): metres in front of him, right-handed
        static readonly Vector3 PassButt = new Vector3(-.13f, .80f, .42f), PassWay = new Vector3(.42f, .36f, .83f);
        static readonly Vector3 PassTopElbow = new Vector3(.27f, 1.03f, .42f), PassLowElbow = new Vector3(-.38f, .93f, .16f);
        const float PassTopDepth = .5f;

        /// <summary>The end of a pass: the top hand has pushed out after the ball and the bottom hand has pulled the butt end
        /// back to his other hip. The shot's own finish swings right across him, which is far too much for a pass.</summary>
        static Pose PassFinish(in Pose from)
        {
            Vector3 way = PassWay.normalized, was = from.turn * Vector3.forward;
            Quaternion by = Quaternion.FromToRotation(was, way);
            var p = from;
            p.turn = by * from.turn;
            p.topDepth = PassTopDepth; p.guideDepth = BottomHand;
            p.pocket = PassButt + way * BottomHand;
            p.guide = PassButt;
            p.topElbow = PassTopElbow; p.guideElbow = PassLowElbow;
            Vector3 top = p.pocket - way * PassTopDepth;
            p.topWrist = top + (PassTopElbow - top).normalized * .15f;
            p.guideWrist = PassButt + (PassLowElbow - PassButt).normalized * .15f;
            p.topPalm = by * from.topPalm; p.guidePalm = by * from.guidePalm;
            return p;
        }

        /// <summary>The stick and hands for this mix, in right-handed terms.</summary>
        public FieldStickV3.Sample StickPose(in Mix m)
        {
            Pose p = default;
            float sum = 0f, left = Mathf.Clamp01((1f - m.hand) * .5f);
            if (m.shot < 1f)
                for (int i = 0; i < Carries; i++)
                {
                    float w = m.Carry(i);
                    if (w <= .0001f) continue;
                    sum += w;
                    Pose q = At(i, FrameOf(m, i, left >= 1f));
                    if (left > 0f && left < 1f) q = Lerp(q, At(i, FrameOf(m, i, true)), left); // changing hands
                    p = sum <= w ? q : Lerp(p, q, w / sum);
                }
            if (m.shot > 0f || sum <= 0f)
            {
                float frame = m.pass > 0f ? Mathf.Min(m.shotFrame, ReleaseFrame) : m.shotFrame;
                Pose s = At((int)Clip.Drive, frame);
                if (m.plant > 0f) s = Lerp(s, At((int)Clip.Plant, frame), m.plant);
                if (m.pass > 0f) s = Lerp(s, PassFinish(s), m.pass);
                p = sum <= 0f ? s : Lerp(p, s, m.shot);
            }
            Vector3 shaft = p.turn * Vector3.forward;
            // the bottom hand comes off only for the sprint, and slides back to the shaft in a wind-up
            float off = Mathf.SmoothStep(0f, 1f, m.sprint * (1f - m.shot));
            Vector3 grip = p.pocket - shaft * p.guideDepth;
            // on its way between the stick and the running arm the hand goes round the hip, not through it
            Vector3 round = new Vector3(-.08f, 0f, .05f) * (4f * off * (1f - off));
            return new FieldStickV3.Sample
            {
                pocket = p.pocket, shaft = shaft, face = p.turn * Vector3.up,
                top = p.pocket - shaft * p.topDepth, guide = off > 0f ? Vector3.Lerp(grip, p.guide, off) + round : grip,
                topElbow = p.topElbow, guideElbow = p.guideElbow + round, topWrist = p.topWrist, guideWrist = p.guideWrist + round,
                topPalm = p.topPalm.normalized, guidePalm = p.guidePalm.normalized,
                freeGuide = off > .02f, handBack = m.shot > 0f, rightHanded = true
            };
        }

        public static FieldStickV3.Sample Mirror(FieldStickV3.Sample s)
        {
            Vector3 X(Vector3 v) => new Vector3(-v.x, v.y, v.z);
            s.pocket = X(s.pocket); s.shaft = X(s.shaft); s.face = X(s.face); s.top = X(s.top); s.guide = X(s.guide);
            s.topElbow = X(s.topElbow); s.guideElbow = X(s.guideElbow); s.topWrist = X(s.topWrist);
            s.guideWrist = X(s.guideWrist); s.topPalm = X(s.topPalm); s.guidePalm = X(s.guidePalm);
            s.rightHanded = !s.rightHanded;
            return s;
        }

        // ---------------------------------------------------------------- body

        /// <summary>One bone of one clip: offset (share of body height) and turn, from rest for Idle and Plant and from the
        /// V7 cycle for the moving clips. sourceSide is -1 when the rig's R bones are on the player's left.</summary>
        internal void Body(in Mix m, Clip clip, int bone, float sourceSide, out Vector3 p, out Quaternion q)
        {
            float left = Mathf.Clamp01((1f - m.hand) * .5f);
            p = Vector3.zero; q = Quaternion.identity;
            if (left < 1f) Read((int)clip, FrameOf(m, (int)clip, false), bone, sourceSide, false, out p, out q);
            if (left <= 0f) return;
            Read((int)clip, FrameOf(m, (int)clip, true), bone, sourceSide, true, out var lp, out var lq);
            if (left >= 1f) { p = lp; q = lq; return; }
            p = Vector3.Lerp(p, lp, left);
            q = Quaternion.Slerp(q, lq, left);
        }

        void Read(int clip, float frame, int bone, float sourceSide, bool left, out Vector3 p, out Quaternion q)
        {
            var c = library.clips[clip];
            if (left && bone > 3) bone = bone < 7 ? bone + 3 : bone - 3; // legs trade places in the mirror
            Locate(c, frame, out int a, out int b, out float t);
            var v = c.body;
            int i = a * BodyWidth + bone * 7, j = b * BodyWidth + bone * 7;
            p = Vector3.Lerp(new Vector3(v[i], v[i+1], v[i+2]), new Vector3(v[j], v[j+1], v[j+2]), t);
            q = Quaternion.Slerp(new Quaternion(v[i+3], v[i+4], v[i+5], v[i+6]), new Quaternion(v[j+3], v[j+4], v[j+5], v[j+6]), t);
            if (sourceSide < 0f != left) { p.x = -p.x; q.y = -q.y; q.z = -q.z; }
        }
    }
}
