using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JetWars.Rendering
{
    /// <summary>
    /// The expensive parts of the picture that can be switched while the game runs. Remembers how
    /// everything was, because the pipeline asset and its features are shared and outlive Play mode.
    /// </summary>
    public sealed class PipelineSwitches
    {
        private readonly UniversalRenderPipelineAsset _asset;
        private readonly ScriptableRendererFeature _ssao;
        private readonly Light _sun;
        private readonly float _scale = 1f;
        private readonly int _msaa = 1;
        private readonly bool _ssaoOn;
        private readonly LightShadows _shadows;

        public PipelineSwitches()
        {
            _sun = RenderSettings.sun;
            _shadows = _sun != null ? _sun.shadows : LightShadows.None;
            _asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_asset == null) return;
            _scale = _asset.renderScale;
            _msaa = _asset.msaaSampleCount;
            foreach (ScriptableRendererData data in _asset.rendererDataList)
            {
                if (data == null) continue;
                // The class is internal to URP, so it can only be found by name.
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                    if (feature != null && feature.GetType().Name == "ScreenSpaceAmbientOcclusion") _ssao = feature;
            }
            _ssaoOn = _ssao != null && _ssao.isActive;
        }

        public float OriginalScale => _scale;
        public int OriginalMsaa => _msaa;

        public float RenderScale
        {
            get => _asset != null ? _asset.renderScale : 1f;
            set { if (_asset != null && !Mathf.Approximately(_asset.renderScale, value)) _asset.renderScale = value; }
        }

        public int Msaa
        {
            set { if (_asset != null && _asset.msaaSampleCount != value) _asset.msaaSampleCount = value; }
        }

        public bool Ssao
        {
            set { if (_ssao != null && _ssao.isActive != value) _ssao.SetActive(value && _ssaoOn); }
        }

        public bool Shadows
        {
            set { if (_sun != null) _sun.shadows = value ? _shadows : LightShadows.None; }
        }

        /// <summary>
        /// STP puts a sharp picture together from several smaller ones. It only runs without MSAA.
        /// Off = plain enlarging.
        /// </summary>
        public static bool TemporalUpscaling
        {
            get => RenderPipelineManager.currentPipeline is UniversalRenderPipeline urp && urp.activeUpscalerName == STPIUpscaler.registeredName;
            set => (RenderPipelineManager.currentPipeline as UniversalRenderPipeline)?.SetUpscaler(value ? STPIUpscaler.registeredId : "unity.auto");
        }

        public void Restore()
        {
            RenderScale = _scale;
            Msaa = _msaa;
            if (_ssao != null && _ssao.isActive != _ssaoOn) _ssao.SetActive(_ssaoOn);
            Shadows = true;
        }
    }
}
