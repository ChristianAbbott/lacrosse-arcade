using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Where the goalie's feet are. A foot on the grass stays where it is while he moves over it; when it is left behind, he
    /// picks it up and puts it down ahead. The foot on the side he is going to steps first and the other one follows, so he
    /// shuffles and never crosses his feet. Looks only: his feet follow him, they never move him. The art bends the legs to them.
    /// </summary>
    public sealed class GoalieFeet
    {
        const float Width = 0.23f, ReadyWidth = 0.07f;  // m: each foot from the middle, and wider when a shot is being wound up
        const float SlowStep = 0.22f, QuickStep = 0.115f; // s a foot is in the air, easing into place and in a hurry
        const float Behind = 0.075f, BehindFast = 0.15f; // m he leaves a foot behind before it steps
        const float Settled = 0.035f, SettleAfter = 0.22f; // standing still he tidies up a foot this far off, after this long
        const float TurnBy = 16f;                        // degrees he turns before a foot turns with him
        const float LeadSide = 0.1f;                     // m: how much the foot on the side he is going to is favoured
        const float LongestReach = 0.3f;                 // m a foot lands ahead of him
        const float High = 0.045f, HighFast = 0.05f;     // m a foot comes off the grass, and how much more when he hurries
        const float ToeOut = 11f;                        // degrees
        const float Apart = 0.34f;                       // m between his feet when the second one closes up
        const float SaveStep = 0.1f, SaveBehind = 0.09f; // going for a shot: s a foot is in the air, m before it goes
        readonly Vector3[] home = new Vector3[2];
        readonly float[] toe = new float[2];
        bool saving;

        struct Foot { public Vector3 at, from; public float yaw, fromYaw, high, fromHigh, t, takes; public bool up; }
        readonly Foot[] foot = new Foot[2]; // his left, his right
        float still;

        /// <summary>The foot is there now: on the ground (y = 0 is the grass), and how far up it is.</summary>
        public void Put(int i, Vector3 at, float high, float yaw)
        {
            foot[i] = new Foot { at = Flat(at), high = Mathf.Max(0f, high), yaw = yaw };
        }

        public Vector3 At(int i) => foot[i].at + Vector3.up * foot[i].high;
        public float Yaw(int i) => foot[i].yaw;
        /// <summary>0 = down, 1 = the middle of a step.</summary>
        public float Step(int i) => foot[i].up ? Mathf.Sin(Mathf.PI * foot[i].t) : 0f;

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>He is stepping to a save: his feet go where the save wants them, both at once if they have to.</summary>
        public void Save(Vector3 left, float leftYaw, Vector3 right, float rightYaw, float dt)
        {
            home[0] = Flat(left); home[1] = Flat(right); toe[0] = leftYaw; toe[1] = rightYaw;
            saving = true;
            Tick((left + right) / 2f, 0f, Vector3.zero, 0f, dt);
            saving = false;
        }

        public void Tick(Vector3 body, float yaw, Vector3 going, float ready, float dt)
        {
            if (dt <= 0f) return;
            body = Flat(body); going = Flat(going);
            float speed = going.magnitude, hurry = Mathf.InverseLerp(0.3f, 3.5f, speed);
            float takes = Mathf.Lerp(SlowStep, QuickStep, hurry);
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            float wide = Width + ReadyWidth * ready;
            still = speed < 0.12f ? still + dt : 0f;

            float most = 0f; int next = -1;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 home = saving ? this.home[i] : body + turn * new Vector3(side * wide, 0f, 0f);
                float toe = saving ? this.toe[i] : yaw + side * ToeOut;
                ref Foot f = ref foot[i];
                float off = (f.at - home).magnitude;
                if (off > 1.4f) { f = new Foot { at = home, yaw = toe }; continue; } // put somewhere else by a whistle
                if (f.up)
                {
                    f.t = Mathf.Min(1f, f.t + dt / f.takes);
                    float s = Mathf.SmoothStep(0f, 1f, f.t);
                    // it lands ahead, so he is over it halfway through the time it stands
                    Vector3 land = home + going * ((1f - f.t) * f.takes) + Vector3.ClampMagnitude(going * (f.takes * 0.6f), LongestReach);
                    if (!saving)
                    {
                        Vector3 across = turn * Vector3.right * side;
                        float gap = Vector3.Dot(land - foot[1 - i].at, across);
                        if (gap < Apart) land += across * (Apart - gap); // closes up without clicking his heels
                    }
                    f.at = Vector3.Lerp(f.from, land, s);
                    f.yaw = Mathf.LerpAngle(f.fromYaw, toe, s);
                    f.high = Mathf.Lerp(f.fromHigh, 0f, s) + Mathf.Sin(Mathf.PI * f.t) * (High + HighFast * hurry);
                    if (f.t >= 1f) { f.up = false; f.high = 0f; }
                    continue;
                }
                f.high = Mathf.MoveTowards(f.high, 0f, dt * 2f);
                float limit = saving ? SaveBehind : still > SettleAfter ? Settled : Mathf.Lerp(Behind, BehindFast, hurry);
                float twist = Mathf.Abs(Mathf.DeltaAngle(f.yaw, toe));
                if (off < limit && twist < TurnBy) continue;
                if (saving) { Lift(ref f, SaveStep); continue; }
                float need = off + twist * 0.004f;
                if (speed > 0.2f && Vector3.Dot(going, turn * Vector3.right) * side > 0.3f * speed) need += LeadSide;
                if (need > most) { most = need; next = i; }
            }
            if (next < 0) return;
            // one foot at a time; in a hurry the second pushes off just before the first is down
            Foot other = foot[1 - next];
            if (other.up && !(hurry > 0.55f && other.t > 0.65f)) return;
            Lift(ref foot[next], takes);
        }

        static void Lift(ref Foot f, float takes)
        {
            f.up = true; f.t = 0f; f.takes = takes; f.from = f.at; f.fromYaw = f.yaw; f.fromHigh = f.high;
        }
    }
}
