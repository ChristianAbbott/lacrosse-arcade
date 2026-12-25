using UnityEngine;

namespace Crosse
{
    /// <summary>A short arc of wind off the stick head as it whips through a pass or a shot, so the throw and the ball's trail
    /// read as one motion. Looks only.</summary>
    [DefaultExecutionOrder(2400)] // the stick is where it will be drawn by then
    public sealed class StickSwoosh : MonoBehaviour
    {
        const float Secs = 0.16f, Width = 0.20f; // how long the arc hangs, and how wide it starts

        Athlete player;
        TrailRenderer arc;
        bool was;

        public static void Attach(Athlete a) { a.gameObject.AddComponent<StickSwoosh>().player = a; }

        void LateUpdate()
        {
            bool on = player.WhippingStick;
            if (!on && !was) return;
            if (arc == null) arc = BallFeel.Ribbon(transform, "StickSwoosh", Width, Secs, 0.42f);
            arc.transform.position = player.stickRig.TransformPoint(Athlete.RigCentre + Athlete.RigShaft * 0.95f);
            if (on && !was) arc.Clear();
            arc.emitting = on;
            was = on;
        }
    }
}
