using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Catching a ball out of the air, for field players. The stick goes to where the ball will be and he has it when the ball
    /// meets the head: being near it is not enough. He shows the passer a target beside his helmet, opens his chest to the ball,
    /// reaches, and gives with it as it lands. The same goes for a defender who picks off a pass.
    /// Spots here are metres from where he stands, x to his stick side, z ahead.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        static readonly Vector3 TargetSpot = new Vector3(0.68f, 1.85f, 0.5f); // where he shows the passer the head of his stick
        const float SeeCatch = 0.5f;           // s before the ball gets there that he starts to go for it
        const float ReachSecs = 0.3f;          // s the reach itself takes, at most
        const float LeastEnter = 0.1f;         // s, at least, to get the stick from how he was carrying it into the reach: quicker reads as a jump
        const float ReachPace = 14f;           // m/s the head of the stick can move
        const float ReachFar = 1.15f;          // m from his hands' usual place to the head, at full stretch
        const float CatchWithin = 0.33f;       // m from the middle of the pocket: in the head
        const float LowestCatch = 0.35f;       // m: a pass lower than this he lets drop and scoops
        const float GiveSecs = 0.18f, GiveMost = 0.24f; // the stick gives with the ball: how long, how far (m)
        const float OpenMost = 40f, OpenRate = 220f;    // degrees his chest turns to the ball on the run, and how fast
        const float LeadMost = 6f;             // m ahead of a running man a pass is thrown, at most

        bool reachOn;                   // the stick is going for a ball in the air this frame, or giving with one
        Vector3 reachAt, reachFace = Vector3.forward;
        FieldStickV3.Sample reachSample;
        float caughtAt = -9f;           // when he last caught one out of the air
        Vector3 giveFrom, giveWay;
        Vector3 metHead, metBall;       // the pocket and the ball last frame
        int metFrame = -9;
        float openYaw;                  // how far his chest is turned to the ball, degrees

        float HandSign { get { return handT >= 0f ? 1f : -1f; } }

        /// <summary>From his feet to the target he shows, level.</summary>
        Vector3 CatchOffset { get { Vector3 o = LevelYaw() * Mirror(TargetSpot, HandSign); o.y = 0f; return o; } }

        /// <summary>Where the head of his stick will be waiting this many seconds from now.</summary>
        internal Vector3 CatchSpotIn(float secs)
        {
            Vector3 run = velocity * secs;
            run.y = 0f;
            Vector3 at = Pos + Vector3.ClampMagnitude(run, LeadMost);
            at.x = Mathf.Clamp(at.x, -LacrosseMatch.HalfWid + 0.8f, LacrosseMatch.HalfWid - 0.8f);
            at.z = Mathf.Clamp(at.z, -LacrosseMatch.HalfLen + 0.8f, LacrosseMatch.HalfLen - 0.8f);
            return at + CatchOffset + Vector3.up * TargetSpot.y;
        }

        /// <summary>This ball is one he may take out of the air.</summary>
        bool MayCatch(Ball b)
        {
            if (isGoalie || Out || !hasStick || Stunned || drawSet || draw != DrawState.Off || b.holder != null || b.rb.isKinematic) return false;
            if (Time.time < cantPickupUntil || match.phase != LacrosseMatch.Phase.Playing || match.Recouping) return false;
            if (match.AwardActive && match.ballAward != this) return false;
            if (b.lastKind == Ball.ThrowKind.Shot && b.Velocity.magnitude > 10f) return false;
            if (PassGoingBy(b)) return passRead == b.throwId && pickHow != Pick.Nothing;
            if (b.lastKind == Ball.ThrowKind.Loose) return Time.time - b.releasedAt >= KnockedLoose;
            Athlete to = b.intended;
            if (b.lastKind != Ball.ThrowKind.Pass || to == null || to == this || to.team != team || b.grounded) return true;
            // a pass for a teammate: hands off until it has gone by him
            Vector3 left = to.Pos - b.transform.position, v = b.Velocity;
            return to.Stunned || to.Out || !to.hasStick || left.x * v.x + left.z * v.z < 0f;
        }

        /// <summary>The best moment on the ball's flight for him to meet it: nearest to where he likes to catch.</summary>
        bool Meeting(Ball b, out Vector3 spot, out float secs)
        {
            spot = TargetSpot;
            secs = 0f;
            float lowest = b.lastKind == Ball.ThrowKind.Pass && !b.grounded ? LowestCatch : CatchAgainAt, best = 1e9f;
            Quaternion level = Quaternion.Inverse(LevelYaw());
            Vector3 run = new Vector3(velocity.x, 0f, velocity.z);
            for (int i = 0; i <= 34; i++)
            {
                float t = SeeCatch * i / 34f;
                Vector3 q = b.FlightAt(t);
                if (q.y < lowest) { if (b.Velocity.y <= 0f) break; continue; }
                Vector3 p = Mirror(level * (q - Ground - run * t), HandSign);
                float off = (p - TargetSpot).sqrMagnitude;
                if (off >= best) continue;
                best = off;
                spot = p;
                secs = t;
            }
            return best < 1e8f;
        }

        float reachShown;
        /// <summary>How far into a reach he is, eased (0 to 1): the body stays upright by this much.</summary>
        internal float ReachShown { get { return Mathf.SmoothStep(0f, 1f, reachShown); } }

        /// <summary>Once a frame, before the stick is posed.</summary>
        void TickReach(float dt)
        {
            PickReach(dt);
            reachShown = Mathf.MoveTowards(reachShown, reachOn ? 1f : 0f, dt / (reachOn ? 0.12f : 0.25f));
        }

        void PickReach(float dt)
        {
            bool was = reachOn;
            reachOn = false;
            Ball b = match.ball;
            if (HasBall && Time.time - caughtAt < GiveSecs && shotPhase == ShotPhase.None && !pendingThrow)
            {
                reachOn = true;
                reachAt = giveFrom + giveWay * (1f - Mathf.Exp(-(Time.time - caughtAt) / 0.05f));
                HoldReach(was, dt);
                return;
            }
            if (!isGoalie && !HasBall && dt > 0f && MayCatch(b))
            {
                Vector3 spot;
                float secs;
                bool mine = PassComingToMe(), found = Meeting(b, out spot, out secs);
                bool soon = found && secs < SeeCatch - 0.001f;                    // it comes nearest within the time he looks ahead
                bool gone = found && secs <= 0f && (spot - TargetSpot).magnitude > ReachFar;
                bool near = soon && (Reachable(spot) - spot).magnitude < CatchWithin;
                reachOn = !gone && (near || mine);
                if (reachOn)
                {
                    Vector3 to = soon ? Reachable(spot) : TargetSpot;
                    if (!was)
                    {
                        reachAt = near ? to : TargetSpot;
                        EnterPose(dt, near ? Mathf.Clamp(0.6f * secs, LeastEnter, 0.2f) : 0.2f);
                    }
                    else
                    {
                        // it gets there as the ball does, and not before
                        float share = soon && secs < ReachSecs ? dt / Mathf.Max(secs - 0.02f, dt) : 1f - Mathf.Exp(-6f * dt);
                        reachAt = Vector3.MoveTowards(reachAt, Vector3.Lerp(reachAt, to, share), ReachPace * dt);
                    }
                    Vector3 face = -Mirror(Quaternion.Inverse(LevelYaw()) * b.Velocity, HandSign);
                    if (face.sqrMagnitude > 1f) reachFace = Vector3.Slerp(reachFace, face.normalized, was ? 1f - Mathf.Exp(-14f * dt) : 1f);
                    HoldReach(was, dt);
                }
            }
            if (was && !reachOn) leftV41At = Time.time - dt;
        }

        const float HeldTurn = 15f; // radians a second: the fastest the shaft of a held reach may swing

        /// <summary>Pose the stick for the reach. After its first frame it moves there, it does not jump.</summary>
        void HoldReach(bool was, float dt)
        {
            FieldStickV3.Sample held = HoldStick(reachAt, reachFace);
            if (was)
            {
                held.pocket = Vector3.MoveTowards(reachSample.pocket, held.pocket, ReachPace * dt);
                held.shaft = Vector3.RotateTowards(reachSample.shaft, held.shaft, HeldTurn * dt, 0f).normalized;
            }
            reachSample = held;
        }

        /// <summary>His hands' usual place for a ball there: they drop for a low one and come across for one on the far side.</summary>
        static Vector3 ReachHands(Vector3 p)
        {
            float across = Mathf.InverseLerp(0.3f, -0.5f, p.x);
            return new Vector3(Mathf.Lerp(0.34f, 0.04f, across), Mathf.Lerp(1f, 1.34f, Mathf.InverseLerp(0.4f, 2.3f, p.y)), Mathf.Lerp(0.38f, 0.5f, across));
        }

        static Vector3 Reachable(Vector3 p)
        {
            Vector3 hands = ReachHands(p);
            p = hands + Vector3.ClampMagnitude(p - hands, ReachFar);
            p.y = Mathf.Max(p.y, 0.3f);
            return p;
        }

        /// <summary>How he holds the stick with its pocket there and the open side turned this way, clear of his helmet and chest.</summary>
        FieldStickV3.Sample HoldStick(Vector3 p, Vector3 face)
        {
            float length = RigPocket.magnitude;
            Vector3 hands = ReachHands(p);
            // a ball close to his hands: they drop, so the stick stands up in front of him instead of poking him in the stomach
            hands.y -= 0.6f * Mathf.Clamp01(1f - (p - hands).magnitude / length);
            Vector3 d = p - hands;
            d = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.up;
            Vector3 c = p - d * length;
            for (int pass = 0; pass < 8; pass++)
            {
                float deep = 0f;
                Vector3 at = Vector3.zero;
                for (int i = 0; i <= 14; i++)
                {
                    Vector3 q = c + d * Mathf.Lerp(-0.7f, length + 0.1f, i / 14f);
                    float inside = InsideBody(q);
                    if (inside > deep) { deep = inside; at = q; }
                }
                if (deep < 0.005f) break;
                // out to the stick side and in front of his face
                Vector3 away = new Vector3(at.x - 0.9f * helmetAt.x + 0.08f, 0f, Mathf.Max(at.z - helmetAt.z, 0f) + 0.05f);
                c += away.normalized * (deep * 1.1f);
            }
            return new FieldStickV3.Sample { pocket = c + d * length, shaft = d, face = face, rightHanded = true };
        }

        /// <summary>How deep this spot is in his helmet or his chest (metres, 0 = clear).</summary>
        float InsideBody(Vector3 p)
        {
            float head = 0.35f - (p - helmetAt).magnitude;
            float chest = 0f;
            if (p.y > 0.75f && p.y < helmetAt.y - 0.2f)
            {
                float up = Mathf.InverseLerp(0.95f, helmetAt.y - 0.45f, p.y); // the chest leans from the hips towards the head
                chest = 0.27f - new Vector2(p.x - helmetAt.x * up, p.z - helmetAt.z * up).magnitude;
            }
            return Mathf.Max(0f, Mathf.Max(head, chest));
        }

        static readonly Vector3 HelmetUpright = new Vector3(0f, 1.86f, 0.03f);
        const float HelmetFollow = 20f, HelmetAstray = 0.8f;
        Vector3 helmetAt = HelmetUpright; // where his drawn helmet is, in the level frame with x to the stick side

        /// <summary>The middle of the helmet as the art has posed it this frame (world space).</summary>
        internal void SeeHelmet(Vector3 centre)
        {
            Vector3 seen = Mirror(Quaternion.Inverse(LevelYaw()) * (centre - Ground), HandSign);
            if ((seen - HelmetUpright).sqrMagnitude > HelmetAstray * HelmetAstray) return; // knocked down
            helmetAt = Vector3.Lerp(helmetAt, seen, 1f - Mathf.Exp(-HelmetFollow * Time.deltaTime));
        }

        void ForgetHelmet() { helmetAt = HelmetUpright; }

        /// <summary>Is he standing square and still, so the helmet's place on the head bone can be measured?</summary>
        internal bool StandsSquare
        {
            get
            {
                return !isGoalie && !Out && !Stunned && !Reeling && !stance && !reachOn && !PickingUpStick && ScoopShown < 0.01f && velocity.magnitude < 0.2f &&
                       Vector3.Angle(facingRoot.up, Vector3.up) < 2f;
            }
        }

        internal Vector3 UprightHelmet { get { return Ground + LevelYaw() * HelmetUpright; } }

        /// <summary>Did the ball come into the head of his stick since the last frame?</summary>
        bool StickMeets(Ball b)
        {
            Vector3 head = pocket.position, ball = b.transform.position;
            Vector3 now = ball - head, before = metFrame == Time.frameCount - 1 ? metBall - metHead : now;
            metHead = head;
            metBall = ball;
            metFrame = Time.frameCount;
            if (!reachOn || !MayCatch(b)) return false;
            if ((before - now).sqrMagnitude > 9f) before = now; // one of them was moved
            Vector3 went = now - before;
            float u = went.sqrMagnitude > 1e-8f ? Mathf.Clamp01(-Vector3.Dot(before, went) / went.sqrMagnitude) : 1f;
            return (before + went * u).magnitude < CatchWithin;
        }

        /// <summary>He is about to have it, out of the air: the stick gives the way the ball was going.</summary>
        void StartGive(Ball b)
        {
            caughtAt = Time.time;
            giveFrom = reachAt;
            Vector3 v = Mirror(Quaternion.Inverse(LevelYaw()) * (b.Velocity - velocity), HandSign);
            giveWay = Vector3.ClampMagnitude(v * 0.013f, GiveMost);
        }

        /// <summary>His chest opens to a pass that is on its way while his legs keep running. Degrees off the way he runs.</summary>
        float CatchTurn(float dt)
        {
            float want = 0f;
            Ball b = match.ball;
            if (!isGoalie && PassComingToMe() && !b.grounded && !Stunned)
            {
                Vector3 to = b.transform.position - Pos;
                to.y = 0f;
                if (to.sqrMagnitude > 1f)
                {
                    float angle = Vector3.SignedAngle(yawRot * Vector3.forward, to, Vector3.up);
                    if (Mathf.Abs(angle) > 150f) angle = 150f * (openYaw != 0f ? Mathf.Sign(openYaw) : HandSign); // straight behind him: over the stick shoulder
                    want = Mathf.Clamp(angle, -OpenMost, OpenMost);
                }
                else want = openYaw;
            }
            openYaw = Mathf.MoveTowards(openYaw, want, OpenRate * dt);
            return openYaw;
        }
    }
}
