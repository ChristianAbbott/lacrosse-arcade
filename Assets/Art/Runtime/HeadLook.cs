using UnityEngine;

namespace Crosse
{
    /// <summary>Where one field player looks. Everybody picks for himself and at his own time: where he is running, the ball, the
    /// man he covers, a teammate, the cage. Head and neck only, never farther or faster than a neck turns. Looks only: nothing
    /// in the game reads it.</summary>
    internal sealed class HeadLook
    {
        // ---- tuning (see TUNING.md)
        const float NeckMost = 68f;                   // degrees the head turns from the chest: a real neck gets to about 80
        const float LookUp = 18f, LookDown = 20f;     // degrees
        const float TurnSecs = .15f, TurnSpeed = 300f; // how long a turn of the head takes to settle, and its fastest, degrees a second
        const float NeckShare = .4f;                  // of the turn, how much the neck does under the head
        const float LeadMost = 30f;                   // degrees he looks into the way he is going when his body is not there yet
        const float Wander = 6f;                      // degrees nobody looks exactly straight at anything
        const float BackFrom = 75f;                   // degrees round: from here it is a look over the shoulder, and those are short
        const float OnHimWithin = 5f;                 // m: a defender this near the carrier in his stance only watches him
        const float LooseNear = 6f;                   // m: this near a loose ball he watches only that
        const float StickSlack = 35f;                 // degrees a second the head gets its room back once the stick has gone by
        const float ChestHigh = 1.35f;                // m up a man he looks at

        // the helmet round the head bone with a finger to spare, as shares of his height: half its width, height and depth, and where its middle is
        static readonly Vector3 Helmet = new Vector3(.195f, .215f, .25f), HelmetMiddle = new Vector3(0f, .175f, 0f);
        const float StickTip = .25f, StickButt = 1.15f, StickStep = .14f; // m from the pocket

        enum At { Ahead, Ball, Man, Mate, Goal, Field }

        readonly float ballHabit = Random.Range(.6f, 1.5f), aheadHabit = Random.Range(.6f, 1.5f), otherHabit = Random.Range(.5f, 1.6f);
        readonly float quick = Random.Range(.85f, 1.3f), patience = Random.Range(.8f, 1.3f), seed = Random.Range(1f, 900f);
        At at = At.Ahead;
        Athlete who, hadBall;
        float clock, next = Random.Range(0f, 1.2f), side = 1f;
        float yawNow, yawSpeed, pitchNow, pitchSpeed, shown;
        float roomRight = NeckMost, roomLeft = NeckMost;
        bool comingToMe, overShoulder;
        Vector3 field;              // the part of the field he glances over, a direction

        /// <summary>Is his head turned, or still on its way back?</summary>
        internal bool Turned => shown > .001f && Mathf.Abs(yawNow) + Mathf.Abs(pitchNow) > .1f;

        /// <summary>He is down or was just put somewhere else.</summary>
        internal void Reset()
        {
            yawNow = yawSpeed = pitchNow = pitchSpeed = shown = 0f;
            roomRight = roomLeft = NeckMost;
            at = At.Ahead; who = null;
            next = clock + Random.Range(.1f, .9f);
            overShoulder = false;
        }

        // ---------------------------------------------------------------- what he looks at

