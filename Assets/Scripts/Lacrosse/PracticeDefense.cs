using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The defense end of the practice field. A bot waits out in front of your own cage. Cross midfield and he gets the ball;
    /// get between him and the cage and he goes: he dodges and shoots until you stop him or he scores, then he lines up again.
    /// Run back over midfield and the ball is yours for shooting practice. Not in the tutorial or the skills course.
    /// </summary>
    public partial class LacrosseMatch
    {
        // ---- tuning (see TUNING.md)
        const float DefendFrom = 3f;             // m past midfield where the ball goes to the bot (back at midfield it is yours again)
        const float BotOut = 15f, BotWide = 6f;  // where he starts: this far out from the cage, on the middle or this far to a side
        const float ReadyNear = 10f, ReadySide = 5f, ReadySecs = 0.6f; // you are set when you are goal-side of him within this, for this long
        const float RepMost = 14f;               // s he may hang on to the ball before it counts as a stop
        const float LooseMost = 5f, ShotMost = 3f; // s a ground ball or a shot may go on
        const float BetweenReps = 1.6f;

        enum Rep { Off, Wait, Live, Over }
        Rep rep;
        Athlete pBot, pKeeper; // the man you guard, and the keeper behind you
        float repSince, readySince = -1f, repLooseSince = -1f;
        int dStops, dSaves, dGoals;

        /// <summary>Is this the bot of the defense end (he has his own brain)?</summary>
        internal bool IsPracticeBot(Athlete a) { return a == pBot; }
        /// <summary>He may go: you are set in front of him.</summary>
        internal bool PracticeBotLive { get { return rep == Rep.Live; } }

        /// <summary>Who is on the practice field: you and the far keeper, and for free practice the bot and a keeper at your own end.</summary>
        static bool OnPracticeField(int team, int index, bool keeper)
        {
            if (team == 0 ? index == 0 : keeper) return true;
            return Drill.Kind == Drill.Free && (keeper || index == 0);
        }

        void FindPracticePlayers()
        {
            foreach (var a in athletes)
            {
                if (a.team == 0) { if (a.isGoalie) pKeeper = a; else pPlayer = a; }
                else if (a.isGoalie) pGoalie = a;
                else pBot = a;
            }
        }

        static Vector3 BotSpot(float x) { return new Vector3(x, 0f, -GoalZ + BotOut); }

        /// <summary>Everybody at the defense end back in place, with nothing going on there.</summary>
        void DefendOff()
        {
            rep = Rep.Off;
            if (pBot == null) return;
            pBot.PracticeStop();
            pBot.Teleport(BotSpot(0f), pBot.AttackDir);
            pKeeper.Teleport(pKeeper.homePos, pKeeper.AttackDir);
        }

        /// <summary>He lines up with the ball and waits for you.</summary>
        void DefendSetUp()
        {
            Vector3 spot = BotSpot(0f);
            for (int i = 0; i < 6; i++)
            {
                spot = BotSpot(Random.Range(-1, 2) * BotWide);
                if (Vector3.Distance(spot, pPlayer.Pos) > 4f) break; // not on top of you
            }
            pBot.PracticeStop();
            pBot.Teleport(spot, pBot.AttackDir);
            pKeeper.Teleport(pKeeper.homePos, pKeeper.AttackDir);
            ball.ResetTo(spot + Vector3.up * 0.5f);
            ball.Pickup(pBot);
            rep = Rep.Wait;
            readySince = repLooseSince = -1f;
        }

        /// <summary>Back over midfield: the ball is yours.</summary>
        void DefendLeave()
        {
            if (rep == Rep.Live && ball.holder == null && ball.lastKind == Ball.ThrowKind.Loose) dStops++; // he lost it and you ran it out
            if (!pPlayer.HasBall) pPlayer.TakeFreeBall();
            DefendOff();
            pGoalieHoldAt = pLooseSince = -1f;
            pWasShot = false;
        }

        /// <summary>Between him and the cage, near enough to play him.</summary>
        bool SetToDefend()
        {
            Vector3 way = GoalPos(0) - pBot.Pos, to = pPlayer.Pos - pBot.Pos;
            way.y = to.y = 0f;
            way.Normalize();
            float along = Vector3.Dot(to, way);
            return along > 1.5f && along < ReadyNear && (to - way * along).magnitude < ReadySide && pPlayer.hasStick && !pPlayer.Stunned;
        }

        /// <summary>Runs the defense end. True while you are there: the shooting practice waits.</summary>
        bool DefendTick()
        {
            if (pBot == null || phase != Phase.Playing) return false;
            if (rep == Rep.Off)
            {
                pBot.cantPickupUntil = Time.time + 0.5f; // a stray ball is not his
                bool shotInAir = ball.holder == null && ball.lastKind == Ball.ThrowKind.Shot && ball.Velocity.magnitude > 2f;
                if (pPlayer.Pos.z > -DefendFrom || shotInAir) return false;
                DefendSetUp();
                return true;
            }
            if (pPlayer.Pos.z > 0f) { DefendLeave(); return true; }
            if (Controls.RestartPressed()) { DefendSetUp(); return true; }

            if (rep == Rep.Wait)
            {
                if (!SetToDefend()) readySince = -1f;
                else if (readySince < 0f) readySince = Time.time;
                else if (Time.time - readySince > ReadySecs)
                {
                    rep = Rep.Live;
                    repSince = Time.time;
                    pBot.PracticeGo();
                    Flash("DEFEND!", 0.8f);
                }
            }
            else if (rep == Rep.Live) DefendLive();
            else if (Time.time - repSince > BetweenReps) DefendSetUp();
            return true;
        }

        void DefendLive()
        {
            Athlete h = ball.holder;
            Vector3 p = h != null ? h.Pos : ball.transform.position;
            bool outside = Mathf.Abs(p.x) > HalfWid || Mathf.Abs(p.z) > HalfLen;
            if (h != null)
            {
                repLooseSince = -1f;
                if (h == pPlayer) RepOver("STOP! YOUR BALL", ref dStops);
                else if (h == pKeeper) RepOver("SAVED", ref dSaves);
                else if (outside) RepOver("STOP! OUT OF BOUNDS", ref dStops);
                else if (h.CarriedOverCrease) RepOver("STOP! IN THE CREASE", ref dStops);
                else if (Time.time - repSince > RepMost) RepOver("STOP! HE HAD NOTHING", ref dStops);
                return;
            }
            if (repLooseSince < 0f) repLooseSince = Time.time;
            float loose = Time.time - repLooseSince;
            bool shot = ball.lastKind == Ball.ThrowKind.Shot;
            if (outside || (shot ? loose > ShotMost || loose > 0.3f && ball.Velocity.magnitude < 1.5f : loose > LooseMost))
                RepOver(shot ? "NO GOAL" : "STOP!", ref dStops);
        }

        void RepOver(string text, ref int count)
        {
            count++;
            rep = Rep.Over;
            repSince = Time.time;
            pBot.PracticeStop();
            Flash(text, 1.4f);
        }

        /// <summary>A ball in either net while you are at the defense end. True = dealt with here.</summary>
        bool DefendGoal(int defendingTeam)
        {
            if (rep == Rep.Off) return false;
            if (rep != Rep.Live || defendingTeam != 0) return true; // the rep was over already
            Sfx.Play(Sfx.Net);
            RepOver("HE SCORED", ref dGoals);
            return true;
        }

        /// <summary>The lines under the title. False = not at the defense end.</summary>
        bool DefendHud(float w, float h)
        {
            if (rep == Rep.Off) return false;
            Shadowed(new Rect(0f, 10f + h / 14f, w, h / 30f), "Stops " + dStops + "    Saved " + dSaves + "    Goals against " + dGoals
                + "      (R / Options: start over     run back over midfield: shooting)", smallStyle, Color.white);
            if (rep == Rep.Wait) Shadowed(new Rect(0f, h * 0.20f, w, h / 20f), "Get between him and the cage to start", smallStyle, Color.white);
            return true;
        }
    }

    public partial class Athlete
    {
        // ---- how the practice bot plays (see TUNING.md)
        const float MoveFrom = 3f;                          // m from you where he makes his move
        const float ThinkWorst = 1.1f, ThinkBest = 0.45f;   // s he sizes you up before a move, by bot difficulty
        const float ShotRoom = 2.6f;                        // m of room he wants for a shot when he has not beaten you
        const float ForceAfter = 9f, ForceFrom = 13f;       // after this many s he shoots over you from this near
        float moveAt = -1f;

        /// <summary>A hit or a shove put him over the crease line with the ball.</summary>
        internal bool CarriedOverCrease { get { return overLine && HasBall; } }

        /// <summary>You are set: go.</summary>
        internal void PracticeGo()
        {
            pickupTime = Time.time;
            receivedFrom = null;
            shootDist = PickRange();
            nextLookAt = nextDecisionAt = 0f;
            moveAt = -1f;
        }

        internal void PracticeStop()
        {
            CancelShot(false);
            pendingThrow = false;
            overLine = false; // the crease only clears this when he is near it, and he lines up far from it
        }

        /// <summary>The bot at the defense end: he waits for you, then takes you on alone.</summary>
        Vector3 PracticeControl()
        {
            Vector3 cage = match.GoalPos(1 - team), toGoal = cage - Pos;
            toGoal.y = 0f;
            Athlete man = match.controlled;
            Vector3 toMan = man != null ? man.Pos - Pos : toGoal;
            toMan.y = 0f;
            if (!match.PracticeBotLive)
            {
                if (HasBall) protectedUntil = Time.time + 0.1f; // no taking it before he has started
                if (toMan.sqrMagnitude > 0.01f) facing = toMan.normalized;
                return Vector3.zero;
            }
            if (!HasBall || !hasStick || man == null) return AiControl(); // after the ground ball or his stick, like anybody else
            if (shotPhase != ShotPhase.None) return BotWindUp(cage);

            float dGoal = toGoal.magnitude, far = toMan.magnitude, held = Time.time - pickupTime;
            Vector3 goalDir = toGoal.normalized;
            facing = goalDir;
            if (pendingThrow) return heading * 0.6f;
            ShieldHandAi();

            // round the side of the cage there is nothing to shoot at: back out in front
            float front = Vector3.Dot(toGoal, AttackDir);
            if (front < 2f || front < Mathf.Abs(toGoal.x) * 0.6f)
            {
                Vector3 back = cage - AttackDir * 9f - Pos;
                if (front < 2f) // behind it: round the crease, not through it
                {
                    float side = toGoal.x > 0f ? -1f : 1f, wide = LacrosseMatch.CreaseR + 3f;
                    Vector3 beside = cage + Vector3.right * (side * wide);
                    if (Mathf.Abs(toGoal.x) < wide - 1f) beside.z = Pos.z; // out to the side first
                    else beside -= AttackDir * 5f;
                    back = beside - Pos;
                }
                back.y = 0f;
                return back.normalized;
            }

            bool inWay = far < 6f && Vector3.Dot(toMan, goalDir) > 0f;
            bool beaten = !inWay || Time.time < man.beatenUntil;
            if (Time.time >= nextDecisionAt && held > 0.6f)
            {
                bool look = dGoal < shootDist && LaneClearToCage(cage) && (beaten || far > ShotRoom);
                if (look || held > ForceAfter && dGoal < ForceFrom)
                {
                    AiShoot(cage);
                    nextDecisionAt = Time.time + 0.5f;
                    return heading * 0.6f;
                }
            }
            if (beaten || far > MoveFrom) { moveAt = -1f; return PickLane(goalDir); }

            // face to face: rock from side to side, then make a move
            Vector3 across = Vector3.Cross(Vector3.up, goalDir);
            if (moveAt < 0f)
            {
                moveAt = Time.time + Mathf.Lerp(ThinkWorst, ThinkBest, match.botSkill) * Random.Range(0.6f, 1.4f);
                probeSide = Random.value < 0.5f ? -1f : 1f;
            }
            if (Mathf.Abs(Pos.x) > LacrosseMatch.HalfWid - 4f) probeSide = across.x * Pos.x > 0f ? -1f : 1f; // off the sideline
            if (Time.time >= moveAt && Time.time >= dodgeReadyAt && Time.time >= dashReadyAt)
            {
                moveAt = -1f;
                PracticeMove(goalDir, across, toMan / Mathf.Max(far, 0.01f));
            }
            return (across * probeSide * 0.8f + goalDir * 0.25f).normalized * 0.7f;
        }

        void PracticeMove(Vector3 goalDir, Vector3 across, Vector3 toMan)
        {
            // the side you leave open, most of the time
            float open = Vector3.Dot(toMan, across) > 0f ? -1f : 1f;
            if (Random.value < 0.3f) open = -open;
            Vector3 way = (across * open + goalDir * 0.5f).normalized;
            float r = Random.value;
            if (r < 0.45f) { SplitDodge(way); match.Flash("SPLIT DODGE", 0.6f); }
            else if (r < 0.7f) { RollDodge(way, open); match.Flash("ROLL DODGE", 0.6f); }
            else if (r < 0.87f) FaceDodge();
            else ToeDrag();
        }
    }
}
