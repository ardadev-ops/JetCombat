using JetWars.Rendering;
using UnityEditor;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>Starts Play mode, runs the graphics benchmark and stops Play mode again.</summary>
    public static class GraphicsBenchmarkMenu
    {
        private const string Pending = "JetWars.BenchmarkPending";
        private const int GraphicsRun = 1, ExplosionRun = 2;

        [MenuItem("JetWars/Measure Graphics (about 80 seconds)")]
        private static void MeasureGraphics()
        {
            Measure(GraphicsRun);
        }

        [MenuItem("JetWars/Measure Explosions (about 50 seconds)")]
        private static void MeasureExplosions()
        {
            Measure(ExplosionRun);
        }

        private static void Measure(int run)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[JetWars] Benchmark skipped: stop Play mode first.");
                return;
            }
            PlayerSettings.enableFrameTimingStats = true; // needed for GPU times
            SessionState.SetInt(Pending, run);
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
            if (change != PlayModeStateChange.EnteredPlayMode || SessionState.GetInt(Pending, 0) == 0) return;
            int run = SessionState.GetInt(Pending, 0);
            SessionState.EraseInt(Pending);
            if (run == ExplosionRun)
            {
                new GameObject("ExplosionBenchmark").AddComponent<ExplosionBenchmark>().Run(EditorApplication.ExitPlaymode);
                return;
            }
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Meshes/SM_Clouds.asset");
            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Cloud.mat");
            new GameObject("GraphicsBenchmark").AddComponent<GraphicsBenchmark>().Run(mesh, material, EditorApplication.ExitPlaymode);
        }
    }
}
