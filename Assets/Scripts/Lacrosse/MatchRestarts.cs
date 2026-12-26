using UnityEngine;

namespace Crosse
{
    /// <summary>Where people stand when play restarts: room for the man picking up a dead ball, and a set field after
    /// a penalty or an over-and-back, so nobody restarts with a free run at the cage.</summary>
    public partial class LacrosseMatch
    {
        // ---- tuning (see TUNING.md)
        public const float DeadBallRoom = 4.6f; // metres (5 yards) the other team gives on a dead ball
        const float SetSecs = 1.2f;             // everybody holds his spot this long at a set restart
        const float RestartPast = 3f;           // the ball starts this far past the midline

        float setUntil;

        // (across the field, out in front of the cage being attacked). Behind the cage is negative.
        static readonly Vector2[] AttackSpots = { new Vector2(-9f, 11f), new Vector2(9f, 11f), new Vector2(-6f, 4.5f), new Vector2(6f, 4.5f), new Vector2(0f, -4f) };
        static readonly Vector2[] DefendSpots = { new Vector2(-3.5f, 5.5f), new Vector2(3.5f, 5.5f), new Vector2(0f, 8f), new Vector2(-6f, 9f), new Vector2(6f, 9f), new Vector2(0f, 4f) };

        /// <summary>The way a player may go just now: held at a set restart, kept off the man picking up a dead ball.</summary>
        public Vector3 RestartSteer(Athlete a, Vector3 desired)
        {
            if (phase != Phase.Playing || a.isGoalie) return desired;
            if (Time.time < setUntil) return Vector3.zero;
            if (ballAward == null || a.team == ballAward.team || ball.holder != null || !Recouping && !AwardActive) return desired;
            Vector3 off = a.Pos - ball.transform.position;
            off.y = 0f;
            float d = off.magnitude;
            if (d > DeadBallRoom + 0.4f) return desired;
            Vector3 away = d > 0.05f ? off / d : -a.AttackDir;
            if (d < DeadBallRoom) return away;
            float into = Vector3.Dot(desired, -away);
            return into > 0f ? desired + away * into : desired; // at the edge he may circle, but not close in
        }

        /// <summary>Restart from just past the midline: 'carrier' has the ball facing the cage, the other team is set in front of it.</summary>
        void SetRestart(Athlete carrier)
        {
            if (carrier == null) return;
            float way = carrier.AttackDir.z, goalZ = GoalPos(1 - carrier.team).z, wide = Mathf.Min(1f, HalfWid / 22f);
            int attack = 0, defend = 0;
            foreach (var a in athletes)
            {
                if (a.Out) continue;
                if (a.isGoalie) { a.Teleport(a.homePos, a.AttackDir); continue; }
                if (a == carrier) { a.Teleport(new Vector3(0f, 0f, way * RestartPast), a.AttackDir); continue; }
                bool with = a.team == carrier.team;
                Vector2 s = with ? AttackSpots[attack++ % AttackSpots.Length] : DefendSpots[defend++ % DefendSpots.Length];
                Vector3 p = new Vector3(s.x * wide, 0f, goalZ - way * s.y);
                Vector3 face = with ? a.AttackDir : new Vector3(-p.x, 0f, way * RestartPast - p.z).normalized; // defenders look at the ball
                a.Teleport(p, face);
            }
            carrier.TakeFreeBall();
            ballAward = null;
            crossed[0] = crossed[1] = false;
            StartRecoup();
            setUntil = Time.time + SetSecs;
        }

        /// <summary>A person plays this one (not a bot).</summary>
        internal bool IsPerson(Athlete a) { return a == controlled || Online && PersonName(a) != null; }
    }
}
