#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Crosse.EditorTools
{
    /// <summary>
    /// The Editor only passes gamepad input to the game while the Game view has focus (that is why clicking in it "fixed" the
    /// trigger). This makes the Input System deliver all devices to the Game view, and focuses the Game view when Play starts.
    /// </summary>
    [InitializeOnLoad]
    public static class InputFocusFix
    {
        static InputFocusFix()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.delayCall += EnsureSettingsAsset;
        }

        const string AssetPath = "Assets/Settings/LacrosseInputSettings.asset";

        /// <summary>
        /// Saves the tweaks in a real Input Settings asset (and makes it the project's), so they are already active on the very
        /// first input update of every Play session instead of being applied a moment too late.
        /// </summary>
        static void EnsureSettingsAsset()
        {
            try
            {
                var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputSettings>(AssetPath);
                if (existing != null) return;
                if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
                var s = ScriptableObject.CreateInstance<UnityEngine.InputSystem.InputSettings>();
                s.maxEventBytesPerUpdate = 0;
                SetEnum(s, "editorInputBehaviorInPlayMode", "AllDeviceInputAlwaysGoesToGameView");
                SetEnum(s, "backgroundBehavior", "IgnoreFocus");
                SetInt(s, "maxQueuedEventsPerUpdate", 0);
                AssetDatabase.CreateAsset(s, AssetPath);
                AssetDatabase.SaveAssets();
                EditorBuildSettings.AddConfigObject("com.unity.input.settings", s, true);
                UnityEngine.InputSystem.InputSystem.settings = s;
                Debug.Log("[Lacrosse] Created " + AssetPath + " (input event limit removed).");
            }
            catch (System.Exception e) { Debug.LogWarning("[Lacrosse] could not create input settings asset: " + e.Message); }
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            try
            {
                var settings = UnityEngine.InputSystem.InputSystem.settings;
                SetEnum(settings, "editorInputBehaviorInPlayMode", "AllDeviceInputAlwaysGoesToGameView");
                SetEnum(settings, "backgroundBehavior", "IgnoreFocus");
                SetInt(settings, "maxEventBytesPerUpdate", 0); // 0 = no limit, so a busy controller never gets events discarded
                SetInt(settings, "maxQueuedEventsPerUpdate", 0);
            }
            catch (System.Exception e) { Debug.LogWarning("[Lacrosse] input focus settings: " + e.Message); }

            try
            {
                var t = System.Type.GetType("UnityEditor.GameView,UnityEditor");
                if (t != null) EditorWindow.FocusWindowIfItsOpen(t);
            }
            catch (System.Exception) { }
        }

        static void SetInt(object target, string property, int value)
        {
            if (target == null) return;
            var p = target.GetType().GetProperty(property);
            if (p == null || !p.CanWrite) return;
            p.SetValue(target, value);
        }

        static void SetEnum(object target, string property, string value)
        {
            if (target == null) return;
            var p = target.GetType().GetProperty(property);
            if (p == null || !p.CanWrite) return;
            p.SetValue(target, System.Enum.Parse(p.PropertyType, value));
        }
    }
}
#endif
