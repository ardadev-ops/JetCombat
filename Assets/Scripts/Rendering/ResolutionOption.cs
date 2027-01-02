using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JetWars.Rendering
{
    /// <summary>
    /// How sharp the picture is: F7 switches between 100, 80 and 60 % of the resolution, remembered for the next start.
    /// Temporal upscaling stays on at 100 % as well and smooths the edges. In a built game the choice is the upper
    /// limit for PerformanceGuard, in the Editor it is used as it is.
    /// </summary>
    public sealed class ResolutionOption : MonoBehaviour
    {
        private const string Key = "JetWars.RenderPercent";
        private static readonly int[] Steps = { 100, 80, 60 };
        private static int _percent;

        private UniversalRenderPipelineAsset _asset;
        private float _before;

        public static ResolutionOption Current { get; private set; }

        /// <summary>The player's choice, 0.6 to 1.</summary>
        public static float Chosen
        {
            get
            {
                if (_percent == 0) _percent = Mathf.Clamp(PlayerPrefs.GetInt(Key, Steps[0]), 60, 100);
                return _percent / 100f;
            }
        }

        /// <summary>What is drawn right now, in percent.</summary>
        public static int ShownPercent =>
            Mathf.RoundToInt((GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset ? asset.renderScale : 1f) * 100f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _percent = 0;
            Current = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            new GameObject("ResolutionOption").AddComponent<ResolutionOption>();
        }

        private void Awake()
        {
            Current = this;
            DontDestroyOnLoad(gameObject);
            _asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_asset != null) _before = _asset.renderScale;
            Apply();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_asset != null) _asset.renderScale = _before; // the asset is shared and outlives Play mode
        }

        public void Apply()
        {
            if (_asset != null) _asset.renderScale = Chosen;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.f7Key.wasPressedThisFrame) return;
            int next = (System.Array.IndexOf(Steps, Mathf.RoundToInt(Chosen * 100f)) + 1) % Steps.Length;
            _percent = Steps[next];
            PlayerPrefs.SetInt(Key, _percent);
            Apply();
            Debug.Log("[JetWars] Auflösung: " + _percent + " %");
        }
    }
}
