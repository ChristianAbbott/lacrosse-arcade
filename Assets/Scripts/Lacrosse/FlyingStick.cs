using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// A stick knocked out of a player's hands: it spins through the air from where he held it to the spot where it will lie,
    /// skips once and stops. The spot is picked first (on the field, outside the creases), so it can never end up out of reach.
    /// </summary>
    public sealed class FlyingStick : MonoBehaviour
    {
        // ---- tuning
        const float FlatSpeed = 6.5f;             // metres per second over the ground
        const float ShortestFlight = 0.45f, LongestFlight = 0.85f;
        const float SkipSecs = 0.22f, SkipHeight = 0.13f, SkipShare = 0.14f; // the little hop at the end, and its share of the distance
        const float SpinTurns = 2f;               // whole turns end over end, so it lands flat
        const float Gravity = 13f;

        Transform stick;
        Vector3 centre;                           // the middle of the shaft, in the stick's own space
        Vector3 from, to, axis;
        Quaternion fromRot, toRot;
        float startAt, flight;
        bool landed;

        /// <summary>Starts the throw and returns how long until it lies still, in seconds.</summary>
        /// <param name="spot">The dropped stick, already where it will lie; 'lying' is the stick itself in its final pose.</param>
        public static float Launch(GameObject spot, Transform lying, Transform held, Vector3 shaftCentre)
        {
            var f = spot.AddComponent<FlyingStick>();
            f.stick = lying;
            f.centre = shaftCentre;
            f.to = lying.TransformPoint(shaftCentre);
            f.toRot = lying.rotation;
            f.from = held.TransformPoint(shaftCentre);
            f.fromRot = held.rotation;
            lying.localScale = held.localScale; // a left-hander's stick is mirrored
            Vector3 path = f.to - f.from;
            path.y = 0f;
            f.flight = Mathf.Clamp(path.magnitude * (1f - SkipShare) / FlatSpeed, ShortestFlight, LongestFlight);
            f.axis = Vector3.Cross(Vector3.up, path);
            f.axis = f.axis.sqrMagnitude > 0.001f ? f.axis.normalized : Vector3.right;
            f.startAt = Time.time;
            f.Pose(0f);
            return f.flight + SkipSecs;
        }

        void LateUpdate()
        {
            float t = Time.time - startAt;
            Pose(t);
            if (!landed && t >= flight) { landed = true; Sfx.Play(Sfx.StickDrop); }
            if (t < flight + SkipSecs) return;
            StickMarker.Attach(gameObject); // lying still: ring it so he can find it
            Destroy(this);
        }

        void Pose(float t)
        {
            float whole = Mathf.Clamp01(t / (flight + SkipSecs));
            Vector3 land = Vector3.Lerp(from, to, 1f - SkipShare);
            land.y = to.y;
            Vector3 p;
            if (t < flight)
            {
                float k = t / flight;
                p = Vector3.Lerp(from, land, k);
                p.y += 0.5f * Gravity * flight * flight * k * (1f - k);
            }
            else
            {
                float k = Mathf.Clamp01((t - flight) / SkipSecs);
                p = Vector3.Lerp(land, to, 1f - (1f - k) * (1f - k));
                p.y += SkipHeight * 4f * k * (1f - k);
            }
            // spins fast at first and is lying flat when it stops
            float slow = 1f - (1f - whole) * (1f - whole);
            Quaternion rot = Quaternion.AngleAxis(360f * SpinTurns * slow, axis) * Quaternion.Slerp(fromRot, toRot, slow);
            p.y = Mathf.Max(p.y, to.y + 0.8f * Mathf.Abs((rot * Athlete.RigShaft).y)); // neither end digs into the grass
            stick.SetPositionAndRotation(p - rot * Vector3.Scale(stick.localScale, centre), rot);
        }
    }
}
