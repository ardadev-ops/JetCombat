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
        private const float SettleSeconds = 0.5f, MeasureSeconds = 1.2f, WarmUpSeconds = 5f;
        private const int Rounds = 2;

        private sealed class Case
        {
            public string Name;
            public Action Apply;
            public readonly FrameStats Frame = new FrameStats(8192), Cpu = new FrameStats(8192), Render = new FrameStats(8192), Gpu = new FrameStats(8192);
        }

        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private Action<string> _finished;
        private UniversalRenderPipelineAsset _asset;
        private PipelineSwitches _switches;
        private WaterMirror _mirror;
        private FlightHud _hud;
        private TrafficSystem _traffic;
        private float _shadowDistance;
        private Vector3 _cascades;
        private int _sync, _target;
        private bool _changed;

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
            _shadowDistance = _asset.shadowDistance;
            _cascades = _asset.cascade4Split;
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
                    yield return Sample(test);
                }
            }
            Standard();
            Finish(Table(cases));
        }

        private List<Case> Cases()
        {
            CloudSettings high = CloudQuality.For(CloudLevel.High);
            return new List<Case>
            {
                new Case { Name = "Alles an (neu)", Apply = () => { } },
                new Case { Name = "Wie vorher (v0.25)", Apply = () => { Merge(false); WaterMirror.FramesPerPicture = 1; } },
                new Case { Name = "ohne Spiegelung", Apply = () => { if (_mirror != null) _mirror.enabled = false; } },
                new Case { Name = "ohne Schatten", Apply = () => _switches.Shadows = false },
                new Case { Name = "Schatten nur 2400 m", Apply = NearShadows },
                new Case { Name = "ohne Wolken", Apply = () => CloudQuality.Override = new CloudSettings(0, 1f, 1f, 0f, 2) },
                new Case { Name = "ohne Strahlen", Apply = () => CloudQuality.Override = new CloudSettings(high.Steps, high.StepFactor, high.Farthest, high.DetailDistance, high.Downsample) },
                new Case { Name = "ohne SSAO", Apply = () => _switches.Ssao = false },
                new Case { Name = "ohne Anzeigen", Apply = () => { if (_hud != null) _hud.enabled = false; } },
                new Case { Name = "ohne Autos", Apply = () => { if (_traffic != null) _traffic.enabled = false; } },
                new Case { Name = "Auflösung halb", Apply = () => _switches.RenderScale = _switches.OriginalScale * 0.5f },
            };
        }

        private static void Merge(bool on)
        {
            if (ShadowMerge.Current != null) ShadowMerge.Current.On = on;
        }

        private void NearShadows()
        {
            _asset.shadowDistance = 2400f;
            _asset.cascade4Split = new Vector3(0.0133f, 0.1f, 0.4f);
        }

        /// <summary>Everything as in the game.</summary>
        private void Standard()
        {
            _switches.Restore();
            _asset.shadowDistance = _shadowDistance;
            _asset.cascade4Split = _cascades;
            CloudQuality.Override = null;
            WaterMirror.FramesPerPicture = 2;
            Merge(true);
            if (_mirror != null) _mirror.enabled = true;
            if (_hud != null) _hud.enabled = true;
            if (_traffic != null) _traffic.enabled = true;
        }

        private IEnumerator Sample(Case test)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < MeasureSeconds)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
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
            text.AppendLine("Prozessor / Zeichnen / Grafikkarte in ms").AppendLine();
            foreach (Case test in cases)
            {
                float ms = test.Frame.Average;
                text.AppendLine(test.Name + ": " + (ms > 0f ? 1000f / ms : 0f).ToString("0") + " FPS, " + ms.ToString("0.0") + " ms  ("
                    + Number(test.Cpu) + " / " + Number(test.Render) + " / " + Number(test.Gpu) + ")");
            }
            return text.ToString();
        }

        private static string Number(FrameStats stats)
        {
            return stats.Count > 0 ? stats.Average.ToString("0.0") : "-";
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
            _asset.shadowDistance = _shadowDistance;
            _asset.cascade4Split = _cascades;
            CloudQuality.Override = null;
            WaterMirror.FramesPerPicture = 2;
            QualitySettings.vSyncCount = _sync;
            Application.targetFrameRate = _target;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }
}
