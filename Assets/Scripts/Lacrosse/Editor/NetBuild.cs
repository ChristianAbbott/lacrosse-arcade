using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Crosse.EditorTools
{
    /// <summary>Makes the Windows build that is sent to friends. Also runs from the command line (-executeMethod Crosse.EditorTools.NetBuild.FromCommandLine).</summary>
    public static class NetBuild
    {
        const string Folder = "Builds/LacrosseArcade";
        const string GameName = "Lacrosse Arcade"; // the project itself keeps its old product name, so nobody's saved settings move

        [MenuItem("Lacrosse/Build For Friends (Windows)")]
        static void FromMenu()
        {
            if (Run()) EditorUtility.RevealInFinder(Folder);
        }

        public static void FromCommandLine() { EditorApplication.Exit(Run() ? 0 : 1); }

        const string Materials = "Assets/Resources/BuildShaders";

        /// <summary>
        /// The game finds its shader by name while it runs, which a build doesn't see, so it would leave it out.
        /// These two materials, never shown, keep the kinds that Mats makes in the build.
        /// </summary>
        static void KeepShaders()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(Materials + "/Lit.mat") != null) return;
            Directory.CreateDirectory(Materials);
            AssetDatabase.Refresh();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            AssetDatabase.CreateAsset(new Material(lit), Materials + "/Lit.mat");
            var net = new Material(lit) { renderQueue = 2450 };
            net.SetFloat("_AlphaClip", 1f);
            net.EnableKeyword("_ALPHATEST_ON");
            net.SetFloat("_Cull", 0f);
            AssetDatabase.CreateAsset(net, Materials + "/LitCutout.mat");
            AssetDatabase.SaveAssets();
        }

        /// <summary>Does nothing but open and close the project (imports and compiles it).</summary>
        public static void ImportOnly() { EditorApplication.Exit(0); }

        static bool Run()
        {
            KeepShaders();
            bool test = System.Environment.GetEnvironmentVariable("LACROSSE_NET_TEST") == "1"; // several copies that play by themselves
            string folder = test ? "Builds/NetTest" : Folder;
            string name = PlayerSettings.productName;
            bool background = PlayerSettings.runInBackground;
            FullScreenMode screen = PlayerSettings.fullScreenMode;
            bool resize = PlayerSettings.resizableWindow;
            try
            {
                PlayerSettings.productName = test ? "LacrosseNetTest" : GameName;
                PlayerSettings.runInBackground = true; // a host who looks away must not freeze the game for everyone
                PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
                PlayerSettings.resizableWindow = true;
                Directory.CreateDirectory(folder);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/Lacrosse.unity" },
                    locationPathName = folder + "/LacrosseArcade.exe",
                    extraScriptingDefines = test ? new[] { "LACROSSE_NET_TEST" } : new string[0],
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
                Debug.Log("[Lacrosse] build: " + report.summary.result + ", " + report.summary.totalSize / 1048576 + " MB, " + report.summary.totalTime);
                return report.summary.result == BuildResult.Succeeded;
            }
            finally
            {
                PlayerSettings.productName = name;
                PlayerSettings.runInBackground = background;
                PlayerSettings.fullScreenMode = screen;
                PlayerSettings.resizableWindow = resize;
            }
        }
    }
}
