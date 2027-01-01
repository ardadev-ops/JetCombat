using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// Small cosmetic layer for the placeholder jet: scales and colours the afterburner
    /// flames from throttle and afterburner state. Purely visual, no gameplay effect.
    /// </summary>
    public sealed class JetVisual : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;

        [Tooltip("Pivots placed at the engine exhaust. The pivot's local Z scale is the flame length.")]
        [SerializeField] private Transform[] flamePivots;
        [Tooltip("Additive glow billboards at the exhaust nozzles.")]
        [SerializeField] private Transform[] glowQuads;
        [Tooltip("Point lights at the exhaust nozzles that react to throttle and afterburner.")]
        [SerializeField] private Light[] engineLights;

        [Header("Look")]
        [SerializeField] private float cruiseFlameLength = 1.1f;
        [SerializeField] private float afterburnerFlameLength = 5.2f;
        [SerializeField] private float flickerAmount = 0.12f;
        [SerializeField] private float lengthSharpness = 10f;
        [SerializeField] private Color cruiseFlameColor = new Color(1f, 0.42f, 0.10f);
        [SerializeField] private Color afterburnerFlameColor = new Color(1f, 0.46f, 0.16f);
        [SerializeField] private float cruiseEmission = 1.6f;
        [SerializeField] private float afterburnerEmission = 9f;
        [SerializeField] private float cruiseLightIntensity = 2f;
        [SerializeField] private float afterburnerLightIntensity = 9f;

        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
        private static readonly int BurnId = Shader.PropertyToID("_Burn");

        private const float FlameTintScale = 0.1f;
        private const float GlowTintScale = 0.22f;

        private Renderer[] _flameRenderers;
        private MaterialPropertyBlock[] _propertyBlocks;
        private Renderer[] _glowRenderers;
        private MaterialPropertyBlock[] _glowBlocks;
        private float _visibleLength;
        private float _burn;
        private Camera _camera;

        private void Awake()
        {
            if (flight == null) flight = GetComponent<JetFlightModel>();
            Prepare();
            _visibleLength = cruiseFlameLength * 0.45f;
        }

        private void Prepare()
        {
            if (flamePivots != null)
            {
                _flameRenderers = new Renderer[flamePivots.Length];
                _propertyBlocks = new MaterialPropertyBlock[flamePivots.Length];
                for (int i = 0; i < flamePivots.Length; i++)
                {
                    _flameRenderers[i] = flamePivots[i] != null ? flamePivots[i].GetComponentInChildren<Renderer>() : null;
                    _propertyBlocks[i] = new MaterialPropertyBlock();
                }
            }

            if (glowQuads != null)
            {
                _glowRenderers = new Renderer[glowQuads.Length];
                _glowBlocks = new MaterialPropertyBlock[glowQuads.Length];
                for (int i = 0; i < glowQuads.Length; i++)
                {
                    _glowRenderers[i] = glowQuads[i] != null ? glowQuads[i].GetComponent<Renderer>() : null;
                    _glowBlocks[i] = new MaterialPropertyBlock();
                }
            }
        }

        /// <summary>Full afterburner for editor tools outside Play mode. The caller restores the transforms.</summary>
        public void PreviewAfterburner(Quaternion facing)
        {
            if (_flameRenderers == null) Prepare();
            _visibleLength = afterburnerFlameLength;
            _burn = 1f;
            Show(true, 1f, 1f, facing);
        }

        /// <summary>Colour scaling also scales alpha, which would dim the additive blend twice.</summary>
        private static Color Opaque(Color color)
        {
            color.a = 1f;
            return color;
        }

        private void LateUpdate()
        {
            if (flight == null) return;
            float dt = Time.deltaTime;

            bool afterburner = flight.AfterburnerActive;
            float throttle = flight.Throttle;

            float targetLength = afterburner
                ? Mathf.Lerp(afterburnerFlameLength * 0.8f, afterburnerFlameLength, throttle)
                : Mathf.Lerp(0.1f, cruiseFlameLength, throttle);

            float blend = 1f - Mathf.Exp(-lengthSharpness * dt);
            _visibleLength = Mathf.Lerp(_visibleLength, targetLength, blend);

            _burn = Mathf.MoveTowards(_burn, afterburner ? 1f : 0f, dt * 5f);

            float flicker = 1f + Mathf.Sin(Time.time * 43f) * flickerAmount * (afterburner ? 1.6f : 1f);

            if (_camera == null) _camera = Camera.main;
            Show(afterburner, throttle, flicker, _camera != null ? _camera.transform.rotation : transform.rotation);
        }

        private void Show(bool afterburner, float throttle, float flicker, Quaternion facing)
        {
            Color color = afterburner
                ? Color.Lerp(afterburnerFlameColor, cruiseFlameColor, 0.25f)
                : cruiseFlameColor;
            float emission = (afterburner ? afterburnerEmission : cruiseEmission * Mathf.Lerp(0.35f, 1f, throttle)) * flicker;
            Color hdr = color * emission;

            if (flamePivots != null)
            {
                for (int i = 0; i < flamePivots.Length; i++)
                {
                    Transform pivot = flamePivots[i];
                    if (pivot == null) continue;

                    pivot.localScale = new Vector3(1f, 1f, Mathf.Max(0.05f, _visibleLength));

                    Renderer r = _flameRenderers[i];
                    if (r == null) continue;
                    _propertyBlocks[i].SetColor(TintColorId, Opaque(hdr * FlameTintScale));
                    _propertyBlocks[i].SetFloat(BurnId, _burn);
                    r.SetPropertyBlock(_propertyBlocks[i]);
                }
            }

            if (glowQuads != null)
            {
                for (int i = 0; i < glowQuads.Length; i++)
                {
                    Transform glow = glowQuads[i];
                    if (glow == null) continue;
                    glow.rotation = facing;
                    float size = (afterburner ? 1.7f : 1.1f) * Mathf.Lerp(0.5f, 1f, throttle) * flicker;
                    glow.localScale = Vector3.one * size;
                    Renderer r = _glowRenderers[i];
                    if (r == null) continue;
                    _glowBlocks[i].SetColor(TintColorId, Opaque(hdr * GlowTintScale));
                    r.SetPropertyBlock(_glowBlocks[i]);
                }
            }

            if (engineLights != null)
            {
                float intensity = Mathf.Lerp(cruiseLightIntensity, afterburnerLightIntensity, afterburner ? 1f : throttle * 0.45f) * flicker;
                for (int i = 0; i < engineLights.Length; i++)
                {
                    if (engineLights[i] != null) engineLights[i].intensity = intensity;
                }
            }
        }
    }
}
