using JetWars.Flight;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JetWars.Rendering
{
    /// <summary>
    /// Graphics choices of the player: F4 cycles the cloud quality, F5 switches motion blur.
    /// Both are remembered. Blur pauses while aiming, so targets stay sharp.
    /// </summary>
    public sealed class GraphicsOptions : MonoBehaviour
    {
        [SerializeField] private Volume volume;
        [SerializeField] private JetInputReader input;
        [Tooltip("Cloud quality until the player chooses another one with F4.")]
        [SerializeField] private CloudLevel cloudQuality = CloudQuality.Default;
        [Tooltip("Motion blur until the player switches it with F5.")]
        [SerializeField] private bool motionBlur = true;
        [Tooltip("Length of the blur. Keep it low: targets must stay readable.")]
        [SerializeField, Range(0f, 1f)] private float blurIntensity = 0.22f;

        private const string CloudKey = "JetWars.CloudQuality", BlurKey = "JetWars.MotionBlur";

        private MotionBlur _blur;

        private void Start()
        {
            cloudQuality = (CloudLevel)Mathf.Clamp(PlayerPrefs.GetInt(CloudKey, (int)cloudQuality), (int)CloudLevel.Low, (int)CloudLevel.High);
            motionBlur = PlayerPrefs.GetInt(BlurKey, motionBlur ? 1 : 0) != 0;
            CloudQuality.Level = cloudQuality;
            // "profile" is a copy for this scene, so the asset stays as the builder wrote it.
            if (volume != null) volume.profile.TryGet(out _blur);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f4Key.wasPressedThisFrame)
            {
                cloudQuality = CloudQuality.Next(cloudQuality);
                CloudQuality.Level = cloudQuality;
                PlayerPrefs.SetInt(CloudKey, (int)cloudQuality);
                Debug.Log("[JetWars] Cloud quality: " + cloudQuality);
            }
            if (keyboard != null && keyboard.f5Key.wasPressedThisFrame)
            {
                motionBlur = !motionBlur;
                PlayerPrefs.SetInt(BlurKey, motionBlur ? 1 : 0);
                Debug.Log("[JetWars] Motion blur: " + (motionBlur ? "on" : "off"));
            }

            if (_blur == null) return;
            float strength = MotionBlurRule.Strength(motionBlur, input != null && input.AimHeld, blurIntensity);
            if (!Mathf.Approximately(strength, _blur.intensity.value)) _blur.intensity.value = strength;
        }
    }
}
