using UnityEngine;

namespace Crosse
{
    /// <summary>The rest of Athlete: online games. Whose controls move him, and how a guest's copy of him is kept up to date.</summary>
    public partial class Athlete
    {
        /// <summary>The person playing him in an online game (null = a bot, or an ordinary game).</summary>
        [System.NonSerialized] internal Seat seat;

        /// <summary>Stick input (x = right, y = up the screen) as a direction on the field, for the view of whoever plays him.</summary>
        internal Vector3 ToWorld(Vector2 m)
        {
            if (seat != null) return Quaternion.Euler(0f, seat.input.yaw, 0f) * new Vector3(m.x, 0f, m.y);
            return match.cam != null ? match.cam.ToWorld(m) : new Vector3(m.x, 0f, m.y);
        }

        bool BehindView { get { return seat != null ? seat.input.behind : match.cam != null && match.cam.Behind; } }

        // ---- a guest's copy: nothing here decides anything, it only shows what the host sent

        internal Vector3? MirrorStick; // where the stick he lost is lying
        Vector2 mirrorShake;
        float mirrorError = 0.3f;

        [System.Flags]
        internal enum Shown : ushort { Stick = 1, Gassed = 2, Stunned = 4, Sprinting = 8, Screen = 16, Stance = 32, RightHanded = 64, Bobbled = 128, Out = 256, Person = 512, Whipping = 1024 }

        internal Shown Showing
        {
            get
            {
                Shown s = 0;
                if (hasStick) s |= Shown.Stick;
                if (Gassed) s |= Shown.Gassed;
                if (Stunned) s |= Shown.Stunned;
                if (Sprinting) s |= Shown.Sprinting;
                if (IsScreen) s |= Shown.Screen;
                if (stance) s |= Shown.Stance;
                if (rightHanded) s |= Shown.RightHanded;
                if (Time.time - bobbledAt < 0.2f) s |= Shown.Bobbled;
                if (Out) s |= Shown.Out;
                if (isControlled) s |= Shown.Person;
                if (WhippingStick) s |= Shown.Whipping;
                return s;
            }
        }

        internal void Mirror(Shown s, float tank, float boxSecs)
        {
            float now = Time.time;
            hasStick = (s & Shown.Stick) != 0;
            tiredUntil = (s & Shown.Gassed) != 0 ? now + 0.2f : 0f;
            stunUntil = (s & Shown.Stunned) != 0 ? now + 0.2f : 0f;
            sprintBuild = (s & Shown.Sprinting) != 0 ? 0.5f : 0f;
            bool screen = (s & Shown.Screen) != 0;
            if (screenDisc != null && screenDisc.activeSelf != screen) screenDisc.SetActive(screen);
            stance = (s & Shown.Stance) != 0;
            rightHanded = (s & Shown.RightHanded) != 0;
            if ((s & Shown.Bobbled) != 0 && now - bobbledAt > 1f) bobbledAt = now;
            penaltyLeft = (s & Shown.Out) != 0 ? Mathf.Max(0.01f, boxSecs) : 0f;
            isControlled = (s & Shown.Person) != 0;
            if ((s & Shown.Whipping) != 0) lastReleaseAt = now;
            stamina = tank;
        }

        internal void WriteShot(Unity.Netcode.FastBufferWriter w)
        {
            bool shooting = shotPhase != ShotPhase.None;
            w.WriteValueSafe((byte)shotPhase);
            if (!shooting) return;
            w.WriteValueSafe(shotQuick);
            Wire.Half(w, charge);
            Wire.Half(w, shotTarget.x); Wire.Half(w, shotTarget.y);
            Vector2 shake = AimShake;
            Wire.Half(w, shake.x); Wire.Half(w, shake.y);
            Wire.Half(w, ShotErrorMeters(shotPhase == ShotPhase.Aiming && shotQuick));
        }

        internal void ReadShot(Unity.Netcode.FastBufferReader r)
        {
            r.ReadValueSafe(out byte p);
            shotPhase = (ShotPhase)p;
            if (shotPhase == ShotPhase.None) { charge = 0f; return; }
            r.ReadValueSafe(out shotQuick);
            charge = Wire.Half(r);
            shotTarget = new Vector2(Wire.Half(r), Wire.Half(r));
            mirrorShake = new Vector2(Wire.Half(r), Wire.Half(r));
            mirrorError = Wire.Half(r);
        }

        /// <summary>Another person takes him over, or he goes back to being a bot (null).</summary>
        internal void GiveTo(Seat s)
        {
            if (isControlled || shotPhase != ShotPhase.None) CancelShot(false);
            seat = s;
            isControlled = s != null;
        }

        void PuppetUpdate(float dt)
        {
            if (match.Loading) // settle into the ready pose, so the art has something to dress
            {
                velocity = Vector3.zero;
                AnimateHand(dt);
                AnimateLimbs(dt);
                ApplyFacing(dt);
                return;
            }
            ShowTired();
        }
    }
}
