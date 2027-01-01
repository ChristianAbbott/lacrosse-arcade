using UnityEngine;

namespace Crosse
{
    public partial class Ball : MonoBehaviour
    {
        public Rigidbody rb;
        public SphereCollider col;
        public Athlete holder;
        /// <summary>Lighter than real gravity so shots stay flat and arcade-y.</summary>
        public float gravityScale = Floaty;
        const float Floaty = 0.45f;

        public Vector3 Velocity { get { return LacrosseMatch.Puppet ? mirrored : rb.linearVelocity; } }

        Vector3 mirrored;
        /// <summary>A guest in an online game: the ball is where the host says it is.</summary>
        internal void Mirror(Vector3 at, Vector3 velocity)
        {
            rb.isKinematic = true;
            col.enabled = false;
            transform.position = at;
            mirrored = velocity;
        }

        /// <summary>A deliberate bounce shot: it skips off the grass once, keeping most of its pace, instead of dying on the ground.</summary>
        public bool bounceShot;
        public bool hasBounced;
        /// <summary>It has been on the grass since it last left a stick: from then on it is a ground ball.</summary>
        [System.NonSerialized] public bool grounded;
        /// <summary>When it last left a stick.</summary>
        [System.NonSerialized] public float releasedAt;
        public const float BounceUp = 0.72f, BounceFwd = 0.88f;

        public static Ball Create(Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Ball";
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * 0.4f;
            // the ball you see is its own object, so it can flow out of the stick while the real one is already on its way
            var skin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            skin.name = "BallSkin";
            Object.Destroy(skin.GetComponent<Collider>());
            skin.GetComponent<Renderer>().sharedMaterial = Mats.Get(Mats.BallColor, 0.5f);
            skin.transform.SetParent(parent, false);
            skin.transform.localScale = go.transform.localScale * 0.5f; // the approved look: half the size of the real one
            Object.Destroy(go.GetComponent<MeshRenderer>());
            Object.Destroy(go.GetComponent<MeshFilter>());

            var b = go.AddComponent<Ball>();
            b.skin = skin.transform;
            b.feel = BallFeel.Attach(skin.transform);
            skin.AddComponent<BallSkinFollow>().ball = b;
            b.col = go.GetComponent<SphereCollider>();
            b.rb = go.AddComponent<Rigidbody>();
            b.rb.mass = 0.2f;
            b.rb.linearDamping = 0.12f;
            b.rb.angularDamping = 0.5f;
            b.rb.interpolation = RigidbodyInterpolation.Interpolate;
            b.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var pm = new PhysicsMaterial("BallMat");
            pm.bounciness = 0.32f;
            pm.dynamicFriction = 0.5f;
            pm.staticFriction = 0.5f;
            pm.bounceCombine = PhysicsMaterialCombine.Maximum;
            b.col.sharedMaterial = pm;
            return b;
        }

        void FixedUpdate()
        {
            if (holder == null && !rb.isKinematic)
            {
                AddKnot(Time.fixedTime, transform.position);
                pathEnd = Time.fixedTime + Time.fixedDeltaTime;
                if (transform.position.y < 0.26f) { grounded = true; gravityScale = Floaty; }
                rb.AddForce(Physics.gravity * (gravityScale - 1f), ForceMode.Acceleration);
                BendToStick();
                LimitPop();

                // bounce shot: skip off the grass once
                if (bounceShot && !hasBounced)
                {
                    Vector3 bv = rb.linearVelocity;
                    if (bv.y < 0f && transform.position.y + bv.y * Time.fixedDeltaTime <= 0.21f)
                    {
                        hasBounced = true;
                        Vector3 bp = transform.position; bp.y = 0.22f;
                        rb.position = bp;
                        feel.Squash(bv);
                        rb.linearVelocity = new Vector3(bv.x * BounceFwd, -bv.y * BounceUp, bv.z * BounceFwd);
                        Sfx.Play(Sfx.Bounce);
                        bouncedAt = Time.time;
                    }
                }

                // Grass: a ball on the ground loses speed quickly and dies in place after a short roll.
                if (transform.position.y < 0.3f && Mathf.Abs(rb.linearVelocity.y) < 2.5f && !bounceShot) // a bounce shot keeps its pace
                {
                    Vector3 v = rb.linearVelocity;
                    Vector3 h = new Vector3(v.x, 0f, v.z);
                    float sp = h.magnitude;
                    if (sp > 0.001f)
                    {
                        float drop = (5.5f + sp * 1.4f) * Time.fixedDeltaTime;   // constant grass drag + speed-proportional drag
                        float ns = sp - drop;
                        if (ns < 0.35f) ns = 0f;                                   // settles instead of creeping forever
                        h = h / sp * ns;
                        rb.linearVelocity = new Vector3(h.x, v.y, h.z);
                        if (ns == 0f) rb.angularVelocity = Vector3.zero;
                        else rb.angularVelocity *= 0.9f;
                    }
                }
            }
        }

