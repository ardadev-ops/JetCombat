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
            bool mirror = WaterMirror.Current != null && renderingData.cameraData.camera == WaterMirror.Current;
            if (type == CameraType.Preview || (type == CameraType.Reflection && !mirror)) return;
            // Without a weather in the scene there are no colours to draw with.
            if (shader == null || !SkyWeather.IsActive) return;
            if (_material == null) _material = CoreUtils.CreateEngineMaterial(shader);

            _pass.Setup(_material, CloudQuality.Current, mirror);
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
            private bool _mirror;

            private static readonly int ShaftsId = Shader.PropertyToID("_JwShafts");
            private static readonly int ShaftTexId = Shader.PropertyToID("_JwShaftTex");
            private static readonly int ShaftSizeId = Shader.PropertyToID("_JwShaftSize");
            private static readonly int ShaftStepsId = Shader.PropertyToID("_JwShaftSteps");

            private const int CloudPass = 0, ComposePass = 1, SheetPass = 2, ShaftPass = 3, SmoothPass = 4, MirrorPass = 5;
            private const int SheetPixels = 512, ShaftDownsample = 4; // the first one also stands in Atmosphere.hlsl

            private sealed class PassData
            {
                public Material Material;
                public MaterialPropertyBlock Block;
                public TextureHandle Source, Shafts;
                public Vector4 Size, ShaftSize, Quality;
                public float ShaftSteps;
                public int Pass;
            }

            public void Setup(Material material, in CloudSettings quality, bool mirror)
            {
                _mirror = mirror;
                _material = material;
                _quality = quality;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                UniversalCameraData camera = frameData.Get<UniversalCameraData>();
                if (!resources.cameraDepthTexture.IsValid()) return;
                if (_mirror)
                {
                    // The mirror image in the water only needs the haze behind the surface.
                    AddPass(renderGraph, "JetWars Mirror Haze", MirrorPass, resources, TextureHandle.nullHandle, TextureHandle.nullHandle, resources.activeColorTexture, default, default);
                    return;
                }

                int width = Mathf.Max(1, camera.cameraTargetDescriptor.width / _quality.Downsample);
                int height = Mathf.Max(1, camera.cameraTargetDescriptor.height / _quality.Downsample);
                TextureHandle clouds = Texture(renderGraph, "_JwClouds", width, height, GraphicsFormat.R16G16B16A16_SFloat);
                Vector4 size = new Vector4(width, height, 1f / width, 1f / height);
                AddPass(renderGraph, "JetWars Clouds", CloudPass, resources, TextureHandle.nullHandle, TextureHandle.nullHandle, clouds, size, default);

                TextureHandle shafts = TextureHandle.nullHandle;
                Vector4 shaftSize = default;
                if (camera.worldSpaceCameraPos.y < SkyWeather.BeamCeiling && _quality.ShaftSteps > 0)
                {
                    int w = Mathf.Max(1, camera.cameraTargetDescriptor.width / ShaftDownsample);
                    int h = Mathf.Max(1, camera.cameraTargetDescriptor.height / ShaftDownsample);
                    shaftSize = new Vector4(w, h, 1f / w, 1f / h);
                    TextureHandle sheet = Texture(renderGraph, "_JwCloudSheet", SheetPixels, SheetPixels, GraphicsFormat.R16_SFloat);
                    TextureHandle rough = Texture(renderGraph, "_JwShaftsRough", w, h, GraphicsFormat.R16G16_SFloat);
                    shafts = Texture(renderGraph, "_JwShafts", w, h, GraphicsFormat.R16G16_SFloat);
                    AddPass(renderGraph, "JetWars Cloud Shadows", SheetPass, resources, TextureHandle.nullHandle, TextureHandle.nullHandle, sheet, size, shaftSize);
                    AddPass(renderGraph, "JetWars Sunbeams", ShaftPass, resources, sheet, TextureHandle.nullHandle, rough, size, shaftSize);
                    AddPass(renderGraph, "JetWars Smooth Sunbeams", SmoothPass, resources, rough, TextureHandle.nullHandle, shafts, size, shaftSize);
                }
                AddPass(renderGraph, "JetWars Haze", ComposePass, resources, clouds, shafts, resources.activeColorTexture, size, shaftSize);
            }

            private static TextureHandle Texture(RenderGraph renderGraph, string name, int width, int height, GraphicsFormat format)
            {
                return renderGraph.CreateTexture(new TextureDesc(width, height)
                {
                    name = name,
                    colorFormat = format,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                });
            }

            private void AddPass(RenderGraph renderGraph, string label, int pass, UniversalResourceData resources,
                TextureHandle source, TextureHandle shafts, TextureHandle target, Vector4 size, Vector4 shaftSize)
            {
                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass(label, out PassData data))
                {
                    data.Material = _material;
                    data.Block = _block;
                    data.Source = source;
                    data.Shafts = shafts;
                    data.Size = size;
                    data.ShaftSize = shaftSize;
                    data.Quality = _quality.ToShader();
                    data.ShaftSteps = _quality.ShaftSteps;
                    data.Pass = pass;
                    if (source.IsValid()) builder.UseTexture(source, AccessFlags.Read);
                    if (shafts.IsValid()) builder.UseTexture(shafts, AccessFlags.Read);
                    if (pass == ShaftPass && resources.mainShadowsTexture.IsValid()) builder.UseTexture(resources.mainShadowsTexture, AccessFlags.Read);
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(target, 0, pass == ComposePass || pass == MirrorPass ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                    {
                        d.Block.Clear();
                        if (d.Source.IsValid()) d.Block.SetTexture(BlitTextureId, d.Source);
                        if (d.Pass == ComposePass)
                        {
                            // Without the map all air counts as sunlit, as before.
                            if (d.Shafts.IsValid()) d.Block.SetTexture(ShaftTexId, d.Shafts);
                            else d.Block.SetVector(ShaftsId, Vector4.zero);
                        }
                        d.Block.SetVector(BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                        d.Block.SetVector(CloudSizeId, d.Size);
                        d.Block.SetVector(ShaftSizeId, d.ShaftSize);
                        d.Block.SetVector(CloudQualityId, d.Quality);
                        d.Block.SetFloat(ShaftStepsId, d.ShaftSteps);
                        context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, d.Pass, MeshTopology.Triangles, 3, 1, d.Block);
                    });
                }
            }
        }
    }
}
