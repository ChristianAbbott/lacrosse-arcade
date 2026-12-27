using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Where a field player's feet are while he shuffles or stands in his stance. A foot on the grass stays where it is while
    /// he moves over it, then he picks it up and puts it down ahead. Going sideways the foot on that side reaches first and the
    /// other one closes up behind it, with a little hop between; going back his feet take turns. Looks only: his feet follow
    /// him, they never move him. The art bends the legs to them. (The goalie has his own, GoalieFeet.)
    /// </summary>
    public sealed class ShuffleFeet
    {
        const float SlowStep = 0.23f, QuickStep = 0.18f;  // s a foot is in the air, easing into place and at full pace
        const float Behind = 0.07f;                       // m he leaves a foot behind before it steps, at a crawl
        const float Settled = 0.05f, SettleAfter = 0.12f; // standing still he tidies up a foot this far off, after this long
        const float TurnBy = 18f;                         // degrees he turns before a foot turns with him
        const float LeadSide = 0.12f;                     // m: how much the foot on the side he is going to is favoured
        const float High = 0.04f, HighFast = 0.05f;       // m a foot comes off the grass, and how much more at full pace
        const float TooFar = 0.36f;                       // m from its place where a foot no longer waits for the other one
        const float ToeOut = 12f, ToeLead = 14f;          // degrees, and how much more the leading foot opens
        const float Apart = 0.25f;                        // m between his feet when the second one closes up
        const float AfterSide = 0.28f, AfterBack = 0.72f;  // how far through one foot's step the other may leave, at full pace
        const float SideReach = 0.62f, SideNarrow = 0.035f; // the share of his reach he uses sideways, and m each foot comes in: more looks like the splits
        const float Carry = 0.3f;                         // how much of his pace a foot gives up as it leaves the grass and before it lands
        const float Hop = 0.05f;                          // m he comes up between two steps sideways at full pace

        struct Foot { public Vector3 at, from, land; public float yaw, fromYaw, high, fromHigh, t, takes; public bool up; }
        readonly Foot[] foot = new Foot[2]; // his left, his right
        float still;

        /// <summary>How far he is off the ground in the middle of a side step, metres.</summary>
        public float Lift { get; private set; }

        /// <summary>The foot is there now: on the ground (y = 0 is the grass), and how far up it is.</summary>
        public void Put(int i, Vector3 at, float high, float yaw)
        {
            foot[i] = new Foot { at = Flat(at), high = Mathf.Max(0f, high), yaw = yaw };
            still = Lift = 0f;
        }

        public Vector3 At(int i) => foot[i].at + Vector3.up * foot[i].high;
        public float Yaw(int i) => foot[i].yaw;
        /// <summary>0 = down, 1 = the middle of a step.</summary>
        public float Step(int i) => foot[i].up ? Mathf.Sin(Mathf.PI * foot[i].t) : 0f;

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <param name="wide">Each foot from the middle, metres.</param>
        /// <param name="reach">How far ahead of its place, or behind it, a foot can be on the grass at full pace, metres.</param>
        public void Tick(Vector3 body, float yaw, Vector3 going, float wide, float reach, float dt)
        {
            if (dt <= 0f) return;
            body = Flat(body); going = Flat(going);
            float speed = going.magnitude, hurry = Mathf.InverseLerp(0.4f, 4.5f, speed);
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = turn * Vector3.right, way = speed > 0.05f ? going / speed : Vector3.zero;
            float across = Vector3.Dot(way, right), sideways = Mathf.InverseLerp(0.35f, 0.8f, Mathf.Abs(across));
            float takes = Mathf.Lerp(SlowStep, QuickStep, hurry);
            reach *= Mathf.Lerp(1f, SideReach, sideways);
            wide -= SideNarrow * sideways * hurry;
            still = speed < 0.15f ? still + dt : 0f;

            float most = 0f, far = 0f; int next = -1;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 home = body + right * (side * wide);
                bool leads = across * side > 0.3f;
                float toe = yaw + side * (ToeOut + (leads ? ToeLead * hurry : 0f));
                ref Foot f = ref foot[i];
                Vector3 off = home - f.at;
                if (off.magnitude > 1.6f) { f = new Foot { at = home, yaw = toe }; continue; } // put somewhere else by a whistle
                if (f.up)
                {
                    f.t = Mathf.Min(1f, f.t + dt / f.takes);
                    float s = Mathf.SmoothStep(0f, 1f, f.t), left = (1f - f.t) * f.takes;
                    // measured from his body, so it is never dragged along behind him. It lands ahead, and he is over it
                    // halfway through the time it stands
                    Vector3 land = home - body + way * Mathf.Min(speed * 0.1f, reach);
                    if (!leads)
                    {
                        // closes up without clicking his heels: where will the other foot be by then?
                        Foot o = foot[1 - i];
                        Vector3 there = o.up ? o.land - going * Mathf.Max(0f, left - (1f - o.t) * o.takes) : o.at - body - going * left;
                        float gap = Vector3.Dot(land - there, right) * side;
                        if (gap < Apart) land += right * (side * (Apart - gap));
                    }
                    f.land = land;
                    float t2 = f.t * f.t, t3 = t2 * f.t;
                    f.at = body + Vector3.Lerp(f.from, land, s) - going * (Carry * f.takes * (2f * t3 - 3f * t2 + f.t));
                    f.yaw = Mathf.LerpAngle(f.fromYaw, toe, s);
                    f.high = Mathf.Lerp(f.fromHigh, 0f, s) + Mathf.Sin(Mathf.PI * f.t) * (High + HighFast * hurry);
                    if (f.t >= 1f) { f.up = false; f.high = 0f; }
                    continue;
                }
                f.high = Mathf.MoveTowards(f.high, 0f, dt * 2f);
                // on the move only what is behind him counts: a foot out ahead is still to be used
                float along = Vector3.Dot(off, way), beside = (off - way * along).magnitude;
                float need = speed < 0.15f ? off.magnitude : Mathf.Max(along, beside - 0.08f);
                float limit = speed >= 0.15f ? Mathf.Lerp(Behind, reach, hurry) : still > SettleAfter ? Settled : 0.2f;
                float twist = Mathf.Abs(Mathf.DeltaAngle(f.yaw, toe));
                if (need < limit && twist < TurnBy + 25f * hurry) continue;
                need += twist * 0.003f;
                if (leads) need += LeadSide;
                if (need > most) { most = need; next = i; far = off.magnitude; }
            }
            float air = Mathf.Sqrt(Step(0) * Step(1)) * Hop * hurry * sideways;
            Lift = Mathf.Lerp(Lift, air, 1f - Mathf.Exp(-dt / 0.03f));
            if (next < 0) return;
            // one foot at a time; at pace the second one leaves while the first is still on its way, which is the hop
            Foot other = foot[1 - next];
            float after = Mathf.Lerp(1f, Mathf.Lerp(AfterBack, AfterSide, sideways), Mathf.InverseLerp(0.2f, 0.7f, hurry));
            if (far > TooFar) after = Mathf.Min(after, 0.2f); // braking out of a run: that leg cannot wait its turn
            if (other.up && other.t < after) return;
            ref Foot go = ref foot[next];
            go.up = true; go.t = 0f; go.takes = takes; go.from = go.at - body;
            go.land = right * ((next == 0 ? -1f : 1f) * wide);
            go.fromYaw = go.yaw; go.fromHigh = go.high;
        }
    }
}
