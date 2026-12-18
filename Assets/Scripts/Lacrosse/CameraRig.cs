using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Game camera with two views (picked in the main menu, saved in PlayerPrefs):
    ///   0 BROADCAST      : fixed direction, high behind the human team, easing toward the action.
    ///   1 BEHIND PLAYER  : low over-the-shoulder camera behind the player you control. It looks toward the goal you attack
    ///                      (or toward the ball when you are defending), so it never chases its own tail. Movement is relative to the view.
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
        float yaw, yawVel;       // automatic heading (toward the goal or the ball)
        float yawOffset;         // look-around turn added by the player (right stick left/right)
        float lastTurnAt = -99f;
        bool yawInit;
        float shakeUntil;
        float shakeMag;

        /// <summary>Camera heading in degrees (0 = looking down +Z). Always 0 in broadcast view.</summary>
        public bool Behind { get { return mode == ModeBehind; } }
        public float Yaw { get { return mode == ModeBehind ? yaw + yawOffset : 0f; } }

        /// <summary>Turns a stick / WASD input (x = right, y = up the screen) into a world direction for the current view.</summary>
        public Vector3 ToWorld(Vector2 m)
        {
            return Quaternion.Euler(0f, Yaw, 0f) * new Vector3(m.x, 0f, m.y);
        }

        public void Shake(float seconds)
        {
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
            if (mode == ModeBehind) BehindPlayer(); else Broadcast();
            if (Time.time < shakeUntil)
                transform.position += Random.insideUnitSphere * shakeMag * ((shakeUntil - Time.time) / 0.4f);
        }

        void Broadcast()
        {
            Vector3 f = match.controlled != null ? Vector3.Lerp(match.controlled.Pos, match.ball.transform.position, 0.3f) : match.ball.transform.position;
            f.x = Mathf.Clamp(f.x, -7f, 7f);
            f.z = Mathf.Clamp(f.z + 3f, -24f, 24f);
            f.y = 0f;

            focus = Vector3.SmoothDamp(focus, f, ref focusVel, 0.25f);
            transform.position = focus + new Vector3(0f, 17f, -14f);
            transform.LookAt(focus + Vector3.up * 0.5f);
        }

        void BehindPlayer()
        {
            Athlete p = match.controlled;
            Vector3 pp = p.Pos; pp.y = 0f;
            Vector3 ballP = match.ball.transform.position; ballP.y = 0f;
            Vector3 goal = match.GoalPos(1 - p.team); goal.y = 0f;

            // what the camera looks toward: the goal when you (or a teammate) have the ball, the ball when you are defending
            Vector3 target;
            if (p.HasBall) target = goal;
            else if (match.ball.holder != null && match.ball.holder.team == p.team) target = Vector3.Lerp(goal, ballP, 0.35f);
            else target = ballP;

            Vector3 d = target - pp;
            d.y = 0f;
            if (!yawInit)
            {
                yaw = d.sqrMagnitude > 0.01f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : (p.team == 0 ? 0f : 180f);
                yawInit = true;
            }
            else if (d.sqrMagnitude > 16f) // closer than 4 m: hold the heading so the view doesn't spin
            {
                float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                yaw = Mathf.SmoothDampAngle(yaw, want, ref yawVel, 0.4f);
            }

            // look-around: the player can turn the view with the right stick; it eases back to the goal / ball view after a pause,
            // and snaps back while a shot is being taken so the shot target lines up with the goal
            float dt = Time.deltaTime;
            bool shooting = p.shotPhase != Athlete.ShotPhase.None;
            float turn = shooting ? 0f : Controls.CameraTurn(p.HasBall);
            if (Mathf.Abs(turn) > 0.01f)
            {
                yawOffset += turn * 150f * dt;
                lastTurnAt = Time.time;
            }
            else if (shooting) yawOffset = Mathf.MoveTowardsAngle(yawOffset, 0f, 420f * dt);
            else if (Time.time - lastTurnAt > 2f) yawOffset = Mathf.MoveTowardsAngle(yawOffset, 0f, 70f * dt);
            yawOffset = Mathf.DeltaAngle(0f, yawOffset);

            focus = Vector3.SmoothDamp(focus, pp, ref focusVel, 0.10f);
            Vector3 fwd = Quaternion.Euler(0f, yaw + yawOffset, 0f) * Vector3.forward;
            Vector3 pos = focus - fwd * 8.5f + Vector3.up * 5.4f;
            pos.x = Mathf.Clamp(pos.x, -LacrosseMatch.HalfWid - 4f, LacrosseMatch.HalfWid + 4f);
            pos.z = Mathf.Clamp(pos.z, -LacrosseMatch.HalfLen - 5f, LacrosseMatch.HalfLen + 5f);
            transform.position = pos;
            transform.LookAt(focus + fwd * 7f + Vector3.up * 1.0f);
        }
    }
}