        const float PopApex = 5f; // m: as high as a deflected or loose ball goes (about two and a half players)
        bool knocked;             // it has hit something, or been knocked, since it last left a stick

        /// <summary>A deflection can go up high, but not out of sight: cap how fast it rises so it tops out at PopApex.</summary>
        void LimitPop()
        {
            if (!knocked && lastKind != ThrowKind.Loose) return;
            Vector3 v = rb.linearVelocity;
            if (v.y <= 0f) return;
            float most = Mathf.Sqrt(2f * -Physics.gravity.y * gravityScale * Mathf.Max(0f, PopApex - transform.position.y));
            if (v.y > most) rb.linearVelocity = new Vector3(v.x, most, v.z);
        }

        const float FlowSecs = 0.12f; // how long the ball you see takes to catch up with a release
        const float CatchFlowMost = 0.18f, CatchFlowLeast = 0.05f; // the same for a catch: a hard one is in the pocket sooner
        Transform skin;
        /// <summary>The ball you see (the real one has no renderer).</summary>
        public Transform Skin { get { return skin; } }
        internal BallFeel feel;       // its stretch, squash and wind trail
        Vector3 flowOff, drawnAt;     // drawnAt = where the ball you see was last frame
        float flowAt = -9f, flowFor = FlowSecs;
        bool shownAt;                 // the ball you see is held at a spot (under the sticks of a face-off)
        Vector3 showSpot;

        /// <summary>Draw the ball here until it is next moved or picked up. The real one stays where it is.</summary>
        public void ShowAt(Vector3 spot) { shownAt = true; showSpot = spot; }

        void LateUpdate()
        {
            if (holder != null && !LacrosseMatch.Puppet)
            {
                // cradling: the ball works side to side in the pocket while running
                Vector3 off = Vector3.zero;
                float sp = holder.velocity.magnitude;
                if (sp > 2f && !holder.PocketSettled) // the authored carries keep it seated
                {
                    float k = Mathf.Clamp01(sp / 6f);
                    off = holder.facingRoot.right * (Mathf.Sin(Time.time * 16f) * 0.06f * k) + Vector3.up * (Mathf.Sin(Time.time * 32f) * 0.02f * k);
                }
                transform.position = holder.pocket.position + holder.PocketRoll + off;
            }
        }

        /// <summary>Run by BallSkinFollow after everything that moves a carried ball (a tumbling body does, late).</summary>
        public void DrawSkin()
        {
            if (skin == null) return;
            if (shownAt && holder == null) { drawnAt = showSpot; feel.Draw(this, drawnAt, true); return; }
            if (caughtNow) { caughtNow = false; FlowIn(); }
            float left = Mathf.Clamp01(1f - (Time.time - flowAt) / flowFor);
            drawnAt = transform.position + flowOff * (left * left) + NetOffset();
            float inMesh = Time.time - meshFrom;
            if (holder != null && holder.isGoalie && inMesh < MeshSecs)
                drawnAt = transform.position + holder.HeadTurn * ((meshAt + (meshGoing + MeshStiff * meshAt) * inMesh) * Mathf.Exp(-MeshStiff * inMesh));
            feel.Draw(this, drawnAt, false);
        }

        // ---------------------------------------------------------------- in the goal net

