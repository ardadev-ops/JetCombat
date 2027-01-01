using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JetWars.Rendering
{
    /// <summary>
    /// Draws the world once more from below the water, just before the game camera, and hands the picture
    /// to the water shader. Skipped completely while no water is in view, high up, or when switched off.
    /// Runs in the Editor as well, so design pictures show it.
    /// </summary>
    [ExecuteAlways]
    public sealed class WaterMirror : MonoBehaviour
    {
        [SerializeField] private float waterHeight = -1.2f;
        [Tooltip("Boxes around harbour and rivers, filled by the scene builder.")]
        [SerializeField] private Bounds[] water;
        [Tooltip("Place of the mirror renderer in the list of the pipeline asset.")]
        [SerializeField] private int rendererIndex = 1;
        [Tooltip("Size of the mirror image compared with the finished picture.")]
        [SerializeField, Range(0.1f, 1f)] private float resolution = 0.4f;
        [Tooltip("Below 1 the mirror leaves out small things (street trees, chimneys) much earlier.")]
        [SerializeField, Range(0.05f, 1f)] private float detail = 0.25f;

        /// <summary>Layer the mirror never shows: cars, sparks, air streaks. Unity's own "TransparentFX".</summary>
        public const int UnmirroredLayer = 1;
        private const float Margin = 1.12f; // waves look past the edge of the picture
        private const float FadeSeconds = 0.8f;

        private static readonly int TextureId = Shader.PropertyToID("_JwMirror"), MatrixId = Shader.PropertyToID("_JwMirrorMatrix"), InfoId = Shader.PropertyToID("_JwMirrorInfo");

        private readonly Plane[] _view = new Plane[6];
        private readonly UniversalRenderPipeline.SingleCameraRequest _request = new UniversalRenderPipeline.SingleCameraRequest();
        private Camera _mirror;
        private RenderTexture _image;
        private float _wanted = 1f;

        /// <summary>The player's choice (F6) and the frame budget; both must agree.</summary>
        public static bool Allowed { get; set; } = true;
        public static bool GovernorAllows { get; set; } = true;

        /// <summary>True for the camera below the water, which needs haze but no clouds.</summary>
        public static Camera Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Allowed = true;
            GovernorAllows = true;
            Current = null;
        }

        private void OnEnable()
        {
            _wanted = Allowed && GovernorAllows ? 1f : 0f;
            RenderPipelineManager.beginCameraRendering += Before;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Before;
            Shader.SetGlobalVector(InfoId, Vector4.zero);
            Shader.SetGlobalTexture(TextureId, Texture2D.blackTexture);
            if (_mirror != null) CoreUtils.Destroy(_mirror.gameObject);
            Release();
        }

        private void Update()
        {
            // Fades, so the governor never makes the city pop out of the water.
            _wanted = Mathf.MoveTowards(_wanted, Allowed && GovernorAllows ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
        }

        private void Before(ScriptableRenderContext context, Camera source)
        {
            if (source == _mirror) return; // the request below calls this again
            Shader.SetGlobalVector(InfoId, Vector4.zero);
            if (source.cameraType != CameraType.Game || source.orthographic) return;

            Transform eye = source.transform;
            float wanted = Application.isPlaying ? _wanted : Allowed && GovernorAllows ? 1f : 0f;
            float height = eye.position.y - waterHeight;
            if (wanted <= 0f || MirrorRules.Strength(height, 0f) <= 0f) return;
            GeometryUtility.CalculateFrustumPlanes(source, _view);
            float strength = wanted * MirrorRules.Strength(height, MirrorRules.NearestInView(_view, water, eye.position));
            if (strength <= 0f) return;

            Prepare(source);
            float bias = QualitySettings.lodBias;
            try
            {
                Current = _mirror;
                QualitySettings.lodBias = bias * detail;
                if (!RenderPipeline.SupportsRenderRequest(_mirror, _request)) return;
                RenderPipeline.SubmitRenderRequest(_mirror, _request);
            }
            finally
            {
                QualitySettings.lodBias = bias;
                Current = null;
            }
            _image.GenerateMips();
            Shader.SetGlobalTexture(TextureId, _image);
            Shader.SetGlobalMatrix(MatrixId, _mirror.projectionMatrix * _mirror.worldToCameraMatrix);
            Shader.SetGlobalVector(InfoId, new Vector4(strength, waterHeight, _image.height, 0f));
        }

        private void Prepare(Camera source)
        {
            if (_mirror == null)
            {
                GameObject go = new GameObject("WaterMirrorCamera") { hideFlags = HideFlags.HideAndDontSave };
                _mirror = go.AddComponent<Camera>();
                _mirror.enabled = false;
                UniversalAdditionalCameraData data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.On; // for the haze
                data.SetRenderer(rendererIndex);
            }
            MirrorRules.Place(source.transform.position, source.transform.rotation, waterHeight, out Vector3 position, out Quaternion rotation);
            _mirror.transform.SetPositionAndRotation(position, rotation);
            _mirror.nearClipPlane = source.nearClipPlane;
            _mirror.farClipPlane = source.farClipPlane;
            _mirror.aspect = source.aspect;
            _mirror.fieldOfView = Mathf.Min(150f, Mathf.Atan(Mathf.Tan(source.fieldOfView * 0.5f * Mathf.Deg2Rad) * Margin) * 2f * Mathf.Rad2Deg);
            _mirror.cullingMask = source.cullingMask & ~(1 << UnmirroredLayer);
            // Empty where the sky is: the water shader knows the sky itself.
            _mirror.clearFlags = CameraClearFlags.SolidColor;
            _mirror.backgroundColor = Color.clear;
            _mirror.useOcclusionCulling = false;
            _mirror.allowHDR = true;
            _mirror.allowMSAA = false;
            // For this kind of camera URP leaves out render scale and temporal upscaling.
            _mirror.cameraType = CameraType.Reflection;

            int width = Mathf.Max(16, Mathf.RoundToInt(source.pixelWidth * resolution)), high = Mathf.Max(16, Mathf.RoundToInt(source.pixelHeight * resolution));
            if (_image != null && _image.width == width && _image.height == high) return;
            Release();
            _image = new RenderTexture(width, high, 32, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "WaterMirror", hideFlags = HideFlags.HideAndDontSave, useMipMap = true, autoGenerateMips = false,
                filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
            };
            _image.Create();
            _request.destination = _image;
        }

        private void Release()
        {
            if (_image == null) return;
            _request.destination = null;
            _image.Release();
            CoreUtils.Destroy(_image);
            _image = null;
        }
    }
}
