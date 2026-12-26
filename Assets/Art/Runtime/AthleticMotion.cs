using UnityEngine;

namespace Crosse
{
    /// <summary>Small, additive adjustments to a field player's sampled pose. Times are in
    /// seconds. Forces come from measured travel and the pose, never from controller input.</summary>
    internal sealed class AthleticMotion
    {
        internal const string Preference = "LacrosseAthleticMotionV1";

        bool primed;
        Vector3 previousForward, trailingVelocity, load;
        float trailingHip, trailingHeight, turn, twist, nod, gaze, gazeDown, clearance;
        float lastAim, lastPitch;

        internal void Reset() => primed = false;

        static float Follow(float dt, float seconds) => 1f - Mathf.Exp(-dt / seconds);
        static float Ramp(float x, float from, float to) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

        // Project onto the torso segment, including its rounded ends. Keep the
        // hint only on the same side of the body and cap the correction on hand swaps.
        internal static Vector3 ClearElbow(Vector3 elbow, Vector3 hint, Vector3 waist,
            Vector3 neck, float height, float weight, bool free = false)
        {
            Vector3 spine = neck - waist;
            if (spine.sqrMagnitude < .0001f) return elbow;
            float t = Mathf.Clamp01(Vector3.Dot(elbow - waist, spine) / spine.sqrMagnitude);
            Vector3 radius = elbow - (waist + spine * t);
            float distance = radius.magnitude;
            if (distance < .001f) return elbow;
            if (free)
            {
                // The free arm swings past the widest part of the jersey. Just
                // clear the fabric without changing the authored wrist path.
                float gap = Mathf.Clamp(.14f * height - distance, 0f, .023f * height);
                return elbow + radius / distance * (gap * weight);
            }
            Vector3 correction = hint - elbow;
            float gain = Vector3.Dot(radius / distance, correction);
            float near = 1f - Ramp(distance / height, .142f, .165f);
            float blend = weight * near * Ramp(gain / height, 0f, .012f);
            return elbow + Vector3.ClampMagnitude(correction, .06f * height) * blend;
        }