        const float NetDrop = 1.4f, NetDrag = 0.3f; // m/s it comes back out of the net at most, and how much of its sideways speed it keeps
        Vector3 netWay;         // the way it went into the net,
        float netDeep, netAt;   // how far the net gives there, and since when

        // A goal stays in the net: it sinks in, comes back a little and drops. From outside it bounces off as it always did.
        void IntoNet(Collision c, ContactPoint hit)
        {
            if (!(c.collider is MeshCollider)) return; // the pipes
            var net = c.collider.GetComponentInParent<GoalNet>();
            float into = Mathf.Abs(Vector3.Dot(c.relativeVelocity, hit.normal));
            if (net == null || into < 2f) return;
            bool inside = net.Holds(transform.position);
            netWay = -hit.normal;
            netDeep = net.Give(transform.position, into, inside);
            netAt = Time.fixedTime + Time.fixedDeltaTime; // it is drawn one physics step behind
            if (!inside) return;
            Vector3 v = rb.linearVelocity, back = Vector3.Project(v, hit.normal);
            rb.linearVelocity = (v - back) * NetDrag + Vector3.ClampMagnitude(back, NetDrop);
        }

        Vector3 NetOffset()
        {
            float t = (Time.time - netAt) * GoalNet.GiveRate;
            if (netDeep <= 0f || t <= 0f) return Vector3.zero;
            if (holder != null || t > 9f) { netDeep = 0f; return Vector3.zero; }
            return netWay * (netDeep * t * Mathf.Exp(1f - t)); // deepest at t = 1
        }

        bool caughtNow;
        float caughtSpeed;

        // A catch reaches farther than the pocket itself: the ball you see travels the rest of the way in instead of jumping.
        void FlowIn()
        {
            flowOff = drawnAt - transform.position;
            float far = flowOff.magnitude;
            if (far > 3f) { flowAt = -9f; return; } // handed over by a whistle, not caught
            flowFor = Mathf.Clamp(2f * far / Mathf.Max(caughtSpeed, 1f), CatchFlowLeast, CatchFlowMost);
            flowAt = Time.time - Mathf.Min(Time.deltaTime, 0.5f * flowFor); // it was already moving this frame
        }

        // ---------------------------------------------------------------- the flight you see, kept for the keeper's stick (AthleteGoalieContact.cs)

        // the ball is drawn one physics step behind: where it was, and when it is drawn there, with a corner where it hit something
        readonly System.Collections.Generic.List<Vector4> path = new System.Collections.Generic.List<Vector4>();
        float pathEnd;          // when the ball will be drawn where the physics has it now
        const float PathKeep = 0.5f;

        void AddKnot(float t, Vector3 at)
        {
            if (path.Count > 0 && t <= path[path.Count - 1].w) return;
            int old = 0;
            while (old < path.Count - 1 && path[old + 1].w < t - PathKeep) old++;
            if (old > 0) path.RemoveRange(0, old);
            path.Add(new Vector4(at.x, at.y, at.z, t));
        }

        void StartPath(float t, Vector3 at, float end)
        {
            path.Clear();
            path.Add(new Vector4(at.x, at.y, at.z, t));
            pathEnd = end;
        }

        /// <summary>From when on its flight is known: it was let go, moved or knocked then.</summary>
        internal float PathStart { get { return path.Count > 0 ? path[0].w : Mathf.Infinity; } }

        void Leg(float t, out Vector4 a, out Vector4 b)
        {
            int i = path.Count - 1;
            while (i > 0 && path[i].w > t) i--;
            a = path[i];
            Vector3 now = rb.position;
            b = i + 1 < path.Count ? path[i + 1] : new Vector4(now.x, now.y, now.z, Mathf.Max(pathEnd, a.w + 1e-4f));
        }

        internal Vector3 PathAt(float t)
        {
            Vector4 a, b;
            Leg(t, out a, out b);
            return Vector3.Lerp(a, b, (t - a.w) / (b.w - a.w));
        }

        internal Vector3 PathVelocity(float t)
        {
            Vector4 a, b;
            Leg(t, out a, out b);
            Vector3 v = ((Vector3)b - (Vector3)a) / (b.w - a.w);
            return b.w - a.w > 0.002f && v.sqrMagnitude > 0.01f ? v : rb.linearVelocity;
        }

