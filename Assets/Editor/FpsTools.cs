using System.IO;
using JetWars.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.EditorTools
{
    /// <summary>Menu entries around the frame rate: find what costs it, and switch the graphics interface on Linux.</summary>
    internal static class FpsTools
    {
        private const string Title = "JetWars", Pending = "JetWars.FpsTestPending", FlightScene = "Assets/Scenes/FlightPrototype.unity";

        [MenuItem("JetWars/FPS-Bremse suchen (etwa 50 Sekunden)")]
        private static void Find()
        {
            if (!Ready()) return;
            if (EditorSceneManager.GetActiveScene().path != FlightScene) EditorSceneManager.OpenScene(FlightScene);
            PlayerSettings.enableFrameTimingStats = true; // needed for the times of the graphics card
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Listen()
        {
            EditorApplication.playModeStateChanged -= OnChanged;
            EditorApplication.playModeStateChanged += OnChanged;
        }

        private static void OnChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            new GameObject("FpsTest").AddComponent<FpsTest>().Run(text =>
            {
                EditorApplication.ExitPlaymode();
                // A window inside Play would stop the frame it was opened in.
                EditorApplication.delayCall += () => EditorUtility.DisplayDialog(Title, text + "\nBitte ein Foto davon schicken.", "OK");
            });
        }

        [MenuItem("JetWars/Vulkan einschalten")]
        private static void UseVulkan()
        {
            Switch(false, "Vulkan");
        }

        [MenuItem("JetWars/Vulkan ausschalten")]
        private static void UseDefault()
        {
            Switch(true, "der normalen Einstellung");
        }

        private static void Switch(bool automatic, string name)
        {
            if (!Ready()) return;
            if (!EditorUtility.DisplayDialog(Title, "Unity startet jetzt neu und läuft danach mit " + name + ".\nDer erste Start kann einige Minuten dauern.", "Neu starten", "Abbrechen")) return;
            if (!automatic) PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore });
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, automatic);
            AssetDatabase.SaveAssets();
            EditorApplication.OpenProject(Directory.GetCurrentDirectory());
        }

        private static bool Ready()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorUtility.DisplayDialog(Title, "Bitte zuerst Play beenden.", "OK");
            return false;
        }
    }
}
