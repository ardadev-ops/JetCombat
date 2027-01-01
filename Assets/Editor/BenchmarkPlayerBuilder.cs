using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Builds a release-like Linux player for repeatable frame-time measurements outside the Editor.
    /// Started with -executeMethod JetWars.EditorTools.BenchmarkPlayerBuilder.Build.
    /// </summary>
    public static class BenchmarkPlayerBuilder
    {
        public static void Build()
        {
            string path = "/tmp/opencode/jwbench";
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-jw-build-path") path = args[i + 1];

            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Directory.CreateDirectory(path);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/FlightPrototype.unity" },
                locationPathName = Path.Combine(path, "JetWarsBench.x86_64"),
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("[JetWars] Benchmark player build failed: " + report.summary.result);
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("[JetWars] Benchmark player built: " + options.locationPathName);
            EditorApplication.Exit(0);
        }
    }
}