        /// <summary>The keeper's stick knocked it on: it carries on from there, still the same shot.</summary>
        internal void KnockAway(Vector3 at, Vector3 velocity, float t)
        {
            float end = Mathf.Max(pathEnd, t + 1e-3f);
            at.y = Mathf.Max(at.y, 0.2f);
            feel.Squash(rb.linearVelocity - velocity);
            MoveTo(at);
            StartPath(t, at, end);
            bounceShot = false;
            rb.linearVelocity = velocity;
            bends = false;
            knocked = true;
            LimitPop();
        }

        /// <summary>It came off the keeper, his stick or his body: that ends his save, and resets the shot clock (once per shot).</summary>
        internal void OffKeeper(Athlete a)
        {
            if (lastKind != ThrowKind.Shot || lastThrower == null || a.team == lastThrower.team) return;
            a.TouchedByShot(throwId);
            if (!hitIron && lastThrower.match != null) lastThrower.match.ShotHitIron(this);
        }

        Vector3 meshAt, meshGoing;  // where it came through the mouth of the keeper's stick, and how fast: seen from the head
        float meshFrom = -9f;
        const float MeshStiff = 30f, MeshFast = 8f, MeshSecs = 0.35f;

        /// <summary>Caught in the keeper's net: it goes the last bit into the mesh from where it came in, and moves with the head.</summary>
        internal void SettleIn(Athlete a, Vector3 local, Vector3 going)
        {
            caughtNow = false;
            flowAt = -9f;
            meshAt = local;
            meshGoing = Vector3.ClampMagnitude(going, MeshFast);
            meshFrom = Time.time;
        }

        void OnDestroy()
        {
            if (skin != null) Destroy(skin.gameObject);
        }

        public enum ThrowKind { Loose, Pass, Shot }

        /// <summary>Goes up by one every time the ball leaves a stick. A shot keeps its number through every bounce; a rebound shot gets a new one.</summary>
        [System.NonSerialized] public int throwId;

        /// <summary>Who last threw it and how: decides who gets the ball if it goes out of bounds.</summary>
        public Athlete lastThrower;
        public ThrowKind lastKind = ThrowKind.Loose;
        /// <summary>True if the last shot was released from outside the two-point arch.</summary>
        public bool shotFromArc;
        /// <summary>How the last shot left the stick, and how much longer (seconds) that makes it to read for the keeper.</summary>
        public Athlete.ShotRelease release;
        public float readDelay;
        /// <summary>True once the last shot has hit the goal frame or the goalie (that resets the shot clock, once).</summary>
        public bool hitIron;
        /// <summary>The teammate a pass was thrown to (null for shots, loose balls and passes with no target). Receivers use it to come to the ball.</summary>
        public Athlete intended;
        /// <summary>The arching pass: it goes over the sticks between here and there (it falls faster than other throws, so it can go up and still be quick).</summary>
        public bool lob;

        float bouncedAt = -9f;
        const float SoundAgain = 0.12f, SoftestBounce = 2f, LoudBounce = 9f; // s between two bounces heard; m/s into it for the first sound and full loudness

        // off the pipes, the keeper's body or the grass
        void Sounds(Collision c, ContactPoint hit)
        {
            float into = Mathf.Abs(Vector3.Dot(c.relativeVelocity, hit.normal));
            if (into < SoftestBounce || Time.time - bouncedAt < SoundAgain) return;
            var who = c.collider.GetComponentInParent<Athlete>();
            AudioClip clip = c.collider.gameObject.name == Surroundings.Solid ? Sfx.Bounce
                           : c.collider.gameObject.name == "Pipe" ? Sfx.Post : who != null && who.isGoalie ? Sfx.Keeper
                           : who == null && hit.normal.y > 0.7f ? Sfx.Bounce : null;
            if (clip == null) return;
            bouncedAt = Time.time;
            Sfx.Play(clip, Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(SoftestBounce, LoudBounce, into)));
        }

