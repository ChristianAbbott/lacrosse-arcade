using UnityEngine;

namespace Crosse
{
    /// <summary>Fixed-orientation broadcast camera: high behind the human team, easing toward the action.</summary>
    public class CameraRig : MonoBehaviour
    {
        public Camera Cam;
        public LacrosseMatch match;
        Vector3 focus;
        Vector3 focusVel;
        float shakeUntil;
        float shakeMag;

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
            rig.Cam = go.AddComponent<Camera>();
            rig.Cam.clearFlags = CameraClearFlags.SolidColor;
            rig.Cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            rig.Cam.fieldOfView = 50f;
            rig.Cam.nearClipPlane = 0.3f;
            rig.Cam.farClipPlane = 200f;
            go.AddComponent<AudioListener>();
            go.transform.position = new Vector3(0f, 17f, -22f);
            go.transform.rotation = Quaternion.Euler(50f, 0f, 0f);
            return rig;
        }

        void LateUpdate()
        {
            if (match == null || match.controlled == null || match.ball == null) return;

            Vector3 f = Vector3.Lerp(match.controlled.Pos, match.ball.transform.position, 0.3f);
            f.x = Mathf.Clamp(f.x, -7f, 7f);
            f.z = Mathf.Clamp(f.z + 3f, -24f, 24f);
            f.y = 0f;

            focus = Vector3.SmoothDamp(focus, f, ref focusVel, 0.25f);
            transform.position = focus + new Vector3(0f, 17f, -14f);
            transform.LookAt(focus + Vector3.up * 0.5f);
            if (Time.time < shakeUntil)
                transform.position += Random.insideUnitSphere * shakeMag * ((shakeUntil - Time.time) / 0.4f);
        }
    }
}
