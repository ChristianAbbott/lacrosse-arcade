using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Crosse
{
    /// <summary>
    /// Slow-motion replays of goals and penalties. While play is live it keeps the last few seconds of how everybody and the
    /// ball looked. To show a replay it stops the clock (time scale 0) and draws those poses instead of the live ones, from its
    /// own camera angle. The live poses are put back before any game code runs (ReplayRestore), so play never sees a replay.
    /// </summary>
    [DefaultExecutionOrder(10000)] // after everything that poses a player, the ball or the camera
    public sealed class Replay : MonoBehaviour
    {
        // ---- tuning (see TUNING.md)
        const float KeepSecs = 8f, Rate = 60f;                       // how much is remembered, and how finely
        const float Longest = 5f;                                    // seconds a replay takes: it starts early enough to fill them, longer ones are sped up to fit
        const float GoalLead = 1f, GoalTail = 0.3f;                 // shown before the shot leaves the stick, and after it is in
        const float LongestShot = 2f;                                // a ball that took longer to go in: only its last two seconds are shown
        const float FoulLead = 1.1f, FoulTail = 0.6f;                // shown before and after the foul
        const float LeadSpeed = 0.75f, FlightSpeed = 0.45f, SlowMo = 0.25f; // 1 = real time
        const float FadeSecs = 0.18f, SkipAfter = 0.4f;              // seconds before a press skips it (a mashed button should not)

        LacrosseMatch match;

        public static Replay Create(LacrosseMatch m)
        {
            var go = new GameObject("Replay");
            go.transform.SetParent(m.transform, false);
            var r = go.AddComponent<Replay>();
            r.match = m;
            go.AddComponent<ReplayRestore>().replay = r;
            return r;
        }

        /// <summary>Replays are on and this is a game a person is playing.</summary>
        public bool Wanted { get { return GameSettings.Replays && !LacrosseMatch.Practice && !LacrosseMatch.Sim; } }
        public bool Showing { get; private set; }
        int endedFrame = -1;
        /// <summary>Showing, or it ended this very frame (so the button that skipped it does nothing in play).</summary>
        public bool Blocking { get { return Showing || Time.frameCount <= endedFrame; } }

        // ---------------------------------------------------------------- what is remembered

        // one player's visible body: a run of entries in 'parts', the first of which is his facing root
        struct Body { public Athlete who; public int first, count, stick; }

        readonly List<Transform> parts = new List<Transform>(); // everything that moves; the ball you see is the last one
        readonly List<bool> anchored = new List<bool>();        // stored in world space (a facing root, the ball); the rest are local
        readonly List<bool> switches = new List<bool>();        // art that is swapped in and out by switching the object on and off
        readonly List<Body> bodies = new List<Body>();
        Vector3[] pos, scale;
        Quaternion[] rot;
        bool[] on;
        float[] at;           // when each frame was taken
        int frames, n, head, kept; // room, parts per frame, next slot to write, slots filled
        float throwAt = -9f;
        int throwId = -1;

        int Live { get { return frames; } }      // one extra slot: the live pose while a replay is drawn over it
        int BallPart { get { return n - 1; } }
        int Slot(int i) { return (head - kept + i + frames) % frames; } // i-th oldest

        /// <summary>Forget everything seen so far.</summary>
        public void Clear() { kept = 0; head = 0; throwAt = -9f; }

        void Build()
        {
            parts.Clear(); anchored.Clear(); switches.Clear(); bodies.Clear();
            foreach (var a in match.athletes)
            {
                var body = new Body { who = a, first = parts.Count };
                body.stick = body.first + VisibleParts(a, parts, switches);
                for (int i = body.first; i < parts.Count; i++) anchored.Add(i == body.first);
                body.count = parts.Count - body.first;
                bodies.Add(body);
            }
            Add(match.ball.Skin, true, false);

            n = parts.Count;
            frames = Mathf.CeilToInt(KeepSecs * Rate);
            int size = (frames + 1) * n;
            if (pos == null || pos.Length != size)
            {
                pos = new Vector3[size]; scale = new Vector3[size]; rot = new Quaternion[size]; on = new bool[size];
                at = new float[frames + 1];
            }
            Clear();
        }

        /// <summary>
        /// Adds everything that moves on a player you can see, his facing root first, and whether each part is art that is switched
        /// on and off (bones are not). Returns the place of his stick, counted from the facing root. Online games send these too.
        /// </summary>
        internal static int VisibleParts(Athlete a, List<Transform> parts, List<bool> switches)
        {
            var need = new HashSet<Transform> { a.facingRoot, a.stickRig };
            var bones = new HashSet<Transform>();
            foreach (var r in a.facingRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue; // the old body under the art
                Need(r.transform, a.facingRoot, need);
                var skin = r as SkinnedMeshRenderer;
                if (skin == null) continue;
                foreach (var b in skin.bones)
                    if (b != null && b.IsChildOf(a.facingRoot)) { Need(b, a.facingRoot, need); bones.Add(b); }
            }
            int first = parts.Count, stick = 0;
            parts.Add(a.facingRoot);
            switches.Add(false);
            foreach (var t in a.facingRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == a.facingRoot || !need.Contains(t)) continue;
                if (t == a.stickRig) stick = parts.Count - first;
                parts.Add(t);
                switches.Add(!bones.Contains(t));
            }
            return stick;
        }

        static void Need(Transform t, Transform top, HashSet<Transform> need)
        {
            while (t != null && t != top && need.Add(t)) t = t.parent;
        }

        void Add(Transform t, bool world, bool swaps) { parts.Add(t); anchored.Add(world); switches.Add(swaps); }

        bool Stale()
        {
            if (n == 0 || bodies.Count != match.athletes.Count) return true;
            foreach (var t in parts) if (t == null) return true; // the art was rebuilt
            return false;
        }

        void Capture(int slot, bool live)
        {
            int k = slot * n;
            for (int i = 0; i < n; i++, k++)
            {
                Transform t = parts[i];
                if (anchored[i]) t.GetPositionAndRotation(out pos[k], out rot[k]);
                else t.GetLocalPositionAndRotation(out pos[k], out rot[k]);
                scale[k] = t.localScale;
                on[k] = !switches[i] || t.gameObject.activeSelf;
            }
            if (live) return;
            // a stick that has been knocked away is another object; show it with the one he holds
            foreach (var b in bodies)
            {
                Transform loose = b.who.LooseStick;
                if (loose == null) continue;
                int s = slot * n + b.stick;
                pos[s] = b.who.facingRoot.InverseTransformPoint(loose.position);
                rot[s] = Quaternion.Inverse(b.who.facingRoot.rotation) * loose.rotation;
                scale[s] = loose.localScale;
                on[s] = true;
            }
        }

        void Apply(int a, int b, float t)
        {
            foreach (var body in bodies) Apply(a, b, body.first, body.count, t, 1.5f);
            Apply(a, b, BallPart, 1, t, 4f);
        }

        // between two frames; something that was put somewhere else in between (a whistle) jumps instead of sliding there
        void Apply(int a, int b, int first, int count, float t, float jump)
        {
            int ka = a * n + first, kb = b * n + first;
            if ((pos[ka] - pos[kb]).sqrMagnitude > jump * jump) t = t < 0.5f ? 0f : 1f;
            for (int i = first; i < first + count; i++, ka++, kb++)
            {
                Transform p = parts[i];
                Vector3 where = Vector3.Lerp(pos[ka], pos[kb], t);
                Quaternion turn = Quaternion.Slerp(rot[ka], rot[kb], t);
                if (anchored[i]) p.SetPositionAndRotation(where, turn);
                else p.SetLocalPositionAndRotation(where, turn);
                p.localScale = Vector3.Lerp(scale[ka], scale[kb], t);
                if (!switches[i]) continue;
                bool show = on[t < 0.5f ? ka : kb];
                if (p.gameObject.activeSelf != show) p.gameObject.SetActive(show);
            }
        }

        void Find(float time, out int a, out int b, out float t)
        {
            int lo = 0, hi = kept - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (at[Slot(mid)] <= time) lo = mid; else hi = mid - 1;
            }
            a = Slot(lo);
            b = Slot(Mathf.Min(lo + 1, kept - 1));
            t = at[b] > at[a] ? Mathf.Clamp01((time - at[a]) / (at[b] - at[a])) : 0f;
        }

        Vector3 Where(int part, float time)
        {
            Find(time, out int a, out int b, out float t);
            return Vector3.Lerp(pos[a * n + part], pos[b * n + part], t);
        }

        int RootOf(Athlete who)
        {
            foreach (var b in bodies) if (b.who == who) return b.first;
            return -1;
        }

        void LateUpdate()
        {
            if (Showing) { Capture(Live, true); over = true; Draw(); return; }
            if (!LacrosseMatch.Puppet) Record(); // a guest's poses arrive later in the frame: NetMatch records them then
        }

        /// <summary>Remember how everybody looks now.</summary>
        internal void Record()
        {
            if (!Wanted || match.Loading || match.Paused || Time.timeScale <= 0f) return;
            if (match.ball.throwId != throwId) { throwId = match.ball.throwId; throwAt = Time.time; }
            if (Stale()) Build();
            if (kept > 0 && Time.time - at[Slot(kept - 1)] < 0.9f / Rate) return;
            Capture(head, false);
            at[head] = Time.time;
            head = (head + 1) % frames;
            kept = Mathf.Min(kept + 1, frames);
        }

        bool over; // the replay's pose is on the players right now

        /// <summary>First thing every frame: the players are back where they really are.</summary>
        internal void PutBack()
        {
            if (!over) return;
            over = false;
            Apply(Live, Live, 0f);
        }

        // ---------------------------------------------------------------- what is shown

        string title = "";
        Athlete star, other;       // the shooter, or the man who fouled and the man he fouled
        bool goal;
        float keyA, keyB;          // the shot and the goal, or the foul (twice)
        float from, to, playhead, speed, pace = 1f, shownFor;
        readonly List<Renderer> hidden = new List<Renderer>(); // live effects that are not part of the replay

        /// <summary>A goal has just gone in: remember what to show.</summary>
        public void MarkGoal(Athlete shooter, string text)
        {
            goal = true;
            star = shooter;
            other = null;
            title = text;
            keyB = Time.time;
            bool shot = shooter != null && Time.time - throwAt < LongestShot;
            if (!shot) star = null;
            keyA = shot ? throwAt : Time.time - LongestShot;
            from = keyA - (shot ? GoalLead : 0f);
            to = keyB + GoalTail;
        }

        public void MarkPenalty(Athlete by, Athlete victim, string text)
        {
            goal = false;
            star = by;
            other = victim;
            title = text;
            keyA = keyB = Time.time;
            from = keyA - FoulLead;
            to = keyA + FoulTail;
        }

        // ---- online: each computer remembers what it showed; the host says what to show again, in seconds before now

        /// <summary>Host, straight after Play: what is being shown.</summary>
        internal void Write(Unity.Netcode.FastBufferWriter w)
        {
            w.WriteValueSafe(goal);
            w.WriteValueSafe((sbyte)match.athletes.IndexOf(star));
            w.WriteValueSafe((sbyte)match.athletes.IndexOf(other));
            w.WriteValueSafe(title);
            Wire.Half(w, Time.time - keyA);
            Wire.Half(w, Time.time - keyB);
            Wire.Half(w, Time.time - from);
            Wire.Half(w, Time.time - to);
        }

        /// <summary>Guest: read the same. The action it returns plays it, when the screen has got that far.</summary>
        internal System.Action Read(Unity.Netcode.FastBufferReader r)
        {
            r.ReadValueSafe(out bool isGoal);
            r.ReadValueSafe(out sbyte s);
            r.ReadValueSafe(out sbyte o);
            r.ReadValueSafe(out string text);
            float a = Wire.Half(r), b = Wire.Half(r), c = Wire.Half(r), d = Wire.Half(r);
            return () =>
            {
                if (Showing) Stop();
                goal = isGoal;
                star = s >= 0 && s < match.athletes.Count ? match.athletes[s] : null;
                other = o >= 0 && o < match.athletes.Count ? match.athletes[o] : null;
                if (!goal && (star == null || other == null)) return;
                title = text;
                keyA = Time.time - a; keyB = Time.time - b; from = Time.time - c; to = Time.time - d;
                Play();
            };
        }

        /// <summary>Show what was marked. False = there is nothing to show.</summary>
        public bool Play()
        {
            if (!Wanted || kept < 2 || Stale()) return false;
            from = Mathf.Max(from, at[Slot(0)]);
            to = Mathf.Min(to, at[Slot(kept - 1)]);
            if (to - from < 0.5f) return false;
            // reach back far enough to show how it came about
            while (from > at[Slot(0)] && Length() < Longest) from = Mathf.Max(at[Slot(0)], from - 0.1f);
            Showing = true;
            playhead = from;
            speed = LeadSpeed;
            pace = Mathf.Max(1f, Length() / Longest);
            shownFor = 0f;
            Time.timeScale = 0f;
            HideLive();
            PickSide();
            return true;
        }

        // one step through the clip: quick on the way in and in flight, slow at the shot, the finish and the foul
        void Step(ref float clip, ref float v, float dt)
        {
            float want = clip > keyB - 0.3f || (star != null && Mathf.Abs(clip - keyA) < 0.15f) ? SlowMo : clip > keyA ? FlightSpeed : LeadSpeed;
            if (!goal && clip > keyA + 0.35f) want = FlightSpeed;
            v = Mathf.MoveTowards(v, want, 5f * dt);
            clip += v * dt;
        }

        // how long the clip would take to show at its own speed
        float Length()
        {
            float clip = from, v = LeadSpeed, secs = 0f;
            while (clip < to && secs < 20f) { Step(ref clip, ref v, 0.01f); secs += 0.01f; }
            return secs;
        }

        /// <summary>How fast the clip is running now (1 = real time), for things that move by themselves in it.</summary>
        internal float ClipRate { get { return speed * pace; } }

        /// <summary>Once a frame while showing. False = it is over, or was skipped.</summary>
        public bool Tick()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            shownFor += dt;
            Step(ref playhead, ref speed, dt * pace);
            // online the game waits for the host, so only the host can cut it short (for everybody)
            if (playhead < to && !(!LacrosseMatch.Puppet && shownFor > SkipAfter && SkipPressed())) return true;
            Stop();
            return false;
        }

        /// <summary>End it now and give the field back.</summary>
        public void Stop()
        {
            if (!Showing) return;
            PutBack();
            Showing = false;
            endedFrame = Time.frameCount;
            foreach (var r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
            if (wind != null) wind.enabled = false;
            Time.timeScale = 1f;
            match.cam.ApplyMode();
        }

        static bool SkipPressed()
        {
            var g = Gamepad.current;
            if (g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) return true;
            var k = Keyboard.current;
            return k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame);
        }

        // rings, trails, dust and sticks on the grass belong to the live moment
        void HideLive()
        {
            hidden.Clear();
            foreach (var a in match.athletes)
                foreach (var r in a.GetComponentsInChildren<Renderer>())
                    if (r.enabled && !r.transform.IsChildOf(a.facingRoot)) hidden.Add(r);
            foreach (var r in FindObjectsByType<Renderer>())
            {
                if (!r.enabled || r == wind) continue;
                if (r is TrailRenderer || r is LineRenderer || r is SpriteRenderer || r.GetComponent<FootDust>() != null
                    || r.GetComponentInParent<CheckFx>() != null || r.transform.root.name == "DroppedStick") hidden.Add(r);
            }
        }

        // ---------------------------------------------------------------- camera

        Vector3 along, side;       // the way the shot went (or from one man to the other), and the side the camera is on
        Vector3 eye, eyeVel, look, lookVel;

        void PickSide()
        {
            int s = RootOf(star), o = RootOf(other);
            Vector3 a, b;
            if (goal)
            {
                a = s >= 0 ? Where(s, keyA) : Where(BallPart, keyA);
                b = Where(BallPart, keyB);
            }
            else { a = Where(s, keyA); b = Where(o, keyA); }
            along = b - a;
            along.y = 0f;
            along = along.sqrMagnitude > 0.04f ? along.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, along);
            side = Blocked(right) <= Blocked(-right) ? right : -right;
            Aim(from, out eye, out look);
            eyeVel = lookVel = Vector3.zero;
        }

        /// <summary>How bad the view is from this side: men in the way, or a camera behind the goal or in the trees.</summary>
        float Blocked(Vector3 which)
        {
            side = which;
            float bad = 0f;
            for (int k = 0; k < 3; k++)
            {
                float time = Mathf.Lerp(goal ? keyA : from, keyB, k * 0.5f);
                Aim(time, out Vector3 e, out Vector3 l);
                foreach (var b in bodies)
                {
                    if (b.who == star || b.who == other) continue;
                    Vector3 p = Where(b.first, time) + Vector3.up;
                    Vector3 line = l - e;
                    float u = Vector3.Dot(p - e, line) / line.sqrMagnitude;
                    if (u < 0.95f && (p - (e + line * Mathf.Max(0f, u))).magnitude < 0.8f) bad += 1f;
                }
                if (Mathf.Abs(e.z) > LacrosseMatch.GoalZ - 0.5f) bad += 2f;
                if (Mathf.Abs(e.x) > LacrosseMatch.HalfWid + 1f) bad += 2f;
            }
            return bad;
        }

        void Aim(float time, out Vector3 e, out Vector3 l)
        {
            int s = RootOf(star), o = RootOf(other);
            if (goal)
            {
                // on the shooter until it leaves his stick, then with the ball
                Vector3 ball = Where(BallPart, time);
                Vector3 man = s >= 0 ? Where(s, time) + Vector3.up * 1.2f : ball;
                // in the build-up the ball may be on a teammate's stick: keep both in view, standing back as they spread
                float apart = s >= 0 ? Flat(ball - man) * (1f - Mathf.Clamp01((time - keyA) / 0.25f)) : 0f;
                float far = Mathf.InverseLerp(10f, 16f, apart); // too far apart for one picture: watch the ball
                Vector3 before = Vector3.Lerp(Vector3.Lerp(man, (man + ball) * 0.5f, Mathf.InverseLerp(1.5f, 4f, apart)), ball, far);
                apart *= 1f - far;
                l = Vector3.Lerp(before, ball, s < 0 ? 1f : Mathf.SmoothStep(0.25f, 1f, (time - keyA) / 0.25f));
                float back = 1f + Mathf.Max(0f, apart - 2f) * 0.13f;
                e = l + (side * 5f - along * 3f) * back;
                e.y = 2.1f * Mathf.Sqrt(back);
            }
            else
            {
                Vector3 one = Where(s, time), two = Where(o, time);
                l = (one + two) * 0.5f + Vector3.up * 1.1f;
                float turn = Mathf.Lerp(-14f, 14f, Mathf.InverseLerp(from, to, time)); // drifts round them
                float back = 1f + Mathf.Max(0f, Flat(two - one) - 2f) * 0.16f; // they start apart: stand back until they close
                e = l + Quaternion.AngleAxis(turn, Vector3.up) * side * (5.2f * back);
                e.y = 1.9f * Mathf.Sqrt(back);
            }
            e.x = Mathf.Clamp(e.x, -LacrosseMatch.HalfWid - 3f, LacrosseMatch.HalfWid + 3f);
            e.z = Mathf.Clamp(e.z, -LacrosseMatch.HalfLen - 2f, LacrosseMatch.HalfLen + 2f);
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        void Draw()
        {
            Find(playhead, out int a, out int b, out float t);
            Apply(a, b, t);
            foreach (var r in hidden) if (r != null) r.enabled = false;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Aim(playhead, out Vector3 e, out Vector3 l);
            if (dt > 0f)
            {
                eye = Vector3.SmoothDamp(eye, e, ref eyeVel, 0.28f, Mathf.Infinity, dt);
                look = Vector3.SmoothDamp(look, l, ref lookVel, 0.10f, Mathf.Infinity, dt);
            }
            match.cam.transform.position = eye;
            match.cam.transform.LookAt(look);
            match.cam.Cam.fieldOfView = 44f;
            DrawWind();
        }

        // ---- the ball's trail, drawn from where it was remembered
        LineRenderer wind;
        const int WindPoints = 10;
        const float WindSecs = 0.11f;

        void DrawWind()
        {
            if (wind == null)
            {
                wind = gameObject.AddComponent<LineRenderer>();
                wind.sharedMaterial = Mats.Overlay();
                wind.useWorldSpace = true;
                wind.positionCount = WindPoints;
                wind.widthCurve = new AnimationCurve(new Keyframe(0f, 0.13f), new Keyframe(1f, 0f));
                wind.startColor = new Color(1f, 1f, 1f, 0.85f);
                wind.endColor = new Color(1f, 1f, 1f, 0f);
                wind.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                wind.receiveShadows = false;
            }
            float back = Mathf.Min(WindSecs, playhead - keyA); // only since it left the stick
            wind.enabled = goal && star != null && back > 0.02f && playhead < keyB + 0.05f;
            if (!wind.enabled) return;
            for (int i = 0; i < WindPoints; i++) wind.SetPosition(i, Where(BallPart, playhead - back * i / (WindPoints - 1)));
        }

        // ---------------------------------------------------------------- on screen

        public void DrawHud(float w, float h, GUIStyle mid, GUIStyle small)
        {
            Texture2D t = Texture2D.whiteTexture;
            float bar = h * 0.1f;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, w, bar), t);
            GUI.DrawTexture(new Rect(0f, h - bar, w, bar), t);
            GUI.color = Color.white;
            LacrosseMatch.Shadowed(new Rect(0f, 0f, w, bar), "REPLAY", mid, new Color(1f, 0.85f, 0.2f));
            LacrosseMatch.Shadowed(new Rect(0f, h - bar, w, bar * 0.6f), title, small, Color.white);
            string key = Gamepad.current == null ? "Space" : Controls.IsPlayStation() ? "Cross" : "A";
            LacrosseMatch.Shadowed(new Rect(0f, h - bar * 0.5f, w, bar * 0.45f), LacrosseMatch.Puppet ? "The host can skip" : key + ": skip", small, new Color(1f, 1f, 1f, 0.65f));

            float left = (to - playhead) / (Mathf.Max(0.05f, speed) * pace);
            float dark = Mathf.Max(1f - shownFor / FadeSecs, 1f - left / FadeSecs);
            if (dark <= 0f) return;
            GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(dark));
            GUI.DrawTexture(new Rect(0f, 0f, w, h), t);
            GUI.color = Color.white;
        }
    }

    /// <summary>Runs before all other code each frame and takes the replay's poses off the players again.</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class ReplayRestore : MonoBehaviour
    {
        internal Replay replay;
        void Update() { if (replay != null) replay.PutBack(); }
    }
}
