using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// Full-screen cover shown while a match is built (every mode) and over a restart or rematch. It hides the original
    /// primitive players and field until the art drivers have dressed them, then fades out and starts play.
    /// Each part can be replaced on its own in Resources/Art/Loading: Background, Logo, BarTrack, BarFill (images) and Tips (text).
    /// A missing image falls back to plain colours or text.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        const string Folder = "Art/Loading/";
        const float MinSeconds = 1.2f, MinRestartSeconds = 0.8f, FadeSeconds = 0.5f, TipSeconds = 3.5f;
        const float GiveUpSeconds = 12f; // then play starts with whatever is ready; undressed players keep their primitives
        const float OthersSeconds = 25f;  // online: how long the host waits for friends with slower computers; they join as they arrive
        const int PaintFrames = 2, WarmFrames = 4;
        static readonly Color Lime = new Color(0.64f, 0.93f, 0.16f);

        enum Step { Cover, Build, Dress, Warm, Fade }
        Step step = Step.Cover;
        LacrosseMatch match;
        bool restart;
        int frames;
        float startedAt, fadeAt, progress, shown;

        BasePlayerFieldPreview players;
        StickFitPreview sticks;
        WoodlandFieldPreview field;

        Camera blank; // keeps the display cleared while no match camera exists
        Texture2D background, logo, barTrack, barFill;
        string[] tips = new string[0];
        int firstTip;
        GUIStyle big, small;

        /// <summary>Covers the screen, then builds the match chosen in PlayerPrefs (mode, size, drill).</summary>
        public static void StartMatch()
        {
            if (FindAnyObjectByType<LoadingScreen>() != null) return;
            new GameObject("LoadingScreen").AddComponent<LoadingScreen>().MakeBlankCamera();
        }

        /// <summary>Covers the screen while the current match starts over.</summary>
        public static void Restart(LacrosseMatch m)
        {
            if (FindAnyObjectByType<LoadingScreen>() != null) return;
            var s = new GameObject("LoadingScreen").AddComponent<LoadingScreen>();
            s.match = m;
            s.restart = true;
            m.Loading = true;
        }

        void Awake()
        {
            startedAt = Time.unscaledTime;
            background = Resources.Load<Texture2D>(Folder + "Background");
            logo = Resources.Load<Texture2D>(Folder + "Logo");
            barTrack = Resources.Load<Texture2D>(Folder + "BarTrack");
            barFill = Resources.Load<Texture2D>(Folder + "BarFill");
            var text = Resources.Load<TextAsset>(Folder + "Tips");
            if (text != null)
            {
                var list = new System.Collections.Generic.List<string>();
                foreach (string raw in text.text.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length > 0 && line[0] != '#') list.Add(line);
                }
                tips = list.ToArray();
            }
            firstTip = tips.Length > 0 ? Random.Range(0, tips.Length) : 0;
        }

        void Update()
        {
            // the match went away under the cover (scene change)
            if (step != Step.Cover && step != Step.Build && match == null) { Destroy(gameObject); return; }
            frames++;
            float age = Time.unscaledTime - startedAt;

            switch (step)
            {
                case Step.Cover: // let the cover reach the screen before the slow frame
                    if (frames > PaintFrames) Next(Step.Build);
                    break;

                case Step.Build:
                    if (restart) { if (match != null) match.RestartGame(); }
                    else
                    {
                        match = new GameObject("LacrosseMatch").AddComponent<LacrosseMatch>();
                        match.Loading = true;
                    }
                    if (blank != null) Destroy(blank.gameObject);
                    players = FindAnyObjectByType<BasePlayerFieldPreview>();
                    sticks = FindAnyObjectByType<StickFitPreview>();
                    field = FindAnyObjectByType<WoodlandFieldPreview>();
                    if (players != null) players.ScanNow();
                    if (sticks != null) sticks.ScanNow();
                    if (field != null) field.ScanNow();
                    progress = 0.15f;
                    Next(Step.Dress);
                    break;

                case Step.Dress:
                    int done = 0, total = 0;
                    if (players != null) players.CountReady(match, ref done, ref total);
                    if (sticks != null) sticks.CountReady(match, ref done, ref total);
                    if (field != null) field.CountReady(match, ref done, ref total);
                    if (match.cam != null && match.cam.Cam != null) done++;
                    total++;
                    progress = 0.15f + 0.7f * done / total;
                    if (done >= total) Next(Step.Warm);
                    else if (age > GiveUpSeconds)
                    {
                        Debug.LogWarning("[Lacrosse] loading: " + (total - done) + " of " + total + " parts were not ready in time; starting with the original models for those.");
                        Next(Step.Warm);
                    }
                    break;

                case Step.Warm: // draw a few frames behind the cover so shaders and shadows are ready too
                    progress = 0.85f + 0.15f * Mathf.Clamp01(frames / (float)WarmFrames);
                    if (frames < WarmFrames || (Compiling && age <= GiveUpSeconds)) break;
                    if (age < (restart ? MinRestartSeconds : MinSeconds) || shown < 0.995f) break;
                    if (!restart && age < OthersSeconds && match.WaitingForOthers) break; // online: start together
                    fadeAt = Time.unscaledTime;
                    Next(Step.Fade);
                    break;

                case Step.Fade:
                    if (Time.unscaledTime - fadeAt < FadeSeconds) break;
                    match.BeginPlay();
                    Destroy(gameObject);
                    break;
            }
            shown = Mathf.MoveTowards(shown, progress, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 2.5f);
        }

        void Next(Step s) { step = s; frames = 0; }

        // The editor compiles shader variants in the background and draws flat cyan until they are done.
        static bool Compiling
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.ShaderUtil.anythingCompiling;
#else
                return false;
