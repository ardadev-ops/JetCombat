using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace JetWars.World
{
    /// <summary>Lets the cloud shadows on the ground drift with the wind. Clouds and waves move in their shaders.</summary>
    public sealed class WeatherMotion : MonoBehaviour
    {
        [SerializeField] private Light sun;
        [SerializeField] private Vector2 shadowDrift = new Vector2(16f, 7f);

        private UniversalAdditionalLightData _sunData;

        private void Start()
        {
            if (sun != null) _sunData = sun.GetUniversalAdditionalLightData();
        }

        private void Update()
        {
            if (_sunData != null) _sunData.lightCookieOffset = shadowDrift * Time.time;
        }
    }
}
