using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using JetWars.Cameras;
using JetWars.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JetWars.Rendering
{
    /// <summary>
    /// Measures what each graphics step costs: same viewpoints, one thing changed at a time, render
    /// scale 1. The world stands still meanwhile. Writes a table and one picture per case to
    /// Logs/DesignShots/benchmark. Started by JetWars > Measure Graphics, not part of the scene.
    /// </summary>
    public sealed class GraphicsBenchmark : MonoBehaviour
    {
        private const string Folder = "Logs/DesignShots/benchmark";
        private const float SettleSeconds = 0.5f, MeasureSeconds = 1.3f, FlightSeconds = 12f;

        private struct View { public string Name; public Vector3 Position, LookAt; }
        private struct Case { public string Name; public Action Apply; }

        private static readonly View[] Views =
        {
            new View { Name = "stadt", Position = new Vector3(-420f, 420f, -1750f), LookAt = new Vector3(-1900f, 130f, -100f) },
            new View { Name = "gebirge", Position = new Vector3(-3900f, 520f, -1700f), LookAt = new Vector3(-2400f, 60f, -2500f) },
            new View { Name = "wolken", Position = new Vector3(-500f, 2300f, -3300f), LookAt = new Vector3(600f, 2150f, 1500f) },
            new View { Name = "gegenlicht", Position = new Vector3(1500f, 1500f, -1500f), LookAt = new Vector3(238f, 2140f, -514f) },
        };

        private readonly FrameStats _frame = new FrameStats(8192), _gpu = new FrameStats(8192);
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private readonly StringBuilder _report = new StringBuilder();

        private Mesh _spriteMesh;
        private Material _spriteMaterial;
        private Action _finished;
        private GameObject _sprites;
        private SkyWeather _weather;
        private Tonemapping _tone;
        private MotionBlur _blur;

        /// <summary>spriteMesh and spriteMaterial are the flat clouds to compare with.</summary>
        public void Run(Mesh spriteMesh, Material spriteMaterial, Action finished)
        {
            _spriteMesh = spriteMesh;
            _spriteMaterial = spriteMaterial;
            _finished = finished;
            StartCoroutine(MeasureAll());
        }

        private IEnumerator MeasureAll()
        {
            yield return new WaitForSecondsRealtime(4f); // loading is over, shaders are compiled
            Camera cam = Camera.main;
            _weather = FindAnyObjectByType<SkyWeather>();
            if (cam == null || _weather == null)
            {
                Debug.LogError("[JetWars] Benchmark: no camera or weather. Build the scene first.");
                Finish();
                yield break;
            }

            ChaseCamera chase = cam.GetComponent<ChaseCamera>();
            if (chase != null) chase.enabled = false;
            PerformanceGuard guard = FindAnyObjectByType<PerformanceGuard>();
            if (guard != null) guard.enabled = false; // it would lower the resolution and spoil the comparison
            GraphicsOptions options = FindAnyObjectByType<GraphicsOptions>();
            if (options != null) options.enabled = false;
            foreach (Volume volume in FindObjectsByType<Volume>())
            {
                volume.profile.TryGet(out _tone);
                volume.profile.TryGet(out _blur);
            }
            UniversalRenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float scaleBefore = pipeline != null ? pipeline.renderScale : 1f;
            int syncBefore = QualitySettings.vSyncCount;
            if (pipeline != null) pipeline.renderScale = 1f;
            QualitySettings.vSyncCount = 0;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            cam.fieldOfView = 64f;
            Directory.CreateDirectory(Folder);

            _report.AppendLine("Ansicht;Fall;Bild ms;GPU ms;1% low FPS");
            List<Case> cases = Cases();
            foreach (View view in Views)
            {
                cam.transform.SetPositionAndRotation(view.Position, Quaternion.LookRotation(view.LookAt - view.Position));
                foreach (Case test in cases)
                {
                    Standard();
                    test.Apply();
                    yield return new WaitForSecondsRealtime(SettleSeconds);
                    yield return Sample(MeasureSeconds, null);
                    Report(view.Name, test.Name);
                    yield return new WaitForEndOfFrame();
                    Save(view.Name + "_" + test.Name);
                }
            }

            Standard();
            yield return Sample(FlightSeconds, t =>
            {
                // Climbs from the ground through the cloud layer and back down.
                float height = 300f + 2300f * Mathf.Sin(t * Mathf.PI);
                Vector3 position = new Vector3(Mathf.Lerp(-2500f, 2500f, t), height, Mathf.Lerp(-3500f, 2500f, t));
                cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(new Vector3(0.6f, Mathf.Cos(t * Mathf.PI) * 0.5f, 0.75f)));
            });
            Report("flug_durch_wolken", "alles_hoch");

            File.WriteAllText(Folder + "/messung.csv", _report.ToString());
            Debug.Log("[JetWars] Benchmark at render scale 1.00, " + Screen.width + "x" + Screen.height + "\n" + _report);

            Standard();
            if (_sprites != null) Destroy(_sprites);
            CloudQuality.Override = null;
            if (pipeline != null) pipeline.renderScale = scaleBefore;
            QualitySettings.vSyncCount = syncBefore;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (chase != null) chase.enabled = true;
            if (guard != null) guard.enabled = true;
            if (options != null) options.enabled = true;
            Finish();
        }

        private void Finish()
        {
            _finished?.Invoke();
            Destroy(gameObject);
        }

        private List<Case> Cases()
        {
            CloudSettings none = new CloudSettings(0, 1f, 1f, 0f, 2), high = CloudQuality.For(CloudLevel.High);
            CloudSettings near = new CloudSettings(high.Steps, high.StepFactor, 6000f, 6000f, high.Downsample);
            return new List<Case>
            {
                new Case { Name = "alles_hoch", Apply = () => { } },
                new Case { Name = "wolken_mittel", Apply = () => CloudQuality.Override = CloudQuality.For(CloudLevel.Medium) },
                new Case { Name = "wolken_niedrig", Apply = () => CloudQuality.Override = CloudQuality.For(CloudLevel.Low) },
                new Case { Name = "wolken_billboards", Apply = () => { CloudQuality.Override = none; Sprites(30f, 350f); } },
                new Case { Name = "wolken_mischung", Apply = () => { CloudQuality.Override = near; Sprites(3700f, 6000f); } },
                new Case { Name = "ohne_wolken", Apply = () => CloudQuality.Override = none },
                new Case { Name = "ohne_wolken_und_dunst", Apply = () => _weather.enabled = false },
                new Case { Name = "ohne_unschaerfe", Apply = () => { if (_blur != null) _blur.active = false; } },
                new Case { Name = "farben_aces", Apply = () => { if (_tone != null) _tone.mode.value = TonemappingMode.ACES; } },
            };
        }

        /// <summary>Everything on at the best quality: the state every case starts from.</summary>
        private void Standard()
        {
            CloudQuality.Override = CloudQuality.For(CloudLevel.High);
            if (_sprites != null) _sprites.SetActive(false);
            if (!_weather.enabled) _weather.enabled = true;
            if (_blur != null) _blur.active = true;
            if (_tone != null) _tone.mode.value = TonemappingMode.AgX;
        }

        private void Sprites(float fadeNear, float fadeFar)
        {
            if (_spriteMesh == null || _spriteMaterial == null) return;
            if (_sprites == null)
            {
                _sprites = new GameObject("BenchmarkClouds");
                _sprites.AddComponent<MeshFilter>().sharedMesh = _spriteMesh;
                _sprites.AddComponent<MeshRenderer>().material = _spriteMaterial;
            }
            _sprites.SetActive(true);
            Material material = _sprites.GetComponent<MeshRenderer>().material;
            material.SetFloat("_FadeNear", fadeNear);
            material.SetFloat("_FadeFar", fadeFar);
        }

        private IEnumerator Sample(float seconds, Action<float> move)
        {
            _frame.Clear();
            _gpu.Clear();
            float start = Time.realtimeSinceStartup;
            for (float t = 0f; t < 1f; t = (Time.realtimeSinceStartup - start) / seconds)
            {
                move?.Invoke(t);
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                _frame.Add(Time.unscaledDeltaTime * 1000f);
                if (FrameTimingManager.GetLatestTimings(1, _timing) > 0) _gpu.Add((float)_timing[0].gpuFrameTime);
            }
        }

        private void Report(string view, string name)
        {
            float slow = _frame.Percentile(0.99f);
            _report.AppendLine(view + ";" + name + ";" + _frame.Average.ToString("0.00") + ";"
                + (_gpu.Count > 0 ? _gpu.Average.ToString("0.00") : "-") + ";" + (slow > 0f ? (1000f / slow).ToString("0") : "-"));
        }

        private static void Save(string name)
        {
            Texture2D image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, Screen.width, Screen.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Folder + "/" + name + ".png", image.EncodeToPNG());
            Destroy(image);
        }
    }
}
