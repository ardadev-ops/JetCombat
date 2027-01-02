using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using JetWars.Cameras;
using JetWars.UI;
using JetWars.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JetWars.Rendering
{
    /// <summary>
    /// Finds out what costs the frame time: the world stands still over one place and one thing after the
    /// other is switched off, in two rounds. Started by JetWars > FPS-Bremse suchen, not part of the scene.
    /// </summary>
    public sealed class FpsTest : MonoBehaviour
    {
        private const string Report = "Logs/fps-bremse.txt";
        private const float SettleSeconds = 0.5f, MeasureSeconds = 1.5f, WarmUpSeconds = 5f, CompileSeconds = 30f;
        private const float ThrottledMs = 90f; // the Editor slowed down, not the game
        private const int Rounds = 2;

        private sealed class Case
        {
            public string Name;
            public Action Apply;
            public bool Unsure; // shaders were still compiling
            public readonly FrameStats Frame = new FrameStats(8192), Cpu = new FrameStats(8192), Render = new FrameStats(8192), Gpu = new FrameStats(8192);
        }

        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private Action<string> _finished;
        private UniversalRenderPipelineAsset _asset;
        private PipelineSwitches _switches;
        private WaterMirror _mirror;
        private FlightHud _hud;
        private TrafficSystem _traffic;
        private int _sync, _target;
        private bool _changed, _interrupted;
        private string _status;

        /// <summary>"finished" gets the table as text.</summary>
        public void Run(Action<string> finished)
        {
            _finished = finished;
            StartCoroutine(Measure());
        }

        private IEnumerator Measure()
        {
            yield return new WaitForSecondsRealtime(WarmUpSeconds);
            for (float waited = 0f; ShadowMerge.Current != null && !ShadowMerge.Current.Ready && waited < 20f; waited += Time.unscaledDeltaTime) yield return null;
            Camera cam = Camera.main;
            _asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (cam == null || _asset == null)
            {
                Finish("Keine Kamera gefunden. Bitte zuerst die Szene FlightPrototype öffnen.");
                yield break;
            }
            PerformanceGuard guard = FindAnyObjectByType<PerformanceGuard>();
            if (guard != null) guard.enabled = false;
            ChaseCamera chase = cam.GetComponent<ChaseCamera>();
            if (chase != null) chase.enabled = false;
            _mirror = FindAnyObjectByType<WaterMirror>();
            _hud = FindAnyObjectByType<FlightHud>();
            _traffic = FindAnyObjectByType<TrafficSystem>();
            _switches = new PipelineSwitches();
            _sync = QualitySettings.vSyncCount;
            _target = Application.targetFrameRate;
            _changed = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            // Low over the harbour, looking at New York: houses, water and mountains together.
            cam.transform.SetPositionAndRotation(new Vector3(-420f, 190f, -1750f), Quaternion.LookRotation(new Vector3(-1480f, -60f, 1650f)));

            List<Case> cases = Cases();
            for (int round = 0; round < Rounds; round++)
            {
                for (int i = 0; i < cases.Count; i++)
                {
                    // Second round backwards: a machine that warms up does not favour the same case twice.
                    Case test = cases[round == 0 ? i : cases.Count - 1 - i];
                    Standard();
                    test.Apply();
                    yield return new WaitForSecondsRealtime(SettleSeconds);
                    // Switching a feature off needs other shader variants. While the Editor compiles them it leaves
                    // objects out and keeps the processor busy, so the case would be measured wrongly.
                    for (float waited = 0f; Compiling && waited < CompileSeconds; waited += Time.unscaledDeltaTime) yield return null;
                    test.Unsure |= Compiling;
                    yield return Sample(test);
                }
            }
            Standard();
            Finish(Table(cases));
        }

        private List<Case> Cases()
        {
            return new List<Case>
            {
                new Case { Name = "Alles an", Apply = () => { } },
                new Case { Name = "Wie v0.25", Apply = () => { Merge(false); WaterMirror.FramesPerPicture = 1; HudCanvas.Merged = false; TrafficSystem.Lean = false; } },
                new Case { Name = "Anzeigen alt", Apply = () => HudCanvas.Merged = false },
                new Case { Name = "Autos alt", Apply = () => TrafficSystem.Lean = false },
                new Case { Name = "ohne Anzeigen", Apply = () => { if (_hud != null) _hud.enabled = false; } },
                new Case { Name = "ohne Autos", Apply = () => { if (_traffic != null) _traffic.enabled = false; } },
                new Case { Name = "ohne Spiegelung", Apply = () => { if (_mirror != null) _mirror.enabled = false; } },
                new Case { Name = "ohne Schatten", Apply = () => _switches.Shadows = false },
                new Case { Name = "ohne Wolken", Apply = () => CloudQuality.Override = new CloudSettings(0, 1f, 1f, 0f, 2) },
                new Case { Name = "ohne SSAO", Apply = () => _switches.Ssao = false },
                new Case { Name = "Auflösung 60 %", Apply = () => _switches.RenderScale = 0.6f },
                new Case { Name = "Auflösung 80 %", Apply = () => _switches.RenderScale = 0.8f },
                new Case { Name = "Auflösung 100 %", Apply = () => _switches.RenderScale = 1f },
            };
        }

#if UNITY_EDITOR
        private static bool InFront => UnityEditorInternal.InternalEditorUtility.isApplicationActive;
        private static bool Compiling => UnityEditor.ShaderUtil.anythingCompiling;
#else
        private static bool InFront => Application.isFocused;
        private static bool Compiling => false;
#endif

        private static void Merge(bool on)
        {
            if (ShadowMerge.Current != null) ShadowMerge.Current.On = on;
        }

        /// <summary>Everything as in the game.</summary>
        private void Standard()
        {
            _switches.Restore();
            if (ResolutionOption.Current != null) ResolutionOption.Current.Apply();
            CloudQuality.Override = null;
            WaterMirror.FramesPerPicture = 2;
            Merge(true);
            HudCanvas.Merged = true;
            TrafficSystem.Lean = true;
            if (_mirror != null) _mirror.enabled = true;
            if (_hud != null) _hud.enabled = true;
            if (_traffic != null) _traffic.enabled = true;
        }

        private IEnumerator Sample(Case test)
        {
            float measured = 0f;
            while (measured < MeasureSeconds)
            {
                if (!InFront)
                {
                    // In the background Unity slows down to about 10 pictures per second. Wait instead of measuring that.
                    _interrupted = true;
                    _status = "Messung wartet: bitte ins Unity-Fenster klicken";
                    while (!InFront) yield return null;
                    _status = null;
                    yield return new WaitForSecondsRealtime(1f);
                    continue;
                }
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                if (!InFront) continue;
                measured += Time.unscaledDeltaTime;
                test.Frame.Add(Time.unscaledDeltaTime * 1000f);
                if (FrameTimingManager.GetLatestTimings(1, _timing) == 0) continue;
                test.Cpu.Add((float)(_timing[0].cpuMainThreadFrameTime - _timing[0].cpuMainThreadPresentWaitTime));
                test.Render.Add((float)_timing[0].cpuRenderThreadFrameTime);
                if (_timing[0].gpuFrameTime < 1000.0) test.Gpu.Add((float)_timing[0].gpuFrameTime); // now and then a driver reports nonsense
            }
        }

        private string Table(List<Case> cases)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine(SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsDeviceType + ", " + Screen.width + " x " + Screen.height);
            // Unity cuts long texts off in its window, so every line is as short as it can be.
            text.AppendLine("FPS, ms: Bild | Prozessor, Zeichnen, Grafikkarte");
            foreach (Case test in cases)
            {
                // The middle value: one long frame, for example while a shader compiles, must not spoil the case.
                float ms = test.Frame.Percentile(0.5f);
                test.Unsure |= ms > ThrottledMs;
                text.AppendLine(test.Name + (test.Unsure ? " (unsicher)" : "") + ": " + (ms > 0f ? 1000f / ms : 0f).ToString("0") + ", " + ms.ToString("0.0") + " | "
                    + Number(test.Cpu) + ", " + Number(test.Render) + ", " + Number(test.Gpu));
            }
            if (_interrupted) text.AppendLine("Unity war zwischendurch im Hintergrund. Die Messung hat so lange gewartet.");
            return text.ToString();
        }

        private void OnGUI()
        {
            if (_status != null) GUI.Label(new Rect(20f, 20f, 800f, 40f), _status);
        }

        private static string Number(FrameStats stats)
        {
            return stats.Count > 0 ? stats.Percentile(0.5f).ToString("0.0") : "-";
        }

        private void Finish(string text)
        {
            Debug.Log("[JetWars] FPS-Bremse\n" + text);
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Report, text);
            Action<string> finished = _finished;
            Destroy(gameObject);
            finished?.Invoke(text);
        }

        /// <summary>Also runs when Play is stopped half way: the pipeline asset is shared and would keep the test values.</summary>
        private void OnDestroy()
        {
            if (!_changed) return;
            _switches.Restore();
            if (ResolutionOption.Current != null) ResolutionOption.Current.Apply();
            CloudQuality.Override = null;
            WaterMirror.FramesPerPicture = 2;
            HudCanvas.Merged = true;
            TrafficSystem.Lean = true;
            QualitySettings.vSyncCount = _sync;
            Application.targetFrameRate = _target;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }
}