        void Choose(Athlete a, Ball ball, bool stance, float speed, Vector3 eyes, Quaternion level)
        {
            comingToMe = ball.holder == null && ball.lastKind == Ball.ThrowKind.Pass && ball.intended == a;
            if (ball.holder != hadBall || comingToMe && at != At.Ball)
            {
                // the ball has changed hands or is in the air: everybody notices, not all at the same moment
                hadBall = ball.holder;
                next = Mathf.Min(next, clock + (comingToMe ? .08f : Random.Range(.1f, .6f)));
            }
            if (clock < next && (who == null || !who.Out)) return;

            At was = at;
            var holder = ball.holder;
            bool theirs = holder != null && holder.team != a.team;
            bool loose = holder == null && !comingToMe && Flat(ball.transform.position - a.Pos) < LooseNear;
            if (comingToMe || loose) { Take(At.Ball, null, .3f); return; }
            if (stance && theirs && Flat(holder.Pos - a.Pos) < OnHimWithin) { Take(At.Man, holder, .4f); return; }

            bool running = speed > 2.5f;
            float ahead = (running ? 1f : .4f) * aheadHabit, toBall = (running ? 1.1f : 1.6f) * ballHabit, man = 0f, mate = 0f, goal = .2f * otherHabit, field = (running ? .35f : .2f) * otherHabit;
            Athlete cover = null, friend = null;
            if (a.HasBall)
            {
                toBall = 0f; goal = .45f * otherHabit;
                friend = Near(a, eyes, level);
                if (friend != null) mate = .7f * otherHabit;
            }
            else if (theirs)
            {
                goal = 0f;
                cover = a.match.defense != null ? a.match.defense[a.team].Covering(a) : null;
                if (cover != null && cover != holder && !cover.Out) man = .9f * otherHabit;
            }
            else if (holder != null)
            {
                friend = Near(a, eyes, level);
                if (friend != null && friend != holder) mate = .3f * otherHabit;
            }
            // his own stick is beside his face: what is on that side he cannot turn to, so he looks over the other side more
            float Free(At what, Athlete him)
            {
                float round = Mathf.Clamp(Bearing(level, Spot(a, ball, what, him) - eyes), -NeckMost, NeckMost), room = round < 0f ? roomLeft : roomRight;
                return Mathf.Abs(round) < room + 12f ? 1f : .1f;
            }
            float wanted = toBall;
            if (toBall > 0f) toBall *= Free(At.Ball, null);
            if (man > 0f) man *= Free(At.Man, cover);
            if (mate > 0f) mate *= Free(At.Mate, friend);
            if (goal > 0f) goal *= Free(At.Goal, null);
            field += (wanted - toBall) * .6f;
            // he has just looked there: something else is likelier now
            if (was == At.Ahead) ahead *= .35f; else if (was == At.Ball) toBall *= .5f; else if (was == At.Man) man *= .35f; else if (was == At.Mate) mate *= .25f; else if (was == At.Goal) goal *= .2f; else field *= .4f;

            // after a look over the shoulder he sees to his own way first
            if (overShoulder) ahead *= 5f;
            overShoulder = false;

            float pick = Random.value * (ahead + toBall + man + mate + goal + field);
            if ((pick -= ahead) < 0f) Take(At.Ahead, null, Random.Range(.6f, 1.7f));
            else if ((pick -= toBall) < 0f) Take(At.Ball, null, Random.Range(.7f, 1.9f));
            else if ((pick -= man) < 0f) Take(At.Man, cover, Random.Range(.5f, 1.2f));
            else if ((pick -= mate) < 0f) Take(At.Mate, friend, Random.Range(.4f, .9f));
            else if ((pick -= goal) < 0f) Take(At.Goal, null, Random.Range(.4f, .9f));
            else
            {
                float way = Random.value * (roomLeft + roomRight) < roomLeft ? -1f : 1f, room = Mathf.Min(way < 0f ? roomLeft : roomRight, 60f);
                this.field = level * Quaternion.Euler(0f, way * Random.Range(.4f, 1f) * room, 0f) * Vector3.forward;
                Take(At.Field, null, Random.Range(.5f, 1.1f));
            }

            // a look over the shoulder is quick: nobody runs on, or stands, with his head turned right round
            if (at == At.Ahead) return;
            float round = Bearing(level, Spot(a, ball, at, who) - eyes);
            side = Mathf.Sign(round);
            overShoulder = Mathf.Abs(round) > BackFrom;
            if (overShoulder) next = Mathf.Min(next, clock + Random.Range(.5f, 1f));
        }

