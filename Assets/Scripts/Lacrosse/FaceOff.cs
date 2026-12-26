using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// The face-off: one player from each team gets down on the line, "DOWN"... "SET"... whistle. Going before the whistle
    /// is a violation and gives the other team the ball. After it:
    ///   Clamp - a marker sweeps over a bar and back; one press each, closest to the middle wins.
    ///   Scrum - only when the clamp is close: both mash the button for a moment, most taps wins.
    ///   Rake  - the winner points the left stick to choose where the ball goes.
    /// </summary>
    public class FaceOff
    {
        enum Stage { Ready, Down, Set, Clamp, Scrum, Rake }

        // ---- feel (all times in seconds; clamp distances run from 0 = dead centre to 1 = the end of the bar)
        const float SweepMin = 0.55f, SweepMax = 0.75f; // one trip along the bar; the marker goes over and back once
        const float CloseCall = 0.08f;                  // clamps nearer than this to each other go to a scrum
        const float SweetSpot = 0.14f;                  // the green part of the bar (a guide for the eye only)
        const float ScrumLead = 0.4f, ScrumSecs = 1.5f;
        const float RakeMin = 0.25f, RakeMax = 0.8f;    // the short minimum also soaks up leftover mashing
        const float RakeSpeed = 5.5f, RakeLift = 2.2f;
        const float DownSecs = 0.9f;

        // ---- how it looks (no effect on who wins)
        const float Drive = 0.18f, DriveRate = 2f;      // metres the winning head pushes the other one back over the ball, and how fast
        const float ClampRoom = 0.10f;                  // a head turned flat over the ball is wider: this much back keeps the two edge to edge
        const float BallOnGrass = 0.1f;                 // the ball you see is half the size of the real one
        const float RakeWait = 8f;                      // the frame of the rake he holds until the ball really goes

        readonly LacrosseMatch match;
        readonly Athlete[] centre = new Athlete[2];
        Stage stage;
        float next, stageAt;

        // clamp
        float sweep;
        bool fromRight;
        readonly bool[] pressed = new bool[2];
        readonly float[] planAt = new float[2]; // when a bot presses, in seconds after the whistle
        readonly float[] mark = new float[2];   // where each press landed on the bar, 0 (left) to 1 (right)
        readonly float[] off = new float[2];    // and how far that is from the middle

        // scrum and rake
        readonly float[] taps = new float[2];
        readonly float[] tapRate = new float[2];
        int winner;

        // what is showing
        readonly float[] clampAt = new float[2]; // when each man's stick is seen to clamp, -1 = not yet
        float push;                              // how far the heads have been driven off centre, + = toward team 1
        float wait;                              // the winner's rake, frame 0 to RakeWait

        public string Banner { get; private set; }

        public FaceOff(LacrosseMatch m) { match = m; }

        // in a solo game nobody else's draw is yours to take, so while you sit in the box the bots play it
        bool Human
        {
            get
            {
                if (LacrosseMatch.Online) return IsHuman(0) || IsHuman(1);
                return !LacrosseMatch.Sim && centre[0] != null && !(LacrosseMatch.Solo && match.controlled != null && match.controlled.Out);
            }
        }
        bool IsHuman(int t) { return LacrosseMatch.Online ? centre[t] != null && centre[t].isControlled : t == 0 && Human; }

        // online either centre can be a person, each with their own controls
        PlayerInput Hands(int t) { return centre[t] != null && centre[t].seat != null ? centre[t].seat.input : null; }

        bool Pressed(int t)
        {
            if (!IsHuman(t)) return false;
            var was = Controls.Use(Hands(t));
            bool yes = Controls.DrawPressed();
            Controls.Use(was);
            return yes;
        }

        /// <summary>The team whose man this computer's player is taking the draw with, -1 = just watching.</summary>
        int Mine
        {
            get
            {
                if (!LacrosseMatch.Online) return Human ? 0 : -1;
                for (int t = 0; t < 2; t++) if (centre[t] != null && centre[t] == match.controlled) return t;
                return -1;
            }
        }

        int draws; // online: people on a team take turns

        static string Key { get { return Gamepad.current == null ? "SPACE" : Controls.IsPlayStation() ? "CROSS" : "A"; } }

        public void Begin()
        {
            Go(Stage.Ready);
            next = Time.time + 1.2f;
            Banner = "FACE-OFF";
            for (int t = 0; t < 2; t++)
            {
                centre[t] = null;
                pressed[t] = false;
                taps[t] = 0f;
                clampAt[t] = -1f;
                foreach (var a in match.athletes)
                    if (a.team == t && !a.isGoalie && !a.Out) { centre[t] = a; break; }
                if (centre[t] == null) continue;

                // you take the draw with the player you are controlling; the usual centre lines up in his place
                Athlete you = LacrosseMatch.Online ? match.NextToDraw(t, draws) : match.controlled;
                if ((LacrosseMatch.Online || IsHuman(t)) && you != null && you != centre[t] && you.team == t && !you.isGoalie && !you.Out)
                {
                    centre[t].Teleport(you.homePos, you.AttackDir);
                    centre[t] = you;
                }
                // off to each side, so the helmets pass each other and the two stick heads meet at the ball
                float s = t == 0 ? -1f : 1f;
                centre[t].Teleport(new Vector3(s * FaceoffV1.PairHalfLateral, 0f, s * FaceoffV1.PairHalfDepth), centre[t].AttackDir);
            }
            for (int t = 0; t < 2; t++)
                if (centre[t] != null) centre[t].StartDraw(centre[1 - t]);
            draws++;
            push = wait = 0f;
            Show();
            if (!LacrosseMatch.Online && Human && match.controlled == null) match.SwitchTo(centre[0]); // first face-off of a match
        }

        void Go(Stage s)
        {
            stage = s;
            stageAt = Time.time;
        }

        /// <summary>Returns true once the ball is live.</summary>
        public bool Tick()
        {
            bool live = Step();
            if (!live) Show();
            return live;
        }

        bool Step()
        {
            float since = Time.time - stageAt;
            switch (stage)
            {
                case Stage.Ready:
                    if (Time.time < next) return false;
                    Go(Stage.Down);
                    next = Time.time + DownSecs;
                    Banner = "DOWN";
                    return false;

                case Stage.Down:
                    if (JumpedGun()) return true;
                    if (Time.time < next) return false;
                    Go(Stage.Set);
                    next = Time.time + Random.Range(0.7f, 1.7f);
                    Banner = "SET";
                    return false;

                case Stage.Set:
                    if (JumpedGun()) return true;
                    if (Time.time >= next) Whistle();
                    return false;

                case Stage.Clamp:
                    ClampTick(since);
                    return false;

                case Stage.Scrum:
                    ScrumTick(since);
                    return false;

                default:
                    return RakeTick(since);
            }
        }

        // ---------------------------------------------------------------- clamp

        void Whistle()
        {
            Go(Stage.Clamp);
            Sfx.Play(Sfx.Whistle);
            Banner = Human ? "" : "GO!"; // nothing over the bar while you are timing it
            sweep = Random.Range(SweepMin, SweepMax);
            fromRight = Random.value < 0.5f;
            // bots aim for the middle on the way over or on the way back, and are truer on harder settings
            float spread = Mathf.Lerp(1.2f, 0.15f, match.botSkill);
            for (int t = 0; t < 2; t++)
            {
                float miss = (Random.value - Random.value) * spread;
                planAt[t] = sweep * ((Random.value < 0.65f ? 0.5f : 1.5f) + 0.5f * Mathf.Clamp(miss, -1f, 1f));
            }
        }

        // the marker, 0 (left) to 1 (right)
        float MarkerAt(float since)
        {
            float x = Mathf.PingPong(Mathf.Min(since / sweep, 2f), 1f);
            return fromRight ? 1f - x : x;
        }

        void Press(int t, float at)
        {
            pressed[t] = true;
            mark[t] = MarkerAt(at);
            off[t] = Mathf.Abs(mark[t] - 0.5f) * 2f;
            if (IsHuman(t)) Sfx.Play(Sfx.Crack);
        }

        const float LateHands = 0.35f; // online: a press in time on their own screen may take this long to get here

        void ClampTick(float since)
        {
            float end = sweep * 2f;
            bool late = false;
            // his clamp shows once yours is in, like his mark on the bar, so it can't be copied
            for (int t = 0; t < 2; t++)
            {
                if (pressed[t]) continue;
                var far = IsHuman(t) ? Hands(t) : null;
                if (far != null && !centre[t].seat.local)
                {
                    // someone far away sees the marker a moment later than it is here: go by what was on their screen
                    if (Pressed(t) && far.drawAt >= 0f) Press(t, Mathf.Clamp(far.drawAt, 0f, end));
                    else late |= since < end + LateHands;
                }
                else if (IsHuman(t)) { if (Pressed(t) && since < end) Press(t, since); }
                else if (since >= planAt[t]) Press(t, planAt[t]);
            }
            for (int t = 0; t < 2; t++) if (pressed[t] && clampAt[t] < 0f && (pressed[1 - t] || !IsHuman(1 - t))) clampAt[t] = Time.time;
            if (!(pressed[0] && pressed[1]) && (since < end || late)) return;
            for (int t = 0; t < 2; t++) if (clampAt[t] < 0f) clampAt[t] = Time.time;

            for (int t = 0; t < 2; t++) if (!pressed[t]) off[t] = 1f; // never pressed
            if (Mathf.Abs(off[0] - off[1]) >= CloseCall) { Won(off[0] < off[1] ? 0 : 1); return; }

            Go(Stage.Scrum);
            Banner = "SCRUM!";
            for (int t = 0; t < 2; t++) tapRate[t] = 2.75f + 4.5f * match.botSkill + Random.Range(-1.2f, 1.2f);
        }

        // ---------------------------------------------------------------- scrum

        void ScrumTick(float since)
        {
            float t0 = since - ScrumLead;
            if (t0 < 0f) return; // a beat to see that it is a scrum
            if (Human) Banner = "";
            for (int t = 0; t < 2; t++)
            {
                if (IsHuman(t)) { if (t0 < ScrumSecs && Pressed(t)) taps[t] += 1f; }
                else taps[t] = tapRate[t] * Mathf.Min(t0, ScrumSecs);
            }
            if (t0 >= ScrumSecs) Won(taps[0] == taps[1] ? (off[0] <= off[1] ? 0 : 1) : taps[0] > taps[1] ? 0 : 1);
        }

        // ---------------------------------------------------------------- rake

        void Won(int t)
        {
            winner = t;
            Go(Stage.Rake);
            Banner = TeamSetup.Name(t) + " WINS IT";
        }

        bool RakeTick(float since)
        {
            if (since < RakeMin) return false;
            Vector3 dir = new Vector3(Random.Range(-1f, 1f), 0f, winner == 0 ? -1f : 1f); // back toward his own end
            if (IsHuman(winner))
            {
                var was = Controls.Use(Hands(winner));
                Vector2 m = Controls.Move();
                Controls.Use(was);
                if (m.magnitude > 0.5f) dir = centre[winner].ToWorld(m);
                else if (since < RakeMax) return false;
            }
            dir.y = 0f;

            Release(true);
            Athlete w = centre[winner], l = centre[1 - winner];
            Ball ball = match.ball;
            ball.ResetTo(new Vector3(0f, 0.45f, 0f));
            ball.Release(dir.normalized * RakeSpeed + Vector3.up * RakeLift);
            match.StartCoroutine(SlipPast(ball, w, l));
            if (w != null) w.cantPickupUntil = Time.time + 0.35f; // it has to leave his feet first, or he would scoop it on the spot
            if (l != null) l.Beaten(0.7f);                        // clamped out: he can't get at it for a moment
            return true;
        }

        // the ball comes out between the two men on the line instead of bouncing off their legs
        static IEnumerator SlipPast(Ball ball, Athlete a, Athlete b)
        {
            Ignore(ball, a, true);
            Ignore(ball, b, true);
            yield return new WaitForSeconds(0.5f);
            Ignore(ball, a, false);
            Ignore(ball, b, false);
        }

        static void Ignore(Ball ball, Athlete a, bool on)
        {
            if (ball == null || a == null) return;
            foreach (var c in a.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(ball.col, c, on);
        }

        void Release(bool raked)
        {
            Banner = "";
            for (int t = 0; t < 2; t++)
            {
                if (centre[t] == null) continue;
                if (raked) centre[t].LeaveDraw(t == winner); else centre[t].StandFromDraw();
            }
        }

        // ---------------------------------------------------------------- what you see

        /// <summary>Put both men on the clip and frame that go with the stage, and the ball under their sticks.</summary>
        void Show()
        {
            float since = Time.time - stageAt, to = 0f;
            if (stage == Stage.Rake) to = winner == 0 ? 1f : -1f;
            else if (stage == Stage.Scrum) to = Mathf.Clamp((taps[0] - taps[1]) / 6f, -1f, 1f);
            else if (stage == Stage.Clamp) to = (Clamped(0) ? 1f : 0f) - (Clamped(1) ? 1f : 0f);
            push = Mathf.MoveTowards(push, to * Drive, DriveRate * Time.deltaTime);
            if (stage == Stage.Rake && since > 0.08f) wait = RakeWait * (1f - Mathf.Exp(-(since - 0.08f) / 0.06f));

            for (int t = 0; t < 2; t++)
            {
                if (centre[t] == null) continue;
                var move = FaceoffV1.Move.Set;
                float frame = since * FaceoffV1.Fps;
                if (stage == Stage.Ready) move = FaceoffV1.Move.Ready;
                else if (stage == Stage.Down) { move = FaceoffV1.Move.Down; frame = since / DownSecs * 54f; }
                else if (stage == Stage.Rake && t == winner && wait > 0f) { move = FaceoffV1.Move.Win; frame = wait; }
                else if (clampAt[t] >= 0f)
                {
                    move = FaceoffV1.Move.Clamp;
                    frame = (Time.time - clampAt[t]) * FaceoffV1.Fps;
                    if (frame >= 15f) { move = FaceoffV1.Move.Scrum; frame -= 15f; }
                }
                float flat = clampAt[t] < 0f ? 0f : Mathf.Clamp01((Time.time - clampAt[t]) * FaceoffV1.Fps / 5f);
                centre[t].ShowDraw(move, frame, (t == 0 ? push : -push) - ClampRoom * flat);
            }

            // it lies between the heads, is dragged a little by the one on top, and comes up with the winner's rake
            Vector3 at = new Vector3(0f, BallOnGrass, push * 0.2f);
            Athlete w = stage == Stage.Rake ? centre[winner] : null;
            if (w != null) at = Vector3.Lerp(at, w.pocket.position, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, RakeWait, wait)));
            match.ball.ShowAt(at);
        }

        bool Clamped(int t) { return clampAt[t] >= 0f && Time.time - clampAt[t] >= 5f / FaceoffV1.Fps; }

        bool JumpedGun()
        {
            for (int t = 0; t < 2; t++) if (Pressed(t)) { Violation(t); return true; }
            return false;
        }

        void Violation(int by)
        {
            Release(false);
            Sfx.Play(Sfx.Whistle);
            Athlete other = centre[1 - by];
            match.ball.ResetTo(new Vector3(0f, 0.45f, 0f));
            if (other != null) other.TakeFreeBall();
            match.Flash("FACE-OFF VIOLATION - " + TeamSetup.Name(1 - by) + " BALL", 2.0f);
        }

        // ---------------------------------------------------------------- HUD

        /// <summary>The bar and its one-line instruction. Only for a human player.</summary>
        public void Draw(float w, float h, GUIStyle small)
        {
            int me = Mine;
            if (me < 0) return;
            string hint;
            if (stage == Stage.Clamp) hint = pressed[me] ? "" : "Press " + Key + " when the marker is in the middle";
            else if (stage == Stage.Scrum) hint = "Close one! MASH " + Key;
            else if (stage == Stage.Rake) hint = winner == me ? "Left stick: choose where the ball goes" : "";
            else hint = "Wait for the whistle, then stop the marker in the middle with " + Key;
            LacrosseMatch.Shadowed(new Rect(0f, h * 0.53f, w, h / 30f), hint, small, Color.white);
            if (stage < Stage.Clamp) return;

            float bw = Mathf.Min(560f, w * 0.5f), bh = Mathf.Max(18f, h / 32f);
            float x = (w - bw) * 0.5f, y = h * 0.60f;
            Box(x - 3f, y - 3f, bw + 6f, bh + 6f, new Color(0f, 0f, 0f, 0.65f));

            if (stage == Stage.Scrum)
            {
                float share = Mathf.Clamp(0.5f + (taps[0] - taps[1]) / 12f, 0.04f, 0.96f);
                Box(x, y, bw * share, bh, TeamSetup.Home);
                Box(x + bw * share, y, bw * (1f - share), bh, TeamSetup.Away);
                Box(x + bw * 0.5f - 1f, y, 2f, bh, Color.white);
                return;
            }

            Box(x + bw * (0.5f - SweetSpot * 0.5f), y, bw * SweetSpot, bh, new Color(0.25f, 0.85f, 0.35f));
            Box(x + bw * 0.5f - 1f, y, 2f, bh, Color.white);
            if (stage == Stage.Clamp && !pressed[me]) Notch(x, y, bw, bh, MarkerAt(Time.time - stageAt), Color.white, "", small);
            if (pressed[me]) Notch(x, y, bw, bh, mark[me], new Color(1f, 0.92f, 0.2f), "YOU", small);
            // his press shows once yours is in, so it can't be copied
            int him = 1 - me;
            if (pressed[him] && (pressed[me] || stage == Stage.Rake)) Notch(x, y, bw, bh, mark[him], him == 0 ? TeamSetup.Home : TeamSetup.Away, "\n" + TeamSetup.Name(him), small);
        }

        // ---------------------------------------------------------------- online: the host's face-off on a guest's screen

        /// <summary>Seconds after the whistle right now, -1 = it has not gone. Sent with a press.</summary>
        internal float SinceWhistle { get { return stage == Stage.Clamp ? Time.time - stageAt : stage > Stage.Clamp ? 0f : -1f; } }

        internal void Write(Unity.Netcode.FastBufferWriter w)
        {
            w.WriteValueSafe((byte)stage);
            Wire.Half(w, Time.time - stageAt);
            Wire.Half(w, sweep);
            w.WriteValueSafe((byte)((fromRight ? 1 : 0) | (pressed[0] ? 2 : 0) | (pressed[1] ? 4 : 0) | (winner == 1 ? 8 : 0)));
            for (int t = 0; t < 2; t++)
            {
                Wire.Half(w, mark[t]);
                Wire.Half(w, taps[t]);
                w.WriteValueSafe((sbyte)(centre[t] != null ? match.athletes.IndexOf(centre[t]) : -1));
            }
        }

        internal void Read(Unity.Netcode.FastBufferReader r, float age)
        {
            r.ReadValueSafe(out byte s);
            stage = (Stage)s;
            stageAt = Time.time - Wire.Half(r) - age;
            sweep = Mathf.Max(0.1f, Wire.Half(r));
            r.ReadValueSafe(out byte bits);
            fromRight = (bits & 1) != 0;
            pressed[0] = (bits & 2) != 0;
            pressed[1] = (bits & 4) != 0;
            winner = (bits & 8) != 0 ? 1 : 0;
            for (int t = 0; t < 2; t++)
            {
                mark[t] = Wire.Half(r);
                taps[t] = Wire.Half(r);
                r.ReadValueSafe(out sbyte who);
                centre[t] = who >= 0 && who < match.athletes.Count ? match.athletes[who] : null;
            }
        }

        static void Notch(float x, float y, float bw, float bh, float at, Color c, string name, GUIStyle small)
        {
            float px = x + bw * at;
            Box(px - 4f, y - 6f, 8f, bh + 12f, c);
            if (name.Length > 0) LacrosseMatch.Shadowed(new Rect(px - 80f, y + bh + 6f, 160f, bh * 2.4f), name, small, c);
        }

        static void Box(float x, float y, float bw, float bh, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, bw, bh), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
