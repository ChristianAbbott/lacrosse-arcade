using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// All player input in one place. Gamepad first (NHL "skill stick" style), keyboard + mouse as a fallback.
    ///   Left stick / WASD   : move; also aims passes and, during a shot, the target in the goal
    ///   Right stick         : pull back = wind up, push forward = shoot (power = how long/far you pull); quick flick forward = quick stick
    ///   R2 / Square / RMB   : pass (with the ball) - call for it (without it, when a teammate has it)
    ///                         R2 light = lob where you aim, half = normal pass, all the way = zip to the man
    ///   L2 / Ctrl           : defensive stance (two hands, back-pedal and shuffle)
    ///   R1 / Triangle / F   : stick check
    ///   L1 / Shift / RMB    : sticks up (block high throws)
    ///   L1 + right stick    : on defense, a check: up poke, down lift, sideways slap (Shift + tap W/A/D/S): see AthleteDefense.cs
    ///   L1 + right stick    : with the ball, stick moves (Shift + tap W/A/S/D): see AthleteMoves.cs
    ///   L2 with the ball    : protect the stick
    ///   R1 / Triangle       : in a wind-up, jump shot (Cross / Space do it too)
    ///   Cross / Space       : dash (hold Space to sprint)
    ///   L3                  : sprint, click once and it lasts until you let the stick go or click again
    ///   L2 on defense       : part tilt = slow shuffle, full tilt = fast shuffle, L3 = side run
    ///   Circle              : switch player (without the ball); during a shot: cancel = fake (F, G)
    ///   Right stick / Z, C  : turn the camera
    ///   Q / Tab             : switch player
    ///   R3 / E              : switch stick hand; in a wind-up it cancels the shot instead
    ///   Mouse + keyboard    : hold left click to wind up, release to shoot (tap = quick stick)
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Controls
    {
        static float lastMouseMove = -99f;

        // ---- whose controls are being read: null = the devices on this computer. In an online game every person has a
        // PlayerInput, and Athlete says whose turn it is before he runs (see Online/PlayerInput.cs).
        static PlayerInput src;
        static readonly Memory own = new Memory();
        static Memory mem = own;

        /// <summary>Read this person's controls from now on (null = this computer's). Returns who it was before, to put back.</summary>
        internal static PlayerInput Use(PlayerInput who)
        {
            var was = src;
            src = who;
            mem = who != null ? who.mem : own;
            return was;
        }

        /// <summary>What has to be remembered between frames, for one person.</summary>
        internal sealed class Memory
        {
            internal int shootFrame = -1, flickFrame = -1, passFrame = -1;
            internal bool shootHeld, flickReady, squeezeArmed;
            internal float holdStart = -99f, squeezeFrom = -1f, squeezePeak, squeezeLast;
        }

        /// <summary>True for DualShock / DualSense / other PlayStation pads (labels in the on-screen hints).</summary>
        public static bool IsPlayStation()
        {
            var g = Gamepad.current;
            if (g == null) return false;
            string n = ((g.displayName ?? "") + " " + (g.layout ?? "")).ToLowerInvariant();
            return n.Contains("dualsense") || n.Contains("dualshock") || n.Contains("playstation") || n.Contains("wireless controller");
        }

        public static Vector2 Move()
        {
            if (src != null) return src.move;
            Vector2 v = Vector2.zero;
            var g = Gamepad.current;
            if (g != null) v = g.leftStick.ReadValue();

            var k = Keyboard.current;
            if (k != null)
            {
                Vector2 kv = Vector2.zero;
                if (k.wKey.isPressed) kv.y += 1f;
                if (k.sKey.isPressed) kv.y -= 1f;
                if (k.dKey.isPressed) kv.x += 1f;
                if (k.aKey.isPressed) kv.x -= 1f;
                if (kv.sqrMagnitude > 0.01f) v = SmoothKeys(kv.normalized);
                else keyDir = Vector2.zero;
            }
            return Vector2.ClampMagnitude(v, 1f);
        }

        // Keys only point eight ways and jump from one to the next. Swing between them the way a thumb stick would.
        const float KeyTurn = 720f; // degrees per second
        static Vector2 keyDir;
        static int keyFrame = -1;

        static Vector2 SmoothKeys(Vector2 want)
        {
            // a fresh press, or straight back the other way, is taken at once
            if (keyDir == Vector2.zero || Vector2.Angle(keyDir, want) > 135f) keyDir = want;
            else if (keyFrame != Time.frameCount)
                keyDir = Vector3.RotateTowards(keyDir, want, KeyTurn * Mathf.Deg2Rad * Time.unscaledDeltaTime, 0f);
            keyFrame = Time.frameCount;
            return keyDir;
        }

        /// <summary>
        /// Mouse shooting: the pointer over the cage is where the shot goes. x = -1..1 post to post as seen on screen,
        /// y = 0..1 up to the crossbar. False = this person is not aiming with a mouse.
        /// </summary>
        public static bool TryGetShotAim(Camera cam, Vector3 goal, out Vector2 aim)
        {
            aim = new Vector2(0f, 0.5f);
            if (src != null) { if (src.shotAiming) aim = src.shotAim; return src.shotAiming; }
            var m = Mouse.current;
            if (m == null || cam == null) return false;
            if (m.leftButton.isPressed) lastMouseMove = Time.time; // holding it counts, and so does the moment after letting go
            if (Gamepad.current != null && Time.time - lastMouseMove > 2f) return false;
            Vector3 mid = cam.WorldToScreenPoint(goal + Vector3.up * (FieldBuilder.GoalHeight * 0.5f));
            if (mid.z <= 0f) return false;
            Vector3 post = cam.WorldToScreenPoint(goal + Vector3.up * (FieldBuilder.GoalHeight * 0.5f) + cam.transform.right * FieldBuilder.GoalHalfW);
            // a far cage is tiny on screen: the pointer gets at least this much room, so it is not a needle to thread
            float half = Mathf.Max(Mathf.Abs(post.x - mid.x), cam.pixelHeight * 0.07f);
            Vector2 p = m.position.ReadValue();
            aim = new Vector2(Mathf.Clamp((p.x - mid.x) / half, -MouseWidest, MouseWidest),
                              Mathf.Clamp(0.5f + (p.y - mid.y) / (2f * half), MouseLowest, MouseHighest));
            return true;
        }

        const float MouseWidest = 0.92f, MouseLowest = 0.05f, MouseHighest = 0.93f; // the pointer alone never aims past a pipe

        public static bool TryGetAim(Camera cam, Vector3 from, out Vector3 dir)
        {
            dir = Vector3.forward;
            if (src != null) { dir = src.aim; return src.aiming; }
            var g = Gamepad.current;

            var m = Mouse.current;
            if (m != null && m.delta.ReadValue().sqrMagnitude > 4f) lastMouseMove = Time.time;
            bool mouseWanted = g == null || Time.time - lastMouseMove < 2f;
            if (m != null && cam != null && mouseWanted)
            {
                Ray r = cam.ScreenPointToRay(m.position.ReadValue());
                Plane p = new Plane(Vector3.up, Vector3.zero);
                float e;
                if (p.Raycast(r, out e))
                {
                    Vector3 d = r.GetPoint(e) - from;
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.25f)
                    {
                        dir = d.normalized;
                        return true;
                    }
                }
            }
            return false;
        }

        // Shoot input is polled once per frame with hysteresis.

        static float ShootAxis()
        {
            if (src != null) return src.Held(PlayerInput.B.Shoot) ? 1f : 0f;
            var m = Mouse.current;
            return m != null && m.leftButton.isPressed ? 1f : 0f;
        }

        /// <summary>Right stick on a gamepad (zero otherwise): the skill stick.</summary>
        public static Vector2 SkillStick()
        {
            if (src != null) return src.look;
            var g = Gamepad.current;
            return g != null ? g.rightStick.ReadValue() : Vector2.zero;
        }

        /// <summary>L1 / Shift: modifier held while releasing a shot = bounce shot.</summary>
        public static bool ModifierHeld()
        {
            if (src != null) return src.Held(PlayerInput.B.Modifier);
            var g = Gamepad.current;
            if (g != null && g.leftShoulder.isPressed) return true;
            return KeyModifier(Keyboard.current);
        }

        static bool KeyModifier(Keyboard k) { return k != null && (k.shiftKey.isPressed || k.vKey.isPressed); }

        /// <summary>R3 (or E) with the modifier held: the between-the-legs shot.</summary>
        public static bool TrickPressed()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Trick);
            var g = Gamepad.current;
            if (g != null && g.rightStickButton.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && k.eKey.wasPressedThisFrame;
        }

        /// <summary>
        /// Keyboard stand-in for a flick of the right stick (zero if none): with Shift held, a tap of W A S D (S held with
        /// A or D = back corner); the arrow keys still work too.
        /// </summary>
        public static Vector2 KeyFlick()
        {
            if (src != null) return src.KeyFlick;
            var k = Keyboard.current;
            if (k == null) return Vector2.zero;
            if (KeyModifier(k))
            {
                bool w = k.wKey.wasPressedThisFrame, s = k.sKey.wasPressedThisFrame, a = k.aKey.wasPressedThisFrame, d = k.dKey.wasPressedThisFrame;
                if (a || d) return new Vector2(a ? -1f : 1f, k.sKey.isPressed ? -1f : 0f).normalized;
                if (s) return new Vector2(k.aKey.isPressed ? -1f : k.dKey.isPressed ? 1f : 0f, -1f).normalized;
                if (w) return Vector2.up;
            }
            if (k.upArrowKey.wasPressedThisFrame) return Vector2.up;
            if (k.downArrowKey.wasPressedThisFrame) return Vector2.down;
            if (k.leftArrowKey.wasPressedThisFrame) return Vector2.left;
            if (k.rightArrowKey.wasPressedThisFrame) return Vector2.right;
            return Vector2.zero;
        }

        /// <summary>
        /// L1 on defense: a fresh flick of the right stick (or an arrow key), zero if there is none. One per flick: the stick has
        /// to come back to the middle first, also when it was already pushed over as L1 went down. Ask every frame.
        /// </summary>
        public static Vector2 CheckFlick(bool modifier)
        {
            Vector2 rs = SkillStick();
            float mag = rs.magnitude;
            bool gap = mem.flickFrame < Time.frameCount - 1; // nobody was asking: the stick may have been held all along
            mem.flickFrame = Time.frameCount;
            if (mag < 0.35f) mem.flickReady = true;
            else if (!modifier || gap) mem.flickReady = false;
            if (!modifier) return Vector2.zero;
            if (mag <= 0.75f || !mem.flickReady) return KeyFlick();
            mem.flickReady = false;
            return rs;
        }

        /// <summary>Keyboard only: hold Z while winding up for a sidearm (a pad pulls the right stick back to the stick side).</summary>
        public static bool SidearmHeld()
        {
            if (src != null) return src.Held(PlayerInput.B.Sidearm);
            var k = Keyboard.current;
            return k != null && k.zKey.isPressed;
        }

        /// <summary>
        /// Look-around: right stick left/right (-1..1), or the Left/Right arrow keys. The response starts gently (a small
        /// push turns slowly) and CameraRig eases in and out of the turn.
        /// With the ball the right stick is also the shooting stick, so only a mostly sideways push counts then.
        /// </summary>
        public static float CameraTurn(bool hasBall)
        {
            if (hasBall && ModifierHeld()) return 0f; // L1 with the ball: the right stick is handling the stick
            float v = 0f;
            var g = Gamepad.current;
            if (g != null)
            {
                Vector2 rs = g.rightStick.ReadValue();
                float ax = Mathf.Abs(rs.x);
                if (ax > 0.18f && (!hasBall || Mathf.Abs(rs.y) < 0.35f))
                {
                    float k01 = Mathf.InverseLerp(0.18f, 0.95f, ax);
                    v = Mathf.Sign(rs.x) * Mathf.Lerp(k01, k01 * k01, 0.6f);
                }
            }
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.rightArrowKey.isPressed || k.cKey.isPressed) v = 1f;
                else if (k.leftArrowKey.isPressed || k.zKey.isPressed) v = -1f;
            }
            return v;
        }

        public static bool CancelPressed()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Cancel);
            var g = Gamepad.current;
            if (g != null && g.buttonEast.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && (k.gKey.wasPressedThisFrame || k.fKey.wasPressedThisFrame); // F: with the ball there is nothing to check
        }

        /// <summary>
        /// R1 / Triangle in a wind-up: jump shot. Cross does it too, but with one thumb on each stick nothing is left to
        /// press it with. (The keyboard uses Space.)
        /// </summary>
        public static bool JumpPressed()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Jump);
            var g = Gamepad.current;
            return g != null && (g.rightShoulder.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame);
        }

        static void PollShoot()
        {
            if (mem.shootFrame == Time.frameCount) return;
            mem.shootFrame = Time.frameCount;
            float v = ShootAxis();
            bool now = mem.shootHeld ? v > 0.3f : v > 0.55f;
            if (now && !mem.shootHeld) mem.holdStart = Time.time;
            mem.shootHeld = now;
        }

        /// <summary>Seconds the shoot input has been continuously held (0 when not held).</summary>
        public static float HoldTime() { PollShoot(); return mem.shootHeld ? Time.time - mem.holdStart : 0f; }

        public static string ShootDebug()
        {
            PollShoot();
            Vector2 rs = SkillStick();
            return "RS=(" + rs.x.ToString("F2") + "," + rs.y.ToString("F2") + ")";
        }

        public static bool ShootHeld() { PollShoot(); return mem.shootHeld; }

        public static string DebugText()
        {
            var g = Gamepad.current;
            string s = g != null
                ? "Pad: " + g.displayName + "   R2=" + g.rightTrigger.ReadValue().ToString("F2") + "   L2=" + g.leftTrigger.ReadValue().ToString("F2") + "   shuffle=" + (DefenseHeld() ? "ON" : "off")
                : "No gamepad detected (using mouse / keyboard)";
            return s;
        }

        /// <summary>Off ball, ask your carrier for a pass: Square or R2 on a pad, X or right click on the keyboard/mouse.</summary>
        public static bool CallPressed()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Call);
            var g = Gamepad.current;
            if (g != null && (g.buttonWest.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame)) return true;
            var m = Mouse.current;
            if (m != null && m.rightButton.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && k.xKey.wasPressedThisFrame;
        }

        /// <summary>How hard a pass was asked for: a light squeeze of R2 lobs it, half way is the normal pass, all the way zips it.</summary>
        public enum PassPower { Lob, Firm, Zip }

        const float TriggerOn = 0.12f, TriggerOff = 0.08f;   // a pass starts above the first, and the trigger is let go below the second
        const float LobBelow = 0.75f, ZipAbove = 0.95f;      // how far it went picks the pass
        const float ReadSecs = 0.18f, ReadMaxSecs = 0.3f;    // how long we watch a squeeze that has not reached the end

        /// <summary>How far down R2 is, 0 to 1.</summary>
        internal static float PassSqueeze()
        {
            if (src != null) return src.squeeze;
            var g = Gamepad.current;
            return g != null ? g.rightTrigger.ReadValue() : 0f;
        }

        /// <summary>Square, or right click.</summary>
        internal static bool PassTapped()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Pass);
            var g = Gamepad.current;
            var m = Mouse.current;
            return (g != null && g.buttonWest.wasPressedThisFrame) || (m != null && m.rightButton.wasPressedThisFrame);
        }

        /// <summary>Hold left click to wind up.</summary>
        internal static bool ShootButton() { return ShootAxis() > 0.5f; }

        /// <summary>The face-off button: Cross / A, or Space.</summary>
        public static bool DrawPressed()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Draw);
            var g = Gamepad.current;
            if (g != null && g.buttonSouth.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && k.spaceKey.wasPressedThisFrame;
        }

        /// <summary>
        /// Did the player ask for a pass this frame, and how hard? Ask every frame he has the ball. Square and right click are
        /// the normal pass. With L1 (V) held, any of the pass buttons lobs it, however hard it is pressed.
        /// </summary>
        public static bool PassRequested(out PassPower power)
        {
            power = PassPower.Firm;
            bool gap = mem.passFrame < Time.frameCount - 1; // just got the ball: a trigger already held down is not a pass
            mem.passFrame = Time.frameCount;
            float v = PassSqueeze();
            if (gap) { mem.squeezeFrom = -1f; mem.squeezeArmed = false; }
            if (v < TriggerOff && mem.squeezeFrom < 0f) mem.squeezeArmed = true;

            if (PassTapped())
            {
                mem.squeezeFrom = -1f;
                if (ModifierHeld()) power = PassPower.Lob;
                return true;
            }
            if (mem.squeezeArmed && v > TriggerOn && ModifierHeld())
            {
                mem.squeezeArmed = false;
                mem.squeezeFrom = -1f;
                power = PassPower.Lob;
                return true;
            }
            if (mem.squeezeFrom < 0f)
            {
                if (!mem.squeezeArmed || v <= TriggerOn) return false;
                mem.squeezeArmed = false;
                mem.squeezeFrom = Time.time;
                mem.squeezePeak = mem.squeezeLast = 0f;
            }

            mem.squeezePeak = Mathf.Max(mem.squeezePeak, v);
            float t = Time.time - mem.squeezeFrom;
            bool rising = v > mem.squeezeLast + 0.02f;
            mem.squeezeLast = v;
            bool letGo = v < TriggerOff || v < mem.squeezePeak - 0.15f;
            if (mem.squeezePeak < ZipAbove && !letGo && (t < ReadSecs || (rising && t < ReadMaxSecs))) return false;
            power = mem.squeezePeak >= ZipAbove ? PassPower.Zip : mem.squeezePeak < LobBelow ? PassPower.Lob : PassPower.Firm;
            mem.squeezeFrom = -1f;
            return true;
        }

        /// <summary>Keyboard only: Space still down = sprint. (A pad sprints with L3, see SprintClicked.)</summary>
        public static bool DashHeld()
        {
            if (src != null) return src.Held(PlayerInput.B.Dash);
            var k = Keyboard.current;
            return k != null && k.spaceKey.isPressed;
        }

        /// <summary>L3: start or stop sprinting.</summary>
        public static bool SprintClicked()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Sprint);
            var g = Gamepad.current;
            return g != null && g.leftStickButton.wasPressedThisFrame;
        }

        public static bool DashPressed()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Dash);
            var g = Gamepad.current;
            if (g != null && g.buttonSouth.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && k.spaceKey.wasPressedThisFrame;
        }

        /// <summary>Stick check: Y on a pad, F on the keyboard.</summary>
        public static bool CheckPressed()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Check);
            var g = Gamepad.current;
            if (g != null && (g.buttonNorth.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame)) return true;
            var k = Keyboard.current;
            return k != null && k.fKey.wasPressedThisFrame;
        }

        /// <summary>Hold to put your stick up and block high throws: L1 / Shift / right mouse (when you don't have the ball).</summary>
        public static bool UpHeld()
        {
            if (src != null) return src.Held(PlayerInput.B.Up);
            var g = Gamepad.current;
            if (g != null && g.leftShoulder.isPressed) return true;
            if (KeyModifier(Keyboard.current)) return true;
            var m = Mouse.current;
            return m != null && m.rightButton.isPressed;
        }

        /// <summary>Hold for the defensive stance: left trigger, or Ctrl on the keyboard.</summary>
        public static bool DefenseHeld()
        {
            if (src != null) return src.Held(PlayerInput.B.Defense);
            // check every connected gamepad (not just .current), and fall back to any device exposing a trigger-like control,
            // so a pad seen as a generic joystick (Steam Input, DS4Windows, Bluetooth) still works
            foreach (var pad in Gamepad.all)
                if (pad.leftTrigger.ReadValue() > 0.35f || pad.leftTrigger.isPressed) return true;
            foreach (var dev in InputSystem.devices)
            {
                if (dev is Gamepad || dev is Keyboard || dev is Mouse) continue;
                var c = dev.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>("leftTrigger");
                if (c != null && c.ReadValue() > 0.35f) return true;
            }
            var k = Keyboard.current;
            return k != null && k.leftCtrlKey.isPressed;
        }

        /// <summary>Change stick hand: click the right thumbstick (R3), E, or middle mouse.</summary>
        public static bool HandSwitchPressed()
        {
            if (src != null) return src.Pressed(PlayerInput.B.Hand);
            var g = Gamepad.current;
            if (g != null && g.rightStickButton.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            if (k != null && k.eKey.wasPressedThisFrame) return true;
            var m = Mouse.current;
            return m != null && m.middleButton.wasPressedThisFrame;
        }

        /// <summary>Circle switches player when you don't have the ball; Q / Tab on the keyboard.</summary>
        public static bool SwitchPressed(bool hasBall)
        {
            if (hasBall) return false;
            if (src != null) return src.Pressed(PlayerInput.B.Switch);
            var g = Gamepad.current;
            if (g != null && g.buttonEast.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && (k.qKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame);
        }

        /// <summary>Share / Create button, Esc or P: back to the main menu.</summary>
        public static bool PracticeTogglePressed()
        {
            var g = Gamepad.current;
            if (g != null && g.selectButton.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && (k.pKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame);
        }

        /// <summary>T or D-pad up: cycle the team size (3v3 to 6v6).</summary>
        public static bool TeamSizePressed()
        {
            var g = Gamepad.current;
            if (g != null && g.dpad.up.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && k.tKey.wasPressedThisFrame;
        }

        public static bool RestartPressed()
        {
            var g = Gamepad.current;
            if (g != null && g.startButton.wasPressedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && k.rKey.wasPressedThisFrame;
        }
    }
}
