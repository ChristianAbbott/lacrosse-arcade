using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Crosse.EditorTools
{
    public static class LacrosseMenu
    {
        const string ScenePath = "Assets/Scenes/Lacrosse.unity";

        [MenuItem("Lacrosse/Practice Field - Open And Play")]
        static void OpenPractice()
        {
            PlayerPrefs.SetInt(LacrosseMatch.PracticePref, 1);
            PlayerPrefs.SetInt(Bootstrap.MenuPref, 0); // skip the menu
            OpenAndPlay();
        }

        [MenuItem("Lacrosse/Open Game Scene And Play (Main Menu)")]
        static void OpenMatch()
        {
            PlayerPrefs.SetInt(Bootstrap.MenuPref, 1); // main menu
            OpenAndPlay();
        }

        [MenuItem("Lacrosse/Team Size/3v3")] static void S3() { PlayerPrefs.SetInt(LacrosseMatch.SizePref, 3); }
        [MenuItem("Lacrosse/Team Size/4v4")] static void S4() { PlayerPrefs.SetInt(LacrosseMatch.SizePref, 4); }
        [MenuItem("Lacrosse/Team Size/5v5")] static void S5() { PlayerPrefs.SetInt(LacrosseMatch.SizePref, 5); }
        [MenuItem("Lacrosse/Team Size/6v6")] static void S6() { PlayerPrefs.SetInt(LacrosseMatch.SizePref, 6); }

        static void OpenAndPlay()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AddToBuild();
                AssetDatabase.Refresh();
            }
            else
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Lacrosse/Create Game Scene Only")]
        static void CreateOnly()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();
            AssetDatabase.Refresh();
        }

        static void AddToBuild()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath))
                list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
