using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// How a guest sees the game. The host plays it and sends how everybody and the ball look, 30 times a second (the same poses
    /// a replay remembers); the guest draws them a moment later, sliding from one to the next.
    /// First the host sends the layout: every part that can move, and how it stands. After that only the parts that stand
    /// differently are sent, so nothing depends on an earlier packet having arrived.
    /// </summary>
    sealed class PoseStream
    {
        const int Most = 1000;       // bytes in a packet: over this it could be cut up on the way
        const byte Rot = 1, Pos = 2, Scale = 4, Flip = 8;

        sealed class Body
        {
            public Athlete who;      // null = the ball
            public Transform[] parts;
            public bool[] swaps;
            public int stick = -1;
            // how each part stood when the layout was made
            public Vector3[] pos, scale;
            public Quaternion[] rot;
            public bool[] on;
            // guest: the last frames heard
            public readonly List<Frame> frames = new List<Frame>();
        }

        sealed class Frame
        {
            public float t;
            public Vector3[] pos, scale;
            public Quaternion[] rot;
            public bool[] on;
        }

        readonly LacrosseMatch match;
        readonly List<Body> bodies = new List<Body>();
        byte layout;                 // goes up when the parts change
        internal byte Layout { get { return layout; } }
        internal bool Ready { get { return bodies.Count > 0; } }

        /// <summary>'round' = which game since the room opened, so a late packet of the last one is not mistaken for this one.</summary>
        internal PoseStream(LacrosseMatch m, int round) { match = m; layout = (byte)(round * 16); }

        // ---------------------------------------------------------------- host

        /// <summary>Host: (re)build the list of parts if the art changed. True = the guests need the new layout.</summary>
        internal bool Refresh()
        {
            bool stale = bodies.Count != match.athletes.Count + 1;
            foreach (var b in bodies)
            {
                if (stale) break;
                foreach (var p in b.parts) if (p == null) { stale = true; break; }
            }
            if (!stale) return false;
            bodies.Clear();
            layout++;
            var parts = new List<Transform>();
            var swaps = new List<bool>();
            foreach (var a in match.athletes)
            {
                parts.Clear();
                swaps.Clear();
                var b = new Body { who = a };
                b.stick = Replay.VisibleParts(a, parts, swaps);
                Settle(b, parts, swaps);
            }
            parts.Clear();
            swaps.Clear();
            parts.Add(match.ball.Skin);
            swaps.Add(false);
            Settle(new Body(), parts, swaps);
            return true;
        }

        void Settle(Body b, List<Transform> parts, List<bool> swaps)
        {
            int n = parts.Count;
            b.parts = parts.ToArray();
            b.swaps = swaps.ToArray();
            Make(out b.pos, out b.rot, out b.scale, out b.on, n);
            Look(b, b.pos, b.rot, b.scale, b.on);
            bodies.Add(b);
        }

        static void Make(out Vector3[] pos, out Quaternion[] rot, out Vector3[] scale, out bool[] on, int n)
        {
            pos = new Vector3[n]; rot = new Quaternion[n]; scale = new Vector3[n]; on = new bool[n];
        }

        // the first part of a body is in world space, the rest hang from it
        static void Look(Body b, Vector3[] pos, Quaternion[] rot, Vector3[] scale, bool[] on)
        {
            for (int i = 0; i < b.parts.Length; i++)
            {
                Transform t = b.parts[i];
                if (i == 0) t.GetPositionAndRotation(out pos[i], out rot[i]);
                else t.GetLocalPositionAndRotation(out pos[i], out rot[i]);
                scale[i] = t.localScale;
                on[i] = !b.swaps[i] || t.gameObject.activeSelf;
            }
            // a stick that has been knocked away is another object; show it with the one he holds
            Transform loose = b.who != null ? b.who.LooseStick : null;
            if (loose == null || b.stick < 0) return;
            pos[b.stick] = b.who.facingRoot.InverseTransformPoint(loose.position);
            rot[b.stick] = Quaternion.Inverse(b.who.facingRoot.rotation) * loose.rotation;
            scale[b.stick] = loose.localScale;
            on[b.stick] = true;
        }

        internal void WriteLayout(FastBufferWriter w)
        {
            w.WriteValueSafe(layout);
            w.WriteValueSafe((byte)bodies.Count);
            foreach (var b in bodies)
            {
                w.WriteValueSafe((ushort)b.parts.Length);
                w.WriteValueSafe((short)b.stick);
                Transform top = b.parts[0];
                for (int i = 0; i < b.parts.Length; i++)
                {
                    w.WriteValueSafe(i == 0 ? 0u : Name(b.parts[i], top));
                    w.WriteValueSafe(b.swaps[i]);
                    w.WriteValueSafe(b.on[i]);
                    w.WriteValueSafe(b.pos[i]);
                    w.WriteValueSafe(b.rot[i]);
                    w.WriteValueSafe(b.scale[i]);
                }
            }
        }

        // a part is known by its path below the player, with a number for brothers of the same name
        static uint Name(Transform t, Transform top)
        {
            uint h = 2166136261;
            while (t != null && t != top)
            {
                foreach (char c in t.name) h = (h ^ c) * 16777619;
                int twin = 0;
                for (int i = t.GetSiblingIndex() - 1; i >= 0; i--) if (t.parent.GetChild(i).name == t.name) twin++;
                h = (h ^ (uint)(twin + 1)) * 16777619;
                t = t.parent;
            }
            return h;
        }

        Vector3[] nowPos = new Vector3[0], nowScale;
        Quaternion[] nowRot;
        bool[] nowOn;
        byte[] what;

        /// <summary>Host: one picture of everybody, handed to 'send' in packets.</summary>
        internal void Capture(float time, System.Action<FastBufferWriter> send)
        {
            var w = new FastBufferWriter(Most + 700, Unity.Collections.Allocator.Temp, 8192);
            var one = new FastBufferWriter(1024, Unity.Collections.Allocator.Temp, 8192);
            try
            {
                int inside = 0;
                for (int k = 0; k < bodies.Count; k++)
                {
                    one.Seek(0);
                    one.Truncate();
                    WriteBody(one, bodies[k]);
                    if (inside > 0 && w.Length + one.Length + 1 > Most) { send(w); inside = 0; }
                    if (inside == 0)
                    {
                        w.Seek(0);
                        w.Truncate();
                        w.WriteValueSafe(layout);
                        w.WriteValueSafe(time);
                    }
                    w.WriteValueSafe((byte)k);
                    w.CopyFrom(one);
                    inside++;
                }
                if (inside > 0) send(w);
            }
            finally { w.Dispose(); one.Dispose(); }
        }

        void WriteBody(FastBufferWriter w, Body b)
        {
            int n = b.parts.Length;
            if (nowPos.Length < n) { Make(out nowPos, out nowRot, out nowScale, out nowOn, n); what = new byte[n]; }
            Look(b, nowPos, nowRot, nowScale, nowOn);
            Wire.Place(w, nowPos[0]);
            for (int i = 0; i < n; i++)
            {
                byte f = 0;
                if (i == 0 || Mathf.Abs(Quaternion.Dot(nowRot[i], b.rot[i])) < 0.999999f) f |= Rot;
                if (i > 0 && Far(nowPos[i], b.pos[i])) f |= Pos;
                if (Far(nowScale[i], b.scale[i])) f |= Scale;
                if (nowOn[i] != b.on[i]) f |= Flip;
                what[i] = f;
            }
            for (int i = 0; i < n; i += 8)
            {
                byte mask = 0;
                for (int j = 0; j < 8 && i + j < n; j++) if (what[i + j] != 0) mask |= (byte)(1 << j);
                w.WriteValueSafe(mask);
            }
            for (int i = 0; i < n; i++)
            {
                byte f = what[i];
                if (f == 0) continue;
                w.WriteValueSafe(f);
                if ((f & Rot) != 0) w.WriteValueSafe(Wire.Pack(nowRot[i]));
                if ((f & Pos) != 0) Wire.Half3(w, nowPos[i]);
                if ((f & Scale) != 0) Wire.Half3(w, nowScale[i]);
            }
        }

        static bool Far(Vector3 a, Vector3 b) { return (a - b).sqrMagnitude > 1e-6f * Mathf.Max(0.25f, b.sqrMagnitude); }

        // ---------------------------------------------------------------- guest

        internal void ReadLayout(FastBufferReader r)
        {
            r.ReadValueSafe(out byte id);
            r.ReadValueSafe(out byte count);
            var fresh = new List<Body>();
            int lost = 0;
            var byName = new Dictionary<uint, Transform>();
            for (int k = 0; k < count; k++)
            {
                r.ReadValueSafe(out ushort n);
                r.ReadValueSafe(out short stick);
                var b = new Body { who = k < match.athletes.Count ? match.athletes[k] : null, stick = stick, parts = new Transform[n], swaps = new bool[n] };
                Make(out b.pos, out b.rot, out b.scale, out b.on, n);
                Transform top = b.who != null ? b.who.facingRoot : match.ball.Skin;
                byName.Clear();
                foreach (var t in top.GetComponentsInChildren<Transform>(true)) if (t != top) byName[Name(t, top)] = t;
                for (int i = 0; i < n; i++)
                {
                    r.ReadValueSafe(out uint name);
                    r.ReadValueSafe(out b.swaps[i]);
                    r.ReadValueSafe(out b.on[i]);
                    r.ReadValueSafe(out b.pos[i]);
                    r.ReadValueSafe(out b.rot[i]);
                    r.ReadValueSafe(out b.scale[i]);
                    if (i == 0) b.parts[i] = top;
                    else if (byName.TryGetValue(name, out var t)) b.parts[i] = t;
                    else lost++;
                }
                fresh.Add(b);
            }
            if (lost > 0) Debug.LogWarning("[Lacrosse] online: " + lost + " body parts of the host's players do not exist here.");
            bodies.Clear();
            bodies.AddRange(fresh);
            layout = id;
        }

        /// <summary>Guest: a packet of poses. Returns the host's time it was taken at, or -1 if it is for another layout.</summary>
        internal float Read(FastBufferReader r)
        {
            r.ReadValueSafe(out byte id);
            r.ReadValueSafe(out float time);
            if (id != layout || bodies.Count == 0) return -1f;
            while (r.TryBeginRead(1))
            {
                r.ReadValueSafe(out byte k);
                if (k >= bodies.Count) return time;
                ReadBody(r, bodies[k], time);
            }
            return time;
        }

        void ReadBody(FastBufferReader r, Body b, float time)
        {
            int n = b.parts.Length;
            Frame f;
            if (b.frames.Count >= 24) { f = b.frames[0]; b.frames.RemoveAt(0); }
            else { f = new Frame(); Make(out f.pos, out f.rot, out f.scale, out f.on, n); }
            f.t = time;
            System.Array.Copy(b.pos, f.pos, n);
            System.Array.Copy(b.rot, f.rot, n);
            System.Array.Copy(b.scale, f.scale, n);
            System.Array.Copy(b.on, f.on, n);
            f.pos[0] = Wire.Place(r);
            if (what == null || what.Length < n) what = new byte[n];
            for (int i = 0; i < n; i += 8)
            {
                r.ReadValueSafe(out byte mask);
                for (int j = 0; j < 8 && i + j < n; j++) what[i + j] = (byte)(mask >> j & 1);
            }
            for (int i = 0; i < n; i++)
            {
                if (what[i] == 0) continue;
                r.ReadValueSafe(out byte d);
                if ((d & Rot) != 0) { r.ReadValueSafe(out uint q); f.rot[i] = Wire.Unpack(q); }
                if ((d & Pos) != 0) f.pos[i] = Wire.Half3(r);
                if ((d & Scale) != 0) f.scale[i] = Wire.Half3(r);
                if ((d & Flip) != 0) f.on[i] = !f.on[i];
            }
            // packets can overtake each other
            int at = b.frames.Count;
            while (at > 0 && b.frames[at - 1].t > time) at--;
            b.frames.Insert(at, f);
        }

        static bool Between(Body b, float time, float jump, out Frame x, out Frame y, out float t)
        {
            x = y = null;
            t = 0f;
            int n = b.frames.Count;
            if (n == 0) return false;
            int hi = 0;
            while (hi < n - 1 && b.frames[hi].t < time) hi++;
            y = b.frames[hi];
            x = b.frames[Mathf.Max(0, hi - 1)];
            t = y.t > x.t ? Mathf.Clamp01((time - x.t) / (y.t - x.t)) : 1f;
            if ((x.pos[0] - y.pos[0]).sqrMagnitude > jump * jump) t = t < 0.5f ? 0f : 1f; // put somewhere else by a whistle
            return true;
        }

        static float Jump(Body b) { return b.who == null ? 4f : 1.5f; }

        /// <summary>Guest, first thing in a frame: where everybody is, for the camera and the markers.</summary>
        internal void Place(float time)
        {
            foreach (var b in bodies)
            {
                if (!Between(b, time, Jump(b), out var x, out var y, out float t)) continue;
                Vector3 at = Vector3.Lerp(x.pos[0], y.pos[0], t);
                Vector3 v = y.t > x.t && (y.pos[0] - x.pos[0]).sqrMagnitude < Jump(b) * Jump(b) ? (y.pos[0] - x.pos[0]) / (y.t - x.t) : Vector3.zero;
                if (b.who == null) { match.ball.Mirror(at, v); continue; }
                b.who.transform.position = new Vector3(at.x, 0f, at.z);
                b.who.velocity = new Vector3(v.x, 0f, v.z);
            }
        }

        /// <summary>Guest, last thing in a frame: put every part where the host had it.</summary>
        internal void Show(float time)
        {
            foreach (var b in bodies)
            {
                if (!Between(b, time, Jump(b), out var x, out var y, out float t)) continue;
                for (int i = 0; i < b.parts.Length; i++)
                {
                    Transform p = b.parts[i];
                    if (p == null) continue;
                    Vector3 where = Vector3.Lerp(x.pos[i], y.pos[i], t);
                    Quaternion turn = Quaternion.Slerp(x.rot[i], y.rot[i], t);
                    if (i == 0) p.SetPositionAndRotation(where, turn);
                    else p.SetLocalPositionAndRotation(where, turn);
                    p.localScale = Vector3.Lerp(x.scale[i], y.scale[i], t);
                    if (!b.swaps[i]) continue;
                    bool on = t < 0.5f ? x.on[i] : y.on[i];
                    if (p.gameObject.activeSelf != on) p.gameObject.SetActive(on);
                }
                if (b.who != null && b.stick >= 0 && b.parts[b.stick] != null) b.who.MirrorStick = b.parts[b.stick].TransformPoint(Athlete.RigCentre);
            }
        }
    }
}
