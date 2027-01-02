using System.Collections;
using JetWars.Rendering;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetWars.World
{
    /// <summary>
    /// Holds the 200 FPS budget: adapts render scale (with temporal upscaling) and then quality
    /// tiers when the frame is too slow, and restores them after sustained headroom. Also writes
    /// measured frame rates to the log, names the likely cause of hitches, and F12 saves a
    /// screenshot including the HUD.
    /// </summary>
    public sealed class PerformanceGuard : MonoBehaviour
    {
        [SerializeField] private float targetFps = 200f;
        [SerializeField, Range(0.35f, 1f)] private float minScale = 0.45f;

        private const float LogInterval = 20f;
        private const float WindowSeconds = 0.75f;
        private const int MaxSamples = 8192;

        private readonly float[] _samples = new float[MaxSamples];
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private PipelineSwitches _switches;
        private QualityLadder _ladder;
        private float _ceiling; // the player's choice (F7)
        private int _count;
        private float _logTime;
        private float _stepTime;
        private int _stepFrames;
        private float _gpuMs;
        private int _timings;
        private float _startTime;
        private int _collections;
        private bool _started;

        private const float WarmUpSeconds = 3f;
        private const float HitchSeconds = 0.05f;
        private const int MaxHitchLogs = 40;
        private int _hitchesLogged;

        // Engine work that typically causes a single long frame.
        private static readonly string[] SuspectNames = { "Shader.CreateGPUProgram", "CreateGraphicsPipelineImpl", "GC.Collect", "FixedUpdate.PhysicsFixedUpdate", "Loading.UpdatePreloading" };
        private readonly ProfilerRecorder[] _suspects = new ProfilerRecorder[SuspectNames.Length];
        private ProfilerRecorder _allocated;

        private void OnEnable()
        {
            _switches = new PipelineSwitches();
            _ceiling = ResolutionOption.Chosen;
            _ladder = new QualityLadder(_ceiling);
            _startTime = Time.unscaledTime;
            _started = false;
            _hitchesLogged = 0;
            for (int i = 0; i < _suspects.Length; i++)
            {
                _suspects[i] = new ProfilerRecorder(SuspectNames[i], 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame);
                _suspects[i].Start();
            }
            _allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        private void OnDisable()
        {
            _switches.Restore(); // the pipeline is a shared asset; leave it as it was
            for (int i = 0; i < _suspects.Length; i++) _suspects[i].Dispose();
            _allocated.Dispose();
        }

        private void Update()
        {
            float frame = Time.unscaledDeltaTime;
            if (frame <= 0f) return;
            FrameTimingManager.CaptureFrameTimings();
            // Zero means the graphics card has not reported back yet. Now and then a driver reports nonsense.
            if (FrameTimingManager.GetLatestTimings(1, _timing) > 0 && _timing[0].gpuFrameTime > 0.0 && _timing[0].gpuFrameTime < 1000.0)
            {
                _gpuMs += (float)_timing[0].gpuFrameTime;
                _timings++;
            }
            if (!_started)
            {
                // Loading the scene is not gameplay; it would hide the real numbers.
                _collections = System.GC.CollectionCount(0);
                if (Time.unscaledTime - _startTime < WarmUpSeconds)
                {
                    if (frame > HitchSeconds) LogHitch(frame, "while starting");
                    return;
                }
                _started = true;
            }
            if (frame > HitchSeconds && frame <= 1f) LogHitch(frame, "in flight");
            _collections = System.GC.CollectionCount(0);
            // Pauses (window switched away, breakpoints) are not performance; hitches are.
            if (frame > 1f) return;
            if (_count < MaxSamples) _samples[_count++] = frame;

            _logTime += frame;
            if (_logTime >= LogInterval) WriteLog();

            _stepTime += frame;
            _stepFrames++;
            // In the Editor its own windows cost most of the time. A worse picture would not buy speed there,
            // and the changes could end up saved in the pipeline asset.
            if (!Application.isEditor && _stepTime >= WindowSeconds)
            {
                float ms = _stepTime * 1000f / _stepFrames;
                if (!Mathf.Approximately(_ceiling, ResolutionOption.Chosen))
                {
                    _ceiling = ResolutionOption.Chosen;
                    _ladder = new QualityLadder(_ceiling);
                }
                QualityDecision decision = _ladder.Decide(ms, _timings > 0 ? _gpuMs / _timings : 0f, 1000f / targetFps,
                    minScale, _ceiling, GraphicsOptions.CloudCeiling, GraphicsOptions.MotionBlurAllowed);
                Apply(decision);
                _stepTime = 0f;
                _stepFrames = 0;
                _gpuMs = 0f;
                _timings = 0;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f12Key.wasPressedThisFrame) StartCoroutine(SaveScreenshot());
        }

        private void Apply(QualityDecision decision)
        {
            _switches.RenderScale = decision.RenderScale;
            _switches.Ssao = decision.Ssao;
            _switches.Shadows = decision.Shadows;
            CloudQuality.Level = decision.Clouds;
            GraphicsOptions.GovernorBlur = decision.MotionBlur;
            WaterMirror.GovernorAllows = decision.Mirror;
        }

        private static IEnumerator SaveScreenshot()
        {
            yield return new WaitForEndOfFrame(); // after the HUD has been drawn
            Texture2D image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, Screen.width, Screen.height), 0, 0);
            image.Apply();
            System.IO.Directory.CreateDirectory("Logs/DesignShots");
            string path = "Logs/DesignShots/play_" + System.DateTime.Now.ToString("HHmmss") + ".png";
            System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
            Destroy(image);
            Debug.Log("[JetWars] Screenshot: " + path);
        }

        /// <summary>The recorders hold the previous frame, which is the one deltaTime describes.</summary>
        private void LogHitch(float frame, string phase)
        {
            if (_hitchesLogged++ >= MaxHitchLogs) return; // a slow machine must not flood the log
            string message = "[JetWars] Hitch " + phase + ": " + (frame * 1000f).ToString("0") + " ms after "
                + (Time.unscaledTime - _startTime).ToString("0.0") + " s, garbage collections "
                + (System.GC.CollectionCount(0) - _collections) + ", allocated " + (_allocated.Valid ? _allocated.LastValue / 1024 : -1) + " KB";
            for (int i = 0; i < _suspects.Length; i++)
            {
                if (_suspects[i].Valid && _suspects[i].LastValue > 1000000) message += ", " + SuspectNames[i] + " " + _suspects[i].LastValue / 1000000 + " ms";
            }
            Debug.Log(message);
        }

        private void WriteLog()
        {
            System.Array.Sort(_samples, 0, _count);
            float sum = 0f;
            for (int i = 0; i < _count; i++) sum += _samples[i];
            float slow = _samples[Mathf.Clamp((int)(_count * 0.99f), 0, _count - 1)];
            Vector3 p = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            Debug.Log("[JetWars] FPS average " + (_count / sum).ToString("0") + ", 1% low " + (1f / slow).ToString("0")
                + ", worst frame " + (_samples[_count - 1] * 1000f).ToString("0") + " ms, render scale "
                + _switches.RenderScale.ToString("0.00") + ", tier " + _ladder.Tier
                + ", cloud " + CloudQuality.Level + ", garbage per frame " + (_allocated.Valid ? _allocated.LastValue / 1024 : -1) + " KB, at " + p.ToString("0"));
            _count = 0;
            _logTime = 0f;
        }
    }
}
