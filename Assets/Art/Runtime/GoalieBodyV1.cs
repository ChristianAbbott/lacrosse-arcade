using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Fits the goalie's body to his stick, after the save poses. His chest leans and turns so both gloves can hold the
    /// shaft, his helmet and chest keep out of the stick's way, his elbows bend around him instead of through him, and
    /// his feet stand on the grass. Art only: it reads the stick and never moves it, the pocket, the ball or the player.
    /// </summary>
    internal sealed class GoalieBodyV1
    {
        // ---- sizes in metres, of the 2.12 m tall model
        const float Reach = .70f;           // shoulder to grip before the chest leans to help
        const float ChestRadius = .22f, ArmRadius = .07f, GloveRadius = .10f, ShaftRadius = .025f;
        const float LegGap = .02f;
        internal const float TopGrip = .56f; // down the shaft from the middle of the pocket to the top glove
        const float LowNear = .82f, LowFar = 1.10f; // the low glove slides along the shaft between these
        static readonly Vector3 HelmetSize = new Vector3(.38f, .43f, .45f); // half its width, height and depth
        static readonly Vector3 HelmetMiddle = new Vector3(0f, 1.83f, .03f);
        const float MostLean = 26f, MostNod = 28f; // degrees
        const float Ease = 34f;             // how quickly the body follows, per second

        readonly Transform facing, spine, neck, head;
        readonly Transform[] thigh = new Transform[2], shin = new Transform[2], foot = new Transform[2];
        readonly Transform[] upperArm = new Transform[2], forearm = new Transform[2], hand = new Transform[2];
        readonly Vector3[] shoulder = new Vector3[2]; // on the spine: left, right
        readonly Vector3 helmetAt; readonly Quaternion helmetTurn;
        readonly Quaternion[] footLevel = new Quaternion[2];
        readonly float ankle;
        readonly Quaternion spineRest, headRest;
        Quaternion lean = Quaternion.identity, nod = Quaternion.identity;
        readonly Vector3[] pole = new Vector3[2];
        readonly Vector3[] elbowAt = new Vector3[2], wristAt = new Vector3[2]; // this frame, so the arms stay out of each other
        int armsDone;
        float low = .9f, lastTime = -1f;
        readonly Vector3[] rod = new Vector3[16];

        internal static GoalieBodyV1 Bind(Dictionary<string, Transform> nodes, Transform facing, string left, string right)
        {
            foreach (string n in new[] { "Spine", "Neck", "Head", "UpperArm_L", "UpperArm_R", "Forearm_L", "Forearm_R", "Hand_L", "Hand_R", "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R" })
                if (!nodes.TryGetValue(n, out var t) || t == null) return null;
            return new GoalieBodyV1(nodes, facing, left, right);
        }

        GoalieBodyV1(Dictionary<string, Transform> nodes, Transform face, string left, string right)
        {
            facing = face; spine = nodes["Spine"]; neck = nodes["Neck"]; head = nodes["Head"];
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? left : right;
                shoulder[i] = spine.InverseTransformPoint(nodes["UpperArm_" + s].position);
                upperArm[i] = nodes["UpperArm_" + s]; forearm[i] = nodes["Forearm_" + s]; hand[i] = nodes["Hand_" + s];
                thigh[i] = nodes["Thigh_" + s]; shin[i] = nodes["Shin_" + s]; foot[i] = nodes["Foot_" + s];
                footLevel[i] = Quaternion.Inverse(face.rotation) * foot[i].rotation;
            }
            spineRest = spine.localRotation; headRest = head.localRotation;
            ankle = face.InverseTransformPoint(foot[0].position).y;
            helmetAt = head.InverseTransformPoint(face.TransformPoint(HelmetMiddle));
            helmetTurn = Quaternion.Inverse(head.rotation) * face.rotation;
        }

        internal void Reset() { spine.localRotation = spineRest; head.localRotation = headRest; }

        readonly Athlete.BodyPart[] parts = new Athlete.BodyPart[13];

        /// <summary>Tells the game where his body is drawn, so a shot can come off it. Last thing, once he is fully posed.</summary>
        internal void Report(Athlete a)
        {
            int n = 0;
            Vector3 helmet = head.TransformPoint(helmetAt), up = head.rotation * helmetTurn * Vector3.up;
            Add(helmet - up * .05f, helmet + up * .05f, .37f, .5f);
            Vector3 low = spine.position, high = Vector3.Lerp(spine.position, neck.position, .7f);
            Add(low - (high - low) * .45f, high, .27f, .28f); // chest pad down to the shorts
            for (int i = 0; i < 2; i++)
            {
                Add(upperArm[i].position, forearm[i].position, .1f, .3f);
                Add(forearm[i].position, hand[i].position, .09f, .35f);
                Add(thigh[i].position, shin[i].position, .13f, .35f);
                Add(shin[i].position, foot[i].position, .1f, .4f);
                Vector3 toe = foot[i].rotation * (Quaternion.Inverse(footLevel[i]) * Vector3.forward);
                Add(foot[i].position, foot[i].position + toe * .16f, .1f, .5f);
            }
            a.SeeBody(parts, n);

            void Add(Vector3 from, Vector3 to, float radius, float bounce)
            {
                parts[n++] = new Athlete.BodyPart { a = from, b = to, radius = radius, bounce = bounce };
            }
        }

        /// <summary>How far a ball of this radius is inside the helmet (metres, negative = clear), and the way out.</summary>
        internal float InHelmet(Vector3 p, float radius, out Vector3 away)
        {
            Quaternion turn = head.rotation * helmetTurn;
            Vector3 d = Quaternion.Inverse(turn) * (p - head.TransformPoint(helmetAt));
            Vector3 size = HelmetSize + Vector3.one * radius;
            Vector3 q = new Vector3(d.x / size.x, d.y / size.y, d.z / size.z);
            float m = q.magnitude;
            Vector3 n = new Vector3(q.x / size.x, q.y / size.y, q.z / size.z);
            away = n.sqrMagnitude > 1e-8f ? turn * n.normalized : turn * Vector3.forward;
            return m < 1e-4f ? size.z : (1f - m) * d.magnitude / m;
        }

        /// <summary>The same for the chest and belly.</summary>
        internal float InChest(Vector3 p, float radius, out Vector3 away)
        {
            Vector3 a = spine.position, b = Vector3.Lerp(spine.position, neck.position, .62f);
            a -= (b - a) * .35f; // down over the belt
            Vector3 line = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, line) / line.sqrMagnitude);
            Vector3 d = p - a - line * t;
            float m = d.magnitude;
            away = m > 1e-4f ? d / m : facing.forward;
            return ChestRadius + radius - m;
        }

        /// <summary>Lean, turn and nod so the gloves reach and nothing overlaps. Gives where each glove holds, in the stick's own space.</summary>
        internal void Fit(Transform stick, bool topIsRight, out float lowGrip)
        {
            float now = Time.time, dt = lastTime < 0f || now - lastTime > .25f ? 1f : now - lastTime;
            lastTime = now;
            float follow = 1f - Mathf.Exp(-Ease * dt);
            int top = topIsRight ? 1 : 0, under = 1 - top;

            // the shaft, the throat and the rim of the head
            int n = 0;
            for (int i = 0; i < 9; i++) rod[n++] = stick.TransformPoint(0f, Mathf.Lerp(-1.48f, -.40f, i / 8f), 0f);
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-155f, 155f, i / 6f) * Mathf.Deg2Rad;
                rod[n++] = stick.TransformPoint(Mathf.Sin(a) * .33f, .08f + Mathf.Cos(a) * .36f, .10f);
            }

            Quaternion spine0 = spine.rotation, head0 = head.rotation;
            Quaternion wantLean = Quaternion.identity, wantNod = Quaternion.identity; // from the pose itself every frame, so nothing builds up
            Vector3 topAt = stick.TransformPoint(0f, -TopGrip, 0f);
            float want = low;
            for (int pass = 0; pass < 8; pass++)
            {
                spine.rotation = wantLean * spine0;
                head.rotation = wantNod * Upright(wantLean) * head0;
                Vector3 pivot = spine.position, underShoulder = spine.TransformPoint(shoulder[under]);
                // slide the low glove to where that arm holds it most easily
                Vector3 up = stick.TransformDirection(Vector3.up);
                float along = Vector3.Dot(stick.position - underShoulder, up);
                want = Mathf.Clamp(along + .12f, LowNear, LowFar);
                Vector3 lowAt = stick.TransformPoint(0f, -want, 0f);

                Vector3 torque = Vector3.zero; float arm = 0f;
                Push(spine.TransformPoint(shoulder[top]), Pull(topAt, spine.TransformPoint(shoulder[top])));
                Push(underShoulder, Pull(lowAt, underShoulder));
                // the deepest touch on the chest and on the helmet
                Vector3 off = Vector3.zero, offHead = Vector3.zero; float worst = 0f, worstHead = 0f;
                for (int i = 0; i < n; i++)
                {
                    float d = InChest(rod[i], ShaftRadius, out var w);
                    if (d > worst) { worst = d; off = -w * d; }
                    d = InHelmet(rod[i], i < 9 ? ShaftRadius : .02f, out w);
                    if (d > worstHead) { worstHead = d; offHead = -w * d; }
                }
                foreach (var g in new[] { topAt, lowAt })
                {
                    float d = InHelmet(g, GloveRadius, out var w);
                    if (d > worstHead) { worstHead = d; offHead = -w * d; }
                }
                Vector3 chest = Vector3.Lerp(pivot, neck.position, .7f), helmet = head.TransformPoint(helmetAt);
                if (worst > 0f) Push(chest, off * 1.4f);
                if (worstHead > 0f) Push(helmet, offHead * 1.3f);
                if (arm > 0f)
                {
                    Vector3 turn = torque / arm;
                    wantLean = Limit(Quaternion.AngleAxis(turn.magnitude * Mathf.Rad2Deg * .8f, turn) * wantLean, MostLean);
                }
                Vector3 lever = helmet - neck.position;
                if (worstHead > 0f)
                {
                    Vector3 turn = Vector3.Cross(lever, offHead) / lever.sqrMagnitude;
                    wantNod = Limit(Quaternion.AngleAxis(turn.magnitude * Mathf.Rad2Deg * .7f, turn) * wantNod, MostNod);
                }

                void Push(Vector3 at, Vector3 by)
                {
                    if (by.sqrMagnitude < 1e-7f) return;
                    Vector3 r = at - pivot;
                    torque += Vector3.Cross(r, by); arm = Mathf.Max(arm, r.sqrMagnitude);
                }
            }
            lean = Quaternion.Slerp(lean, wantLean, follow);
            nod = Quaternion.Slerp(nod, wantNod, follow);
            low = Mathf.Lerp(low, want, follow);
            spine.rotation = lean * spine0;
            head.rotation = nod * Upright(lean) * head0;
            armsDone = 0;
            lowGrip = low;
        }

        static Vector3 Pull(Vector3 grip, Vector3 from)
        {
            Vector3 d = grip - from;
            float far = d.magnitude;
            return far > Reach ? d * ((far - Reach) / far) : Vector3.zero;
        }

        // his head stays up with his eyes on the ball, whatever the chest does
        static Quaternion Upright(Quaternion chest) => Quaternion.Slerp(Quaternion.identity, chest, .2f);

        static Quaternion Limit(Quaternion q, float most)
        {
            float angle = Quaternion.Angle(Quaternion.identity, q);
            return angle > most ? Quaternion.Slerp(Quaternion.identity, q, most / angle) : q;
        }

        /// <summary>Where the elbow goes: the bend of the arm that keeps it clear of chest and helmet, near where it was.</summary>
        /// When the arms cross in front of him, the top arm goes over and the low arm under.
        internal Vector3 Elbow(bool right, bool over, Vector3 from, Vector3 wrist, float upper, float fore)
        {
            Vector3 d = wrist - from;
            float far = d.magnitude;
            if (far < .001f) return from;
            Vector3 dir = d / far;
            float reached = Mathf.Clamp(far, Mathf.Abs(upper - fore) + .005f, upper + fore - .001f);
            float cos = Mathf.Clamp((upper * upper + reached * reached - fore * fore) / (2f * upper * reached), -1f, 1f);
            Vector3 middle = from + dir * (upper * cos);
            float bend = upper * Mathf.Sqrt(1f - cos * cos);
            int i = right ? 1 : 0;
            Vector3 natural = (facing.right * (right ? 1f : -1f) * .75f - Vector3.up * .65f).normalized;
            // the hand is on the far side of him: lift this elbow or tuck it, so the arms pass each other
            float cross = Mathf.InverseLerp(.05f, .35f, -facing.InverseTransformDirection(wrist - from).x * (right ? 1f : -1f));
            natural = Vector3.Slerp(natural, (facing.up * (over ? .8f : -1f) + facing.forward * (over ? .35f : 0f)).normalized, cross * .8f).normalized;
            Vector3 last = pole[i].sqrMagnitude > .01f ? facing.TransformDirection(pole[i]) : natural;
            Vector3 side = Vector3.ProjectOnPlane(natural, dir);
            if (side.sqrMagnitude < .001f) side = Vector3.ProjectOnPlane(facing.forward, dir);
            side.Normalize();
            float best = float.MaxValue; Vector3 pick = side;
            for (int k = 0; k < 24; k++)
            {
                Vector3 way = Quaternion.AngleAxis(k * 15f, dir) * side;
                Vector3 e = middle + way * bend;
                float cost = .035f * (1f - Vector3.Dot(way, natural)) + .03f * (1f - Vector3.Dot(way, last));
                for (int s = 1; s <= 5; s++)
                {
                    Vector3 p = s < 2 ? Vector3.Lerp(from, e, .8f) : Vector3.Lerp(e, wrist, (s - 2) / 3f);
                    cost += Mathf.Max(0f, InChest(p, ArmRadius, out _)) + Mathf.Max(0f, InHelmet(p, ArmRadius, out _));
                }
                if (armsDone > 0) cost += 4f * Mathf.Max(0f, 1.8f * ArmRadius - Apart(e, Vector3.Lerp(e, wrist, .85f), elbowAt[1 - i], Vector3.Lerp(elbowAt[1 - i], wristAt[1 - i], .85f)));
                if (cost < best) { best = cost; pick = way; }
            }
            float dt = Mathf.Max(Time.deltaTime, 0f);
            Vector3 eased = Vector3.ProjectOnPlane(Vector3.Slerp(last, pick, 1f - Mathf.Exp(-Ease * dt)), dir);
            pick = eased.sqrMagnitude > .01f ? eased.normalized : pick;
            pole[i] = facing.InverseTransformDirection(pick);
            armsDone++; wristAt[i] = wrist;
            return elbowAt[i] = middle + pick * bend;
        }

        /// <summary>The nearest two lines come to each other.</summary>
        static float Apart(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 u = b - a, v = d - c, w = a - c;
            float uu = Vector3.Dot(u, u), uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w);
            float den = uu * vv - uv * uv;
            float s = den < 1e-7f ? 0f : Mathf.Clamp01((uv * vw - vv * uw) / den);
            float t = vv < 1e-7f ? 0f : Mathf.Clamp01((uv * s + vw) / vv);
            s = uu < 1e-7f ? 0f : Mathf.Clamp01((uv * t - uw) / uu);
            return (a + u * s - c - v * t).magnitude;
        }

        const float RunFrom = 4.4f;         // m/s: faster than this he runs, and the running legs take over
        readonly GoalieFeet feet = new GoalieFeet();
        Vector3 bodyWas, going;
        float walk, clip, walkTime = -1f;

        /// <summary>His legs go to where his feet are standing or stepping. A save clip says where they should go, and he steps there. In a run the running legs take over.</summary>
        internal void Walk(Athlete a, bool saving)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(facing.forward, Vector3.up);
            if (ahead.sqrMagnitude < .01f) return;
            ahead.Normalize();
            float now = Time.time, dt = walkTime < 0f ? 0f : now - walkTime;
            walkTime = now;
            Vector3 body = a.Ground;
            if (dt > 0f)
            {
                Vector3 v = (body - bodyWas) / dt; v.y = 0f;
                going = v.sqrMagnitude > 400f ? Vector3.zero : Vector3.Lerp(going, v, 1f - Mathf.Exp(-dt * 25f));
                bodyWas = body;
            }
            else if (bodyWas == Vector3.zero) bodyWas = body;
            float floor = body.y + ankle, yaw = Quaternion.LookRotation(ahead).eulerAngles.y;
            bool own = !a.Stunned && going.magnitude < RunFrom;
            if (own && walk <= 0f) walk = 1f; // his feet are where the clip left them
            else walk = Mathf.MoveTowards(walk, own ? 1f : 0f, dt / .1f);
            if (walk <= 0f)
            {
                for (int i = 0; i < 2; i++) feet.Put(i, foot[i].position, foot[i].position.y - floor, FootYaw(i, ahead));
                return;
            }
            clip = Mathf.MoveTowards(clip, saving ? 1f : 0f, dt / .12f);
            if (saving) feet.Save(foot[0].position, FootYaw(0, ahead), foot[1].position, FootYaw(1, ahead), dt);
            else feet.Tick(body, yaw, going, a.goalieReady, dt);
            for (int i = 0; i < 2; i++)
            {
                Vector3 to = feet.At(i); to.y += floor;
                Quaternion turn = Quaternion.Euler(16f * feet.Step(i), feet.Yaw(i), 0f) * footLevel[i], was = foot[i].rotation;
                turn = Quaternion.Slerp(turn, Quaternion.AngleAxis(Mathf.DeltaAngle(FootYaw(i, ahead), feet.Yaw(i)), Vector3.up) * was, clip); // his heel comes up as the clip has it
                if (saving) to.y = Mathf.Max(to.y, foot[i].position.y);
                BendLeg(i, Vector3.Lerp(foot[i].position, to, walk), ahead);
                foot[i].rotation = Quaternion.Slerp(was, turn, walk);
            }
        }

        float FootYaw(int i, Vector3 ahead)
        {
            Vector3 toe = Vector3.ProjectOnPlane(foot[i].rotation * (Quaternion.Inverse(footLevel[i]) * Vector3.forward), Vector3.up);
            return Quaternion.LookRotation(toe.sqrMagnitude > .05f ? toe : ahead).eulerAngles.y;
        }

        /// <summary>Thigh and shin so the ankle is there, the knee forward and a little out.</summary>
        void BendLeg(int i, Vector3 to, Vector3 ahead)
        {
            Vector3 hip = thigh[i].position, knee = shin[i].position, d = to - hip;
            float a = (knee - hip).magnitude, b = (foot[i].position - knee).magnitude;
            float far = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + .02f, a + b - .001f);
            Vector3 dir = d.normalized;
            float cos = Mathf.Clamp((a * a + far * far - b * b) / (2f * a * far), -1f, 1f);
            Vector3 natural = (ahead + facing.right * ((i == 0 ? -1f : 1f) * .35f)).normalized, posed = Vector3.ProjectOnPlane(knee - hip, foot[i].position - hip);
            if (posed.sqrMagnitude > 1e-5f) natural = Vector3.Slerp(natural, posed.normalized, clip); // a save keeps its own knees
            Vector3 bend = Vector3.ProjectOnPlane(natural, dir).normalized;
            Vector3 k = hip + dir * (a * cos) + bend * (a * Mathf.Sqrt(1f - cos * cos));
            thigh[i].rotation = Quaternion.FromToRotation(knee - hip, k - hip) * thigh[i].rotation;
            shin[i].rotation = Quaternion.FromToRotation(foot[i].position - shin[i].position, hip + dir * far - shin[i].position) * shin[i].rotation;
        }

        /// <summary>Knees bend so his feet stay on the grass instead of sinking into it.</summary>
        internal void Stand(float ground)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(facing.forward, Vector3.up);
            if (ahead.sqrMagnitude < .01f) return;
            ahead.Normalize();
            for (int i = 0; i < 2; i++)
            {
                Vector3 hip = thigh[i].position, knee = shin[i].position, at = foot[i].position;
                float floor = ground + ankle, sunk = floor - at.y;
                float near = Mathf.InverseLerp(-.06f, 0f, sunk);
                if (near <= 0f) continue;
                Quaternion turn = foot[i].rotation;
                Vector3 toe = Vector3.ProjectOnPlane(turn * (Quaternion.Inverse(footLevel[i]) * Vector3.forward), Vector3.up);
                Quaternion flat = (toe.sqrMagnitude > .05f ? Quaternion.LookRotation(toe) : Quaternion.LookRotation(ahead)) * footLevel[i];
                if (sunk > 0f)
                {
                    Vector3 to = at + Vector3.up * sunk;
                    float a = (knee - hip).magnitude, b = (at - knee).magnitude;
                    Vector3 d = to - hip;
                    // too close under him to fold the leg: the foot goes a little wider
                    float least = Mathf.Abs(a - b) + .12f;
                    if (d.magnitude < least)
                    {
                        Vector3 wide = facing.right * (i == 0 ? -1f : 1f); wide.y = 0f; wide.Normalize();
                        to += wide * Mathf.Sqrt(Mathf.Max(0f, least * least - d.sqrMagnitude));
                        d = to - hip;
                    }
                    float far = Mathf.Min(d.magnitude, a + b - .001f);
                    Vector3 dir = d.normalized;
                    float cos = Mathf.Clamp((a * a + far * far - b * b) / (2f * a * far), -1f, 1f);
                    Vector3 bend = Vector3.ProjectOnPlane(knee - hip, dir) + ahead * .12f + facing.right * ((i == 0 ? -1f : 1f) * (.05f + LegGap));
                    bend = Vector3.ProjectOnPlane(bend, dir).normalized;
                    Vector3 k = hip + dir * (a * cos) + bend * (a * Mathf.Sqrt(1f - cos * cos));
                    thigh[i].rotation = Quaternion.FromToRotation(knee - hip, k - hip) * thigh[i].rotation;
                    shin[i].rotation = Quaternion.FromToRotation(foot[i].position - shin[i].position, to - shin[i].position) * shin[i].rotation;
                }
                foot[i].rotation = Quaternion.Slerp(turn, flat, near);
            }
        }
    }
}
