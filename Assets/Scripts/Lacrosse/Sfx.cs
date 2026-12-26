using System.Collections.Generic;
using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Every sound in the game. The clips are in Resources/Sounds; the recipes they were made from are in ArtSource/Sounds.
    /// Play: something that happens in the match (an online host passes it on to the guests).
    /// Local: only on this computer (menus, footsteps, the crowd's murmur).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Sfx
    {
        const string Folder = "Sounds/";
        public static AudioClip Whistle, Foul, Horn, Buzzer;                       // Foul: penalties and broken rules; Whistle: everything else
        public static AudioClip Pass, Shot, Catch, Scoop, Net, Post, Bounce, Oops;
        public static AudioClip Crack, Tap, Ding, Hit, Grunt, Knockdown, StickDrop, Keeper, Dodge;
        public static AudioClip Ooh, Cheer, Murmur, Music, MenuMove, MenuPick;
        static AudioClip[] steps, sprints;

        /// <summary>What a host sends a guest, by its place in this list. Changing it means a new NetGame.Version.</summary>
        internal static AudioClip[] Shared { get; private set; }

        static AudioSource src;

        public static void Init()
        {
            if (Whistle == null) Load();
            if (src != null) return;
            var go = new GameObject("Sound"); // its own object, so a menu click is not cut off when the menu goes
            Object.DontDestroyOnLoad(go);
            src = Source(go);
        }

        static void Load()
        {
            Whistle = Clip("Whistle"); Foul = Clip("PenaltyWhistle"); Horn = Clip("Horn"); Buzzer = Clip("Buzzer");
            Pass = Clip("Pass"); Shot = Clip("Shot"); Catch = Clip("Catch"); Scoop = Clip("Scoop");
            Net = Clip("Net"); Post = Clip("Post"); Bounce = Clip("Bounce"); Oops = Clip("Oops");
            Crack = Clip("StickCheck"); Tap = Clip("LightCheck"); Ding = Clip("GoodCheck"); Hit = Clip("BodyHit"); Grunt = Clip("Grunt");
            Knockdown = Clip("Knockdown"); StickDrop = Clip("StickDrop"); Keeper = Clip("Keeper"); Dodge = Clip("Dodge");
            Ooh = Clip("CrowdOoh"); Cheer = Clip("CrowdCheer"); Murmur = Clip("CrowdMurmur");
            Music = Clip("MenuMusic"); MenuMove = Clip("MenuMove"); MenuPick = Clip("MenuPick");
            steps = new[] { Clip("Step1"), Clip("Step2"), Clip("Step3"), Clip("Step4") };
            sprints = new[] { Clip("Sprint1"), Clip("Sprint2"), Clip("Sprint3"), Clip("Sprint4") };
            Shared = new[] { Whistle, Foul, Horn, Buzzer, Pass, Shot, Catch, Scoop, Net, Post, Bounce, Oops, Crack, Tap, Ding, Hit, Grunt, Knockdown,
                             StickDrop, Keeper, Dodge, Ooh, Cheer };
        }

        static AudioClip Clip(string name)
        {
            var c = Resources.Load<AudioClip>(Folder + name);
            if (c == null) Debug.LogWarning("[Lacrosse] no sound: " + name);
            else c.LoadAudioData(); // now, or the first one of each comes late
            return c;
        }

        static AudioSource Source(GameObject host)
        {
            var s = host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        /// <summary>Told about every sound of the match (an online host passes them on).</summary>
        internal static System.Action<AudioClip, float> Heard;

        public static void Play(AudioClip c, float volume = 1f)
        {
            if (c != null && Heard != null) Heard(c, volume);
            Local(c, volume);
        }

        internal static void Local(AudioClip c, float volume = 1f)
        {
            if (src != null && c != null) src.PlayOneShot(c, volume);
        }

        /// <summary>One foot landing on the grass.</summary>
        internal static void Step(bool sprinting, float volume)
        {
            if (steps == null) return;
            var from = sprinting ? sprints : steps;
            Local(from[Random.Range(0, from.Length)], volume);
        }

        /// <summary>A sound that goes round and round for as long as its host is there.</summary>
        internal static void Loop(GameObject host, AudioClip c, float volume = 1f)
        {
            if (c == null) return;
            var s = Source(host);
            s.clip = c;
            s.loop = true;
            s.volume = volume;
            s.Play();
        }
    }
}
