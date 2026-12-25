using UnityEngine;

namespace Crosse
{
    /// <summary>One player's way of running. Each man gets his own mix when he is made, and it drifts a little while he runs, so a
    /// line of players never moves in step. Looks only: speed, turning and stamina do not read it.</summary>
    internal sealed class RunStyle
    {
        // ---- tuning (see TUNING.md): the most any player differs from the authored run, either way
        const float StrideSpread = .09f;     // share of the stride
        const float LeanSpread = 4f;         // degrees forward or upright
        const float TiltSpread = 1.5f;       // degrees to one side
        const float ShoulderSpread = 5f;     // degrees of extra shoulder swing
        const float BounceSpread = .014f;    // metres
        const float LookSecs = 1.1f, LookGap = 2.6f; // a look for the ball, and the time between two of them, on average

        readonly float stride, lean, tilt, shoulders, bounce, seed;
        public readonly float firstFoot;     // where his first step starts: right foot or left
        float clock, lookEnds, lookNext;

        RunStyle()
        {
            stride = Random.Range(-1f, 1f); lean = Random.Range(-1f, 1f); tilt = Random.Range(-1f, 1f);
            shoulders = Random.Range(-.4f, 1f); bounce = Random.Range(-.5f, 1f); seed = Random.Range(1f, 900f);
            firstFoot = Random.value < .5f ? 0f : .5f;
            clock = 0f; lookNext = Random.Range(0f, LookGap);
        }

        public static RunStyle Next() => new RunStyle();

        public void Tick(float dt)
        {
            clock += dt;
            if (clock < lookNext) return;
            lookEnds = clock + LookSecs * Random.Range(.6f, 1.5f);
            lookNext = lookEnds + LookGap * Random.Range(.4f, 1.6f);
        }

        // slow and smooth, -1 to 1
        float Drift(float row) => Mathf.Clamp(Mathf.PerlinNoise(seed + row, clock * .45f) * 2f - 1f, -1f, 1f);

        public float Stride => StrideSpread * (.7f * stride + .3f * Drift(0f));
        public float Lean => LeanSpread * (.7f * lean + .3f * Drift(17f));
        public float Tilt => TiltSpread * (.6f * tilt + .4f * Drift(31f));
        public float Shoulders => ShoulderSpread * shoulders;
        public float Bounce => BounceSpread * bounce;
        public bool Looking => clock < lookEnds;
    }
}
