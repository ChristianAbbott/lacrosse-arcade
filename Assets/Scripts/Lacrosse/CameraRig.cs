using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Game camera with two views (picked in the main menu, saved in PlayerPrefs):
    ///   0 BROADCAST      : high and wide, easing toward the action.
    ///   1 BEHIND PLAYER  : low over-the-shoulder camera behind the player you control.
    /// In both views the right stick turns the camera, it stays where you leave it, and movement is relative to the view.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public const string ModePref = "LacrosseCamMode";
        public const int ModeBroadcast = 0, ModeBehind = 1;
        public static readonly string[] ModeNames = { "BROADCAST", "BEHIND PLAYER" };
        public static int SavedMode { get { return Mathf.Clamp(PlayerPrefs.GetInt(ModePref, 0), 0, ModeNames.Length - 1); } }

        public Camera Cam;
        public LacrosseMatch match;
        int mode;
        Vector3 focus;
        Vector3 focusVel;
        float yaw;               // camera heading, changed only by the player (0 = looking at the goal you attack)
        float turnSpeed, turnAccel; // eased look-around, degrees per second
        float shakeUntil;
        float shakeMag;

        /// <summary>Camera heading in degrees (0 = looking down +Z).</summary>
        public bool Behind { get { return mode == ModeBehind; } }
        public float Yaw { get { return yaw; } }

        /// <summary>Turns a stick / WASD input (x = right, y = up the screen) into a world direction for the current view.</summary>
        public Vector3 ToWorld(Vector2 m)
        {
            return Quaternion.Euler(0f, Yaw, 0f) * new Vector3(m.x, 0f, m.y);
        }

        /// <summary>Picks up a camera view changed in the pause menu.</summary>
        public void ApplyMode()
        {
            mode = SavedMode;
            Cam.fieldOfView = mode == ModeBehind ? 62f : 50f;
        }

        public void Shake(float seconds)
        {
            if (!GameSettings.ScreenShake) return;
            shakeUntil = Time.time + seconds;
            shakeMag = 0.3f;
        }

        public static CameraRig Create(LacrosseMatch m)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var rig = go.AddComponent<CameraRig>();
            rig.match = m;
            rig.mode = SavedMode;
            rig.Cam = go.AddComponent<Camera>();
            rig.Cam.clearFlags = CameraClearFlags.SolidColor;
            rig.Cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            rig.Cam.fieldOfView = rig.mode == ModeBehind ? 62f : 50f;
            rig.Cam.nearClipPlane = 0.3f;
            rig.Cam.farClipPlane = 200f;
            go.AddComponent<AudioListener>();
            go.transform.position = new Vector3(0f, 17f, -22f);
            go.transform.rotation = Quaternion.Euler(50f, 0f, 0f);
            return rig;
        }

        void LateUpdate()
        {
            if (match == null || match.ball == null) return;
            if (match.controlled == null) { if (!LacrosseMatch.Sim) return; Broadcast(); return; } // bot-vs-bot: nobody to follow, so follow the ball
            if (match.Loading) { focusVel = Vector3.zero; turnSpeed = turnAccel = 0f; } else LookAround();
            if (mode == ModeBehind) BehindPlayer(); else Broadcast();
            if (Time.time < shakeUntil && Time.timeScale > 0f)
                transform.position += Random.insideUnitSphere * shakeMag * ((shakeUntil - Time.time) / 0.4f);
        }

        // Right stick left/right (or arrow keys) turns the view in both camera modes. It stays where you leave it:
        // it never re-aims at the ball or the goal by itself.
        void LookAround()
        {
            Athlete p = match.controlled;
            if (p.shotPhase != Athlete.ShotPhase.None) { turnSpeed = turnAccel = 0f; return; } // the right stick is the shooting stick right now
            if (p.DefenseModifier) { turnSpeed = turnAccel = 0f; return; } // ... or it is throwing checks
            if (Time.deltaTime <= 0f) return;
            float want = Controls.CameraTurn(p.HasBall) * GameSettings.TurnRate;
            // ease into the turn, settle a little quicker when the stick is let go
            turnSpeed = Mathf.SmoothDamp(turnSpeed, want, ref turnAccel, Mathf.Abs(want) > Mathf.Abs(turnSpeed) ? 0.16f : 0.10f);
            yaw = Mathf.Repeat(yaw + turnSpeed * Time.deltaTime, 360f);
        }

        void Broadcast()
        {
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 f = match.controlled != null ? Vector3.Lerp(match.controlled.Pos, match.ball.transform.position, 0.3f) : match.ball.transform.position;
            f += fwd * 3f;
            f.x = Mathf.Clamp(f.x, -7f, 7f);
            f.z = Mathf.Clamp(f.z, -24f, 24f);
            f.y = 0f;

            focus = match.Loading ? f : Vector3.SmoothDamp(focus, f, ref focusVel, 0.25f); // already in place when the loading screen lifts
            transform.position = focus - fwd * 14f + Vector3.up * 17f;
            transform.LookAt(focus + Vector3.up * 0.5f);
        }

        void BehindPlayer()
        {
            Vector3 pp = match.controlled.Pos; pp.y = 0f;
            focus = match.Loading ? pp : Vector3.SmoothDamp(focus, pp, ref focusVel, 0.10f);
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            // no clamping to the field edges: clamping one axis would twist the view near the lines
            transform.position = focus - fwd * 8.5f + Vector3.up * 5.4f;
            transform.LookAt(focus + fwd * 7f + Vector3.up * 1.0f);
        }
    }
}
