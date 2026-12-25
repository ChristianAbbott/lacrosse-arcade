using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The life in the ball you see: it stretches with its speed, squashes when it is caught or bounces, rides a little loose
    /// in the pocket, and pulls a wind trail behind a pass or a shot. Looks only: the real ball is not touched.
    /// </summary>
    public sealed class BallFeel : MonoBehaviour
    {
        // ---- tuning (see TUNING.md)
        const float StretchFrom = 7f, StretchFull = 30f, StretchMost = 0.55f; // m/s, and how much longer it gets
        const float SquashMost = 0.38f, SquashDecay = 9f, SquashRate = 30f;    // a catch or a bounce: how flat, how fast it settles
        const float PocketSpring = 420f, PocketDamp = 20f, PocketRoom = 0.03f; // how it rides in the pocket, and how far it may move
        const float WindAbove = 5f;                                            // m/s: slower than this it leaves no trail
        const float WindSecs = 0.24f, WispSecs = 0.36f;                        // how long the trail hangs in the air
        const float WispOut = 0.13f, WispTurns = 2.2f;                         // the two thin curls: distance from the ball, turns a second

        Transform wind;
        TrailRenderer core;
        readonly TrailRenderer[] wisps = new TrailRenderer[2];
        Vector3 rest;                 // its normal size
        Vector3 squashAlong = Vector3.up;
        float squash, squashAt = -9f;
        int windFor = -1;             // the throw the trail belongs to
        Athlete carrier;
        Vector3 ride, rideSpeed, pocketWas, pocketSpeed;

        public static BallFeel Attach(Transform skin)
        {
            var f = skin.gameObject.AddComponent<BallFeel>();
            f.rest = skin.localScale;
            var look = GearLook.Ball(Mats.BallColor);
            if (look != null) skin.GetComponent<Renderer>().sharedMaterials = look;

            f.wind = new GameObject("BallWind").transform;
            f.wind.SetParent(skin.parent, false);
            f.core = Ribbon(f.wind, "Core", 0.17f, WindSecs, 0.5f);
            for (int i = 0; i < 2; i++) 
            {
                f.wisps[i] = Ribbon(f.wind, "Wisp", 0.055f, WispSecs, 0.75f);
                f.wisps[i].widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f)); // a point at both ends
            }
            return f;
        }

        /// <summary>A white ribbon that narrows and fades to nothing.</summary>
        internal static TrailRenderer Ribbon(Transform parent, string name, float width, float secs, float alpha)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = Mats.Overlay();
            t.time = secs;
            t.minVertexDistance = 0.08f;
            t.widthMultiplier = width;
            t.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            t.startColor = new Color(1f, 1f, 1f, alpha);
            t.endColor = new Color(0.88f, 0.96f, 1f, 0f);
            t.numCapVertices = 2;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.receiveShadows = false;
            t.emitting = false;
            return t;
        }

        /// <summary>It has just hit something, or been caught: flatten along the way it was going, then wobble back.</summary>
        public void Squash(Vector3 velocity)
        {
            float speed = velocity.magnitude;
            if (speed < 3f) return;
            squash = SquashMost * Mathf.Clamp01(speed / 18f);
            squashAlong = velocity / speed;
            squashAt = Time.time;
        }

        /// <summary>Once a frame, last of all.</summary>
        public void Draw(Ball ball, Vector3 at, bool still)
        {
            float dt = Time.deltaTime;
            Vector3 v = ball.holder == null && !still ? ball.Velocity : Vector3.zero;
            float speed = v.magnitude;

            Vector3 shown = at + Ride(ball, at, dt);

            // squash first, and stretch once that has settled
            float since = Time.time - squashAt;
            float flat = since < 0.5f ? squash * Mathf.Exp(-SquashDecay * since) * Mathf.Cos(SquashRate * since) : 0f;
            float stretch = StretchMost * Mathf.InverseLerp(StretchFrom, StretchFull, speed) * Mathf.Clamp01(since / 0.12f);
            Vector3 along = stretch > 0.01f ? v / speed : squashAlong;
            float length = Mathf.Max(0.4f, 1f + stretch - flat), thick = 1f / Mathf.Sqrt(length); // same amount of ball
            transform.SetPositionAndRotation(shown, Quaternion.FromToRotation(Vector3.forward, along));
            transform.localScale = Vector3.Scale(rest, new Vector3(thick, thick, length));

            Wind(ball, shown, v, speed);
        }

        // carried: the pocket moves and the ball follows it a touch late
        Vector3 Ride(Ball ball, Vector3 at, float dt)
        {
            if (ball.holder == null || ball.holder != carrier || dt < 0.0001f)
            {
                if (ball.holder != carrier) { carrier = ball.holder; ride = rideSpeed = pocketSpeed = Vector3.zero; pocketWas = at; }
                return ride;
            }
            Vector3 now = (at - pocketWas) / dt;
            bool jumped = (at - pocketWas).sqrMagnitude > 1f; // put somewhere else by a whistle
            pocketWas = at;
            if (jumped) { pocketSpeed = ride = rideSpeed = Vector3.zero; return ride; }
            Vector3 kick = Vector3.ClampMagnitude(now - pocketSpeed, 3f);
            pocketSpeed = now;
            rideSpeed -= kick * 0.35f;
            // small steps, so a slow frame cannot make the spring run away
            for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.008f)
            {
                float h = Mathf.Min(left, 0.008f);
                rideSpeed -= (ride * PocketSpring + rideSpeed * PocketDamp) * h;
                ride += rideSpeed * h;
            }
            if (ride.magnitude > PocketRoom) { ride = ride.normalized * PocketRoom; rideSpeed *= 0.5f; }
            return ride;
        }

        void Wind(Ball ball, Vector3 at, Vector3 v, float speed)
        {
            bool blow = ball.holder == null && ball.lastKind != Ball.ThrowKind.Loose && speed > WindAbove;
            wind.position = at;
            if (blow)
            {
                wind.rotation = Quaternion.LookRotation(v, Mathf.Abs(v.y) > speed * 0.95f ? Vector3.forward : Vector3.up);
                for (int i = 0; i < 2; i++)
                {
                    float a = (Time.time * WispTurns + i * 0.5f) * Mathf.PI * 2f;
                    wisps[i].transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * WispOut;
                }
                if (windFor != ball.throwId)
                {
                    windFor = ball.throwId;
                    core.Clear();
                    foreach (var w in wisps) w.Clear();
                }
                float strong = Mathf.InverseLerp(WindAbove, 26f, speed);
                core.widthMultiplier = Mathf.Lerp(0.10f, 0.20f, strong);
            }
            core.emitting = blow;
            foreach (var w in wisps) w.emitting = blow;
        }

        void OnDestroy()
        {
            if (wind != null) Destroy(wind.gameObject);
        }
    }
}
