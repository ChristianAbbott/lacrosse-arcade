using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// What a save costs the keeper. Every save commits his body: how low he dropped and how far he went sideways. That
    /// commitment fades as he gets back up, and until it has gone he is slower to drive the stick the other way (up after a
    /// low save, or back across after a lunge). It only changes how fast the stick and feet get going: the read, the catch
    /// radius, the ball and the scoring are the same as for any other shot, and a keeper who has recovered pays nothing.
    /// Also tells the art (GoalieSaveV1) which save to show and how it ended. The art never feeds back into any of this.
    /// </summary>
    public partial class Athlete
    {
        // ---- tuning (see TUNING.md)
        const float RecoverSecs = 1.8f;        // back to ready after a full-stretch save...
        const float ShallowRecover = 0.4f;      // ...and this share of it after a tiny one
        const float CatchRecover = 1.45f, DeflectRecover = 1.18f, MissRecover = 0.83f; // recovery speed by outcome
        const float RecoverHold = 0.06f;        // share of the recovery spent planted before he starts to come up
        const float RiseCost = 0.95f;           // stick speed lost at first when he has to go up from a full drop
        const float ReverseCost = 0.75f;        // the same for coming back across from a full lunge
        const float OffSideCost = 1.2f, StickSideCost = 0.9f; // coming back across the body is harder than to the stick side
        const float MomentumCost = 0.3f;        // extra for feet still sliding the wrong way
        const float DriveBuild = 1.6f;          // how fast he gets that speed back once he is moving (share per second)
        const float FootingCost = 0.5f;         // foot acceleration lost when pushing back off a full lunge
        const float GuardReturn = 4f, StickReach = 11f; // stick speed back to the guard, and to a shot (m/s)

        const float SaveTurn = 45f;             // how far he may turn from square toward a save (degrees)

        /// <summary>One direction of commitment: how far he went, which throw made him, and how much of the recovery is done.</summary>
        struct Commitment
        {
            public float peak;      // 0..1 (sideways: -1 = his left, +1 = his right)
            public int throwId;
            float done;             // 0..1 of the recovery

            public float Now
            {
                get { return done >= 1f ? 0f : peak * (1f - Mathf.SmoothStep(0f, 1f, (done - RecoverHold) / (1f - RecoverHold))); }
            }

            /// <summary>He is this far into a save right now. Only counts if it is further than what is left of the last one.</summary>
            public void Reach(float to, int id)
            {
                if (Mathf.Abs(to) < 0.02f || Mathf.Abs(to) < Mathf.Abs(Now)) return;
                peak = to;
                throwId = id;
                done = 0f;
            }

            public void Recover(float dt, float speed)
            {
                if (done >= 1f) return;
                done += dt * speed / (RecoverSecs * Mathf.Lerp(ShallowRecover, 1f, Mathf.Abs(peak)));
            }

            public void Clear() { peak = 0f; done = 1f; }
        }

        Commitment lowSave, sideSave;
        float recoverSpeed = 1f;
        float riseDrive = 1f, sideDrive = 1f, sideDriveFrom; // 1 = full stick speed; sideDriveFrom = the side he is coming back from
        int driveThrow = -1;    // the shot he is moving for
        int commitThrow = -1;   // the last shot he went for
        bool saveOpen;          // ...and its outcome is still to come
        bool saveTouched;
        GoalieSaveV1 saveArt;

        /// <summary>Commitment left from an earlier shot. The shot he is playing now never counts against itself, however it hops.</summary>
        float PriorLow { get { return lowSave.throwId != match.ball.throwId ? lowSave.Now : 0f; } }
        float PriorSide { get { return sideSave.throwId != match.ball.throwId ? sideSave.Now : 0f; } }

        /// <summary>He has started to move for this shot: work out what the last save costs him, once, from where his body is now.</summary>
        void StartDrive(int throwId)
        {
            driveThrow = throwId;
            float low = PriorLow, side = PriorSide;
            riseDrive = 1f - RiseCost * low;

            float left = Mathf.Max(low, Mathf.Abs(side)); // nothing left of the last save: no cost, whatever his feet are doing
            sideDriveFrom = Mathf.Abs(side) > 0.02f ? Mathf.Sign(side) : 0f;
            float slide = Mathf.Clamp01(Vector3.Dot(velocity, facingRoot.right) * sideDriveFrom / 6.2f);
            float load = Mathf.Abs(side) + MomentumCost * slide * Mathf.Clamp01(left * 2f);
            // he comes back the other way: from his right means going left
            bool toStick = sideDriveFrom < 0f == rightHanded;
            load *= toStick ? StickSideCost : OffSideCost;
            sideDrive = 1f - ReverseCost * Mathf.Clamp01(load);
        }

        /// <summary>Move the stick's reach toward the save (or back to the guard). Full speed unless he is fighting his last save.</summary>
        void ReachStick(Vector3 wantOff, float dt)
        {
            float speed;
            if (goalieStickActive)
            {
                float rise = riseDrive, side = sideDrive;
                riseDrive = Mathf.Min(1f, riseDrive + DriveBuild * dt);
                sideDrive = Mathf.Min(1f, sideDrive + DriveBuild * dt);
                Vector3 way = (wantOff - gOff).normalized;
                float up = Mathf.Max(0f, way.y), back = Mathf.Max(0f, -way.x * sideDriveFrom);
                // the mean over the step, so the frame rate does not change how far he gets
                float lost = up * (1f - 0.5f * (rise + riseDrive)) + back * (1f - 0.5f * (side + sideDrive));
                speed = StickReach * Mathf.Clamp(1f - lost, 0.15f, 1f);
            }
            else speed = GuardReturn * (1f - 0.65f * Mathf.Max(lowSave.Now, Mathf.Abs(sideSave.Now))); // the stick comes up with the body
            gOff = Vector3.MoveTowards(gOff, wantOff, speed * dt);
        }

        /// <summary>1 = sure feet. Less while he pushes back against his last lunge.</summary>
        float GoalieFooting(Vector3 desired)
        {
            float side = PriorSide;
            float against = Mathf.Max(0f, -Vector3.Dot(desired, facingRoot.right) * Mathf.Sign(side));
            return 1f - FootingCost * Mathf.Abs(side) * Mathf.Clamp01(against);
        }

        // ---------------------------------------------------------------- one save, start to finish

        /// <summary>The keeper has read this shot and goes for it. Called every frame of the save; the art is told once per shot.</summary>
        void CommitToSave(Ball b, Vector3 cross, float secsToBall)
        {
            if (commitThrow == b.throwId) return;
            commitThrow = b.throwId;
            saveOpen = true;
            saveTouched = false;
            recoverSpeed = 1f;

            if (saveArt == null || Mathf.Abs(cross.x) > FieldBuilder.GoalHalfW + 0.6f) return; // going well wide: no dive for it
            Vector3 rel = Quaternion.Inverse(yawRot) * (cross - Pos);
            float across = Mathf.Abs(rel.x), low = Mathf.Clamp01((1.35f - rel.y) / 1.1f);
            float stretch = Mathf.Lerp(0.65f, 1f, Mathf.Max(low, Mathf.Clamp01(across / 1.1f)));
            int side = across < 0.05f ? (rightHanded ? 1 : -1) : (rel.x > 0f ? 1 : -1);
            bool skips = b.bounceShot && !b.hasBounced;
            if (skips) saveArt.Begin(GoalieSaveV1.Save.Bounce, side, secsToBall, stretch);
            else if (rel.y < 1.1f) saveArt.Begin(across < 0.3f ? GoalieSaveV1.Save.FiveHole : GoalieSaveV1.Save.Low, side, secsToBall, stretch);
            else if (PriorLow > 0.15f) saveArt.Begin(GoalieSaveV1.Save.Rise, side, secsToBall, 1f);
            // any other high shot: there is no clip for it, the keeper's own stretch shows it
        }

        /// <summary>The ball came off the keeper (called by the ball).</summary>
        public void TouchedByShot(int throwId) { if (throwId == commitThrow) saveTouched = true; }

        void EndSave(GoalieSaveV1.Result how)
        {
            saveOpen = false;
            recoverSpeed = how == GoalieSaveV1.Result.Catch ? CatchRecover : how == GoalieSaveV1.Result.Deflection ? DeflectRecover : MissRecover;
            if (saveArt != null) saveArt.Finish(how);
        }

        /// <summary>Every frame, whistle or not: how far he is committed, how the last save ended, and getting back up from it.</summary>
        void TickSave(float dt)
        {
            Ball b = match.ball;
            if (goalieStickActive && b.throwId == commitThrow)
            {
                lowSave.Reach(Mathf.Max(0f, saveLow), b.throwId);
                sideSave.Reach(saveSide, b.throwId);
            }
            lowSave.Recover(dt, recoverSpeed);
            sideSave.Recover(dt, recoverSpeed);

            if (!saveOpen) return;
            if (!hasStick || Stunned)
            {
                saveOpen = false;
                recoverSpeed = MissRecover;
                if (saveArt != null) saveArt.Cancel();
                return;
            }
            if (b.holder == this) { EndSave(GoalieSaveV1.Result.Catch); return; }
            if (saveTouched) { EndSave(GoalieSaveV1.Result.Deflection); return; }
            Vector3 inward = team == 0 ? Vector3.forward : Vector3.back;
            bool past = Vector3.Dot(b.transform.position - Pos, inward) < -0.3f;
            if (past || b.throwId != commitThrow || b.holder != null || match.phase != LacrosseMatch.Phase.Playing) EndSave(GoalieSaveV1.Result.Miss);
        }

        /// <summary>A whistle, a restart or a new line-up: he starts fresh.</summary>
        void ResetSave()
        {
            lowSave.Clear();
            sideSave.Clear();
            recoverSpeed = riseDrive = sideDrive = 1f;
            driveThrow = commitThrow = -1;
            saveOpen = saveTouched = false;
            goalieStickActive = false;
            goalieReactAt = 0f;
            saveSide = saveLow = 0f;
            if (saveArt != null) saveArt.Cancel();
        }
    }
}
