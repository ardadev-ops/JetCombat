using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace JetWars.Rendering
{
    /// <summary>
    /// The weather: sun, sky colours, haze and clouds. Feeds the sky, atmosphere and water shaders
    /// through global values, and sets sunlight and ambient light to match. F3 switches the weather.
    /// </summary>
    [ExecuteAlways]
    public sealed class SkyWeather : MonoBehaviour
    {
        [Serializable]
        public struct Preset
        {
            public string Name;
            [Tooltip("Height of the sun above the horizon (degrees).")]
            public float SunHeight;
            [ColorUsage(false, true)] public Color Sun, Zenith, Horizon, Glow, CloudShade;
            [Tooltip("Distance at which haze starts to dominate (metres).")]
            public float Visibility;
            [Tooltip("Height in which the haze thins out to about a third (metres).")]
            public float HazeHeight;
            public float GlowStrength;
            [Range(0f, 1f)] public float Cirrus, Coverage;
            public float CloudBottom, CloudTop;
            public float CloudDensity;
            public float Flare;
            [Tooltip("Strength of the sunbeams below the clouds. 0 = none.")]
            [Range(0f, 2f)] public float Beams;
            public Mood Mood;
        }

        [SerializeField] private Light sun;
        [SerializeField] private float sunHeading = -52f;
        [SerializeField] private LensFlareComponentSRP flare;
        [SerializeField] private ReflectionProbe skyProbe;
        [SerializeField] private Texture3D cloudNoise;
        [SerializeField] private Texture2D weatherMap;
        [Tooltip("Strength of the blue haze of clean air. 1 = Earth; more makes the map look larger.")]
        [SerializeField, Range(0f, 6f)] private float airScattering = 0.33f;
        [Tooltip("Sunlight on solid things. Sky and clouds keep their brightness.")]
        [SerializeField, Range(0.5f, 2f)] private float sunlight = 1.45f;
        [Tooltip("Light in the shadows. Lower = more contrast between the sunny and the shaded side.")]
        [SerializeField, Range(0.3f, 1.5f)] private float shadowLight = 0.66f;
        [SerializeField] private Vector2 wind = new Vector2(14f, 6f);
        [SerializeField, Min(0.1f)] private float transitionSeconds = 5f;
        [SerializeField] private Preset[] presets =
        {
            new Preset
            {
                Name = "Klar", SunHeight = 27f, Sun = new Color(3.0f, 2.62f, 2.1f), Zenith = new Color(0.085f, 0.21f, 0.50f),
                Horizon = new Color(0.50f, 0.63f, 0.78f), Glow = new Color(1.0f, 0.72f, 0.42f), CloudShade = new Color(0.30f, 0.37f, 0.48f),
                Visibility = 70000f, HazeHeight = 1500f, GlowStrength = 1f, Cirrus = 0.75f, Coverage = 0.50f,
                CloudBottom = 1150f, CloudTop = 3300f, CloudDensity = 0.02f, Flare = 0.55f, Beams = 0.025f,
                Mood = new Mood { Shadows = new Color(0.93f, 0.99f, 1.10f), Highlights = new Color(1.04f, 1.0f, 0.93f) },
            },
            new Preset
            {
                Name = "Abendrot", SunHeight = 7f, Sun = new Color(3.4f, 1.65f, 0.70f), Zenith = new Color(0.085f, 0.14f, 0.33f),
                Horizon = new Color(0.74f, 0.47f, 0.34f), Glow = new Color(1.8f, 0.72f, 0.22f), CloudShade = new Color(0.20f, 0.19f, 0.28f),
                Visibility = 21000f, HazeHeight = 1200f, GlowStrength = 1.2f, Cirrus = 1f, Coverage = 0.52f,
                CloudBottom = 1250f, CloudTop = 3200f, CloudDensity = 0.02f, Flare = 0.7f, Beams = 0.20f,
                Mood = new Mood { Contrast = 4f, Saturation = 4f, Shadows = new Color(0.88f, 0.97f, 1.20f), Highlights = new Color(1.10f, 0.98f, 0.84f) },
            },
            new Preset
            {
                Name = "Bedeckt", SunHeight = 35f, Sun = new Color(1.7f, 1.65f, 1.6f), Zenith = new Color(0.24f, 0.31f, 0.41f),
                Horizon = new Color(0.55f, 0.60f, 0.66f), Glow = new Color(0.5f, 0.45f, 0.4f), CloudShade = new Color(0.22f, 0.26f, 0.32f),
                Visibility = 20000f, HazeHeight = 1300f, GlowStrength = 0.5f, Cirrus = 0.2f, Coverage = 0.74f,
                CloudBottom = 1000f, CloudTop = 2500f, CloudDensity = 0.022f, Flare = 0.1f, Beams = 0.22f,
                Mood = new Mood { Contrast = 0f, Saturation = -16f, Shadows = new Color(0.97f, 1.0f, 1.04f), Highlights = new Color(1f, 1f, 1f) },
            },
            new Preset
            {
                Name = "Sturm", SunHeight = 22f, Sun = new Color(0.95f, 0.95f, 1.0f), Zenith = new Color(0.10f, 0.135f, 0.19f),
                Horizon = new Color(0.26f, 0.30f, 0.35f), Glow = new Color(0.3f, 0.28f, 0.25f), CloudShade = new Color(0.07f, 0.09f, 0.12f),
                Visibility = 10000f, HazeHeight = 1500f, GlowStrength = 0.4f, Cirrus = 0f, Coverage = 0.86f,
                CloudBottom = 850f, CloudTop = 2900f, CloudDensity = 0.03f, Flare = 0f, Beams = 1.3f,
                Mood = new Mood { Exposure = -0.1f, Contrast = 6f, Saturation = -24f, Shadows = new Color(0.93f, 1.0f, 1.08f), Highlights = new Color(0.95f, 1.0f, 1.06f) },
            },
        };
        [SerializeField, Min(0)] private int current;

        public static bool IsActive { get; private set; }
        /// <summary>Cameras above this height see no sunbeams (the underside of the clouds); their passes are skipped then.</summary>
        public static float BeamCeiling { get; private set; } = float.NegativeInfinity;

        private static readonly int SunDirId = Shader.PropertyToID("_JwSunDir"), SunColorId = Shader.PropertyToID("_JwSunColor"),
            ZenithId = Shader.PropertyToID("_JwZenith"), HorizonId = Shader.PropertyToID("_JwHorizon"), GlowId = Shader.PropertyToID("_JwGlow"),
            CloudShadeId = Shader.PropertyToID("_JwCloudShade"), HazeId = Shader.PropertyToID("_JwHaze"), CloudId = Shader.PropertyToID("_JwCloud"),
            WindId = Shader.PropertyToID("_JwWind"), NoiseId = Shader.PropertyToID("_JwNoise"), WeatherId = Shader.PropertyToID("_JwWeather"),
            AirId = Shader.PropertyToID("_JwAir"), ShaftsId = Shader.PropertyToID("_JwShafts");

        private Preset _from, _shown;
        private float _blend = 1f;
        private OceanSurface _ocean;
        private WeatherGrade _grade;

        public string WeatherName => presets != null && presets.Length > 0 ? presets[current % presets.Length].Name : "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsActive = false;
            BeamCeiling = float.NegativeInfinity;
        }

        private void OnEnable()
        {
            if (presets == null || presets.Length == 0 || cloudNoise == null || weatherMap == null) return;
            IsActive = true;
            _ocean = new OceanSurface(wind);
            _grade = new WeatherGrade();
            _shown = presets[current % presets.Length];
            _blend = 1f;
            Apply(_shown);
            if (skyProbe != null) skyProbe.RenderProbe();
        }

        private void OnDisable()
        {
            IsActive = false;
            _ocean?.Dispose();
            _ocean = null;
            _grade?.Dispose();
            _grade = null;
        }

        public int Count => presets != null ? presets.Length : 0;
        public int Current => current;

        /// <summary>Switches to a weather at once, also outside Play mode.</summary>
        public void Show(int index)
        {
            if (!IsActive || Count == 0) return;
            current = Mathf.Abs(index) % Count;
            _shown = presets[current];
            _blend = 1f;
            Apply(_shown);
            if (skyProbe != null) skyProbe.RenderProbe();
        }

        /// <summary>Glides to the next weather.</summary>
        public void Next()
        {
            if (presets == null || presets.Length < 2) return;
            _from = _shown;
            _blend = 0f;
            current = (current + 1) % presets.Length;
            Debug.Log("[JetWars] Weather: " + WeatherName);
        }

        private void Update()
        {
            if (!IsActive) return;
            Vector2 drift = Application.isPlaying ? wind * Time.time : Vector2.zero;
            Shader.SetGlobalVector(WindId, drift);
            if (!Application.isPlaying) return;
            _ocean?.Step(Time.time);

            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame) Next();
            if (_blend >= 1f) return;
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / transitionSeconds);
            _shown = Lerp(_from, presets[current], Mathf.SmoothStep(0f, 1f, _blend));
            Apply(_shown);
            // The reflection is only refreshed at the end; six extra views per frame would be wasteful.
            if (_blend >= 1f && skyProbe != null) skyProbe.RenderProbe();
        }

        private void Apply(in Preset p)
        {
            Quaternion rotation = Quaternion.Euler(p.SunHeight, sunHeading, 0f);
            Shader.SetGlobalTexture(NoiseId, cloudNoise);
            Shader.SetGlobalTexture(WeatherId, weatherMap);
            Shader.SetGlobalVector(SunDirId, -(rotation * Vector3.forward));
            Shader.SetGlobalVector(SunColorId, p.Sun);
            Shader.SetGlobalVector(ZenithId, p.Zenith);
            Shader.SetGlobalVector(HorizonId, p.Horizon);
            Shader.SetGlobalVector(GlowId, p.Glow);
            Shader.SetGlobalVector(CloudShadeId, p.CloudShade);
            Shader.SetGlobalFloat(AirId, airScattering);
            BeamCeiling = p.Beams > 0.001f ? p.CloudBottom : float.NegativeInfinity;
            // Dark air between the beams shows them without making the picture milky. A closed cover counts as thinner than it is,
            // otherwise no beam would ever come through.
            Shader.SetGlobalVector(ShaftsId, new Vector4(p.Beams, Mathf.Min(0.42f, p.Beams * 11f),
                Mathf.Lerp(1f, 0.16f, Mathf.InverseLerp(0.52f, 0.86f, p.Coverage)), 0f));
            Shader.SetGlobalVector(HazeId, new Vector4(1f / Mathf.Max(500f, p.Visibility), p.HazeHeight, p.GlowStrength, p.Cirrus));
            Shader.SetGlobalVector(CloudId, new Vector4(p.CloudBottom, p.CloudTop, p.Coverage, p.CloudDensity));

            if (sun != null)
            {
                float strongest = Mathf.Max(0.01f, p.Sun.maxColorComponent);
                sun.transform.rotation = rotation;
                // Shader values are linear; Light.color expects gamma.
                sun.color = (p.Sun / strongest).gamma;
                sun.intensity = strongest * sunlight;
            }
            if (flare != null) flare.intensity = p.Flare;
            _grade?.Apply(p.Mood);
            // Murky weather is windy weather.
            _ocean?.Publish(Mathf.InverseLerp(34000f, 10000f, p.Visibility));

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ((p.Zenith * 0.75f + p.Horizon * 0.35f) * shadowLight).gamma;
            RenderSettings.ambientEquatorColor = ((p.Horizon * 0.42f + p.Zenith * 0.15f) * shadowLight).gamma;
            RenderSettings.ambientGroundColor = ((p.Horizon * 0.14f + p.Sun * 0.02f) * shadowLight).gamma;
        }

        private static Preset Lerp(in Preset a, in Preset b, float t)
        {
            return new Preset
            {
                Name = b.Name,
                SunHeight = Mathf.Lerp(a.SunHeight, b.SunHeight, t),
                Sun = Color.Lerp(a.Sun, b.Sun, t),
                Zenith = Color.Lerp(a.Zenith, b.Zenith, t),
                Horizon = Color.Lerp(a.Horizon, b.Horizon, t),
                Glow = Color.Lerp(a.Glow, b.Glow, t),
                CloudShade = Color.Lerp(a.CloudShade, b.CloudShade, t),
                // Haze is a density, so it blends as the inverse of the visibility.
                Visibility = 1f / Mathf.Lerp(1f / a.Visibility, 1f / b.Visibility, t),
                HazeHeight = Mathf.Lerp(a.HazeHeight, b.HazeHeight, t),
                GlowStrength = Mathf.Lerp(a.GlowStrength, b.GlowStrength, t),
                Cirrus = Mathf.Lerp(a.Cirrus, b.Cirrus, t),
                Coverage = Mathf.Lerp(a.Coverage, b.Coverage, t),
                CloudBottom = Mathf.Lerp(a.CloudBottom, b.CloudBottom, t),
                CloudTop = Mathf.Lerp(a.CloudTop, b.CloudTop, t),
                CloudDensity = Mathf.Lerp(a.CloudDensity, b.CloudDensity, t),
                Flare = Mathf.Lerp(a.Flare, b.Flare, t),
                Beams = Mathf.Lerp(a.Beams, b.Beams, t),
                Mood = Mood.Lerp(a.Mood, b.Mood, t),
            };
        }
    }
}
