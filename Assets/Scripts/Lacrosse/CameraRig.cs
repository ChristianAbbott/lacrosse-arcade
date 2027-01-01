using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Game camera with two views (picked in the main menu, saved in PlayerPrefs):
    ///   0 BROADCAST      : high and wide, easing toward the action.
    ///   1 BEHIND PLAYER  : low over-the-shoulder camera behind the player you control.
    /// A solo game always uses a third view, SOLO: the behind-player camera moved in close.
    /// In every view the right stick turns the camera, it stays where you leave it, and movement is relative to the view.
    /// While you shuffle with the ball the view leans a little toward the cage, and leans back when you stop.
    /// While you wind up a shot it swings round until you can see the cage, and goes back after the shot.
    /// With FOLLOW THE PLAY on (GameSettings.FollowCamera) it also turns by itself toward the ball.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public const string ModePref = "LacrosseCamMode";
        public const int ModeBroadcast = 0, ModeBehind = 1, ModeSolo = 2; // solo is not a choice in the settings
        public static readonly string[] ModeNames = { "BROADCAST", "BEHIND PLAYER" };
        public static int SavedMode { get { return Mathf.Clamp(PlayerPrefs.GetInt(ModePref, 0), 0, ModeNames.Length - 1); } }

        static int ModeNow { get { return LacrosseMatch.Solo ? ModeSolo : SavedMode; } }
        static float Fov(int m) { return m == ModeSolo ? 60f : m == ModeBehind ? 62f : 50f; }

        public Camera Cam;
        public LacrosseMatch match;
        int mode;
        Vector3 focus;
        Vector3 focusVel;
        float yaw;               // camera heading, changed by the player, and by FOLLOW THE PLAY if that is on (0 = looking at the goal you attack)
        float turnSpeed, turnAccel; // eased look-around, degrees per second
        // ---- the lean toward the cage while the carrier shuffles (see TUNING.md)
        const float CageShare = 0.4f;                       // how much of the way round to the cage
        const float CageLeanBehind = 16f, CageLeanWide = 7f; // and never more than this many degrees, in each view
        const float CageSlide = 1.5f;                       // m: the high view also slides this far toward the cage
        const float CageLeanSecs = 0.45f;                   // how slowly it comes and goes
        float lean, leanVel, cageShown, cageShownVel;
        // ---- the swing toward the cage while a shot is wound up (see TUNING.md)
        const float AimSlackBehind = 10f, AimSlackWide = 32f; // stops this many degrees short of the cage, so he does not stand in front of it
        const float AimTurnSecs = 0.16f, AimTurnMost = 520f;  // how soon it is there, and the fastest it may turn (degrees per second)
        const float AimHold = 0.45f, AimBackSecs = 0.35f;     // after the shot or a fake: stays this long, then how slowly it goes back
        const float AimTooClose = 2.5f;                       // m: on top of the cage the way there swings about, so hold still
        float aimTurn, aimVel, aimHeldUntil;
        float stickTurn;         // the part of it the left stick goes by
        bool aimed;              // the shot was going on until now
        Vector2 stickWas;        // the stick when stickTurn was last picked: held like that, he keeps his way
        // ---- FOLLOW THE PLAY (see TUNING.md)
        const float FollowSlackBehind = 8f, FollowSlackWide = 12f; // the ball may be this far off the middle before the view moves
        const float FollowPull = 3f, FollowMost = 140f;       // degrees per second for each degree past that, and the fastest
        const float FollowEase = 0.22f, FollowBallSecs = 0.25f; // eases in and out; the ball it goes by trails the real one
        const float FollowRest = 1.2f;                        // s: hands off after the player turned the view himself
        const float FollowBackSecs = 1.5f;                    // s: then it takes over again little by little
        const float StickNudge = 0.08f, StickFlick = 0.7f;    // left stick: smaller moves are a held stick, bigger ones a new push
        const float StickTakeBack = 150f;                     // degrees given back to the view for each unit the stick is moved
        float followSpeed, followAccel, followFrom;
        Vector3 ballSeen, ballSeenVel;
        float shakeUntil;
        float shakeMag;

        public bool Behind { get { return mode != ModeBroadcast; } }
        /// <summary>The heading the sticks go by, in degrees (0 = down +Z). The same as the view, except while the view goes back after a shot.</summary>
        public float Yaw { get { return yaw + lean + stickTurn; } }
        /// <summary>Where the camera really looks.</summary>
        float ViewYaw { get { return yaw + lean + aimTurn; } }

        /// <summary>Turns a stick / WASD input (x = right, y = up the screen) into a world direction for the current view.</summary>
        public Vector3 ToWorld(Vector2 m)
        {
            return Quaternion.Euler(0f, Yaw, 0f) * new Vector3(m.x, 0f, m.y);
        }

        /// <summary>Look the way this team attacks (online games: you may be on either side).</summary>
        internal void FaceTeam(int team) { yaw = team == 0 ? 0f : 180f; turnSpeed = turnAccel = 0f; EndTurns(); }

        /// <summary>Picks up a camera view changed in the pause menu.</summary>
        public void ApplyMode()
        {
            mode = ModeNow;
            Cam.fieldOfView = Fov(mode);
        }

        public void Shake(float seconds)
        {
            if (!GameSettings.ScreenShake) return;
            shakeUntil = Time.time + seconds;
            shakeMag = mode == ModeSolo ? 0.18f : 0.3f; // up close the same shake looks bigger
        }

        public static CameraRig Create(LacrosseMatch m)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var rig = go.AddComponent<CameraRig>();
            rig.match = m;
            rig.mode = ModeNow;
            rig.Cam = go.AddComponent<Camera>();
            rig.Cam.clearFlags = CameraClearFlags.SolidColor;
            rig.Cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            rig.Cam.fieldOfView = Fov(rig.mode);
            rig.Cam.nearClipPlane = 0.3f;
            rig.Cam.farClipPlane = 200f;
            go.AddComponent<AudioListener>();
            go.transform.position = new Vector3(0f, 17f, -22f);
            go.transform.rotation = Quaternion.Euler(50f, 0f, 0f);
            return rig;
        }

        void LateUpdate()
        {
            if (match == null || match.ball == null || match.Replaying) return; // a replay has its own camera
            if (match.controlled == null) { if (!LacrosseMatch.Sim) return; Broadcast(); return; } // bot-vs-bot: nobody to follow, so follow the ball
            if (match.Loading) { focusVel = Vector3.zero; turnSpeed = turnAccel = lean = leanVel = cageShown = cageShownVel = 0f; EndTurns(); } else { LookAround(); LeanToCage(); AimAtCage(); FollowPlay(); }
            if (mode == ModeSolo) Solo(); else if (mode == ModeBehind) BehindPlayer(8.5f, 5.4f, 7f, 1.0f); else Broadcast();
            if (Time.time < shakeUntil && Time.timeScale > 0f)
                transform.position += Random.insideUnitSphere * shakeMag * ((shakeUntil - Time.time) / 0.4f);
        }

        // Right stick left/right (or arrow keys) turns the view in both camera modes. It stays where you leave it:
        // it never re-aims at the ball or the goal by itself, unless FOLLOW THE PLAY is on.
        void LookAround()
        {
            Athlete p = match.controlled;
            if (p.shotPhase != Athlete.ShotPhase.None) { turnSpeed = turnAccel = 0f; return; } // the right stick is the shooting stick right now
            if (match.HandsOff) { turnSpeed = turnAccel = 0f; return; } // the menu is open and the game goes on behind it
            if (p.DefenseModifier) { turnSpeed = turnAccel = 0f; return; } // ... or it is throwing checks
            if (Time.deltaTime <= 0f) return;
            float want = Controls.CameraTurn(p.HasBall) * GameSettings.TurnRate;
            if (want != 0f) followFrom = Time.time + FollowRest;
            // ease into the turn, settle a little quicker when the stick is let go
            turnSpeed = Mathf.SmoothDamp(turnSpeed, want, ref turnAccel, Mathf.Abs(want) > Mathf.Abs(turnSpeed) ? 0.16f : 0.10f);
            yaw = Mathf.Repeat(yaw + turnSpeed * Time.deltaTime, 360f);
        }

        // A hint of where he will want to go, not a lock: the right stick still turns the view, and what it set comes back after.
        void LeanToCage()
        {
            if (Time.deltaTime <= 0f) return;
            Athlete p = match.controlled;
            float want = 0f, show = 0f;
            if (p.Protecting)
            {
                Vector3 to = match.GoalPos(1 - p.team) - p.Pos;
                float off = Mathf.DeltaAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                show = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(90f, 150f, Mathf.Abs(off))); // looking away from it: leave the view alone
                show *= Mathf.InverseLerp(2f, 5f, new Vector2(to.x, to.z).magnitude);                // on top of it the way there swings about
                float most = Behind ? CageLeanBehind : CageLeanWide;
                want = Mathf.Clamp(off * CageShare, -most, most) * show;
            }
            lean = Mathf.SmoothDamp(lean, want, ref leanVel, CageLeanSecs);
            cageShown = Mathf.SmoothDamp(cageShown, show, ref cageShownVel, CageLeanSecs);
        }

        void EndTurns()
        {
            aimTurn = aimVel = stickTurn = aimHeldUntil = followSpeed = followAccel = followFrom = 0f;
            aimed = false;
            ballSeen = match.ball != null ? match.ball.transform.position : Vector3.zero;
            ballSeenVel = Vector3.zero;
        }

        /// <summary>How far to turn from this heading to have the point in view: 0 when it is within 'slack' of the middle.</summary>
        static float TurnTo(float heading, Vector3 to, float slack)
        {
            float off = Mathf.DeltaAngle(heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            return Mathf.Sign(off) * Mathf.Max(0f, Mathf.Abs(off) - slack);
        }

        // Pull back for a shot and the view comes round until the cage is in it, also from behind it or out on the side.
        void AimAtCage()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Athlete p = match.controlled;
            if (p.shotPhase == Athlete.ShotPhase.Winding)
            {
                Vector3 to = match.GoalPos(1 - p.team) - p.Pos;
                to.y = 0f;
                float turn = to.magnitude < AimTooClose ? 0f : TurnTo(ViewYaw, to, Behind ? AimSlackBehind : AimSlackWide);
                if (Mathf.Abs(turn) > 120f && turn * aimVel < 0f) turn += 360f * Mathf.Sign(aimVel); // right behind him: keep going the way it started
                aimTurn = Mathf.SmoothDamp(aimTurn, aimTurn + turn, ref aimVel, AimTurnSecs, AimTurnMost, dt);
                aimHeldUntil = Time.time + AimHold;
            }
            else if (aimTurn != 0f && (p.shotPhase != Athlete.ShotPhase.None || Time.time < aimHeldUntil))
            {
                aimVel *= Mathf.Exp(-dt / 0.06f); // the ball is on its way: settle and watch it
                aimTurn += aimVel * dt;
            }
            else if (aimTurn != 0f && GameSettings.FollowCamera)
            {
                yaw = Mathf.Repeat(yaw + aimTurn, 360f); // the following camera goes on from here
                stickTurn -= aimTurn;
                aimTurn = aimVel = 0f;
            }
            else if (aimTurn != 0f)
            {
                aimTurn = Mathf.SmoothDamp(aimTurn, 0f, ref aimVel, AimBackSecs, AimTurnMost, dt);
                if (Mathf.Abs(aimTurn) < 0.05f && Mathf.Abs(aimVel) < 1f) aimTurn = aimVel = 0f;
            }

            StickAfterShot(p.shotPhase != Athlete.ShotPhase.None, dt);
        }

        // The view and the way he runs must not pull on each other. A stick held since the shot keeps sending him the way he was going
        // before the view turned. A new push goes by what is on the screen, or by the view it is going back to.
        void StickAfterShot(bool shooting, float dt)
        {
            Vector2 stick = Controls.Move();
            if (shooting) { stickTurn = aimTurn; stickWas = stick; aimed = true; return; }
            if (GameSettings.FollowCamera && !aimed) { StickWhileFollowing(stick); return; }
            bool held = stick.magnitude > 0.2f && (stick - stickWas).magnitude < 0.35f;
            if (aimed) { aimed = false; if (held) stickTurn = 0f; }
            if (!held) { stickTurn = Time.time < aimHeldUntil ? aimTurn : 0f; stickWas = stick; }
            else if (aimTurn == 0f) stickTurn = Mathf.MoveTowards(stickTurn, 0f, 60f * dt);
        }

        // The following view turns a lot while he runs. A held stick keeps sending him the same way (FollowPlay takes the turn back
        // out of stickTurn). Steering hands it back a little at a time, and a new push goes by what is on the screen.
        void StickWhileFollowing(Vector2 stick)
        {
            float moved = (stick - stickWas).magnitude;
            if (stick.magnitude < 0.2f || moved > StickFlick) stickTurn = Time.time < aimHeldUntil ? aimTurn : 0f;
            else if (moved > StickNudge) stickTurn = Mathf.MoveTowards(stickTurn, 0f, moved * StickTakeBack);
            else return;
            stickWas = stick;
        }

        // For players who would rather not turn the camera themselves. With the ball it looks for the cage, without it for the ball.
        // Both are allowed to wander near the middle of the view, and it eases in and out, so a quick pass does not snap it round.
        void FollowPlay()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            ballSeen = Vector3.SmoothDamp(ballSeen, match.ball.transform.position, ref ballSeenVel, FollowBallSecs, Mathf.Infinity, dt);
            if (!GameSettings.FollowCamera) { followSpeed = followAccel = 0f; return; }
            Athlete p = match.controlled;
            float want = 0f;
            if (p.shotPhase == Athlete.ShotPhase.None && aimTurn == 0f && !p.Out && !match.HandsOff && Time.time >= followFrom)
            {
                Vector3 to = (p.HasBall ? match.GoalPos(1 - p.team) : ballSeen) - p.Pos;
                to.y = 0f;
                want = Mathf.Clamp(TurnTo(ViewYaw, to, Behind ? FollowSlackBehind : FollowSlackWide) * FollowPull, -FollowMost, FollowMost);
                want *= Mathf.InverseLerp(2f, 6f, to.magnitude); // right next to him the way there swings about
                want *= Mathf.SmoothStep(0f, 1f, (Time.time - followFrom) / FollowBackSecs); // no jolt away from where he put the view
                if (Mathf.Abs(want) > 40f && Mathf.Abs(followSpeed) > 10f && want * followSpeed < 0f && Vector3.Dot(Quaternion.Euler(0f, ViewYaw, 0f) * Vector3.forward, to.normalized) < -0.8f) want = -want; // straight behind him: do not dither
            }
            followSpeed = Mathf.SmoothDamp(followSpeed, want, ref followAccel, FollowEase, Mathf.Infinity, dt);
            yaw = Mathf.Repeat(yaw + followSpeed * dt, 360f);
            Vector2 stick = Controls.Move();
            if (stick.magnitude >= 0.2f && (stick - stickWas).magnitude <= StickNudge) stickTurn = Mathf.DeltaAngle(0f, stickTurn - followSpeed * dt);
        }

        void Broadcast()
        {
            Vector3 fwd = Quaternion.Euler(0f, ViewYaw, 0f) * Vector3.forward;
            Vector3 f = match.controlled != null ? Vector3.Lerp(match.controlled.Pos, match.ball.transform.position, 0.3f) : match.ball.transform.position;
            f += fwd * 3f;
            if (match.controlled != null) f += Vector3.ClampMagnitude(match.GoalPos(1 - match.controlled.team) - match.controlled.Pos, CageSlide) * cageShown;
            f.x = Mathf.Clamp(f.x, -7f, 7f);
            f.z = Mathf.Clamp(f.z, -24f, 24f);
            f.y = 0f;

            focus = match.Loading ? f : Vector3.SmoothDamp(focus, f, ref focusVel, 0.25f); // already in place when the loading screen lifts
            transform.position = focus - fwd * 14f + Vector3.up * 17f;
            transform.LookAt(focus + Vector3.up * 0.5f);
        }

        void Solo()
        {
            // nothing to see in the box: watch the ball from farther back until he is let out
            if (match.controlled.Out) Follow(match.ball.transform.position, 0.35f, 9.5f, 6f, 7f, 1.0f);
            else BehindPlayer(5.6f, 3.2f, 6f, 1.3f);
        }

        void BehindPlayer(float back, float up, float ahead, float lookUp) { Follow(match.controlled.Pos, 0.10f, back, up, ahead, lookUp); }

        void Follow(Vector3 pp, float lag, float back, float up, float ahead, float lookUp)
        {
            pp.y = 0f;
            focus = match.Loading ? pp : Vector3.SmoothDamp(focus, pp, ref focusVel, lag);
            Vector3 fwd = Quaternion.Euler(0f, ViewYaw, 0f) * Vector3.forward;
            // no clamping to the field edges: clamping one axis would twist the view near the lines
            transform.position = focus - fwd * back + Vector3.up * up;
            transform.LookAt(focus + fwd * ahead + Vector3.up * lookUp);
        }
    }
}
