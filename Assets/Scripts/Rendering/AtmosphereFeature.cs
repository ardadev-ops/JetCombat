using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace JetWars.Rendering
{
    /// <summary>
    /// Adds haze and volumetric clouds to every camera. The clouds are computed at reduced
    /// resolution and then laid over the opaque picture together with the haze, before the picture is
    /// copied for heat shimmer and before flames,
    /// smoke and other transparent effects are drawn.
    /// </summary>
    public sealed class AtmosphereFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader shader;

        private Material _material;
        private AtmospherePass _pass;

        public override void Create()
        {
            _pass = new AtmospherePass { renderPassEvent = RenderPassEvent.AfterRenderingSkybox };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType type = renderingData.cameraData.cameraType;
            if (type == CameraType.Preview || type == CameraType.Reflection) return;
            // Without a weather in the scene there are no colours to draw with.
            if (shader == null || !SkyWeather.IsActive) return;
            if (_material == null) _material = CoreUtils.CreateEngineMaterial(shader);

            _pass.Setup(_material, CloudQuality.Current);
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
        }

        private sealed class AtmospherePass : ScriptableRenderPass
        {
            private static readonly int BlitTextureId = Shader.PropertyToID("_BlitTexture");
            private static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
            private static readonly int CloudSizeId = Shader.PropertyToID("_JwCloudSize");
            private static readonly int CloudQualityId = Shader.PropertyToID("_JwCloudQuality");

            private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
            private Material _material;
            private CloudSettings _quality;

            private sealed class PassData
            {
                public Material Material;
                public MaterialPropertyBlock Block;
                public TextureHandle Clouds;
                public Vector4 Size, Quality;
                public int Pass;
            }

            public void Setup(Material material, in CloudSettings quality)
            {
                _material = material;
                _quality = quality;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                UniversalCameraData camera = frameData.Get<UniversalCameraData>();
                if (!resources.cameraDepthTexture.IsValid()) return;

                int width = Mathf.Max(1, camera.cameraTargetDescriptor.width / _quality.Downsample);
                int height = Mathf.Max(1, camera.cameraTargetDescriptor.height / _quality.Downsample);
                TextureHandle clouds = renderGraph.CreateTexture(new TextureDesc(width, height)
                {
                    name = "_JwClouds",
                    colorFormat = GraphicsFormat.R16G16B16A16_SFloat,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                });
                Vector4 size = new Vector4(width, height, 1f / width, 1f / height);

                AddPass(renderGraph, "JetWars Clouds", 0, resources, TextureHandle.nullHandle, clouds, size);
                AddPass(renderGraph, "JetWars Haze", 1, resources, clouds, resources.activeColorTexture, size);
            }

            private void AddPass(RenderGraph renderGraph, string label, int pass, UniversalResourceData resources,
                TextureHandle source, TextureHandle target, Vector4 size)
            {
                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass(label, out PassData data))
                {
                    data.Material = _material;
                    data.Block = _block;
                    data.Clouds = source;
                    data.Size = size;
                    data.Quality = _quality.ToShader();
                    data.Pass = pass;
                    if (source.IsValid()) builder.UseTexture(source, AccessFlags.Read);
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(target, 0, pass == 0 ? AccessFlags.WriteAll : AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                    {
                        d.Block.Clear();
                        if (d.Pass == 1) d.Block.SetTexture(BlitTextureId, d.Clouds);
                        d.Block.SetVector(BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                        d.Block.SetVector(CloudSizeId, d.Size);
                        d.Block.SetVector(CloudQualityId, d.Quality);
                        context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, d.Pass, MeshTopology.Triangles, 3, 1, d.Block);
                    });
                }
            }
        }
    }
}
