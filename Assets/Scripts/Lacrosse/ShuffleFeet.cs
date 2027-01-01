using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Where a field player's feet are while he shuffles or stands in his stance. A foot on the grass stays where it is while
    /// he moves over it, then he picks it up and puts it down ahead. Going sideways the foot on that side reaches first and the
    /// other one closes up once it is down, so one foot is always on the grass; at pace that one glides along with him. Looks only: his feet follow
    /// him, they never move him. The art bends the legs to them. (The goalie has his own, GoalieFeet.)
    /// </summary>
    public sealed class ShuffleFeet
    {
        const float SlowStep = 0.28f, BackStep = 0.26f;   // s a foot is in the air: easing into place, and going back at full pace
        const float SideStep = 0.27f;                     // the same going sideways at full pace: under four steps a second, calm enough to read
        const float Range = 0.34f;                        // m he moves over a foot on the grass going sideways; past that it glides with him
        const float HighSide = 0.05f;                     // m a foot comes off the grass going sideways: he skims it
        const float Settle = 0.4f;                        // how much of his weight his knees show at each side step; all of it in a cut
        const float Behind = 0.07f;                       // m he leaves a foot behind before it steps, at a crawl
        const float Settled = 0.05f, SettleAfter = 0.12f; // standing still he tidies up a foot this far off, after this long
        const float TurnBy = 18f;                         // degrees he turns before a foot turns with him

        const float Swerve = 5f;                          // m/s: how fast he changes his mind about where a foot will land
        const float CutHard = 25f, CutFast = 2.5f;        // m/s2 of braking sideways, and m/s, that make it a cut: the outside foot stabs down
        const float Stab = 0.11f, Hold = 0.10f;           // s that foot takes to get down, and s it stays there to push him back
        const float FrontWaits = 0.08f;                   // m he moves off the front foot before it steps again, easing along
        const float LeadSide = 0.12f;                     // m: how much the foot on the side he is going to is favoured
        const float High = 0.04f, HighFast = 0.06f;       // m a foot comes off the grass, and how much more at full pace
        const float Snap = 0.6f;                          // under 1 = the foot comes off the grass and down onto it more sharply
        const float TooFar = 0.36f;                       // m from its place where a foot no longer waits for the other one
        const float ToeOut = 12f, ToeLead = 14f;          // degrees, and how much more the leading foot opens
        const float Apart = 0.48f, Closest = 0.44f;       // m between his feet when the second one closes up, and at any time: about his shoulders
        const float Out = 0.46f, Crossed = 0.02f;         // m to its own side of him a foot can be, and to the other side
        const float OutSide = 0.42f;                      // m the same for a foot on the grass going sideways
        const float Widest = 0.84f;                       // m between them at most, with one in the air
        const float AfterBack = 1f;                    // how far through one foot's step the other may leave, going back at full pace
        const float SideReach = 0.5f, SideNarrow = 0.035f; // the share of his reach he uses sideways, and m each foot comes in: more looks like the splits
        const float Carry = 0.5f;                         // how much of his pace a foot gives up as it leaves the grass and before it lands
        const float GiveIn = 0.03f, GiveOut = 0.11f;      // s his knees take to give as he lands, and to push up again

        struct Foot { public Vector3 at, from, land; public float yaw, fromYaw, high, fromHigh, t, takes, stood, aside, stab, hold; public bool up; }
        Vector3 was; float cutAgo = 1f;
        int whose; bool pairs; // whose turn it is to step going sideways
        readonly Foot[] foot = new Foot[2]; // his left, his right
        float still;

        /// <summary>1 = he has just come down on his feet with all his weight, 0 = no weight to take.</summary>
        public float Weight { get; private set; }
        /// <summary>Which foot he pushes off came down this frame at a good pace (0 left, 1 right), or -1.</summary>
        public int Bite { get; private set; } = -1;
        float weight;

        /// <summary>The foot is there now: on the ground (y = 0 is the grass), and how far up it is.</summary>
        public void Put(int i, Vector3 at, float high, float yaw)
        {
            foot[i] = new Foot { at = Flat(at), high = Mathf.Max(0f, high), yaw = yaw };
            still = Weight = weight = 0f; Bite = -1; was = Vector3.zero; cutAgo = 1f;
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
            // sideways his feet take turns: one is always on the grass, the front one reaches, then the back one closes up
            int ahead = across > 0f ? 1 : 0;
            if (paired && (!pairs || cutAgo == 0f)) whose = cutAgo < 0.02f || !foot[ahead].up ? ahead : 1 - ahead;
            pairs = paired;
            float glide = paired ? Mathf.Clamp01(1f - Range / Mathf.Max(0.01f, speed * takes)) * sideways : 0f;
            float carry = Mathf.Lerp(Carry, 1f - glide, paired ? sideways : 0f);
            float most = -1f, far = 0f; int next = -1;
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
                    if (f.stab > 0f) { f.t += (1f - f.t) * Mathf.Clamp01(dt / f.stab); f.stab -= dt; if (f.stab <= 0.001f) f.t = 1f; }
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
                        Vector3 there = o.up ? o.land - going * Mathf.Max(0f, left - (1f - o.t) * o.takes) : o.at - body - going * (left * (1f - glide));
                        // it will have stepped on before he leaves it far behind
                        float behind = Vector3.Dot(right * (-side * wide) - there, way) - reach;
                        if (behind > 0f) there += way * behind;
                        float gap = Vector3.Dot(land - there, right) * side;
                        if (gap < Apart) land += right * (side * (Apart - gap));
                    }
                    f.land = land = Vector3.MoveTowards(f.land, land, Swerve * dt);
                    float t2 = f.t * f.t, t3 = t2 * f.t;
                    f.at = body + Vector3.Lerp(f.from, land, s) - going * (carry * f.takes * (2f * t3 - 3f * t2 + f.t));
                    f.aside = Mathf.MoveTowards(f.aside, 0f, Swerve * dt);
                    f.at += right * f.aside;
                    f.yaw = Mathf.LerpAngle(f.fromYaw, toe, s);
                    f.high = Mathf.Lerp(f.fromHigh, 0f, s) + Mathf.Pow(Mathf.Sin(Mathf.PI * f.t), Snap) * Mathf.Lerp(High + HighFast * hurry, HighSide, sideways);
                    if (f.t >= 1f)
                    {
                        f.up = false; f.high = f.stood = 0f;
                        whose = 1 - i;
                        weight = Mathf.Max(weight, hurry * sideways * Settle);
                        if (!leads && hurry * sideways > 0.6f || f.hold > 0f) Bite = i;
                        if (f.hold > 0f) weight = 1f;
                    }
                    continue;
                }
                f.high = Mathf.MoveTowards(f.high, 0f, dt * 2f);
                f.stood += dt;
                if (f.hold <= 0f) f.at += going * (glide * dt);
                if (paired)
                {
                    // never further from him than that leg goes, nor across under him
                    float rel = Vector3.Dot(f.at - body, right) * side;
                    f.at += right * (side * (Mathf.Clamp(rel, Crossed, OutSide) - rel));
                    off = home - f.at;
                }
                if (f.hold > 0f) { f.hold -= dt; if (off.magnitude < TooFar) continue; }
                // on the move only what is behind him counts: a foot out ahead is still to be used
                float along = Vector3.Dot(off, way), beside = (off - way * along).magnitude;
                float need = speed < 0.15f ? off.magnitude : Mathf.Max(along, beside - 0.08f);
                float limit = speed >= 0.15f ? Mathf.Lerp(Behind, reach, hurry) : still > SettleAfter ? Settled : 0.2f;
                if (paired)
                {
                    if (i != whose || foot[1 - i].up) continue; // the other one is not down yet
                    limit = i == ahead ? FrontWaits * (1f - hurry) : -1f;
                }
                float twist = Mathf.Abs(Mathf.DeltaAngle(f.yaw, toe));
                if (need < limit && twist < TurnBy + 25f * hurry) continue;
                need += twist * 0.003f;
                if (leads) need += LeadSide;
                if (need > most) { most = need; next = i; far = off.magnitude; }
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
            if (next < 0) return;
            // one foot at a time; only going back at pace does the second one leave while the first is still on its way
            Foot other = foot[1 - next];
            float after = Mathf.Lerp(Mathf.Lerp(1f, AfterBack, Mathf.InverseLerp(0.2f, 0.7f, hurry)), 1f, sideways);
            if (far > TooFar && !paired) after = Mathf.Min(after, 0.2f); // braking out of a run: that leg cannot wait its turn
            if (other.up && other.t < after) return;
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