        // Angular response is measured in the level player frame. The chest resists a
        // small part of pelvis rotation. The head follows the turn with a short lag.
        // No free oscillation or extra gait clock. A stationary pose settles to rest.
        internal bool Apply(float dt, Quaternion yaw, Vector3 velocity, float height,
            Vector3 ground, Vector3 focus, float amount, float guard, Vector3 pocket,
            Vector3 shaft, Vector3[] pos, Quaternion[] rot, Quaternion[] bind)
        {
            if (dt > .15f || height < .1f) { Reset(); return false; }
            Vector3 forward = yaw * Vector3.forward;
            Quaternion inverse = Quaternion.Inverse(yaw);
            Vector3 hips = pos[0];
            Vector3 hipForward = inverse * (rot[0] * (Quaternion.Inverse(bind[0]) * Vector3.forward));
            float hipYaw = Mathf.Atan2(hipForward.x, hipForward.z) * Mathf.Rad2Deg;
            float hipHeight = (hips.y - ground.y) / height;
            // Use the nearest point on the shaft, including the head of the stick.
            // Suppress additional motion close to the cage. Allow a gradual return
            // after the equipment clears, even during a fast one-handed cradle.
            float room = 1f;
            if (shaft.sqrMagnitude > .5f)
            {
                Vector3 helmet = pos[3] + Vector3.up * (.135f * height);
                Vector3 gap = helmet - pocket;
                float along = Mathf.Clamp(Vector3.Dot(gap, shaft), -1.15f, .25f);
                room = Ramp((gap - shaft * along).magnitude / height, .23f, .30f);
            }
            if (!primed || Vector3.Dot(previousForward, forward) < .4f)
            {
                previousForward = forward;
                trailingVelocity = velocity;
                trailingHip = hipYaw;
                trailingHeight = hipHeight;
                load = Vector3.zero;
                clearance = room;
                turn = twist = nod = gaze = gazeDown = 0f;
                lastAim = lastPitch = 0f;
                primed = true;
            }

            if (dt > .00001f)
            {
                clearance = Mathf.Min(room, Mathf.Lerp(clearance, room, Follow(dt, .14f)));
                float spin = Vector3.SignedAngle(previousForward, forward, Vector3.up) / dt;
                previousForward = forward;
                turn = Mathf.Lerp(turn, Mathf.Clamp(spin / 325f, -1f, 1f), Follow(dt, .075f));
                // A trailing velocity gives a short, bounded load on cuts, starts and stops.
                // Filter in world space so turning on the spot cannot invent a lateral force.
                Vector3 impulse = Vector3.ClampMagnitude((velocity - trailingVelocity) / 3.8f, 1f);
                trailingVelocity = Vector3.Lerp(trailingVelocity, velocity, Follow(dt, .105f));
                load = Vector3.Lerp(load, impulse, Follow(dt, .055f));
                float hipSwing = Mathf.DeltaAngle(trailingHip, hipYaw);
                trailingHip += hipSwing * Follow(dt, .09f);
                twist = Mathf.Lerp(twist, Mathf.Clamp(-.25f * hipSwing, -3f, 3f), Follow(dt, .04f));
                float lift = (hipHeight - trailingHeight) * 82f;
                trailingHeight = Mathf.Lerp(trailingHeight, hipHeight, Follow(dt, .065f));
                nod = Mathf.Lerp(nod, Mathf.Clamp(lift, -1.5f, 1.5f), Follow(dt, .039f));

                // Fade out at the edge of vision so a target going behind the player
                // cannot whip the helmet from one side to the other.
                Vector3 to = inverse * focus;
                float range = Mathf.Sqrt(to.x * to.x + to.z * to.z);
                float angle = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float track = Ramp(range, .55f, 1.6f) * (1f - Ramp(Mathf.Abs(angle), 56f, 92f));
                float down = -Mathf.Atan2(to.y, Mathf.Max(.01f, range)) * Mathf.Rad2Deg;
                // Average the endpoints of this interval. A new target or possession
                // change should not receive a whole frame's head turn immediately.
                float aim = Mathf.Clamp(angle * .48f, -15f, 15f) * track;
                float aimPitch = Mathf.Clamp(down * .34f, -4f, 9f) * track;
                gaze = Mathf.Lerp(gaze, (lastAim + aim) * .5f, Follow(dt, .104f));
                gazeDown = Mathf.Lerp(gazeDown, (lastPitch + aimPitch) * .5f, Follow(dt, .12f));
                lastAim = aim;
                lastPitch = aimPitch;
            }

            if (amount <= .001f) return false;
            Vector3 force = inverse * load;
            float body = amount * Mathf.Lerp(.24f, 1f, clearance);
            // Sink into the outside leg, then carry the ribs a little farther into the
            // cut. Leave the feet where the authored stride planted them.
            Vector3 shift = new Vector3(.008f * force.x, -.008f * load.magnitude, .005f * force.z);
            shift = yaw * shift * (height * body);
            Quaternion InWorld(float pitch, float swivel, float roll) =>
                yaw * Quaternion.Euler(pitch, swivel, roll) * inverse;
            Quaternion pelvis = InWorld(1.7f * force.z * body, 2.7f * turn * body, -1.4f * force.x * body);
            Quaternion ribs = InWorld(Mathf.Lerp(2.5f, 1.7f, guard) * force.z * body,
                (twist - 1.9f * turn) * body, -3.25f * force.x * body);
            // Keep the head line inside the turn, with much less roll than the torso.
            float head = amount * clearance;
            float pitch = (gazeDown + nod - .95f * force.z) * head;
            float swivel = (gaze - 3.4f * turn) * head;
            float roll = (1.35f * force.x - .7f * turn) * head;
            Quaternion headTurn = InWorld(pitch, swivel, roll);
            Quaternion neck = Quaternion.Slerp(ribs, headTurn, .5f);
            Vector3 waist = pos[1], baseNeck = pos[2], baseHead = pos[3];
            pos[0] += shift;
            rot[0] = pelvis * rot[0];
            pos[1] = pos[0] + pelvis * (waist - hips);
            pos[2] = pos[1] + ribs * (baseNeck - waist);
            pos[3] = pos[2] + neck * (baseHead - baseNeck);
            rot[1] = ribs * rot[1];
            rot[2] = neck * rot[2];
            rot[3] = headTurn * rot[3];
            return shift.sqrMagnitude > 1e-10f || Mathf.Abs(turn * body) > .001f;
        }
    }
}