        void Take(At what, Athlete him, float secs)
        {
            at = what; who = him;
            next = clock + secs * patience;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        static float Bearing(Quaternion level, Vector3 to)
        {
            to = Quaternion.Inverse(level) * to;
            return Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        }

        /// <summary>A teammate he can see without looking behind him.</summary>
        static Athlete Near(Athlete a, Vector3 eyes, Quaternion level)
        {
            Athlete best = null;
            float least = 25f;
            foreach (var m in a.match.athletes)
            {
                if (m == a || m.team != a.team || m.isGoalie || m.Out || m.Stunned) continue;
                float d = Flat(m.Pos - a.Pos) * Random.Range(.6f, 1.4f); // not always the same one
                if (d >= least || Mathf.Abs(Bearing(level, m.Pos - eyes)) > 95f) continue;
                least = d; best = m;
            }
            return best;
        }

        Vector3 Spot(Athlete a, Ball ball, At what, Athlete him)
        {
            if (what == At.Field) return a.Pos + field * 15f + Vector3.up * ChestHigh;
            if (what == At.Goal) return a.match.GoalPos(1 - a.team) + Vector3.up * 1.2f;
            if (what == At.Ball) him = ball.holder;
            // a man's chest, not his stick: the eyes do not follow a cradle
            return him != null ? him.Ground + Vector3.up * ChestHigh : ball.transform.position;
        }

        // ---------------------------------------------------------------- the turn of the head

        /// <summary>Turn the head and neck of the finished pose. Call once a frame, last.</summary>
        /// <param name="velocity">his real, smoothed velocity in the world</param>
        /// <param name="free">1 = he may look where he likes, 0 = the pose has his head (a shot, a check)</param>
        internal void Apply(Athlete a, float dt, Quaternion level, Vector3 velocity, bool stance, float free, float height,
            Vector3[] pos, Quaternion[] rot, Quaternion[] bind)
        {
            dt = Mathf.Min(dt, .1f);
            if (dt <= .00001f) { Turn(level, pos, rot, bind); return; }
            clock += dt;
            var ball = a.match != null ? a.match.ball : null;
            float speed = Flat(velocity), yaw = 0f, pitch = 0f;
            if (ball != null)
            {
                Vector3 eyes = pos[3] + level * HelmetMiddle * height;
                Choose(a, ball, stance, speed, eyes, level);
                if (at == At.Ahead)
                {
                    if (!stance && speed > 1.5f) yaw = Mathf.Clamp(Bearing(level, velocity), -LeadMost, LeadMost);
                }
                else
                {
                    Vector3 to = Spot(a, ball, at, who) - eyes;
                    float round = Bearing(level, to), far = Flat(to);
                    // straight behind him he keeps to the shoulder he looks over, he does not whip round to the other one
                    if (Mathf.Abs(round) < 130f) side = round < 0f ? -1f : 1f;
                    else if (side * round < 0f) round = side * 180f;
                    float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.5f, 1.4f, far)); // right under his nose there is no way to turn
                    yaw = Mathf.Clamp(round, -NeckMost, NeckMost) * near;
                    pitch = Mathf.Clamp(-Mathf.Atan2(to.y, Mathf.Max(.01f, far)) * Mathf.Rad2Deg * .6f, -LookUp, LookDown) * near;
                    pitch *= 1f - .6f * Mathf.Abs(yaw) / NeckMost; // over the shoulder the chin stays up
                }
                yaw += Wander * (Mathf.PerlinNoise(seed, clock * .5f) * 2f - 1f);
                pitch += Wander * .5f * (Mathf.PerlinNoise(seed + 40f, clock * .4f) * 2f - 1f);
            }
            MakeRoom(a, height, dt, pos[3], rot[3] * Quaternion.Inverse(bind[3]));
            yaw = Mathf.Clamp(yaw, -roomLeft, roomRight);
            yawNow = Mathf.SmoothDamp(yawNow, yaw, ref yawSpeed, TurnSecs * quick, TurnSpeed, dt);
            pitchNow = Mathf.SmoothDamp(pitchNow, pitch, ref pitchSpeed, TurnSecs * quick, TurnSpeed, dt);
            shown = Mathf.MoveTowards(shown, free, dt / .18f);
            Turn(level, pos, rot, bind);
        }

