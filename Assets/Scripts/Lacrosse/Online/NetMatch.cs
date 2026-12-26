using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Crosse
{
    /// <summary>Host: one person in the game, their controls and the player they have.</summary>
    internal sealed class Seat
    {
        internal ulong id;
        internal byte slot;
        internal bool local;        // the host himself
        internal Athlete man;
        internal bool followPass;
        internal readonly PlayerInput input = new PlayerInput();
    }

    /// <summary>
    /// What goes over the network while a game is on.
    /// Host: gives people their players, feeds them their controls, and 30 times a second sends everybody how things look
    /// (PoseStream) and stand (LacrosseMatch.WriteState), and now and then an event: a message, a sound, a hit.
    /// Guest: sends the controls, and shows all of that a moment late, so that an uneven connection still looks smooth.
    /// </summary>
    [DefaultExecutionOrder(-9000)] // controls and places are ready before anybody runs
    internal sealed class NetMatch : MonoBehaviour
    {
        const float SendEvery = 1f / 30f;
        const float Quiet = 0.6f;       // nothing heard for this long: let go of their controls

        LacrosseMatch match;
        NetGame room;
        PoseStream poses;
        internal readonly List<Seat> seats = new List<Seat>();
        readonly HashSet<ulong> greeted = new HashSet<ulong>();
        readonly List<ulong> far = new List<ulong>();  // the guests who see the field
        float nextSend;
        string bannerSent = "";
        bool resultsSent;

        internal static NetMatch Create(LacrosseMatch m)
        {
            var n = new GameObject("NetMatch").AddComponent<NetMatch>();
            n.match = m;
            n.room = NetGame.Now;
            n.poses = new PoseStream(m, n.room.Round);
            n.people = new byte[m.athletes.Count];
            for (int i = 0; i < n.people.Length; i++) n.people[i] = 255;
            n.gameObject.AddComponent<Last>().net = n;
            n.room.match = n;
            if (!LacrosseMatch.Puppet)
            {
                Sfx.Heard = n.SendSound;
                CheckFx.Seen = n.SendBurst;
            }
            return n;
        }

        void OnDestroy()
        {
            if (Sfx.Heard == SendSound) Sfx.Heard = null;
            if (CheckFx.Seen == SendBurst) CheckFx.Seen = null;
            if (room != null && room.match == this) room.match = null;
        }

        /// <summary>The same thing at the very end of the frame, when every body is in its place.</summary>
        [DefaultExecutionOrder(10001)]
        sealed class Last : MonoBehaviour
        {
            internal NetMatch net;
            void LateUpdate() { if (net.match != null && net.room != null && NetGame.Now == net.room) net.EndOfFrame(); }
        }

        void Update()
        {
            if (match == null || room == null || NetGame.Now != room) return;
            if (LacrosseMatch.Puppet) GuestUpdate(); else HostUpdate();
        }

        void EndOfFrame()
        {
            if (LacrosseMatch.Puppet) { if (clock > 0f && !match.Replaying) { poses.Show(clock); match.Replayer.Record(); } } // a replay has the players just now
            else HostSend();
        }

        // ---------------------------------------------------------------- host

        void HostUpdate()
        {
            if (match.Loading) return;
            Reconcile();
            foreach (var s in seats)
            {
                if (s.local)
                {
                    if (match.HandsOff) s.input.Rest();
                    else s.input.ReadDevices(match.cam, s.man != null ? s.man.Pos : Vector3.zero, match.GoalPos(1 - (s.man != null ? s.man.team : 0)), 0f);
                    s.input.View(match.cam);
                }
                else if (Time.unscaledTime - s.input.heardAt > Quiet) s.input.Rest();
                s.input.Advance();
            }
        }

        /// <summary>Everybody in the room who sees the field has a player on his side, and nobody else has one.</summary>
        internal void Reconcile()
        {
            for (int i = seats.Count - 1; i >= 0; i--)
            {
                var s = seats[i];
                if (room.people.Exists(p => p.id == s.id)) continue;
                match.Give(s, null);
                seats.RemoveAt(i);
            }
            foreach (var p in room.people)
            {
                if (!p.loaded) continue;
                var s = seats.Find(x => x.id == p.id);
                if (s == null)
                {
                    s = new Seat { id = p.id, slot = p.slot, local = p.id == room.MyId };
                    seats.Add(s);
                    if (!s.local) Announce(p.name + " JOINED " + TeamSetup.Name(p.team));
                }
                s.followPass = p.follow;
                if (s.man != null && s.man.team == p.team) continue;
                Athlete free = null;
                foreach (var a in match.athletes)
                    if (a.team == p.team && !a.isGoalie && a.seat == null && (free == null || free.Out && !a.Out)) free = a;
                match.Give(s, free);
            }
        }

        /// <summary>Circle: the free teammate nearest the ball.</summary>
        internal void SwitchPlayers()
        {
            foreach (var s in seats)
            {
                if (s.man == null) continue;
                var was = Controls.Use(s.input);
                bool ask = Controls.SwitchPressed(s.man.HasBall);
                Controls.Use(was);
                if (!ask) continue;
                Athlete pick = null;
                float best = 1e9f;
                foreach (var a in match.athletes)
                {
                    if (a.team != s.man.team || a.isGoalie || a.Out || a.seat != null) continue;
                    Vector3 d = a.Pos - match.ball.transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude < best) { best = d.sqrMagnitude; pick = a; }
                }
                if (pick != null) match.Give(s, pick);
            }
        }

        internal void HearInput(ulong id, FastBufferReader r)
        {
            var s = seats.Find(x => x.id == id);
            if (s != null && !s.local) s.input.Read(r);
        }

        void HostSend()
        {
            if (match.Loading) return;
            far.Clear();
            foreach (var p in room.people) if (p.loaded && p.id != room.MyId) far.Add(p.id);
            greeted.RemoveWhere(id => !far.Contains(id));

            bool fresh = poses.Refresh();
            foreach (ulong id in far)
            {
                bool first = greeted.Add(id);
                if (!first && !fresh) continue;
                var one = new[] { id };
                using (var w = new FastBufferWriter(65536, Allocator.Temp, 1 << 20))
                {
                    poses.WriteLayout(w);
                    room.SendLayout(one, w);
                }
                if (!first) continue;
                SendBanner(one);
                if (resultsSent) SendResults(one);
            }

            if (match.Banner != bannerSent) { bannerSent = match.Banner; SendBanner(far); }
            bool over = match.phase == LacrosseMatch.Phase.GameOver;
            if (over && !resultsSent) SendResults(far);
            resultsSent = over;

            if (Time.unscaledTime < nextSend) return;
            nextSend = Mathf.Max(nextSend + SendEvery, Time.unscaledTime - SendEvery);
            if (far.Count == 0) return;
            // times are unscaled: a replay stops the game's clock, but not what goes over the network. And while one is
            // on, the players here are posed as they were, which is not for sending: every guest plays his own.
            if (!match.Replaying) poses.Capture(Time.unscaledTime, w => room.SendPose(far, w));
            foreach (var s in seats)
            {
                if (s.local) continue;
                using (var w = new FastBufferWriter(512, Allocator.Temp, 1200))
                {
                    w.WriteValueSafe(Time.unscaledTime);
                    match.WriteState(w, s.man);
                    room.SendState(s.id, w);
                }
            }
        }

        // ---- events
        enum Kind : byte { Flash, Banner, Sound, Shake, Burst, Results, Replay }

        internal void SendReplay(Replay replay) { Event(far, Kind.Replay, replay.Write); }

        void Event(IReadOnlyList<ulong> to, Kind k, Action<FastBufferWriter> fill)
        {
            if (to.Count == 0) return;
            using (var w = new FastBufferWriter(256, Allocator.Temp, 16384))
            {
                w.WriteValueSafe(Time.unscaledTime);
                w.WriteValueSafe((byte)k);
                fill(w);
                room.SendEvent(to, w);
            }
        }

        IReadOnlyList<ulong> To(Seat s) { return s == null ? (IReadOnlyList<ulong>)far : new[] { s.id }; }

        internal void SendFlash(string text, float secs, Seat only = null) { Event(To(only), Kind.Flash, w => { w.WriteValueSafe(text); Wire.Half(w, secs); }); }
        internal void SendShake(float secs, Seat only) { Event(To(only), Kind.Shake, w => Wire.Half(w, secs)); }
        void SendBanner(IReadOnlyList<ulong> to) { Event(to, Kind.Banner, w => { w.WriteValueSafe(match.Banner ?? ""); Wire.Half(w, match.BannerLeft); }); }
        void SendSound(AudioClip c, float volume)
        {
            int i = Array.IndexOf(Clips, c);
            if (i >= 0) Event(far, Kind.Sound, w => { w.WriteValueSafe((byte)i); Wire.Half(w, volume); });
        }
        void SendBurst(Vector3 at, Color c, float size, float life, int rays)
        {
            Event(far, Kind.Burst, w => { Wire.Place(w, at); w.WriteValueSafe((Color32)c); Wire.Half(w, size); Wire.Half(w, life); w.WriteValueSafe((byte)rays); });
        }
        void SendResults(IReadOnlyList<ulong> to)
        {
            string[] lines = match.Menu.ResultLines();
            Event(to, Kind.Results, w => { w.WriteValueSafe((byte)lines.Length); foreach (string l in lines) w.WriteValueSafe(l); });
        }
        internal void Announce(string text) { match.Flash(text, 1.6f); }

        static AudioClip[] Clips { get { return new[] { Sfx.Whistle, Sfx.Hit, Sfx.Crack, Sfx.Horn, Sfx.Whoosh, Sfx.Oops, CheckFx.Ding, CheckFx.Knock }; } }

        // ---------------------------------------------------------------- guest

        // the host's time that is on screen now. It runs behind the newest packet by as much as the packets are uneven.
        float clock = -1f;
        const int Heard = 64;
        readonly float[] lead = new float[Heard]; // host time minus ours, for the last packets
        int leads;
        float lastPose = -1f;
        readonly PlayerInput mine = new PlayerInput();
        float nextInput;

        sealed class Pending { internal float t; internal FastBufferReader r; }
        readonly List<Pending> states = new List<Pending>();
        readonly List<KeyValuePair<float, Action>> events = new List<KeyValuePair<float, Action>>();
        byte[] people;

        internal void HearLayout(FastBufferReader r) { poses.ReadLayout(r); }

        internal void HearPose(FastBufferReader r)
        {
            float t = poses.Read(r);
            if (t < 0f || t == lastPose) return; // the other packets of the same picture
            lastPose = t;
            lead[leads++ % Heard] = t - Time.unscaledTime;
        }

        internal void HearState(FastBufferReader r)
        {
            r.ReadValueSafe(out float t);
            int left = r.Length - r.Position;
            var copy = new byte[left];
            r.ReadBytesSafe(ref copy, left);
            int at = states.Count;
            while (at > 0 && states[at - 1].t > t) at--;
            states.Insert(at, new Pending { t = t, r = new FastBufferReader(copy, Allocator.Persistent) });
            while (states.Count > 60) Forget(0);
        }

        void Forget(int i) { states[i].r.Dispose(); states.RemoveAt(i); }

        void OnDisable() { while (states.Count > 0) Forget(0); }

        internal void HearEvent(FastBufferReader r)
        {
            r.ReadValueSafe(out float t);
            r.ReadValueSafe(out byte k);
            Action act;
            switch ((Kind)k)
            {
                case Kind.Flash:
                {
                    r.ReadValueSafe(out string text);
                    float secs = Wire.Half(r);
                    act = () => match.ShowFlash(text, secs);
                    break;
                }
                case Kind.Banner:
                {
                    r.ReadValueSafe(out string text);
                    float left = Wire.Half(r);
                    act = () => match.ShowBanner(text, left);
                    break;
                }
                case Kind.Sound:
                {
                    r.ReadValueSafe(out byte i);
                    float volume = Wire.Half(r);
                    act = () => { if (i < Clips.Length) Sfx.Play(Clips[i], volume); };
                    break;
                }
                case Kind.Shake:
                {
                    float secs = Wire.Half(r);
                    act = () => match.cam.Shake(secs);
                    break;
                }
                case Kind.Burst:
                {
                    Vector3 at = Wire.Place(r);
                    r.ReadValueSafe(out Color32 c);
                    float size = Wire.Half(r), life = Wire.Half(r);
                    r.ReadValueSafe(out byte rays);
                    act = () => CheckFx.Burst(at, c, size, life, rays);
                    break;
                }
                case Kind.Results:
                {
                    r.ReadValueSafe(out byte n);
                    var lines = new string[n];
                    for (int i = 0; i < n; i++) r.ReadValueSafe(out lines[i]);
                    act = () => match.Menu.Received = lines;
                    break;
                }
                case Kind.Replay:
                    act = match.Replayer.Read(r);
                    break;
                default: return;
            }
            events.Add(new KeyValuePair<float, Action>(t, act));
        }

        /// <summary>How far behind the newest picture we draw (seconds), for the tests.</summary>
        internal float Behind { get; private set; }
        internal float Clock { get { return clock; } }

        void RunClock()
        {
            int n = Mathf.Min(leads, Heard);
            if (n == 0) return;
            // the quickest packet says how far apart the two clocks are; the slowest ones say how long to wait
            var sorted = new float[n];
            Array.Copy(lead, sorted, n);
            Array.Sort(sorted);
            float quick = sorted[n - 1], slow = sorted[Mathf.Min(n - 1, n / 20)];
            Behind = Mathf.Clamp(quick - slow, 0f, 0.2f) + SendEvery * 1.5f;
            float target = Time.unscaledTime + quick - Behind;
            if (clock < 0f || Mathf.Abs(target - clock) > 0.5f) { clock = Mathf.Max(0.001f, target); return; }
            clock += Time.unscaledDeltaTime * (1f + Mathf.Clamp((target - clock) * 2f, -0.1f, 0.15f));
        }

        void GuestUpdate()
        {
            RunClock();
            if (clock > 0f && !match.Loading)
            {
                poses.Place(clock);
                int due = -1;
                for (int i = 0; i < states.Count && states[i].t <= clock; i++) due = i;
                if (due >= 0)
                {
                    try { match.ReadState(states[due].r, clock - states[due].t, people); }
                    catch (OverflowException) { }
                    for (int i = due; i >= 0; i--) Forget(i);
                }
                for (int i = 0; i < events.Count; i++)
                {
                    if (events[i].Key > clock) continue;
                    var act = events[i].Value;
                    events.RemoveAt(i--);
                    act();
                }
            }

            if (match.Loading || Time.unscaledTime < 0f) return;
            if (match.HandsOff || match.Replaying || match.controlled == null) mine.Rest();
            else mine.ReadDevices(match.cam, match.controlled.Pos, match.GoalPos(1 - match.controlled.team), match.SinceWhistle);
            mine.View(match.cam);
            if (Time.unscaledTime < nextInput) return;
            nextInput = Mathf.Max(nextInput + 1f / 60f, Time.unscaledTime - 1f / 60f);
            using (var w = new FastBufferWriter(PlayerInput.Bytes, Allocator.Temp, 256))
            {
                mine.Write(w);
                room.SendInput(w);
            }
        }

        // ---------------------------------------------------------------- who is who

        byte SlotOf(Athlete a)
        {
            if (!LacrosseMatch.Puppet) return a.seat != null ? a.seat.slot : (byte)255;
            int i = match.athletes.IndexOf(a);
            return i >= 0 ? people[i] : (byte)255;
        }

        internal string NameOf(Athlete a)
        {
            byte slot = SlotOf(a);
            if (slot == 255) return null;
            var p = room.people.Find(x => x.slot == slot);
            return p != null ? p.name : null;
        }

        /// <summary>Names over the players other people have.</summary>
        internal void DrawNames(Camera cam, GUIStyle label)
        {
            if (cam == null) return;
            foreach (var a in match.athletes)
            {
                if (a == match.controlled) continue;
                string name = NameOf(a);
                if (name == null) continue;
                Vector3 at = cam.WorldToScreenPoint(a.Pos + Vector3.up * 2.75f);
                if (at.z <= 0f) continue;
                LacrosseMatch.Shadowed(new Rect(at.x - 120f, Screen.height - at.y - 24f, 240f, 24f), name, label, Color.Lerp(a.team == 0 ? TeamSetup.Home : TeamSetup.Away, Color.white, 0.35f));
            }
        }
    }
}
