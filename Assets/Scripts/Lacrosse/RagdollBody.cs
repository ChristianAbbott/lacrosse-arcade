using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// A small loose body made of points and fixed-length links: big hits throw it, gravity and the grass stop it, and muscles
    /// bring it back to its feet. Its own little simulation rather than rigidbodies, so a flattened player can never knock the
    /// ball, the goal or anybody else about, and how far he flies stays under control.
    /// </summary>
    public sealed class RagdollBody
    {
        // ---- the points
        public const int Pelvis = 0, Neck = 1, Head = 2, ShoulderL = 3, ShoulderR = 4, ElbowL = 5, ElbowR = 6, WristL = 7, WristR = 8,
            HipL = 9, HipR = 10, KneeL = 11, KneeR = 12, AnkleL = 13, AnkleR = 14, Butt = 15, Tip = 16, Count = 17;

        const float Step = 1f / 120f;
        const float Gravity = 13f;             // a bit more than real: he drops, he does not float
        const int Passes = 8;
        const float GroundGrip = 9f;           // how fast the grass stops a sliding body
        const float Follow = 30f, KeepUp = 0.3f; // how closely he slides along with the player's real position
        const float LimbDrag = 2.6f;           // stops arms and legs whipping about

        // how far each point stays above the grass (the thickness of the body there)
        static readonly float[] Thick = { 0.19f, 0.19f, 0.28f, 0.16f, 0.16f, 0.09f, 0.09f, 0.10f, 0.10f, 0.17f, 0.17f, 0.10f, 0.10f, 0.12f, 0.12f, 0.05f, 0.06f };
        // share of the hit each point takes: the top half is driven, the feet are left behind
        static readonly float[] Share = { 0.82f, 1.05f, 1.12f, 1.05f, 1.05f, 0.85f, 0.85f, 0.75f, 0.75f, 0.78f, 0.78f, 0.55f, 0.55f, 0.35f, 0.35f, 0.7f, 0.7f };

        struct Link { public int a, b; public float from, length, stiff; } // from = its length when the hit landed

        public readonly Vector3[] P = new Vector3[Count];
        readonly Vector3[] old = new Vector3[Count], vel = new Vector3[Count];
        readonly Link[] links = new Link[32];
        int linkCount;
        float gripAt;          // where along the stick (0 butt, 1 tip) the holding hand is
        int gripHand = -1;     // -1 = no stick in his hands
        Vector3 homeWas, homeVel; // where the player really is, and how fast that is moving
        float spare;           // time not simulated yet
        float age;             // seconds since the hit
        const float ArmSettle = 0.2f; // stretched arms are back to normal length after this long
        float leg, arm, torso; // body sizes, for the joint limits

        /// <summary>Which hand has the stick (WristL or WristR), or -1.</summary>
        public int GripHand { get { return gripHand; } }

        // ---------------------------------------------------------------- start

        /// <summary>Take over from the pose he is in. The points in 'pose' are where his joints are now.</summary>
        /// <param name="armSlack">How much longer than normal his arms are drawn right now (left, right); they go back to normal length.</param>
        public void Begin(Vector3[] pose, Vector3 home, bool holdsStick, Vector2 armSlack, Vector3 carried, Vector3 hit, float lift, Vector3 twist)
        {
            for (int i = 0; i < Count; i++) old[i] = P[i] = pose[i];
            spare = age = 0f;
            homeWas = home;
            linkCount = 0;

            // trunk: nearly rigid across, a little give in bend and twist
            Join(Pelvis, HipL, 1f); Join(Pelvis, HipR, 1f); Join(HipL, HipR, 1f);
            Join(Neck, ShoulderL, 1f); Join(Neck, ShoulderR, 1f); Join(ShoulderL, ShoulderR, 1f);
            Join(Pelvis, Neck, 1f);
            Join(Pelvis, ShoulderL, 0.6f); Join(Pelvis, ShoulderR, 0.6f); Join(Neck, HipL, 0.6f); Join(Neck, HipR, 0.6f);
            Join(ShoulderL, HipL, 0.25f); Join(ShoulderR, HipR, 0.25f); Join(ShoulderL, HipR, 0.25f); Join(ShoulderR, HipL, 0.25f);
            Join(Neck, Head, 1f); Join(Head, ShoulderL, 0.12f); Join(Head, ShoulderR, 0.12f); Join(Head, Pelvis, 0.12f);
            // limbs
            Join(HipL, KneeL, 1f); Join(KneeL, AnkleL, 1f); Join(HipR, KneeR, 1f); Join(KneeR, AnkleR, 1f);
            Join(ShoulderL, ElbowL, 1f, armSlack.x); Join(ElbowL, WristL, 1f, armSlack.x);
            Join(ShoulderR, ElbowR, 1f, armSlack.y); Join(ElbowR, WristR, 1f, armSlack.y);

            leg = LengthOf(HipL, KneeL) + LengthOf(KneeL, AnkleL);
            arm = LengthOf(ShoulderL, ElbowL) + LengthOf(ElbowL, WristL);
            torso = LengthOf(Pelvis, Neck);

            gripHand = -1;
            if (holdsStick)
            {
                Join(Butt, Tip, 1f);
                Vector3 shaft = P[Tip] - P[Butt];
                float atL = Along(WristL, shaft), atR = Along(WristR, shaft);
                gripHand = atL > atR ? WristL : WristR; // he hangs on with the top hand
                gripAt = Mathf.Clamp(Mathf.Max(atL, atR), 0.1f, 0.9f);
            }

            Vector3 middle = P[Pelvis];
            for (int i = 0; i < Count; i++)
                vel[i] = carried + hit * Share[i] + Vector3.up * (lift * (0.6f + 0.4f * Share[i])) + Vector3.Cross(twist, P[i] - middle);
        }

        float Along(int hand, Vector3 shaft) { return Vector3.Dot(P[hand] - P[Butt], shaft) / Mathf.Max(0.0001f, shaft.sqrMagnitude); }

        void Join(int a, int b, float stiff, float slack = 1f)
        {
            float now = Vector3.Distance(P[a], P[b]);
            links[linkCount++] = new Link { a = a, b = b, stiff = stiff, from = now, length = now / Mathf.Max(1f, slack) };
        }

        float LengthOf(int a, int b)
        {
            for (int i = 0; i < linkCount; i++) if (links[i].a == a && links[i].b == b) return links[i].length;
            return 0f;
        }

        // ---------------------------------------------------------------- every frame

        /// <summary>Advance the body.</summary>
        /// <param name="home">Where the player really is on the field: the body is kept near him.</param>
        /// <param name="stand">His normal standing pose this frame, used while he gets up.</param>
        /// <param name="getUp">0 = limp, 0 to 1 = getting back to his feet.</param>
        public void Tick(float dt, Vector3 home, Vector3[] stand, float getUp)
        {
            if (dt <= 0f) return;
            homeVel = Vector3.ClampMagnitude((home - homeWas) / dt, 14f);
            homeWas = home;
            spare = Mathf.Min(spare + dt, 0.1f);
            while (spare >= Step)
            {
                spare -= Step;
                OneStep(home, stand, getUp);
            }
        }

        void OneStep(Vector3 home, Vector3[] stand, float getUp)
        {
            Vector3 drift = Vector3.zero;
            for (int i = 0; i <= Head; i++) drift += vel[i] / 3f;
            Vector3 pull = home - P[Pelvis];
            pull += (homeVel - drift) * KeepUp;
            pull.y = 0f;
            pull = Vector3.ClampMagnitude(pull * Follow, 45f);

            for (int i = 0; i < Count; i++)
            {
                old[i] = P[i];
                vel[i] += (pull + Vector3.down * Gravity) * Step;
                vel[i] = Vector3.Lerp(vel[i], drift + Vector3.up * (vel[i].y - drift.y), LimbDrag * Step);
                P[i] += vel[i] * Step;
            }

            if (getUp > 0f) Muscles(stand, getUp);
            age += Step;
            float settle = Mathf.SmoothStep(0f, 1f, age / ArmSettle);
            for (int n = 0; n < Passes; n++) Hold(settle);

            for (int i = 0; i < Count; i++)
            {
                vel[i] = (P[i] - old[i]) / Step;
                if (P[i].y <= Thick[i] + 0.004f)
                {
                    vel[i].y = Mathf.Max(0f, vel[i].y);
                    float grip = Mathf.Exp(-GroundGrip * Step);
                    vel[i].x *= grip;
                    vel[i].z *= grip;
                }
                vel[i] = Vector3.ClampMagnitude(vel[i], 16f);
            }
        }

        // the links, the grass and what a body cannot do
        void Hold(float settle)
        {
            for (int i = 0; i < linkCount; i++)
            {
                Link l = links[i];
                Vector3 d = P[l.b] - P[l.a];
                float m = d.magnitude;
                if (m < 0.0001f) continue;
                d *= 0.5f * l.stiff * (m - Mathf.Lerp(l.from, l.length, settle)) / m;
                P[l.a] += d;
                P[l.b] -= d;
            }

            // knees bend forward only, elbows back only; neither folds flat
            Vector3 right = P[HipR] - P[HipL], up = P[Neck] - P[Pelvis];
            Vector3 front = Vector3.Cross(right, up).normalized;
            Bend(HipL, KneeL, AnkleL, front, 0.4f * leg);
            Bend(HipR, KneeR, AnkleR, front, 0.4f * leg);
            Bend(ShoulderL, ElbowL, WristL, -front, 0.4f * arm);
            Bend(ShoulderR, ElbowR, WristR, -front, 0.4f * arm);

            Apart(KneeL, KneeR, 0.2f); Apart(AnkleL, AnkleR, 0.2f);
            Apart(KneeL, Neck, 0.6f * torso); Apart(KneeR, Neck, 0.6f * torso); // hips do not fold him in half
            Apart(Head, Pelvis, 1.35f * torso);
            Apart(ElbowL, Pelvis, 0.3f); Apart(ElbowR, Pelvis, 0.3f);
            Apart(WristL, Pelvis, 0.24f); Apart(WristR, Pelvis, 0.24f);
            Apart(WristL, Neck, 0.24f); Apart(WristR, Neck, 0.24f);

            if (gripHand >= 0)
            {
                Vector3 off = P[gripHand] - Vector3.Lerp(P[Butt], P[Tip], gripAt);
                P[gripHand] -= off * 0.3f; // the stick is light: it mostly follows the hand
                P[Butt] += off * 0.7f;
                P[Tip] += off * 0.7f;
            }

            for (int i = 0; i < Count; i++)
                if (P[i].y < Thick[i]) P[i].y = Thick[i];
        }

        void Bend(int top, int mid, int end, Vector3 way, float shortest)
        {
            Vector3 half = 0.5f * (P[top] + P[end]);
            float wrong = 0.015f - Vector3.Dot(P[mid] - half, way);
            if (wrong > 0f)
            {
                P[mid] += way * (wrong * 0.5f);
                P[top] -= way * (wrong * 0.25f);
                P[end] -= way * (wrong * 0.25f);
            }
            Apart(top, end, shortest);
        }

        void Apart(int a, int b, float least)
        {
            Vector3 d = P[b] - P[a];
            float m = d.magnitude;
            if (m >= least || m < 0.0001f) return;
            d *= 0.5f * (m - least) / m;
            P[a] += d;
            P[b] -= d;
        }

        // ---------------------------------------------------------------- getting up

        /// <summary>Feet under him first, then a crouch leaning over them, then up straight.</summary>
        void Muscles(Vector3[] stand, float t)
        {
            Vector3 feet = 0.5f * (stand[AnkleL] + stand[AnkleR]);
            Vector3 right = stand[HipR] - stand[HipL];
            right.y = 0f;
            right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;
            Vector3 front = Vector3.Cross(right, Vector3.up);

            float gather = Mathf.SmoothStep(0f, 1f, t / 0.45f), rise = Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.6f);
            float standHeight = stand[Pelvis].y, crouch = Mathf.Lerp(Mathf.Min(P[Pelvis].y, 0.4f * standHeight), 0.5f * standHeight, gather);
            Vector3 hip = stand[Pelvis];
            hip.y = Mathf.Lerp(crouch, standHeight, rise);
            hip -= front * (0.18f * gather * (1f - rise)); // sits back over his heels while he is low
            Quaternion lean = Quaternion.AngleAxis(48f * (1f - rise), right);

            float body = Mathf.Lerp(2f, 24f, t * t), leftover = Mathf.Lerp(0f, 26f, rise);
            for (int i = 0; i < Count; i++)
            {
                Vector3 to;
                float rate;
                if (i == AnkleL || i == AnkleR) { to = stand[i]; rate = Mathf.Lerp(6f, 40f, gather); }
                else if (i == KneeL || i == KneeR)
                {
                    int foot = i == KneeL ? AnkleL : AnkleR, top = i == KneeL ? HipL : HipR;
                    to = Vector3.Lerp(0.5f * (P[foot] + P[top]) + front * (0.3f * leg * (1f - rise)), stand[i], rise);
                    rate = Mathf.Lerp(4f, 26f, gather);
                }
                else
                {
                    to = hip + lean * (stand[i] - stand[Pelvis]);
                    bool limb = i >= ElbowL && i <= WristR || i >= Butt;
                    rate = limb ? leftover : body;
                }
                if (i >= Butt && gripHand < 0) continue;
                // move the point and its past together: muscles place him, they do not fling him
                Vector3 move = (to - P[i]) * (1f - Mathf.Exp(-rate * Step));
                P[i] += move;
                old[i] += move * 0.85f;
                P[i].y += Gravity * Step * Step * Mathf.Clamp01(rate / 20f);
            }
        }
    }
}
