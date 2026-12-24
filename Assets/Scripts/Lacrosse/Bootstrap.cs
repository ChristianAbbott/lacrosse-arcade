using UnityEngine;
using UnityEngine.SceneManagement;

namespace Crosse
{
    /// <summary>
    /// The game builds itself at runtime inside the scene named "Lacrosse".
    /// (Create that scene with the menu: Lacrosse > Open Game Scene And Play.)
    /// </summary>
    public static class Bootstrap
    {
        public const string SceneName = "Lacrosse";
        public const string MenuPref = "LacrosseShowMenu"; // 1 = start at the main menu (default); 0 = skip it for the next load only

        // Runs before the first scene loads, so the input event limit is lifted before a busy controller can overflow it.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void TuneInput()
        {
            // AfterSceneLoad below only fires once at startup; listen to every scene load so a reload (back to menu, team size) rebuilds the game.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            try
            {
                var st = UnityEngine.InputSystem.InputSystem.settings;
                if (st == null) return;
                st.maxEventBytesPerUpdate = 0; // 0 = no limit
                var q = st.GetType().GetProperty("maxQueuedEventsPerUpdate");
                if (q != null && q.CanWrite) q.SetValue(st, 0);
            }
            catch (System.Exception e) { Debug.LogWarning("[Lacrosse] input tuning: " + e.Message); }
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Init(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (SceneManager.GetActiveScene().name != SceneName) return;
            if (Object.FindAnyObjectByType<LacrosseMatch>() != null || Object.FindAnyObjectByType<MainMenu>() != null
                || Object.FindAnyObjectByType<LoadingScreen>() != null) return; // a match is already on its way
            if (PlayerPrefs.GetInt(MenuPref, 1) == 1) { new GameObject("MainMenu").AddComponent<MainMenu>(); return; }
            // "Skip the menu" is used once, so closing the game mid-match still opens the main menu next time.
            PlayerPrefs.SetInt(MenuPref, 1);
            LoadingScreen.StartMatch();
        }
    }
}
