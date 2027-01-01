using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The body of a jump shot, over the running shot (V4.1 Drive), from Christian's footage (2026-12-31). He plants the foot on
    /// the side of his bottom hand, drives the other knee up and turns side-on to the cage, leaning away from it. Then the hips
    /// come round first, the chest whips after them, and the free leg kicks out behind as he folds over toward the cage. He
    /// comes down on the foot he left from. Keyed to the frames of the shot, so 52 is always the ball leaving.
    /// Right-handed: a lefty is the mirror image. Looks only, never moves the player.
    /// </summary>
    internal static class JumpShotPose
    {
        // ---- tuning (see TUNING.md)
        internal const float InSecs = .09f, OutSecs = .3f; // s to get into it from the run, and back into the run once he is down
        internal const float Load = .05f;                  // of his height: how far the hips sink on the planted foot
        internal const float Reach = .3f;                  // m ahead of his hips the foot is planted
        internal const float ReachSecs = .2f;              // s before he lands that the foot starts reaching out for the grass
        internal const float HoldSecs = .08f, LiftSecs = .12f; // s the landing foot stays exactly where it came down, and to hand it to his stride
        internal const float HoldPast = .3f, LiftPast = .45f; // the same in metres he has gone past it: sooner when he is running fast
        internal const float SwingSecs = .2f;              // s for the free leg to come through for the next step
        internal const float Touch = .02f;                 // of his stride: where the foot touches the grass
        const float StickShare = .7f;                      // of his lean after the release, how much the stick goes along with

        internal struct Key
        {
            public float frame;
            public float hips, chest;    // degrees from the cage: where the hips face, and how much more the chest turns than in the running shot (+ = to his stick side)
            public float lean;           // degrees toward the cage
            public Vector3 free, plant;  // ankle from the hip joint, in legs: x = to his stick side, z = to the cage
            public float toes;           // degrees the free foot points
        }

        static readonly Key[] Keys =
        {
            //       frame       hips        chest       lean
            new Key { frame = 0f,  hips = 25f,  chest = 0f,   lean = 0f,   free = new Vector3(.10f, -.80f, -.45f), plant = new Vector3(-.02f, -.97f, .05f), toes = 25f },
            new Key { frame = 24f, hips = 62f,  chest = 8f,   lean = -13f, free = new Vector3(.52f, -.42f, .02f),  plant = new Vector3(.02f, -.97f, -.05f), toes = 30f },
            new Key { frame = 38f, hips = 78f,  chest = 14f,  lean = -18f, free = new Vector3(.60f, -.36f, -.18f), plant = new Vector3(.02f, -.97f, .02f), toes = 30f },
            new Key { frame = 46f, hips = 50f,  chest = 8f,   lean = -2f,  free = new Vector3(.52f, -.48f, -.55f), plant = new Vector3(0f, -.97f, .08f), toes = 35f },
            new Key { frame = 52f, hips = 6f,   chest = 0f,   lean = 20f,  free = new Vector3(.24f, -.45f, -.82f), plant = new Vector3(-.03f, -.95f, .12f), toes = 45f },
            new Key { frame = 60f, hips = -26f, chest = -8f,  lean = 38f,  free = new Vector3(.08f, -.12f, -.96f), plant = new Vector3(-.04f, -.93f, .16f), toes = 50f },
            new Key { frame = 72f, hips = -30f, chest = -6f,  lean = 42f,  free = new Vector3(.05f, -.08f, -.96f), plant = new Vector3(-.04f, -.93f, .10f), toes = 50f },
            new Key { frame = 96f, hips = -8f,  chest = 0f,   lean = 16f,  free = new Vector3(.05f, -.65f, -.65f), plant = new Vector3(-.03f, -.95f, 0f), toes = 30f },
        };

        /// <summary>The pose on this frame of the shot, smooth through the keys.</summary>
        internal static Key At(float frame)
        {
            int b = 1;
            while (b < Keys.Length - 1 && Keys[b].frame < frame) b++;
            int a = b - 1;
            Key p = Keys[a], q = Keys[b], o = Keys[Mathf.Max(0, a - 1)], r = Keys[Mathf.Min(Keys.Length - 1, b + 1)];
            float span = q.frame - p.frame, t = Mathf.Clamp01((frame - p.frame) / span);
            float into = span / Mathf.Max(1f, q.frame - o.frame), outOf = span / Mathf.Max(1f, r.frame - p.frame);
            float t2 = t * t, t3 = t2 * t, h1 = 2f * t3 - 3f * t2 + 1f, h2 = -2f * t3 + 3f * t2, g1 = (t3 - 2f * t2 + t) * into, g2 = (t3 - t2) * outOf;
            float F(float x, float y, float z, float w) => h1 * y + h2 * z + g1 * (z - x) + g2 * (w - y);
            Vector3 V(Vector3 x, Vector3 y, Vector3 z, Vector3 w) => y * h1 + z * h2 + (z - x) * g1 + (w - y) * g2;
            return new Key
            {
                frame = frame, hips = F(o.hips, p.hips, q.hips, r.hips), chest = F(o.chest, p.chest, q.chest, r.chest),
                lean = F(o.lean, p.lean, q.lean, r.lean), toes = F(o.toes, p.toes, q.toes, r.toes),
                free = V(o.free, p.free, q.free, r.free), plant = V(o.plant, p.plant, q.plant, r.plant)
            };
        }

        /// <summary>How much of it shows, this long after he left for it (0 to 1).</summary>
        internal static float Weight(float age, float airSecs) =>
            age < 0f ? 0f : Mathf.SmoothStep(0f, 1f, age / InSecs) * (1f - Mathf.SmoothStep(0f, 1f, (age - airSecs) / OutSecs));

        /// <summary>The follow-through goes over with his body. Nothing before the ball is gone, so the release is where it was.</summary>
        internal static FieldStickV3.Sample Follow(FieldStickV3.Sample s, float frame, float weight)
        {
            float more = Mathf.SmoothStep(0f, 1f, (frame - CarryShootV41.ReleaseFrame) / 10f);
            if (more * weight <= 0f) return s;
            Quaternion over = Quaternion.AngleAxis(At(frame).lean * StickShare * more * weight, Vector3.right);
            Vector3 hips = new Vector3(0f, .8f, 0f);
            Vector3 P(Vector3 p) => hips + over * (p - hips);
            s.pocket = P(s.pocket); s.top = P(s.top); s.guide = P(s.guide);
            s.topElbow = P(s.topElbow); s.guideElbow = P(s.guideElbow); s.topWrist = P(s.topWrist); s.guideWrist = P(s.guideWrist);
            s.shaft = over * s.shaft; s.face = over * s.face; s.topPalm = over * s.topPalm; s.guidePalm = over * s.guidePalm;
            return s;
        }
    }
}
