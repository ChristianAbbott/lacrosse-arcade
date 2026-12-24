using System;
using UnityEngine;

namespace Crosse
{
    /// <summary>Approved field-stick references. The caller owns the clip, clock, stick and ball.
    /// Positions are metres from the player root in level facing space. No root motion.</summary>
    [DisallowMultipleComponent]
    public sealed class FieldStickV3 : MonoBehaviour
    {
        public enum Move { Cradle, Sprint, Feed, Quick, Full }
        public struct Sample
        {
            public Vector3 pocket, shaft, face, top, guide, topElbow, guideElbow;
            public Vector3 topWrist, guideWrist, topPalm, guidePalm;
            public bool freeGuide, rightHanded;
            public bool handBack; // the free hand is on its way back to the shaft for a shot
        }

        [Serializable] sealed class Clip
        {
            public string name = "";
            public int count = 0, release = -1;
            public float[] values = Array.Empty<float>();
        }
        [Serializable] sealed class Library
        {
            public int version = 0, fps = 0;
            public Clip[] clips = Array.Empty<Clip>();
        }
        const int Width = 33;
        Library library;
        bool tried;
        Sample current;
        int submitted = -1;

        bool Load()
        {
            if (tried) return library != null;
            tried = true;
            var asset = Resources.Load<TextAsset>("Art/FieldStickV3");
            if (asset == null) return false;
            Library data;
            try { data = JsonUtility.FromJson<Library>(asset.text); }
            catch (ArgumentException) { return false; }
            if (data == null || data.version != 3 || data.fps != 60 || data.clips == null ||
                data.clips.Length != 5) return false;
            for (int i = 0; i < data.clips.Length; i++)
            {
                var c = data.clips[i];
                if (c == null || c.name != ((Move)i).ToString() || c.count < 2 || c.count > 240 ||
                    c.values == null || c.values.Length != Width * c.count || c.release >= c.count ||
                    (i < 3 ? c.release != -1 : c.release < 0)) return false;
                foreach (float x in c.values) if (float.IsInfinity(x) || float.IsNaN(x)) return false;
            }
            library = data;
            return true;
        }

        /// <summary>Fractional source frames at 60 Hz. Carries loop, shots clamp.
        /// A sample alone never moves the player. Shot release markers are 22 and 52.</summary>
        public bool TrySample(Move move, float frame, bool rightHanded, out Sample pose)
        {
            pose = default;
            if ((uint)move > (uint)Move.Full || (float.IsInfinity(frame) || float.IsNaN(frame)) || !Load()) return false;
            var clip = library.clips[(int)move];
            bool loop = clip.release < 0;
            frame = loop ? Mathf.Repeat(frame, clip.count) : Mathf.Clamp(frame, 0, clip.count - 1);
            int a = Mathf.Min(clip.count - 1, Mathf.FloorToInt(frame));
            int b = a + 1 < clip.count ? a + 1 : loop ? 0 : a;
            float t = frame - a;
            Vector3 Read(int sample, int channel)
            {
                var v = clip.values;
                int j = Width * sample + 3 * channel;
                return new Vector3(rightHanded ? v[j] : -v[j], v[j+1], v[j+2]);
            }
            Vector3 At(int channel) => Vector3.Lerp(Read(a, channel), Read(b, channel), t);
            pose = new Sample {
                pocket = At(0), shaft = At(1).normalized, face = At(2).normalized,
                top = At(3), guide = At(4), topElbow = At(5), guideElbow = At(6),
                topWrist = At(7), guideWrist = At(8), topPalm = At(9).normalized,
                guidePalm = At(10).normalized, freeGuide = move == Move.Sprint,
                rightHanded = rightHanded
            };
            return true;
        }

        /// <summary>Call before the visual LateUpdate, after choosing a matching gameplay pose.
        /// No submission on a frame restores both live grips. No persistent state transition.</summary>
        public void Present(Sample pose)
        {
            current = pose;
            submitted = Time.frameCount;
        }

        internal bool ReadThisFrame(bool right, out Sample pose)
        {
            pose = current;
            return isActiveAndEnabled && submitted == Time.frameCount && pose.rightHanded == right;
        }
    }
}
