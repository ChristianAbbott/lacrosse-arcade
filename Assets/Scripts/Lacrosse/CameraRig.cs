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
        float yaw;               // camera heading, changed only by the player (0 = looking at the goal you attack)
        float turnSpeed, turnAccel; // eased look-around, degrees per second
        // ---- the lean toward the cage while the carrier shuffles (see TUNING.md)
        const float CageShare = 0.4f;                       // how much of the way round to the cage
        const float CageLeanBehind = 16f, CageLeanWide = 7f; // and never more than this many degrees, in each view
        const float CageSlide = 1.5f;                       // m: the high view also slides this far toward the cage
        const float CageLeanSecs = 0.45f;                   // how slowly it comes and goes
        float lean, leanVel, cageShown, cageShownVel;
        float shakeUntil;
        float shakeMag;

        /// <summary>Camera heading in degrees (0 = looking down +Z).</summary>
        public bool Behind { get { return mode != ModeBroadcast; } }
        public float Yaw { get { return yaw + lean; } }

        /// <summary>Turns a stick / WASD input (x = right, y = up the screen) into a world direction for the current view.</summary>
        public Vector3 ToWorld(Vector2 m)
        {
            return Quaternion.Euler(0f, Yaw, 0f) * new Vector3(m.x, 0f, m.y);
        }

        /// <summary>Look the way this team attacks (online games: you may be on either side).</summary>
        internal void FaceTeam(int team) { yaw = team == 0 ? 0f : 180f; turnSpeed = turnAccel = 0f; }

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
            if (match.Loading) { focusVel = Vector3.zero; turnSpeed = turnAccel = lean = leanVel = cageShown = cageShownVel = 0f; } else { LookAround(); LeanToCage(); }
            if (mode == ModeSolo) Solo(); else if (mode == ModeBehind) BehindPlayer(8.5f, 5.4f, 7f, 1.0f); else Broadcast();
            if (Time.time < shakeUntil && Time.timeScale > 0f)
                transform.position += Random.insideUnitSphere * shakeMag * ((shakeUntil - Time.time) / 0.4f);
        }

        // Right stick left/right (or arrow keys) turns the view in both camera modes. It stays where you leave it:
        // it never re-aims at the ball or the goal by itself.
        void LookAround()
        {
            Athlete p = match.controlled;
            if (p.shotPhase != Athlete.ShotPhase.None) { turnSpeed = turnAccel = 0f; return; } // the right stick is the shooting stick right now
            if (match.HandsOff) { turnSpeed = turnAccel = 0f; return; } // the menu is open and the game goes on behind it
            if (p.DefenseModifier) { turnSpeed = turnAccel = 0f; return; } // ... or it is throwing checks
            if (Time.deltaTime <= 0f) return;
            float want = Controls.CameraTurn(p.HasBall) * GameSettings.TurnRate;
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

        void Broadcast()
        {
            Vector3 fwd = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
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
            Vector3 fwd = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            // no clamping to the field edges: clamping one axis would twist the view near the lines
            transform.position = focus - fwd * back + Vector3.up * up;
            transform.LookAt(focus + fwd * ahead + Vector3.up * lookUp);
        }
    }
}