        /// <summary>Something else has his body now (he is hit): the head goes back to where the pose has it.</summary>
        internal void LetGo(float dt, Quaternion facing, Vector3[] pos, Quaternion[] rot, Quaternion[] bind)
        {
            shown = Mathf.MoveTowards(shown, 0f, dt / .18f);
            if (shown <= 0f) Reset(); else Turn(facing, pos, rot, bind);
        }

        void Turn(Quaternion level, Vector3[] pos, Quaternion[] rot, Quaternion[] bind)
        {
            float w = Mathf.SmoothStep(0f, 1f, shown);
            if (w <= .001f) return;
            float Heading(int i) => Bearing(level, rot[i] * (Quaternion.Inverse(bind[i]) * Vector3.forward));
            // count from the chest: that is what the neck sits on
            float chest = Heading(1), was = Heading(3);
            float turn = Mathf.Clamp(was + yawNow * w - chest, -NeckMost, NeckMost) + chest - was;
            Quaternion swivel = Quaternion.AngleAxis(turn, Vector3.up), neck = Quaternion.AngleAxis(turn * NeckShare, Vector3.up);
            pos[3] = pos[2] + neck * (pos[3] - pos[2]);
            rot[2] = neck * rot[2];
            rot[3] = swivel * rot[3];
            Vector3 across = Vector3.ProjectOnPlane(rot[3] * (Quaternion.Inverse(bind[3]) * Vector3.right), Vector3.up).normalized;
            rot[3] = Quaternion.AngleAxis(pitchNow * w, across) * rot[3];
        }

        /// <summary>How far the face mask can come round to either side before it meets the stick he carries.</summary>
        void MakeRoom(Athlete a, float height, float dt, Vector3 head, Quaternion tilt)
        {
            float right = NeckMost, left = NeckMost;
            if (a.hasStick && a.stickRig != null && a.pocket != null)
            {
                Vector3 pocket = a.pocket.position - head, shaft = a.stickRig.TransformDirection(Athlete.RigShaft).normalized;
                right = Room(pocket, shaft, tilt, height, 1f);
                left = Room(pocket, shaft, tilt, height, -1f);
            }
            roomRight = Mathf.Min(right, roomRight + StickSlack * dt);
            roomLeft = Mathf.Min(left, roomLeft + StickSlack * dt);
        }

        static float Room(Vector3 pocket, Vector3 shaft, Quaternion tilt, float height, float way)
        {
            const float Step = NeckMost / 8f;
            float straight = Gap(pocket, shaft, tilt, height, 0f);
            for (int i = 1; i <= 8; i++)
            {
                float gap = Gap(pocket, shaft, tilt, height, way * Step * i);
                if (gap < 1f && gap < straight - .01f) return Step * (i - 1);
            }
            return NeckMost;
        }

        /// <summary>The stick's nearest point to a helmet turned this far; below 1 is inside it.</summary>
        static float Gap(Vector3 pocket, Vector3 shaft, Quaternion tilt, float height, float turn)
        {
            Quaternion back = Quaternion.Inverse(Quaternion.AngleAxis(turn, Vector3.up) * tilt);
            float least = 99f;
            for (float s = -StickButt; s <= StickTip; s += StickStep)
            {
                Vector3 p = back * (pocket + shaft * s) / height - HelmetMiddle;
                // a helmet is boxier than an egg: chin and mask stick out at the corners
                float x = p.x / Helmet.x, y = p.y / Helmet.y, z = p.z / Helmet.z;
                x *= x; y *= y; z *= z;
                least = Mathf.Min(least, x * x + y * y + z * z);
            }
            return Mathf.Sqrt(Mathf.Sqrt(least));
        }
    }
}
