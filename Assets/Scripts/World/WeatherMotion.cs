using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace JetWars.World
{
    /// <summary>Lets clouds, their shadows on the ground and the waves drift with the wind.</summary>
    public sealed class WeatherMotion : MonoBehaviour
    {
        [SerializeField] private Transform clouds;
        [SerializeField] private Light sun;
        [SerializeField] private Material water;
        [SerializeField] private float cloudDegreesPerSecond = 0.16f;
        [SerializeField] private Vector2 shadowDrift = new Vector2(16f, 7f);
        [SerializeField] private Vector2 waveDrift = new Vector2(0.018f, 0.011f);

        private UniversalAdditionalLightData _sunData;
        private Vector2 _waveStart;

        private void Start()
        {
            if (sun != null) _sunData = sun.GetUniversalAdditionalLightData();
            if (water != null) _waveStart = water.GetTextureOffset("_BaseMap");
        }

        private void Update()
        {
            // Turning around the centre of the map never runs out of clouds.
            if (clouds != null) clouds.Rotate(0f, cloudDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            if (_sunData != null) _sunData.lightCookieOffset = shadowDrift * Time.time;
            if (water != null)
            {
                Vector2 wave = _waveStart + waveDrift * Time.time;
                water.SetTextureOffset("_BaseMap", new Vector2(Mathf.Repeat(wave.x, 1f), Mathf.Repeat(wave.y, 1f)));
            }
        }

        private void OnDestroy()
        {
            // The material is a shared asset; leave it as it was.
            if (water != null) water.SetTextureOffset("_BaseMap", _waveStart);
        }
    }
}
