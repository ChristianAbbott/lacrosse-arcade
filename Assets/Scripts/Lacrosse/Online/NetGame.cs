using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Crosse
{
    /// <summary>
    /// The room of an online game: who is in it, on which side, and whether a game is on. It lives from HOST or JOIN until you leave,
    /// through any number of games. The host's computer runs everything; friends connect straight to it by address
    /// (on the same network, or through a free tunnel such as playit.gg). What happens on the field is NetMatch's job.
    /// </summary>
    public sealed class NetGame : MonoBehaviour
    {
        /// <summary>Raise this whenever what is sent changes: different builds can't play together.</summary>
        const int Version = 7;
        public const int Port = 7777;
        public const string NamePref = "LacrosseOnlineName", AddressPref = "LacrosseOnlineAddress";
        public const int NameLength = 12;

        /// <summary>The room you are in, null = none.</summary>
        public static NetGame Now { get; private set; }
        /// <summary>Players per side in this room.</summary>
        public static int Size { get { return Now != null ? Now.size : 3; } }
        /// <summary>Why you are back at the menu (shown there).</summary>
        public static string Notice = "";

        public sealed class Person
        {
            public ulong id;
            public byte slot;       // a small number for packets
            public string name;
            public int team;
            public bool follow = true;  // control goes with the ball after a pass
            public bool loaded;     // sees the field
        }

        public readonly List<Person> people = new List<Person>();
        public bool Hosting { get; private set; }
        /// <summary>A game is on (or loading).</summary>
        public bool Playing { get; private set; }
        /// <summary>Guest: the host has let us in.</summary>
        public bool Inside { get; private set; }

        int size = 3;
        internal int Round { get; private set; }
        NetworkManager net;
        UnityTransport wire;
        int[] looks;                // the host's team names, colours and gear
        string[] texts;             // and the names they typed
        bool dropped;
        string dropReason = "";
        internal NetMatch match;    // the game that is on

        public ulong MyId { get { return net != null ? net.LocalClientId : 0; } }
        public Person Me { get { return people.Find(p => p.id == MyId); } }
        public string MyName { get { var me = Me; return me != null ? me.name : ""; } }
        public string PingText { get { return "ping " + (net != null && net.IsConnectedClient ? wire.GetCurrentRtt(NetworkManager.ServerClientId) : 0) + " ms"; } }
        internal bool StillLoading { get { return people.Exists(p => !p.loaded && p.id != MyId); } }
        public int Count(int team) { int n = 0; foreach (var p in people) if (p.team == team) n++; return n; }

        public static string SavedName
        {
            get { return Clean(PlayerPrefs.GetString(NamePref, "")); }
            set { PlayerPrefs.SetString(NamePref, Clean(value)); PlayerPrefs.Save(); }
        }

        static string Clean(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s ?? "") if (b.Length < NameLength && (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.')) b.Append(char.ToUpperInvariant(c));
            string name = b.ToString().Trim();
            return name.Length > 0 ? name : "PLAYER";
        }

        // ---------------------------------------------------------------- opening and closing

        static NetGame Create()
        {
            var go = new GameObject("NetGame");
            DontDestroyOnLoad(go);
            var g = go.AddComponent<NetGame>();
            g.wire = go.AddComponent<UnityTransport>();
            g.wire.MaxPacketQueueSize = 1024;
            g.wire.ConnectTimeoutMS = 1000;
            g.wire.MaxConnectAttempts = 12;
            g.wire.DisconnectTimeoutMS = 20000; // a slow computer goes quiet while it builds the field
            g.net = go.AddComponent<NetworkManager>();
            g.net.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = g.wire,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                ForceSamePrefabs = false,
                TickRate = 30,
                ConnectionData = Hello()
            };
            g.net.ConnectionApprovalCallback = g.Approve;
            g.net.OnClientDisconnectCallback += g.Gone;
            g.net.OnTransportFailure += g.Failed;
            Now = g;
            Notice = "";
            Application.runInBackground = true; // a host who looks away must not freeze the game for everyone
            return g;
        }

        static byte[] Hello() { return Encoding.UTF8.GetBytes(Version + "\n" + SavedName); }

        /// <summary>Open a room on this computer. False = it did not work (see Notice).</summary>
        public static bool Host(int port = Port)
        {
            if (Now != null) return false;
            var g = Create();
            g.Hosting = true;
            g.size = Mathf.Clamp(PlayerPrefs.GetInt(LacrosseMatch.SizePref, 3), 3, 6);
            g.looks = TeamSetup.Lend();
            g.texts = TeamSetup.LendTexts();
            g.wire.SetConnectionData("127.0.0.1", (ushort)port, "0.0.0.0");
            if (!g.net.StartHost())
            {
                g.Close();
                Notice = "Could not open a room. Is another copy of the game already hosting?";
                return false;
            }
            g.Listen();
            g.Inside = true;
            g.people.Add(new Person { id = g.net.LocalClientId, name = SavedName, team = 0, follow = !GameSettings.StayOffBall });
            return true;
        }

        /// <summary>Go to a friend's room: "address" or "address:port".</summary>
        public static async void Join(string address)
        {
            if (Now != null) return;
            if (!Split(address, out string host, out ushort port)) { Notice = "That address does not look right. It should be like name.example.com:12345"; return; }
            var g = Create();
            string ip = null;
            try
            {
                if (IPAddress.TryParse(host, out var plain)) ip = plain.ToString();
                else
                {
                    var all = await Dns.GetHostAddressesAsync(host);
                    if (g == null || Now != g) return; // gave up meanwhile
                    var best = Array.Find(all, a => a.AddressFamily == AddressFamily.InterNetwork) ?? (all.Length > 0 ? all[0] : null);
                    if (best != null) ip = best.ToString();
                }
            }
            catch (Exception) { }
            if (g == null || Now != g) return;
            if (ip == null) { g.Drop("Could not find " + host + ". Check the address."); return; }
            g.wire.SetConnectionData(ip, port);
            if (!g.net.StartClient()) { g.Drop("Could not start the connection."); return; }
            g.Listen();
        }

        internal static bool Split(string address, out string host, out ushort port)
        {
            host = (address ?? "").Trim();
            port = Port;
            int at = host.IndexOf("://", StringComparison.Ordinal);
            if (at >= 0) host = host.Substring(at + 3);
            host = host.TrimEnd('/');
            int colon = host.LastIndexOf(':');
            if (colon >= 0 && host.IndexOf(':') == colon)
            {
                if (!ushort.TryParse(host.Substring(colon + 1), out port) || port == 0) return false;
                host = host.Substring(0, colon);
            }
            return host.Length > 0 && Uri.CheckHostName(host) != UriHostNameType.Unknown;
        }

        /// <summary>This computer's address on the home network.</summary>
        public static string HomeAddress
        {
            get
            {
                try
                {
                    // no packet is sent: this only asks which network card would be used
                    using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                    {
                        s.Connect("192.0.2.1", 9);
                        return ((IPEndPoint)s.LocalEndPoint).Address + ":" + Port;
                    }
                }
                catch (Exception) { return "127.0.0.1:" + Port; }
            }
        }

        /// <summary>Leave the room (the host closes it for everybody).</summary>
        public static void Leave() { if (Now != null) Now.Drop(""); }

        void Drop(string why)
        {
            bool inGame = Playing;
            Close();
            Notice = why;
            if (inGame) ToMenu();
        }

        void Close()
        {
            if (Now == this) Now = null;
            TeamSetup.Borrow(null, null);
            net.OnClientDisconnectCallback -= Gone;
            net.OnTransportFailure -= Failed;
            Application.runInBackground = false;
            net.Shutdown();
            Destroy(gameObject, 0.5f); // time for the goodbye to go out
        }

        void OnDestroy() { if (Now == this) { Now = null; TeamSetup.Borrow(null, null); } }

        /// <summary>The menu is opening after an online game, so it should open at PLAY ONLINE.</summary>
        internal static bool CameBack;

        static void ToMenu()
        {
            CameBack = true;
            PlayerPrefs.SetInt(Bootstrap.MenuPref, 1);
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void Update()
        {
            if (Now != this || !dropped) return;
            dropped = false;
            Drop(dropReason);
        }

        // ---------------------------------------------------------------- people come and go

        void Approve(NetworkManager.ConnectionApprovalRequest q, NetworkManager.ConnectionApprovalResponse a)
        {
            a.CreatePlayerObject = false;
            a.Approved = true;
            if (q.ClientNetworkId == NetworkManager.ServerClientId) return;
            string[] hello = Encoding.UTF8.GetString(q.Payload ?? new byte[0], 0, Mathf.Min(q.Payload != null ? q.Payload.Length : 0, 128)).Split('\n');
            if (hello.Length < 2 || hello[0] != Version.ToString()) { a.Approved = false; a.Reason = "You and the host have different versions of the game. Get the latest one."; return; }
            if (people.Count >= size * 2) { a.Approved = false; a.Reason = "That room is full."; return; }
            byte slot = 0;
            while (people.Exists(p => p.slot == slot)) slot++;
            people.Add(new Person { id = q.ClientNetworkId, slot = slot, name = Clean(hello[1]), team = Count(1) < Count(0) ? 1 : Count(0) < size ? 0 : 1 });
            tellAt = Time.unscaledTime + 0.1f;
        }

        float tellAt = -1f;
        void LateUpdate()
        {
            if (!Hosting || tellAt < 0f || Time.unscaledTime < tellAt) return;
            tellAt = -1f;
            SendRoom();
        }

        void Gone(ulong id)
        {
            if (Hosting)
            {
                var p = people.Find(x => x.id == id);
                if (p == null || id == MyId) return;
                people.Remove(p);
                if (match != null) match.Announce(p.name + " LEFT");
                tellAt = Time.unscaledTime;
                return;
            }
            dropReason = !string.IsNullOrEmpty(net.DisconnectReason) && net.DisconnectReason.Length < 90 && !net.DisconnectReason.StartsWith("[") ? net.DisconnectReason
                       : Inside ? "The connection to the host was lost, or the host closed the room."
                       : "No answer from that address. Is the host's room open?";
            dropped = true;
        }

        void Failed() { dropReason = "The network connection stopped working."; dropped = true; }

        // ---------------------------------------------------------------- messages

        const string RoomMsg = "room", AskMsg = "ask", InputMsg = "in", PoseMsg = "pose", StateMsg = "state", LayoutMsg = "lay", EventMsg = "ev";

        void Listen()
        {
            var m = net.CustomMessagingManager;
            if (Hosting)
            {
                On(m, AskMsg, HearAsk);
                On(m, InputMsg, (id, r) => { if (match != null) match.HearInput(id, r); });
                return;
            }
            On(m, RoomMsg, (id, r) => HearRoom(r));
            On(m, PoseMsg, (id, r) => { if (match != null) match.HearPose(r); });
            On(m, StateMsg, (id, r) => { if (match != null) match.HearState(r); });
            On(m, LayoutMsg, (id, r) => { if (match != null) match.HearLayout(r); });
            On(m, EventMsg, (id, r) => { if (match != null) match.HearEvent(r); });
        }

        static void On(CustomMessagingManager m, string name, Action<ulong, FastBufferReader> hear)
        {
            m.RegisterNamedMessageHandler(name, (id, r) =>
            {
                try { hear(id, r); }
                catch (OverflowException) { } // cut short or made up: not worth a word
            });
        }

        internal void SendPose(IReadOnlyList<ulong> to, FastBufferWriter w) { Send(PoseMsg, to, w, NetworkDelivery.Unreliable); }
        internal void SendState(ulong to, FastBufferWriter w)
        {
            if (net.CustomMessagingManager != null) net.CustomMessagingManager.SendNamedMessage(StateMsg, to, w, NetworkDelivery.Unreliable);
        }
        internal void SendLayout(IReadOnlyList<ulong> to, FastBufferWriter w) { Send(LayoutMsg, to, w, NetworkDelivery.ReliableFragmentedSequenced); }
        internal void SendEvent(IReadOnlyList<ulong> to, FastBufferWriter w) { Send(EventMsg, to, w, NetworkDelivery.ReliableFragmentedSequenced); }
        internal void SendInput(FastBufferWriter w)
        {
            if (net.IsConnectedClient) net.CustomMessagingManager.SendNamedMessage(InputMsg, NetworkManager.ServerClientId, w, NetworkDelivery.Unreliable);
        }

        void Send(string name, IReadOnlyList<ulong> to, FastBufferWriter w, NetworkDelivery how)
        {
            if (to.Count > 0 && net.CustomMessagingManager != null) net.CustomMessagingManager.SendNamedMessage(name, to, w, how);
        }

        void SendRoom()
        {
            using (var w = new FastBufferWriter(1024, Allocator.Temp, 8192))
            {
                w.WriteValueSafe(Playing);
                w.WriteValueSafe((byte)Round);
                w.WriteValueSafe((byte)size);
                w.WriteValueSafe((byte)looks.Length);
                foreach (int v in looks) w.WriteValueSafe(v);
                foreach (string t in texts) w.WriteValueSafe(t);
                w.WriteValueSafe((byte)people.Count);
                foreach (var p in people)
                {
                    w.WriteValueSafe(p.id);
                    w.WriteValueSafe(p.slot);
                    w.WriteValueSafe((byte)p.team);
                    w.WriteValueSafe(p.name);
                }
                var to = new List<ulong>();
                foreach (ulong id in net.ConnectedClientsIds) if (id != MyId) to.Add(id);
                Send(RoomMsg, to, w, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        void HearRoom(FastBufferReader r)
        {
            r.ReadValueSafe(out bool playing);
            r.ReadValueSafe(out byte round);
            r.ReadValueSafe(out byte n);
            size = Mathf.Clamp(n, 3, 6);
            r.ReadValueSafe(out byte count);
            var l = new int[count];
            for (int i = 0; i < count; i++) { r.ReadValueSafe(out int v); l[i] = v; }
            var names = new string[2];
            for (int i = 0; i < names.Length; i++) r.ReadValueSafe(out names[i]);
            TeamSetup.Borrow(l, names);
            r.ReadValueSafe(out byte all);
            var fresh = new List<Person>();
            for (int i = 0; i < all; i++)
            {
                var p = new Person();
                r.ReadValueSafe(out p.id);
                r.ReadValueSafe(out p.slot);
                r.ReadValueSafe(out byte t);
                p.team = t & 1;
                r.ReadValueSafe(out p.name);
                fresh.Add(p);
            }
            people.Clear();
            people.AddRange(fresh);
            if (!Inside) { Inside = true; Ask(255); }

            bool was = Playing;
            int before = Round;
            Round = round;
            if (playing && was && before != round) { Playing = false; ToMenu(); startSoon = true; Playing = true; return; }
            Playing = playing;
            if (playing && !was) BeginMatch();
            else if (!playing && was) ToMenu();
        }

        bool startSoon; // the menu we are going back to has to go straight on to the next game

        /// <summary>The main menu has opened with a room still open. True = a game is on, so go to it.</summary>
        internal bool GoStraightOn { get { bool go = startSoon; startSoon = false; return go; } }

        // guest to host: which side I want (255 = no wish), my own settings, and whether I see the field
        void Ask(byte team, bool loaded = false)
        {
            if (!net.IsConnectedClient) return;
            using (var w = new FastBufferWriter(16, Allocator.Temp))
            {
                w.WriteValueSafe(team);
                w.WriteValueSafe(!GameSettings.StayOffBall);
                w.WriteValueSafe(loaded);
                w.WriteValueSafe((byte)Round);
                net.CustomMessagingManager.SendNamedMessage(AskMsg, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
            }
        }

        void HearAsk(ulong id, FastBufferReader r)
        {
            var p = people.Find(x => x.id == id);
            if (p == null) return;
            r.ReadValueSafe(out byte team);
            r.ReadValueSafe(out bool follow);
            r.ReadValueSafe(out bool loaded);
            r.ReadValueSafe(out byte round);
            p.follow = follow;
            if (loaded && Playing && round == Round) p.loaded = true;
            if (team <= 1) Move(p, team);
        }

        void Move(Person p, int team)
        {
            if (p.team == team || Count(team) >= size) return;
            p.team = team;
            if (match != null) match.Announce(p.name + " IS NOW WITH " + TeamSetup.Name(team));
            SendRoom();
        }

        /// <summary>Your settings changed.</summary>
        internal void TellSettings()
        {
            if (!Hosting) { if (Inside) Ask(255); return; }
            Me.follow = !GameSettings.StayOffBall;
        }

        /// <summary>Go to the other side. False = it is full.</summary>
        public bool SwitchSide()
        {
            if (Me == null) return false;
            int to = 1 - Me.team;
            if (Count(to) >= size) return false;
            if (Hosting) Move(Me, to); else Ask((byte)to);
            return true;
        }

        // ---------------------------------------------------------------- host: the room's buttons

        /// <summary>Host, between games: players per side. False = too many people for that.</summary>
        public bool Resize(int n)
        {
            n = n > 6 ? 3 : n < 3 ? 6 : n;
            if (!Hosting || Playing || Count(0) > n || Count(1) > n) return false;
            size = n;
            PlayerPrefs.SetInt(LacrosseMatch.SizePref, n);
            SendRoom();
            return true;
        }

        /// <summary>Host: start a game for everybody.</summary>
        public void StartGame()
        {
            if (!Hosting || Playing) return;
            Round = (Round + 1) & 15;
            looks = TeamSetup.Lend();
            texts = TeamSetup.LendTexts();
            foreach (var p in people) p.loaded = false;
            Playing = true;
            SendRoom();
            BeginMatch();
        }

        /// <summary>Host: stop the game and take everybody back to the room.</summary>
        public void EndGame()
        {
            if (!Hosting || !Playing) return;
            Playing = false;
            SendRoom();
            ToMenu();
        }

        void BeginMatch()
        {
            var menu = FindAnyObjectByType<MainMenu>();
            if (menu != null) { menu.enabled = false; Destroy(menu.gameObject); }
            LoadingScreen.StartMatch();
        }

        /// <summary>The loading screen is gone here.</summary>
        internal void Loaded()
        {
            if (Hosting) Me.loaded = true;
            else Ask(255, true);
        }
    }
}
