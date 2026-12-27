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
        const float SlowStep = 0.24f, BackStep = 0.26f;   // s a foot is in the air: easing into place, and going back at full pace
        const float SideStep = 0.40f;                     // the same going sideways at full pace: about four steps a second
        const float Behind = 0.07f;                       // m he leaves a foot behind before it steps, at a crawl
        const float Settled = 0.05f, SettleAfter = 0.12f; // standing still he tidies up a foot this far off, after this long
        const float TurnBy = 18f;                         // degrees he turns before a foot turns with him
        const float AfterSlow = 0.4f;                     // the same easing along sideways
        const float Swerve = 5f;                          // m/s: how fast he changes his mind about where a foot will land
        const float CutHard = 25f, CutFast = 2.5f;        // m/s2 of braking sideways, and m/s, that make it a cut: the outside foot stabs down
        const float Stab = 0.07f, Hold = 0.10f;           // s that foot takes to get down, and s it stays there to push him back
        const float Stand = 0.05f;                        // s a foot stands at least before it leaves again
        const float FrontFar = 0.16f;                     // m the front foot can be behind its place before it stops waiting for the back one
        const float FrontFirst = 0.06f;                   // m sooner the front foot goes, so that it is always the first
        const float LeadSide = 0.12f;                     // m: how much the foot on the side he is going to is favoured
        const float High = 0.04f, HighFast = 0.06f;       // m a foot comes off the grass, and how much more at full pace
        const float Snap = 0.6f;                          // under 1 = the foot comes off the grass and down onto it more sharply
        const float TooFar = 0.36f;                       // m from its place where a foot no longer waits for the other one
        const float ToeOut = 12f, ToeLead = 14f;          // degrees, and how much more the leading foot opens
        const float Apart = 0.40f, Closest = 0.36f;       // m between his feet when the second one closes up, and at any time: about his shoulders
        const float Out = 0.50f, Crossed = 0.02f;         // m to its own side of him a foot can be, and to the other side
        const float Widest = 0.88f;                       // m between them at most, with one in the air
        const float AfterSide = 0.07f, AfterBack = 0.72f;  // how far through one foot's step the other may leave, at full pace
        const float SideReach = 0.62f, SideNarrow = 0.035f; // the share of his reach he uses sideways, and m each foot comes in: more looks like the splits
        const float Carry = 0.5f;                         // how much of his pace a foot gives up as it leaves the grass and before it lands
        const float Hop = 0.07f;                          // m he comes up between two steps sideways at full pace
        const float GiveIn = 0.03f, GiveOut = 0.11f;      // s his knees take to give as he lands, and to push up again

        struct Foot { public Vector3 at, from, land; public float yaw, fromYaw, high, fromHigh, t, takes, stood, aside, stab, hold; public bool up; }
        Vector3 was; float cutAgo = 1f;
        readonly Foot[] foot = new Foot[2]; // his left, his right
        float still;

        /// <summary>How far he is off the ground in the middle of a side step, metres.</summary>
        public float Lift { get; private set; }
        /// <summary>1 = he has just come down on his feet with all his weight, 0 = no weight to take.</summary>
        public float Weight { get; private set; }
        /// <summary>Which foot he pushes off came down this frame at a good pace (0 left, 1 right), or -1.</summary>
        public int Bite { get; private set; } = -1;
        float weight;

        /// <summary>The foot is there now: on the ground (y = 0 is the grass), and how far up it is.</summary>
        public void Put(int i, Vector3 at, float high, float yaw)
        {
            foot[i] = new Foot { at = Flat(at), high = Mathf.Max(0f, high), yaw = yaw };
            still = Lift = Weight = weight = 0f; Bite = -1; was = Vector3.zero; cutAgo = 1f;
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
            Bite = -1;
            if (dt <= 0f) return;
            body = Flat(body); going = Flat(going);
            float speed = going.magnitude, hurry = Mathf.InverseLerp(0.4f, 4.5f, speed);
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = turn * Vector3.right, way = speed > 0.05f ? going / speed : Vector3.zero;
            float across = Vector3.Dot(way, right), sideways = Mathf.InverseLerp(0.35f, 0.8f, Mathf.Abs(across));
            float takes = Mathf.Lerp(SlowStep, Mathf.Lerp(BackStep, SideStep, sideways), hurry);
            reach *= Mathf.Lerp(1f, SideReach, sideways);
            wide -= SideNarrow * sideways * hurry;
            still = speed < 0.15f ? still + dt : 0f;

            // cutting back or stopping dead: the outside foot goes down hard and pushes
            cutAgo += dt;
            float old = Vector3.Dot(was, right), lost = Mathf.Abs(old) - Vector3.Dot(going, right) * Mathf.Sign(old);
            if (cutAgo > 0.25f && Mathf.Abs(old) > CutFast && Mathf.Abs(old) > was.magnitude * 0.7f && lost > CutHard * dt)
            {
                cutAgo = 0f;
                int o = old > 0f ? 1 : 0;
                foot[o].hold = Hold;
                if (foot[o].up) foot[o].stab = Stab; else { Bite = o; weight = 1f; }
            }
            was = going;

            bool paired = sideways * hurry > 0.12f;
            float most = -1f, far = 0f; int next = -1; bool front = false, now = false;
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
                    if (takes < f.takes) f.takes = Mathf.MoveTowards(f.takes, takes, dt * 2f); // he is stopping: get it down
                    Foot front1 = foot[1 - i];
                    if (f.stab > 0f) { f.t += (1f - f.t) * Mathf.Clamp01(dt / f.stab); f.stab -= dt; if (f.stab <= 0.001f) f.t = 1f; }
                    else if (paired && !leads && front1.up) // he lands on the front foot first, this one right behind it
                        f.t += (1f - f.t) * Mathf.Clamp01(dt / Mathf.Max((1f - f.t) * f.takes, (1f - front1.t) * front1.takes + 0.02f));
                    else f.t += dt / f.takes;
                    f.t = Mathf.Min(1f, f.t);
                    float s = Mathf.SmoothStep(0f, 1f, f.t), left = (1f - f.t) * f.takes;
                    // measured from his body, so it is never dragged along behind him. It lands ahead, and he is over it
                    // halfway through the time it stands
                    Vector3 land = home - body + way * Mathf.Min(speed * 0.1f, reach);
                    if (!leads)
                    {
                        // closes up without clicking his heels: where will the other foot be by then?
                        Foot o = foot[1 - i];
                        Vector3 there = o.up ? o.land - going * Mathf.Max(0f, left - (1f - o.t) * o.takes) : o.at - body - going * left;
                        // it will have stepped on before he leaves it far behind
                        float behind = Vector3.Dot(right * (-side * wide) - there, way) - reach;
                        if (behind > 0f) there += way * behind;
                        float gap = Vector3.Dot(land - there, right) * side;
                        if (gap < Apart) land += right * (side * (Apart - gap));
                    }
                    f.land = land = Vector3.MoveTowards(f.land, land, Swerve * dt);
                    float t2 = f.t * f.t, t3 = t2 * f.t;
                    f.at = body + Vector3.Lerp(f.from, land, s) - going * (Carry * f.takes * (2f * t3 - 3f * t2 + f.t));
                    f.aside = Mathf.MoveTowards(f.aside, 0f, Swerve * dt);
                    f.at += right * f.aside;
                    f.yaw = Mathf.LerpAngle(f.fromYaw, toe, s);
                    f.high = Mathf.Lerp(f.fromHigh, 0f, s) + Mathf.Pow(Mathf.Sin(Mathf.PI * f.t), Snap) * (High + HighFast * hurry);
                    if (f.t >= 1f)
                    {
                        f.up = false; f.high = f.stood = 0f;
                        weight = Mathf.Max(weight, hurry * sideways);
                        if (!leads && hurry * sideways > 0.6f || f.hold > 0f) Bite = i;
                        if (f.hold > 0f) weight = 1f;
                    }
                    continue;
                }
                f.high = Mathf.MoveTowards(f.high, 0f, dt * 2f);
                f.stood += dt;
                if (f.hold > 0f) { f.hold -= dt; if (off.magnitude < TooFar) continue; }
                // on the move only what is behind him counts: a foot out ahead is still to be used
                float along = Vector3.Dot(off, way), beside = (off - way * along).magnitude;
                float need = speed < 0.15f ? off.magnitude : Mathf.Max(along, beside - 0.08f);
                float limit = speed >= 0.15f ? Mathf.Lerp(Behind, reach, hurry) : still > SettleAfter ? Settled : 0.2f;
                // sideways at pace they go as a pair: the back foot pushes off right behind the front one
                if (paired && leads) limit -= FrontFirst;
                else if (paired && foot[1 - i].up && foot[1 - i].t < 0.5f && f.stood >= Stand && along > -0.1f) limit = Mathf.Min(limit, -0.1f);
                else if (paired && off.magnitude < TooFar && Vector3.Dot(f.at - body, right) * side > -Crossed) continue;
                float twist = Mathf.Abs(Mathf.DeltaAngle(f.yaw, toe));
                if (need < limit && twist < TurnBy + 25f * hurry) continue;
                need += twist * 0.003f;
                if (leads) need += LeadSide;
                float outward = Vector3.Dot(f.at - body, right) * side;
                bool must = paired && (outward < -Crossed || outward > Out); // his body has gone past what that leg can reach
                if (must) need += 1f;
                if (need > most) { most = need; next = i; far = off.magnitude; front = leads; now = must; }
            }
            KeepApart(right);
            // no foot out further than his leg goes; the other one makes room for it
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, over = Vector3.Dot(foot[i].at - body, right) * side - Out;
                if (over <= 0f || !foot[i].up) continue;
                Aside(i, right, -side * over);
                float close = Closest - Vector3.Dot(foot[1].at - foot[0].at, right);
                if (close > 0f && foot[1 - i].up) Aside(1 - i, right, -side * close);
            }
            weight = Mathf.MoveTowards(weight, 0f, dt / GiveOut);
            Weight = Mathf.Lerp(Weight, weight, 1f - Mathf.Exp(-dt / GiveIn));
            float air = Mathf.Sqrt(Step(0) * Step(1)) * Hop * hurry * sideways;
            Lift = Mathf.Lerp(Lift, air, 1f - Mathf.Exp(-dt / 0.03f));
            if (next < 0) return;
            // one foot at a time; at pace the second one leaves while the first is still on its way, which is the hop
            Foot other = foot[1 - next];
            float after = Mathf.Lerp(1f, Mathf.Lerp(AfterBack, AfterSide, sideways), Mathf.InverseLerp(0.2f, 0.7f, hurry));
            if (paired) after = front ? 1f : Mathf.Lerp(AfterSlow, AfterSide, hurry * 1.6f); // the front foot waits for the back one to land
            if (far > (paired && front ? FrontFar : TooFar)) after = Mathf.Min(after, 0.2f); // braking out of a run: that leg cannot wait its turn
            if (other.up && other.t < after && !now) return;
            ref Foot go = ref foot[next];
            go.up = true; go.t = go.aside = go.stab = go.hold = 0f; go.takes = takes; go.from = go.at - body;
            go.land = right * ((next == 0 ? -1f : 1f) * wide);
            go.fromYaw = go.yaw; go.fromHigh = go.high;
        }

        /// <summary>His feet never click together or cross: one in the air goes round the other. A foot on the grass stays put.</summary>
        void KeepApart(Vector3 right)
        {
            float close = Closest - Vector3.Dot(foot[1].at - foot[0].at, right);
            bool l = foot[0].up || foot[0].stood == 0f, r = foot[1].up || foot[1].stood == 0f; // in the air, or landing right now
            if (!(l || r)) return;
            bool split = close < Closest - Widest; // and never the splits: then the one that left last is pulled in
            if (split) close += Widest - Closest;
            else if (close <= 0f) return;
            // the one that left first goes round: which one that is does not change on the way
            if (l && (!r || (foot[0].t >= foot[1].t) != split)) Aside(0, right, -close);
            else Aside(1, right, close);
        }

        void Aside(int i, Vector3 right, float by) { foot[i].at += right * by; foot[i].aside += by; }
    }
}