        void OnCollisionEnter(Collision c)
        {
            if (holder == null)
            {
                bends = false;
                ContactPoint hit = c.GetContact(0);
                feel.Squash(Vector3.Project(c.relativeVelocity, hit.normal));
                Sounds(c, hit);
                knocked = true;
                LimitPop();
                IntoNet(c, hit);
                if (path.Count > 0)
                {
                    Vector4 last = path[path.Count - 1];
                    Vector3 middle = hit.point + hit.normal * (col.radius * transform.localScale.x);
                    float took = (middle - (Vector3)last).magnitude / Mathf.Max(c.relativeVelocity.magnitude, 0.1f);
                    if (took < pathEnd - last.w - 1e-3f) AddKnot(last.w + took, middle);
                }
            }
            if (holder != null || lastKind != ThrowKind.Shot || lastThrower == null) return;
            Collider o = c.collider;
            if (o == null) return;
            var a = o.GetComponentInParent<Athlete>();
            bool goalie = a != null && a.isGoalie && a.team != lastThrower.team;
            if (goalie) OffKeeper(a);
            if (hitIron) return;
            bool pipe = o.gameObject.name == "Pipe" && o.GetComponentInParent<Goal>() != null;
            if (pipe && lastThrower.match != null) lastThrower.match.ShotHitIron(this);
        }

        public void Pickup(Athlete a)
        {
            caughtNow = true;
            caughtSpeed = rb.isKinematic ? 0f : rb.linearVelocity.magnitude;
            if (!rb.isKinematic) feel.Squash(rb.linearVelocity); // it gives as it lands in the pocket
            holder = a;
            grounded = false;
            shownAt = false;
            intended = null;
            lob = false;
            gravityScale = Floaty;
            hitIron = false;
            bounceShot = false;
            hasBounced = false;
            lastThrower = null;
            lastKind = ThrowKind.Loose;
            rb.isKinematic = true;
            col.enabled = false;
        }

        public void Release(Vector3 velocity)
        {
            Release(velocity, null, ThrowKind.Loose);
        }

        public void Release(Vector3 velocity, Athlete thrower, ThrowKind kind)
        {
            throwId++;
            knocked = false;
            meshFrom = -9f;
            releasedAt = Time.time;
            lastThrower = thrower;
            lastKind = kind;
            intended = null;
            lob = false;
            gravityScale = Floaty;
            release = Athlete.ShotRelease.Overhand;
            readDelay = 0f;
            hitIron = false;
            bounceShot = false;
            hasBounced = false;
            grounded = false;
            shotFromArc = kind == ThrowKind.Shot && thrower != null && thrower.match != null && thrower.match.OutsideArch(thrower.Pos, thrower.team);
            holder = null;
            col.enabled = true;
            rb.isKinematic = false;
            StartPath(Time.time, transform.position, Time.time + Time.fixedDeltaTime);
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.insideUnitSphere * 10f;
        }

        /// <summary>
        /// Teleport the ball. The body is interpolated, so moving only the transform can be overwritten by the old physics
        /// position (the ball stayed in the net after a restart): move both.
        /// </summary>
        public void MoveTo(Vector3 position)
        {
            // moved out of a stick to its release spot: the one you see starts where it was in the pocket
            if (holder != null || shownAt) { flowOff = drawnAt - position; flowAt = Time.time; flowFor = FlowSecs; } // the body's own pose can lag the pocket
            else flowAt = -9f;
            shownAt = caughtNow = false;
            netDeep = 0f;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.position = position;
            transform.position = position;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            StartPath(Time.time, position, Time.time + Time.fixedDeltaTime);
        }

        public void ResetTo(Vector3 position)
        {
            SimStats.ShotEnded();
            holder = null;
            grounded = true;
            lob = false;
            gravityScale = Floaty;
            bounceShot = false;
            hasBounced = false;
            lastThrower = null;
            lastKind = ThrowKind.Loose;
            col.enabled = true;
            rb.isKinematic = false;
            MoveTo(position);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    /// <summary>Draws the ball you see once everything else has had its say about where the ball is.</summary>
    [DefaultExecutionOrder(2500)]
    public class BallSkinFollow : MonoBehaviour
    {
        public Ball ball;

        void LateUpdate()
        {
            if (ball != null) ball.DrawSkin();
        }
    }
}
