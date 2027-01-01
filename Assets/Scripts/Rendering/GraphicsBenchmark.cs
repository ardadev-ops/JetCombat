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
        private const float SettleSeconds = 0.5f, MeasureSeconds = 1.3f, WarmUpSeconds = 8f;

        private float _flightSeconds = 12f;

        private struct View { public string Name; public Vector3 Position, LookAt; }
        private struct Case { public string Name; public Action Apply; }

        private static readonly View[] Views =
        {
            new View { Name = "stadt", Position = new Vector3(-420f, 420f, -1750f), LookAt = new Vector3(-1900f, 130f, -100f) },
            new View { Name = "gebirge", Position = new Vector3(-3900f, 520f, -1700f), LookAt = new Vector3(-2400f, 60f, -2500f) },
            new View { Name = "wolken", Position = new Vector3(-500f, 2300f, -3300f), LookAt = new Vector3(600f, 2150f, 1500f) },
            new View { Name = "wasser", Position = new Vector3(-1100f, 29f, -1400f), LookAt = new Vector3(-1900f, 60f, -200f) },
            new View { Name = "gegenlicht", Position = new Vector3(1500f, 1500f, -1500f), LookAt = new Vector3(238f, 2140f, -514f) },
        };

        private readonly FrameStats _frame = new FrameStats(8192), _cpu = new FrameStats(8192), _gpu = new FrameStats(8192);
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private readonly StringBuilder _report = new StringBuilder();

        private Mesh _spriteMesh;
        private Material _spriteMaterial;
        private Action _finished;
        private GameObject _sprites;
        private RenderTexture _target;
        private Vector2Int _targetSize;
        private Camera _cam;
        private PipelineSwitches _switches;
        private SkyWeather _weather;
        private Tonemapping _tone;
        private MotionBlur _blur;
        private WaterMirror _mirror;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoRunFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool requested = false;
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "-jw-bench") requested = true;
            if (!requested) return;
            bool done = false;
            // A closed window would end the measurement half way without a word.
            Application.wantsToQuit += () =>
            {
                if (!done) Debug.LogWarning("[JetWars] Benchmark still running, request to quit ignored.");
                return done;
            };
            new GameObject("GraphicsBenchmark").AddComponent<GraphicsBenchmark>().Run(null, null, () =>
            {
                done = true;
                Debug.Log("[JetWars] Benchmark finished.");
                Application.Quit();
            });
        }

        private static int CommandLineInt(string name, int fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name && int.TryParse(args[i + 1], out int value)) return value;
            return fallback;
        }

        /// <summary>spriteMesh and spriteMaterial are the flat clouds to compare with.</summary>
        public void Run(Mesh spriteMesh, Material spriteMaterial, Action finished)
        {
            _spriteMesh = spriteMesh;
            _spriteMaterial = spriteMaterial;
            _finished = finished;
            _report.AppendLine("Ansicht;Fall;Bild ms;CPU ms;GPU ms;FPS;1% low FPS");
            Directory.CreateDirectory(Folder);
            StartCoroutine(MeasureAll());
        }

        private IEnumerator MeasureAll()
        {
            Camera cam = Camera.main;
            int width = CommandLineInt("-jw-rt-width", 0), height = CommandLineInt("-jw-rt-height", 0);
            yield return new WaitForSecondsRealtime(WarmUpSeconds); // loading is over, shaders are compiled
            _weather = FindAnyObjectByType<SkyWeather>();
            if (cam == null || _weather == null)
            {
                Debug.LogError("[JetWars] Benchmark: no camera or weather. Build the scene first.");
                Finish();
                yield break;
            }

            _cam = cam;
            _mirror = FindAnyObjectByType<WaterMirror>();
            PerformanceGuard guard = FindAnyObjectByType<PerformanceGuard>();
            if (guard != null) guard.enabled = false; // it would lower the resolution and spoil the comparison
            _switches = new PipelineSwitches();
            bool temporal = PipelineSwitches.TemporalUpscaling;
            if (width > 0 && height > 0) _targetSize = new Vector2Int(width, height);
            Shown(temporal);
            yield return Sample(4f, null);
            Report("echter_flug", "ohne_regler"); // time runs, settings as in the game
            ChaseCamera chase = cam.GetComponent<ChaseCamera>();
            if (chase != null) chase.enabled = false;
            GraphicsOptions options = FindAnyObjectByType<GraphicsOptions>();
            if (options != null) options.enabled = false;
            foreach (Volume volume in FindObjectsByType<Volume>())
            {
                if (_tone == null) volume.profile.TryGet(out _tone);
                if (_blur == null) volume.profile.TryGet(out _blur);
            }
            int syncBefore = QualitySettings.vSyncCount;
            int targetBefore = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 0;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            cam.fieldOfView = 64f;

            List<Case> cases = Cases();
            int views = Mathf.Clamp(CommandLineInt("-jw-views", Views.Length), 1, Views.Length);
            if (views < Views.Length) _flightSeconds = 6f; // the short run, for comparing two builds
            int first = Mathf.Clamp(CommandLineInt("-jw-first-view", 0), 0, Views.Length - 1);
            for (int i = first; i < Mathf.Min(first + views, Views.Length); i++)
            {
                View view = Views[i];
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
            yield return Sample(_flightSeconds, t =>
            {
                // Climbs from the ground through the cloud layer and back down.
                float climb = 300f + 2300f * Mathf.Sin(t * Mathf.PI);
                Vector3 position = new Vector3(Mathf.Lerp(-2500f, 2500f, t), climb, Mathf.Lerp(-3500f, 2500f, t));
                cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(new Vector3(0.6f, Mathf.Cos(t * Mathf.PI) * 0.5f, 0.75f)));
            });
            Report("flug_durch_wolken", "alles_hoch");

            if (_sprites != null) Destroy(_sprites);
            CloudQuality.Override = null;
            Shown(temporal);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (chase != null) chase.enabled = true;
            if (guard != null) guard.enabled = true;
            if (options != null) options.enabled = true;
            if (_targetSize.x > 0)
            {
                yield return Sample(_flightSeconds, null); // time for the guard to find its level
                yield return Sample(_flightSeconds, null);
                Report("echter_flug", "mit_regler_" + _switches.RenderScale.ToString("0.00"));
                Save("echter_flug");
            }

            Debug.Log("[JetWars] Benchmark, " + cam.pixelWidth + "x" + cam.pixelHeight + "\n" + _report);
            QualitySettings.vSyncCount = syncBefore;
            Application.targetFrameRate = targetBefore;
            if (_target != null)
            {
                cam.targetTexture = null;
                _target.Release();
                Destroy(_target);
            }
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
            List<Case> cases = new List<Case>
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
            // Started from the command line there are no flat clouds to compare; the pipeline is tested instead.
            if (_spriteMesh != null) return cases;
            cases.RemoveAll(test => test.Name.StartsWith("wolken_b") || test.Name == "wolken_mischung" || test.Name == "farben_aces" || test.Name == "ohne_unschaerfe");
            cases.Add(new Case { Name = "ohne_msaa", Apply = () => SetMsaa(1) });
            cases.Add(new Case { Name = "ohne_ssao", Apply = () => _switches.Ssao = false });
            cases.Add(new Case { Name = "ohne_schatten", Apply = () => _switches.Shadows = false });
            foreach (float scale in new[] { 0.5f, 0.6f, 0.7f, 1f })
            {
                float s = scale;
                cases.Add(new Case { Name = "stp_" + (s * 100f).ToString("000"), Apply = () => Temporal(s) });
            }
            CloudSettings noBeams = new CloudSettings(high.Steps, high.StepFactor, high.Farthest, high.DetailDistance, high.Downsample);
            cases.Add(new Case { Name = "stp_060_ohne_strahlen", Apply = () => { Temporal(0.6f); CloudQuality.Override = noBeams; } });
            cases.Add(new Case { Name = "stp_060_ohne_spiegelung", Apply = () => { Temporal(0.6f); if (_mirror != null) _mirror.enabled = false; } });
            cases.Add(new Case { Name = "alles_hoch_nochmal", Apply = () => { } }); // shows how much the machine drifts
            return cases;
        }

        /// <summary>Everything on at the best quality: the state every case starts from.</summary>
        private void Standard()
        {
            CloudQuality.Override = CloudQuality.For(CloudLevel.High);
            WaterMirror.GovernorAllows = true;
            if (_mirror != null) _mirror.enabled = true;
            if (_sprites != null) _sprites.SetActive(false);
            if (!_weather.enabled) _weather.enabled = true;
            if (_blur != null) _blur.active = true;
            if (_tone != null) _tone.mode.value = TonemappingMode.AgX;
            PipelineSwitches.TemporalUpscaling = false;
            _switches.RenderScale = 1f;
            _switches.Ssao = true;
            _switches.Shadows = true;
            SetMsaa(4);
        }

        /// <summary>The settings the player gets.</summary>
        private void Shown(bool temporal)
        {
            _switches.Restore();
            SetMsaa(_switches.OriginalMsaa);
            PipelineSwitches.TemporalUpscaling = temporal;
        }

        private void Temporal(float scale)
        {
            SetMsaa(1); // temporal upscaling replaces it and refuses to run with it
            _switches.RenderScale = scale;
            PipelineSwitches.TemporalUpscaling = true;
        }

        /// <summary>
        /// The picture can be larger than the window. URP takes the sample count of such a target from
        /// the target itself, not from the pipeline asset.
        /// </summary>
        private void SetMsaa(int samples)
        {
            _switches.Msaa = samples;
            if (_targetSize.x <= 0 || (_target != null && _target.antiAliasing == samples)) return;
            RenderTexture old = _target;
            _target = new RenderTexture(_targetSize.x, _targetSize.y, 24, RenderTextureFormat.ARGB32) { antiAliasing = samples };
            _target.Create();
            _cam.targetTexture = _target;
            if (old == null) return;
            old.Release();
            Destroy(old);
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
            _cpu.Clear();
            _gpu.Clear();
            float start = Time.realtimeSinceStartup;
            for (float t = 0f; t < 1f; t = (Time.realtimeSinceStartup - start) / seconds)
            {
                move?.Invoke(t);
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                _frame.Add(Time.unscaledDeltaTime * 1000f);
                if (FrameTimingManager.GetLatestTimings(1, _timing) > 0)
                {
                    // Waiting for the graphics card is not work.
                    _cpu.Add((float)(_timing[0].cpuMainThreadFrameTime - _timing[0].cpuMainThreadPresentWaitTime));
                    if (_timing[0].gpuFrameTime < 1000.0) _gpu.Add((float)_timing[0].gpuFrameTime); // now and then a driver reports nonsense
                }
            }
        }

        private void Report(string view, string name)
        {
            float slow = _frame.Percentile(0.99f);
            float average = _frame.Average;
            _report.AppendLine(view + ";" + name + ";" + average.ToString("0.00") + ";"
                + (_cpu.Count > 0 ? _cpu.Average.ToString("0.00") : "-") + ";"
                + (_gpu.Count > 0 ? _gpu.Average.ToString("0.00") : "-") + ";"
                + (average > 0f ? (1000f / average).ToString("0") : "-") + ";"
                + (slow > 0f ? (1000f / slow).ToString("0") : "-"));
            File.WriteAllText(Folder + "/messung.csv", _report.ToString()); // after every case: a broken run still tells something
        }

        private void Save(string name)
        {
            int width = _target != null ? _target.width : Screen.width, height = _target != null ? _target.height : Screen.height;
            RenderTexture resolved = null;
            if (_target != null)
            {
                resolved = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(_target, resolved);
            }
            RenderTexture.active = resolved;
            Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            RenderTexture.active = null;
            if (resolved != null) RenderTexture.ReleaseTemporary(resolved);
            image.Apply();
            File.WriteAllBytes(Folder + "/" + name + ".png", image.EncodeToPNG());
            Destroy(image);
        }
    }
}
