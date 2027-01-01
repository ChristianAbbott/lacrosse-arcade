using UnityEngine;

namespace Crosse
{
    /// <summary>The rest of FieldPlayerLocomotion: a man without his stick. His arms swing against his legs as he runs, and he
    /// gets low enough for a hand to reach the stick on the grass. Looks only.</summary>
    internal sealed partial class FieldPlayerLocomotion
    {
        // ---- tuning (see TUNING.md). Degrees; an upper arm straight down is 0, ahead is positive
        const float JogFront = 24f, JogBack = 42f;        // how far an upper arm swings ahead of him and behind him
        const float SprintFront = 42f, SprintBack = 66f;
        const float JogBend = 84f, SprintBend = 94f;      // how far the elbows are bent on average
        const float BendMore = 17f;                       // and how much more in front, less on the way back
        const float HangBend = 20f, HangAhead = 2f;       // standing: loose at his sides
        const float ArmsOut = 15f;                        // the upper arms stay this far off his ribs
        const float HandsAcross = 24f;                    // a hand comes this far in toward the middle in front of him
        const float BraceBack = 84f, BraceBend = 42f, BraceOut = 34f; // bent down for his stick, the other arm goes back and out to balance him
        const float ArmTwist = 8f;                        // his shoulders turn with the arms, against the hips
        const float LegsApart = 62f;                      // degrees between his thighs at a full stride
        const float ArmLag = .035f;                       // s the forearm trails the upper arm

        float armSwing, foreSwing, armPace; // right arm ahead = 1, back = -1; 0 standing to 1 running to 2 sprinting
        bool armsPrimed;

        float ThighAngle(int thigh, Vector3 ahead)
        {
            Vector3 d = pos[thigh + 1] - pos[thigh];
            return Mathf.Atan2(Vector3.Dot(d, ahead), -d.y) * Mathf.Rad2Deg;
        }

        /// <summary>Reads the arm swing off the legs as they are this frame, so the two can never fall out of step: the right
        /// arm goes with the left leg. Turns the shoulders with it.</summary>
        void Pump(Athlete a, Quaternion yaw, float speed, float dt)
        {
            if (a.hasStick && !a.PickingUpStick) { armsPrimed = false; return; }
            Vector3 ahead = yaw * Vector3.forward;
            int right = side > 0f ? 7 : 4, left = 11 - right;
            armSwing = Mathf.Clamp((ThighAngle(left, ahead) - ThighAngle(right, ahead)) / LegsApart, -1.1f, 1.1f);
            float pace = Ramp(.3f, 3.5f, speed) + Ramp(5f, 8.5f, speed);
            if (!armsPrimed) { armsPrimed = true; foreSwing = armSwing; armPace = pace; }
            foreSwing = Ease(foreSwing, armSwing, dt, ArmLag);
            armPace = Ease(armPace, pace, dt, .09f);

            Quaternion turn = Quaternion.AngleAxis(-ArmTwist * armSwing * Mathf.Min(1f, armPace), Vector3.up);
            for (int i = 1; i < 3; i++)
            {
                pos[i] = pos[0] + turn * (pos[i] - pos[0]);
                rot[i] = turn * rot[i]; // the head stays on what is ahead of him
            }
            pos[3] = pos[0] + turn * (pos[3] - pos[0]);
        }

        /// <summary>Where an empty arm is: the way the upper arm points and the way the forearm points, in the world.</summary>
        public void FreeArm(bool physicalRight, out Vector3 upper, out Vector3 fore)
        {
            float s = physicalRight ? 1f : -1f, run = Mathf.Min(1f, armPace), fast = Mathf.Max(0f, armPace - 1f);
            float u = armSwing * s, lag = foreSwing * s;
            float front = Mathf.Lerp(JogFront, SprintFront, fast), behind = Mathf.Lerp(JogBack, SprintBack, fast);
            float swing = Mathf.Lerp(HangAhead, (front - behind) * .5f + (front + behind) * .5f * u, run);
            float bend = Mathf.Lerp(HangBend, Mathf.Lerp(JogBend, SprintBend, fast) + BendMore * lag, run);
            float across = HandsAcross * Mathf.Lerp(.5f, Mathf.InverseLerp(-1f, 1f, lag), run);
            Quaternion chest = Chest.rotation * Quaternion.Inverse(bindRot[1]);
            float bent = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 65f, Vector3.Angle(Vector3.up, chest * Vector3.up))), wide = Mathf.Lerp(ArmsOut, BraceOut, bent);
            swing = Mathf.Lerp(swing, -BraceBack, bent);
            bend = Mathf.Lerp(bend, BraceBend, bent);
            // from the chest, but not all of his lean: bent over, his arms still hang
            Vector3 flat = Vector3.ProjectOnPlane(facing.forward, Vector3.up);
            Quaternion yaw = flat.sqrMagnitude > .001f ? Quaternion.LookRotation(flat) : Quaternion.identity;
            Vector3 way = Vector3.ProjectOnPlane(chest * Vector3.forward, Vector3.up);
            Quaternion level = way.sqrMagnitude > .05f ? Quaternion.LookRotation(way) : yaw;
            Quaternion frame = Quaternion.Slerp(level, chest, Mathf.Lerp(.25f, .5f, run) * (1f - bent));
            upper = frame * (Quaternion.Euler(-swing, 0f, wide * s) * Vector3.down);
            fore = frame * (Quaternion.Euler(0f, -across * s, 0f) * (Quaternion.Euler(-swing - bend, 0f, wide * .4f * s) * Vector3.down));
        }

        /// <summary>Lowers his hips, and everything above them, by this much. The feet stay and the knees bend.</summary>
        public void Lower(Vector3 by)
        {
            for (int i = 0; i < bones.Length; i++) { pos[i] = bones[i].position; rot[i] = bones[i].rotation; }
            for (int i = 0; i < 4; i++) pos[i] += by;
            Leg(4); Leg(7);
            for (int i = 0; i < bones.Length; i++) bones[i].SetPositionAndRotation(pos[i], rot[i]);
        }
    }
}
