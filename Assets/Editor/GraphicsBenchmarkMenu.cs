using JetWars.Rendering;
using UnityEditor;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>Starts Play mode, runs the graphics benchmark and stops Play mode again.</summary>
    public static class GraphicsBenchmarkMenu
    {
        private const string Pending = "JetWars.BenchmarkPending";

        [MenuItem("JetWars/Measure Graphics (about 80 seconds)")]
        private static void Measure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[JetWars] Benchmark skipped: stop Play mode first.");
                return;
            }
            PlayerSettings.enableFrameTimingStats = true; // needed for GPU times
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Listen()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Meshes/SM_Clouds.asset");
            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Cloud.mat");
            new GameObject("GraphicsBenchmark").AddComponent<GraphicsBenchmark>().Run(mesh, material, EditorApplication.ExitPlaymode);
        }
    }
}
