using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The keeper's stick really touches the ball. Every frame the ball's flight since the last one is followed through the
    /// moving, turning head: into the mouth from the front is a catch; the rim, the shaft, a glove or the back of the net
    /// sends it off again; anything else goes by. The first thing it meets counts. Nothing is caught for being near.
    /// The sizes are the real goalie stick's (GoalieStickV2), and the ball is the one you see. His body is in AthleteGoalieBody.cs.
    /// </summary>
    public partial class Athlete
    {
        // ---- the head, seen from the pocket: x across, y up the shaft, z out of the mouth toward the shooter (metres)
        static readonly float[] RimY = { -0.30f, -0.26f, -0.20f, -0.14f, -0.08f, 0f, 0.10f, 0.22f, 0.32f, 0.40f, 0.46f, 0.49f };
        static readonly float[] RimX = { 0.03f, 0.115f, 0.16f, 0.21f, 0.25f, 0.29f, 0.325f, 0.345f, 0.34f, 0.31f, 0.23f, 0f }; // middle of the rail, each side
        const float NetBack = -0.12f;           // the deepest the mesh hangs behind the pocket
        const float BallR = 0.1f;               // the ball you see
        const float RailR = 0.02f, ShaftR = 0.025f, GloveR = 0.09f;
        const float ShaftEnd = -1.48f, TopGlove = -0.56f, LowGlove = -0.9f;
        const float MouthRub = 0.05f;           // the middle of the ball has to be this far inside the rail to go in (a full ball radius would be a clean entry)

        // ---- how it comes off
        const float RimBounce = 0.45f, NetBounce = 0.15f, GloveBounce = 0.2f; // share of the speed into it that comes back
        const float RubKeep = 0.85f;            // share of the speed along it that is kept
        const float TouchAgain = 0.08f;         // s before the same stick can knock it again

        static readonly Quaternion HeadInRig = Quaternion.Euler(55f, 0f, 0f);

        struct HeadPose
        {
            public float t; public Vector3 at; public Quaternion turn;
            public Vector3 Out(Vector3 local) { return at + turn * local; }
            public Vector3 In(Vector3 world) { return Quaternion.Inverse(turn) * (world - at); }
        }

        HeadPose headWas, headNow;
        float touchedTo;                        // the ball's flight has been followed up to here
        float knockedAt = -9f;

        HeadPose HeadAt(float t)
        {
            float span = headNow.t - headWas.t, u = span > 1e-5f ? Mathf.Clamp01((t - headWas.t) / span) : 1f;
            return new HeadPose { t = t, at = Vector3.Lerp(headWas.at, headNow.at, u), turn = Quaternion.Slerp(headWas.turn, headNow.turn, u) };
        }

        /// <summary>End of his frame: the stick is where you will see it.</summary>
        void GoalieContact()
        {
            headWas = headNow;
            headNow = new HeadPose { t = Time.time, at = pocket.position, turn = stickRig.rotation * HeadInRig };
            if (headNow.t - headWas.t > 0.25f || (headNow.at - headWas.at).sqrMagnitude > 2.25f) headWas = headNow; // moved by a restart
            SolidBody(match.ball);
            FollowBall(Time.time);
        }

        /// <summary>The ball is about to count as a goal: did his stick get to it first? True if it did.</summary>
        internal bool StickGotThere(float upTo) { return headNow.t > 0f && FollowBall(upTo); }

        bool FollowBall(float until)
        {
            Ball b = match.ball;
            float from = Mathf.Max(touchedTo, b.PathStart);
            touchedTo = Mathf.Max(touchedTo, until);
            if (b.holder != null || b.rb.isKinematic || match.phase != LacrosseMatch.Phase.Playing || until <= from) return false;
            bool body = bodySolid && !(b.lastThrower == this && Time.time - b.releasedAt < 0.3f); // his own throw leaves him alone
            bool stick = hasStick && !Stunned && !match.Recouping && !(match.AwardActive && match.ballAward != this) && Time.time >= cantPickupUntil;
            if (!stick && !body) return false;

            Vector3 a = b.PathAt(from), z = b.PathAt(until);
            float travel = (z - a).magnitude + (headNow.at - headWas.at).magnitude + 0.5f * Mathf.Deg2Rad * Quaternion.Angle(headWas.turn, headNow.turn);
            if (((a + z) * 0.5f - headNow.at).magnitude > 3f + travel) return false;

            int n = Mathf.Clamp(Mathf.CeilToInt(travel / 0.02f), 1, 80);
            Vector3 q0 = HeadAt(from).In(a);
            float t0 = from;
            for (int i = 1; i <= n; i++)
            {
                float t1 = Mathf.Lerp(from, until, (float)i / n);
                Vector3 q1 = HeadAt(t1).In(b.PathAt(t1));
                float d0 = q0.z - MouthZ(q0.y), d1 = q1.z - MouthZ(q1.y);
                if (stick && d0 > 0f && d1 <= 0f)
                {
                    Vector3 q = Vector3.Lerp(q0, q1, d0 / (d0 - d1));
                    if (InsideRim(q) > MouthRub) { CatchInNet(b, q, (q1 - q0) / Mathf.Max(t1 - t0, 1e-4f)); return true; }
                }
                Vector3 normal; float bounce;
                bool again = Time.time - knockedAt > TouchAgain;
                if (stick && again && Bumps(q1, (q1 - q0) / Mathf.Max(t1 - t0, 1e-4f), out normal, out bounce)) { KnockOff(b, t1, q1, normal, bounce); return true; }
                if (body && again)
                {
                    Vector3 at = b.PathAt(t1);
                    if (BumpsBody(at, b.PathVelocity(t1) - velocity, Mathf.InverseLerp(headWas.t, headNow.t, t1), out normal, out bounce)) { KnockOffBody(b, t1, at, normal, bounce); return true; }
                }
                q0 = q1;
                t0 = t1;
            }
            return false;
        }

        static float MouthZ(float y) { return 0.15f + 0.12f * Mathf.Clamp(y, -0.3f, 0.5f); }

        /// <summary>How far inside the rail this point is, looking into the mouth (metres, negative = outside).</summary>
        static float InsideRim(Vector3 q)
        {
            Vector3 near;
            float far = ToRim(new Vector3(q.x, q.y, 0f), true, out near);
            if (q.y <= RimY[0] || q.y >= RimY[RimY.Length - 1]) return -far;
            int i = 1;
            while (RimY[i] < q.y) i++;
            float half = Mathf.Lerp(RimX[i - 1], RimX[i], Mathf.InverseLerp(RimY[i - 1], RimY[i], q.y));
            return Mathf.Abs(q.x) < half ? far : -far;
        }

        static float ToRim(Vector3 q, bool flat, out Vector3 near)
        {
            float side = q.x < 0f ? -1f : 1f, best = float.MaxValue; // both rails are the same: only the nearer one can be nearest
            near = Vector3.zero;
            for (int i = 1; i < RimY.Length; i++)
            {
                Vector3 a = new Vector3(side * RimX[i - 1], RimY[i - 1], flat ? 0f : MouthZ(RimY[i - 1]));
                Vector3 c = new Vector3(side * RimX[i], RimY[i], flat ? 0f : MouthZ(RimY[i]));
                Vector3 p = OnLine(q, a, c);
                float d = (q - p).sqrMagnitude;
                if (d < best) { best = d; near = p; }
            }
            return Mathf.Sqrt(best);
        }

        static Vector3 OnLine(Vector3 q, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            return a + ab * Mathf.Clamp01(Vector3.Dot(q - a, ab) / ab.sqrMagnitude);
        }

        /// <summary>Is the ball against something solid, and going into it?</summary>
        static bool Bumps(Vector3 q, Vector3 going, out Vector3 normal, out float bounce)
        {
            normal = Vector3.zero;
            bounce = RimBounce;
            float inside = InsideRim(q), behind = MouthZ(q.y) - q.z;
            Vector3 p;
            // the rail: a ball that is far enough in rubs past it
            if (!(inside > MouthRub) && ToRim(q, false, out p) < BallR + RailR) return Off(q, p, going, out normal);
            // the back of the mesh, from outside
            if (inside > 0f && behind > 0f)
            {
                float mid = Mathf.Clamp01(inside / 0.25f), back = Mathf.Lerp(MouthZ(q.y) - 0.04f, NetBack, mid); // hangs deepest in the middle
                if (q.z < back && q.z > back - BallR && going.z > 0f) { normal = Vector3.back; bounce = NetBounce; return true; }
            }
            if (q.y > RimY[0] + BallR) return false;
            foreach (float glove in Gloves)
            {
                p = new Vector3(0f, glove, 0f);
                if ((q - p).magnitude < BallR + GloveR) { bounce = GloveBounce; return Off(q, p, going, out normal); }
            }
            p = OnLine(q, new Vector3(0f, RimY[0], 0f), new Vector3(0f, ShaftEnd, 0f));
            return (q - p).magnitude < BallR + ShaftR && Off(q, p, going, out normal);
        }

        static readonly float[] Gloves = { TopGlove, LowGlove };

        static bool Off(Vector3 q, Vector3 p, Vector3 going, out Vector3 normal)
        {
            normal = (q - p).sqrMagnitude > 1e-8f ? (q - p).normalized : Vector3.forward;
            return Vector3.Dot(going, normal) < 0f;
        }

        void CatchInNet(Ball b, Vector3 local, Vector3 going)
        {
            GiveWithBall(b.Velocity);
            WinBall(b);
            b.SettleIn(this, local, going);
        }

        void KnockOff(Ball b, float t, Vector3 local, Vector3 normal, float bounce)
        {
            knockedAt = Time.time;
            HeadPose head = HeadAt(t);
            Vector3 n = head.turn * normal, at = head.Out(local);
            float span = headNow.t - headWas.t;
            Vector3 stick = span > 1e-4f && t <= headNow.t ? (headNow.Out(local) - headWas.Out(local)) / span : Vector3.zero;
            Vector3 v = b.PathVelocity(t) - stick;
            float into = Vector3.Dot(v, n);
            v = into < 0f ? (v - n * into) * RubKeep - n * (into * bounce) : v;
            b.KnockAway(at, v + stick, t);
            b.OffKeeper(this);
            Sfx.Play(Sfx.Keeper, Mathf.Clamp01(-into / 30f));
        }

        internal Quaternion HeadTurn { get { return stickRig.rotation * HeadInRig; } }
    }
}