#endif
            }
        }

        void MakeBlankCamera()
        {
            blank = new GameObject("LoadingCamera").AddComponent<Camera>();
            blank.transform.SetParent(transform, false);
            blank.clearFlags = CameraClearFlags.SolidColor;
            blank.backgroundColor = Color.black;
            blank.cullingMask = 0;
        }

        void OnDestroy() { if (match != null) match.Loading = false; }

        // ---------------------------------------------------------------- drawing

        void OnGUI()
        {
            GUI.depth = -1000; // above the HUD and menus
            if (Event.current.type != EventType.Repaint) return;
            float alpha = step == Step.Fade ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - fadeAt) / FadeSeconds)) : 1f;
            float w = Screen.width, h = Screen.height;
            var all = new Rect(0f, 0f, w, h);

            Fill(all, new Color(0.05f, 0.11f, 0.07f), alpha);
            if (background != null) Image(all, background, ScaleMode.ScaleAndCrop, alpha);
            DrawLogo(w, h, alpha);

            float panelH = h * 0.2f, y = h - panelH, side = w * 0.08f;
            Fill(new Rect(0f, y, w, panelH), new Color(0.02f, 0.05f, 0.03f, 0.78f), alpha);
            DrawBar(new Rect(side, y + panelH * 0.24f, w - side * 2f, Mathf.Max(6f, h * 0.018f)), alpha);
            DrawTip(new Rect(side, y + panelH * 0.42f, w - side * 2f, panelH * 0.5f), alpha);
        }

        void DrawLogo(float w, float h, float alpha)
        {
            if (logo != null) { Image(new Rect(w * 0.2f, h * 0.12f, w * 0.6f, h * 0.42f), logo, ScaleMode.ScaleToFit, alpha); return; }
            Styles();
            big.fontSize = Mathf.RoundToInt(Mathf.Min(h * 0.17f, w * 0.115f));
            Label(new Rect(0f, h * 0.15f, w, h * 0.2f), "LACROSSE", big, Color.white, alpha);
            Label(new Rect(0f, h * 0.32f, w, h * 0.2f), "ARCADE", big, Lime, alpha);
        }

        void DrawBar(Rect r, float alpha)
        {
            if (barTrack != null) Image(r, barTrack, ScaleMode.StretchToFill, alpha);
            else Fill(r, new Color(1f, 1f, 1f, 0.16f), alpha);
            if (shown <= 0f) return;
            var part = new Rect(r.x, r.y, r.width * shown, r.height);
            if (barFill == null) { Fill(part, Lime, alpha); return; }
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(part, barFill, new Rect(0f, 0f, shown, 1f)); // uncovered, not squashed
            GUI.color = Color.white;
        }

        void DrawTip(Rect r, float alpha)
        {
            if (tips.Length == 0) return;
            Styles();
            small.fontSize = Mathf.RoundToInt(Mathf.Min(Screen.height / 32f, Screen.width / 58f));
            float t = Time.unscaledTime - startedAt;
            string tip = ForDevice(tips[(firstTip + (int)(t / TipSeconds)) % tips.Length]);
            float part = Mathf.Repeat(t, TipSeconds);
            float ease = Mathf.Clamp01(Mathf.Min(part, TipSeconds - part) / 0.25f);
            Label(r, "TIP   " + tip, small, Color.white, alpha * ease);
        }

        /// <summary>A tip is one text for everyone, or "PlayStation || Xbox || keyboard".</summary>
        static string ForDevice(string tip)
        {
            var parts = tip.Split(new[] { "||" }, System.StringSplitOptions.None);
            if (parts.Length < 3) return tip;
            int i = UnityEngine.InputSystem.Gamepad.current == null ? 2 : Controls.IsPlayStation() ? 0 : 1;
            return parts[i].Trim();
        }

        void Styles()
        {
            if (big != null) return;
            big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.BoldAndItalic, wordWrap = false };
            small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
        }

        static void Fill(Rect r, Color c, float alpha)
        {
            c.a *= alpha;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Image(Rect r, Texture2D t, ScaleMode mode, float alpha)
        {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(r, t, mode, true);
            GUI.color = Color.white;
        }

        static void Label(Rect r, string text, GUIStyle s, Color c, float alpha)
        {
            float d = Mathf.Max(2f, s.fontSize * 0.05f);
            s.normal.textColor = new Color(0f, 0f, 0f, 0.6f * alpha);
            s.Draw(new Rect(r.x + d, r.y + d, r.width, r.height), text, false, false, false, false); // no hover colour under the mouse
            c.a *= alpha;
            s.normal.textColor = c;
            s.Draw(r, text, false, false, false, false);
        }
    }
}
