using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// A soft brush of grass each time a foot lands. It watches the feet you see, so it is in step with the running at any speed,
    /// and works for a guest in an online game too, where the players are only drawn.
    /// </summary>
    [DefaultExecutionOrder(2460)]
    public sealed class FootSound : MonoBehaviour
    {
        // ---- tuning
        const float Slowest = 1.8f;                  // m/s: below this he is shuffling, not running
        const float Swinging = 0.8f, Planted = 0.4f; // how fast a foot goes forward, as a share of his own speed
        const float OnGrass = 0.2f;                  // metres: the ankle is this low when the shoe is on the ground
        const float SprintFrom = 6.5f;               // m/s: from here on the quicker sprint step is used
        const float Near = 3f, Far = 16f, Others = 0.6f; // metres from your player: other men's steps fade out over this, and start this loud
        const float QuietPace = 2f, FullPace = 9.5f;     // m/s: a step this slow is at its quietest, this fast at its loudest
        const float Softest = 0.2f, Loudest = 1.3f;  // how loud those two are
        const float Again = 0.12f;                   // s before the same foot can land again

        Athlete player;
        readonly Transform[] foot = new Transform[2];
        readonly Vector3[] was = new Vector3[2];
        readonly bool[] down = { true, true };
        readonly float[] at = new float[2];
        Vector3 bodyWas;
        Vector3 going;

        public static void Attach(Athlete a) { a.gameObject.AddComponent<FootSound>().player = a; }

        bool Bind()
        {
            if (foot[0] != null && foot[1] != null) return true;
            foreach (Transform child in player.facingRoot)
            {
                if (child == player.stickRig) continue;
                foreach (var t in child.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Foot_L") foot[0] = t; else if (t.name == "Foot_R") foot[1] = t;
                if (foot[0] != null && foot[1] != null) return true;
            }
            return false;
        }

        void LateUpdate()
        {
            var match = player.match;
            float dt = Time.deltaTime;
            if (dt < 0.0001f || Time.timeScale > 1.5f || match == null || match.Loading || match.Paused || match.Replaying || !Bind()) return;
            Vector3 body = player.Pos;
            Vector3 v = (body - bodyWas) / dt;
            bodyWas = body;
            v.y = 0f;
            bool jumped = v.sqrMagnitude > 400f; // put somewhere else by a whistle
            going = jumped ? Vector3.zero : Vector3.Lerp(going, v, 1f - Mathf.Exp(-dt * 20f));
            float speed = going.magnitude;
            bool quiet = jumped || speed < Slowest || player.Out || player.Stunned;
            for (int i = 0; i < 2; i++)
            {
                Vector3 step = (foot[i].position - was[i]) / dt;
                was[i] = foot[i].position;
                if (quiet) { down[i] = true; continue; }
                float share = Vector3.Dot(step, going) / (speed * speed); // 0 = planted, over 1 = swinging through
                if (share > Swinging) down[i] = false;
                else if (share < Planted && !down[i] && foot[i].position.y - player.Ground.y < OnGrass)
                {
                    down[i] = true;
                    if (Time.time - at[i] < Again) continue;
                    at[i] = Time.time;
                    float loud = Loudness(match, body) * Mathf.Lerp(Softest, Loudest, Mathf.InverseLerp(QuietPace, FullPace, speed));
                    if (loud > 0.03f) Sfx.Step(speed > SprintFrom, loud);
                }
            }
        }

        float Loudness(LacrosseMatch match, Vector3 body)
        {
            if (player.isControlled) return 1f;
            var ear = match.controlled;
            Vector3 from = ear != null ? ear.Pos : match.ball.transform.position;
            return Others * Mathf.InverseLerp(Far, Near, Vector3.Distance(from, body));
        }
    }
}
