using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// The rest of LacrosseMatch: online games. The host's match runs as always, except that several people play in it.
    /// A guest's match (Puppet) decides nothing: NetMatch fills it in with what the host sends, and it draws that.
    /// </summary>
    public partial class LacrosseMatch
    {
        static bool online, puppet;
        /// <summary>This match is an online game.</summary>
        public static bool Online { get { return online; } }
        /// <summary>... on a guest's computer.</summary>
        public static bool Puppet { get { return puppet; } }
        static bool Hosting { get { return online && !puppet; } }

        NetMatch net;

        void BeginOnline()
        {
            online = NetGame.Now != null && NetGame.Now.Playing;
            puppet = online && !NetGame.Now.Hosting;
        }

        void EndOnline()
        {
            if (running != null && running != this) return;
            online = puppet = false;
        }

        void OnlineLoaded()
        {
            if (NetGame.Now == null) return;
            NetGame.Now.Loaded();
            if (Hosting) net.Reconcile(); // everybody has his player before the first face-off
        }

        /// <summary>Host: friends are still looking at their loading screens.</summary>
        internal bool WaitingForOthers { get { return Hosting && NetGame.Now != null && NetGame.Now.StillLoading; } }

        /// <summary>The menu is open while the game goes on behind it: your player stands still.</summary>
        internal bool HandsOff { get { return Online && menu != null && menu.Blocking; } }

        /// <summary>The name of the person playing him, null for a bot or an ordinary game.</summary>
        string PersonName(Athlete a) { return Online && net != null ? net.NameOf(a) : null; }

        /// <summary>A message for whoever plays him.</summary>
        internal void Tell(Athlete who, string text, float seconds)
        {
            if (!Hosting || who.seat == null) Flash(text, seconds);
            else if (who.seat.local) ShowFlash(text, seconds);
            else net.SendFlash(text, seconds, who.seat);
        }

        /// <summary>Shake the camera of whoever plays him (null = everybody's).</summary>
        internal void Shake(float seconds, Athlete who = null)
        {
            if (!Hosting || who == null || who.seat == null || who.seat.local) cam.Shake(seconds);
            if (!Hosting || net == null) return;
            if (who == null) net.SendShake(seconds, null);
            else if (who.seat != null && !who.seat.local) net.SendShake(seconds, who.seat);
        }

        /// <summary>He passed: control goes with the ball if that is how whoever plays him likes it.</summary>
        internal void FollowBall(Athlete from, Athlete mate)
        {
            if (mate == null) return;
            if (!Online) { if (from.team == 0 && FollowPass) SwitchTo(mate); }
            else if (from.seat != null && from.seat.followPass && mate.seat == null) Give(from.seat, mate);
        }

        /// <summary>Host: this person plays him from now on (null = nobody).</summary>
        internal void Give(Seat s, Athlete a)
        {
            if (s.man == a) return;
            if (s.man != null) s.man.GiveTo(null);
            s.man = a;
            if (a != null) a.GiveTo(s);
            if (s.local) Watch(a);
        }

        /// <summary>The camera, the ring and the HUD are for this player.</summary>
        internal void Watch(Athlete a)
        {
            if (a == controlled) return;
            int side = controlled != null ? controlled.team : -1;
            if (controlled != null) controlled.ring.SetActive(false);
            controlled = a;
            if (a == null) return;
            a.ring.SetActive(true);
            if (a.team != side) cam.FaceTeam(a.team);
        }

        /// <summary>Host: whose turn it is to take the draw for this team. People take turns; null = a bot does it.</summary>
        internal Athlete NextToDraw(int team, int turn)
        {
            if (net == null) return null;
            var people = new List<Athlete>();
            foreach (var s in net.seats) if (s.man != null && s.man.team == team && !s.man.Out && !s.man.isGoalie) people.Add(s.man);
            return people.Count > 0 ? people[turn % people.Count] : null;
        }

        void DrawOnline(float w, float h)
        {
            NetGame g = NetGame.Now;
            if (g == null) return;
            string line = g.MyName + (g.Hosting ? "   HOST, " + g.people.Count + (g.people.Count == 1 ? " person" : " people") : "   " + g.PingText);
            Shadowed(new Rect(w - 412f, 8f, 400f, h / 30f), line, smallStyle, new Color(1f, 0.92f, 0.2f));
        }

        // ---------------------------------------------------------------- the state a guest is sent

        internal string Banner { get { return banner; } }
        internal float BannerLeft { get { return bannerExpire > 0f ? Mathf.Max(0.01f, bannerExpire - Time.time) : -1f; } }
        internal void ShowBanner(string text, float left)
        {
            banner = text;
            bannerExpire = left > 0f ? Time.time + left : -1f;
        }

        internal GameMenu Menu { get { return menu; } }

        internal Replay Replayer { get { return replay; } }
        bool hostReplaying; // guest: what the host last said

        internal void WriteState(Unity.Netcode.FastBufferWriter w, Athlete own)
        {
            w.WriteValueSafe((byte)phase);
            w.WriteValueSafe(overtime);
            w.WriteValueSafe(Replaying);
            Wire.Half(w, timeLeft);
            w.WriteValueSafe((byte)Mathf.Clamp(score[0], 0, 255));
            w.WriteValueSafe((byte)Mathf.Clamp(score[1], 0, 255));
            w.WriteValueSafe((sbyte)possTeam);
            Wire.Half(w, shotClock);
            Wire.Half(w, RecoupLeft);
            w.WriteValueSafe((sbyte)(ball.holder != null ? athletes.IndexOf(ball.holder) : -1));
            w.WriteValueSafe((byte)ball.lastKind);
            w.WriteValueSafe(ball.grounded);
            w.WriteValueSafe((sbyte)(own != null ? athletes.IndexOf(own) : -1));
            w.WriteValueSafe((byte)athletes.Count);
            foreach (var a in athletes)
            {
                var s = a.Showing;
                w.WriteValueSafe((ushort)s);
                w.WriteValueSafe((byte)Mathf.RoundToInt(Mathf.Clamp01(a.stamina) * 255f));
                if ((s & Athlete.Shown.Out) != 0) Wire.Half(w, a.penaltyLeft);
                w.WriteValueSafe(a.seat != null ? a.seat.slot : (byte)255);
            }
            w.WriteValueSafe(own != null);
            if (own != null) own.WriteShot(w);
            if (phase == Phase.Countdown) faceOff.Write(w);
        }

        /// <summary>Guest: 'age' = how long before the moment now on screen this was.</summary>
        internal void ReadState(Unity.Netcode.FastBufferReader r, float age, byte[] people)
        {
            r.ReadValueSafe(out byte p);
            phase = (Phase)p;
            r.ReadValueSafe(out overtime);
            r.ReadValueSafe(out bool showing);
            if (!showing && hostReplaying) replay.Stop(); // the host skipped it, or his is over
            hostReplaying = showing;
            timeLeft = Wire.Half(r);
            r.ReadValueSafe(out byte home); r.ReadValueSafe(out byte away);
            score[0] = home; score[1] = away;
            r.ReadValueSafe(out sbyte poss); possTeam = poss;
            shotClock = Wire.Half(r);
            recoupUntil = Time.time + Wire.Half(r) - age;
            r.ReadValueSafe(out sbyte has);
            ball.holder = At(has);
            r.ReadValueSafe(out byte kind); ball.lastKind = (Ball.ThrowKind)kind;
            r.ReadValueSafe(out ball.grounded);
            r.ReadValueSafe(out sbyte mine);
            r.ReadValueSafe(out byte count);
            for (int i = 0; i < count; i++)
            {
                r.ReadValueSafe(out ushort shown);
                r.ReadValueSafe(out byte tank);
                float secs = ((Athlete.Shown)shown & Athlete.Shown.Out) != 0 ? Wire.Half(r) : 0f;
                r.ReadValueSafe(out byte slot);
                if (i >= athletes.Count) continue;
                athletes[i].Mirror((Athlete.Shown)shown, tank / 255f, secs);
                people[i] = slot;
            }
            Watch(At(mine));
            r.ReadValueSafe(out bool shot);
            if (shot)
            {
                Athlete me = At(mine);
                if (me == null) return;
                me.ReadShot(r);
            }
            if (phase == Phase.Countdown) faceOff.Read(r, age);
        }

        Athlete At(int i) { return i >= 0 && i < athletes.Count ? athletes[i] : null; }

        internal float SinceWhistle { get { return phase == Phase.Countdown ? faceOff.SinceWhistle : 0f; } }
    }
}
