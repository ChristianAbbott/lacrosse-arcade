using Unity.Netcode;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// What one person in an online game is doing with their controls. It is read from the devices on their own computer, sent
    /// to the host, and there Controls answers from it while that person's player runs (Controls.Use).
    /// A press is sent as a running count, so one that falls into a lost packet still arrives with the next.
    /// </summary>
    public sealed class PlayerInput
    {
        public enum B { Modifier, Trick, FlickUp, FlickDown, FlickLeft, FlickRight, Sidearm, Cancel, Shoot, Call, Pass, Dash, Check, Up, Defense, Hand, Switch, Draw, Jump, Sprint, Count }

        internal readonly Controls.Memory mem = new Controls.Memory();
        internal Vector2 move, look;
        internal float squeeze;      // R2
        internal bool aiming;        // the mouse is choosing where passes go
        internal Vector3 aim = Vector3.forward;
        internal bool shotAiming;    // the mouse is placing the shot ...
        internal Vector2 shotAim;    // ... here on the cage (see Controls.TryGetShotAim)
        internal float yaw;          // which way their camera looks: the sticks are relative to it
        internal bool behind;        // ... and it is the behind-player view
        /// <summary>Face-off: seconds after the whistle on their own screen when they last pressed (-1 = before it).</summary>
        internal float drawAt = -1f;

        uint held, pressed;
        readonly byte[] count = new byte[(int)B.Count], seen = new byte[(int)B.Count];
        bool first = true;
        uint order;                  // of the packets, so an old one that comes late is ignored
        internal float heardAt = -9f;

        public bool Held(B b) { return (held & (1u << (int)b)) != 0; }
        public bool Pressed(B b) { return (pressed & (1u << (int)b)) != 0; }
        public Vector2 KeyFlick
        {
            get { return new Vector2((Pressed(B.FlickRight) ? 1f : 0f) - (Pressed(B.FlickLeft) ? 1f : 0f), (Pressed(B.FlickUp) ? 1f : 0f) - (Pressed(B.FlickDown) ? 1f : 0f)).normalized; } // two at once = a corner
        }

        /// <summary>Let go of everything (a menu is open, or nothing has been heard from them for a while).</summary>
        internal void Rest()
        {
            move = look = Vector2.zero;
            squeeze = 0f;
            held = 0;
            aiming = false;
            shotAiming = false;
        }

        /// <summary>Read the devices on this computer. Once a frame. 'cage' = the goal this person shoots at.</summary>
        internal void ReadDevices(CameraRig rig, Vector3 from, Vector3 cage, float sinceWhistle)
        {
            var was = Controls.Use(null);
            move = Controls.Move();
            look = Controls.SkillStick();
            squeeze = Controls.PassSqueeze();
            aiming = Controls.TryGetAim(rig != null ? rig.Cam : null, from, out Vector3 to);
            if (aiming) aim = to;
            shotAiming = Controls.TryGetShotAim(rig != null ? rig.Cam : null, cage, out shotAim);
            held = 0;
            Hold(B.Modifier, Controls.ModifierHeld());
            Hold(B.Sidearm, Controls.SidearmHeld());
            Hold(B.Shoot, Controls.ShootButton());
            Hold(B.Dash, Controls.DashHeld());
            Hold(B.Up, Controls.UpHeld());
            Hold(B.Defense, Controls.DefenseHeld());
            Vector2 k = Controls.KeyFlick();
            Press(B.FlickUp, k.y > 0f); Press(B.FlickDown, k.y < 0f); Press(B.FlickLeft, k.x < 0f); Press(B.FlickRight, k.x > 0f);
            Press(B.Trick, Controls.TrickPressed());
            Press(B.Cancel, Controls.CancelPressed());
            Press(B.Call, Controls.CallPressed());
            Press(B.Pass, Controls.PassTapped());
            Press(B.Dash, Controls.DashPressed());
            Press(B.Sprint, Controls.SprintClicked());
            Press(B.Check, Controls.CheckPressed());
            Press(B.Hand, Controls.HandSwitchPressed());
            Press(B.Switch, Controls.SwitchPressed(false));
            Press(B.Jump, Controls.JumpPressed());
            if (Controls.DrawPressed()) { Press(B.Draw, true); drawAt = sinceWhistle; }
            Controls.Use(was);
            View(rig);
        }

        internal void View(CameraRig rig)
        {
            if (rig == null) return;
            yaw = rig.Yaw;
            behind = rig.Behind;
        }

        internal void Hold(B b, bool on) { if (on) held |= 1u << (int)b; }
        internal void Press(B b, bool on) { if (on) count[(int)b]++; }

        /// <summary>Host, once a frame: turn new presses into "pressed this frame", one at a time so mashing is counted.</summary>
        internal void Advance()
        {
            pressed = 0;
            for (int i = 0; i < count.Length; i++)
            {
                byte waiting = (byte)(count[i] - seen[i]);
                if (waiting == 0) continue;
                if (waiting > 6) seen[i] = (byte)(count[i] - 1); // a long gap: only the last one still means anything
                seen[i]++;
                pressed |= 1u << i;
            }
        }

        // ---------------------------------------------------------------- over the network

        internal const int Bytes = 72;

        internal void Write(FastBufferWriter w)
        {
            w.WriteValueSafe(++order);
            w.WriteValueSafe(held);
            Wire.Half(w, move.x); Wire.Half(w, move.y);
            Wire.Half(w, look.x); Wire.Half(w, look.y);
            Wire.Half(w, squeeze);
            Wire.Half(w, aiming ? aim.x : 0f); Wire.Half(w, aiming ? aim.z : 0f);
            w.WriteValueSafe(shotAiming);
            Wire.Half(w, shotAim.x); Wire.Half(w, shotAim.y);
            Wire.Half(w, yaw);
            w.WriteValueSafe(behind);
            Wire.Half(w, drawAt);
            foreach (byte c in count) w.WriteValueSafe(c);
        }

        internal void Read(FastBufferReader r)
        {
            r.ReadValueSafe(out uint n);
            if (!first && (int)(n - order) <= 0) return;
            order = n;
            r.ReadValueSafe(out held);
            move = Vector2.ClampMagnitude(new Vector2(Wire.Half(r), Wire.Half(r)), 1f);
            look = Vector2.ClampMagnitude(new Vector2(Wire.Half(r), Wire.Half(r)), 1f);
            squeeze = Mathf.Clamp01(Wire.Half(r));
            Vector3 to = new Vector3(Wire.Half(r), 0f, Wire.Half(r));
            aiming = to.sqrMagnitude > 0.25f;
            if (aiming) aim = to.normalized;
            r.ReadValueSafe(out shotAiming);
            shotAim = new Vector2(Mathf.Clamp(Wire.Half(r), -1f, 1f), Mathf.Clamp01(Wire.Half(r)));
            yaw = Wire.Half(r);
            r.ReadValueSafe(out behind);
            drawAt = Wire.Half(r);
            for (int i = 0; i < count.Length; i++) r.ReadValueSafe(out count[i]);
            if (first) { System.Array.Copy(count, seen, count.Length); first = false; }
            heardAt = Time.unscaledTime;
        }
    }

    /// <summary>Small numbers for the network. Anything that is not a number (a broken or made-up packet) reads as 0.</summary>
    static class Wire
    {
        internal static void Half(FastBufferWriter w, float v) { w.WriteValueSafe(Mathf.FloatToHalf(v)); }
        internal static float Half(FastBufferReader r)
        {
            r.ReadValueSafe(out ushort h);
            float v = Mathf.HalfToFloat(h);
            return float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
        }

        internal static void Half3(FastBufferWriter w, Vector3 v) { Half(w, v.x); Half(w, v.y); Half(w, v.z); }
        internal static Vector3 Half3(FastBufferReader r) { float x = Half(r), y = Half(r), z = Half(r); return new Vector3(x, y, z); }

        // a place on the field, to 2 mm
        internal static void Place(FastBufferWriter w, Vector3 v)
        {
            for (int i = 0; i < 3; i++) w.WriteValueSafe((short)Mathf.Clamp(Mathf.RoundToInt(v[i] * 500f), short.MinValue, short.MaxValue));
        }
        internal static Vector3 Place(FastBufferReader r)
        {
            r.ReadValueSafe(out short x); r.ReadValueSafe(out short y); r.ReadValueSafe(out short z);
            return new Vector3(x, y, z) / 500f;
        }

        // a rotation in 32 bits: the largest of the four numbers is left out, the others get 10 bits each
        internal static uint Pack(Quaternion q)
        {
            q = q.normalized;
            int big = 0;
            for (int i = 1; i < 4; i++) if (Mathf.Abs(q[i]) > Mathf.Abs(q[big])) big = i;
            float sign = q[big] < 0f ? -1f : 1f;
            uint bits = (uint)big;
            for (int i = 0; i < 4; i++)
            {
                if (i == big) continue;
                bits = bits << 10 | (uint)Mathf.Clamp(Mathf.RoundToInt((q[i] * sign * 1.41421356f * 0.5f + 0.5f) * 1023f), 0, 1023);
            }
            return bits;
        }
        internal static Quaternion Unpack(uint bits)
        {
            int big = (int)(bits >> 30);
            var q = new Quaternion();
            float sum = 0f;
            for (int i = 3; i >= 0; i--)
            {
                if (i == big) continue;
                float v = ((bits & 1023) / 1023f - 0.5f) * 2f / 1.41421356f;
                bits >>= 10;
                q[i] = v;
                sum += v * v;
            }
            q[big] = Mathf.Sqrt(Mathf.Max(0f, 1f - sum));
            return q.normalized;
        }
    }
}
