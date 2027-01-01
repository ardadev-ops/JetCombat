using JetWars.Flight;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JetWars.Rendering
{
    /// <summary>
    /// Graphics choices of the player: F4 cycles the cloud quality, F5 switches motion blur,
    /// F6 the reflections in the water. All are remembered. Blur pauses while aiming, so targets stay sharp.
    /// </summary>
    public sealed class GraphicsOptions : MonoBehaviour
    {
        [SerializeField] private Volume volume;
        [SerializeField] private JetInputReader input;
        [Tooltip("Cloud quality until the player chooses another one with F4.")]
        [SerializeField] private CloudLevel cloudQuality = CloudQuality.Default;
        [Tooltip("Motion blur until the player switches it with F5.")]
        [SerializeField] private bool motionBlur;
        [Tooltip("Length of the blur. Keep it low: targets must stay readable.")]
        [SerializeField, Range(0f, 1f)] private float blurIntensity = 0.22f;

        [Tooltip("City and mountains mirrored in the water until the player switches it with F6.")]
        [SerializeField] private bool waterMirror = true;

        private const string MirrorKey = "JetWars.WaterMirror";
        private const string CloudKey = "JetWars.CloudQuality", BlurKey = "JetWars.MotionBlurWanted"; // new name: blur used to be on by default and was saved that way

        private MotionBlur _blur;

        /// <summary>Player's ceiling for the automatic quality governor; F4/F5 can only lower it.</summary>
        public static CloudLevel CloudCeiling { get; private set; } = CloudQuality.Default;
        public static bool MotionBlurAllowed { get; private set; }
        /// <summary>Set by PerformanceGuard when the frame budget cannot pay for motion blur.</summary>
        public static bool GovernorBlur { get; set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            CloudCeiling = CloudQuality.Default;
            MotionBlurAllowed = false;
            GovernorBlur = true;
        }

        private void Start()
        {
            cloudQuality = (CloudLevel)Mathf.Clamp(PlayerPrefs.GetInt(CloudKey, (int)cloudQuality), (int)CloudLevel.Low, (int)CloudLevel.High);
            motionBlur = PlayerPrefs.GetInt(BlurKey, motionBlur ? 1 : 0) != 0;
            waterMirror = PlayerPrefs.GetInt(MirrorKey, waterMirror ? 1 : 0) != 0;
            WaterMirror.Allowed = waterMirror;
            CloudCeiling = cloudQuality;
            MotionBlurAllowed = motionBlur;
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
                CloudCeiling = cloudQuality;
                CloudQuality.Level = cloudQuality;
                PlayerPrefs.SetInt(CloudKey, (int)cloudQuality);
                Debug.Log("[JetWars] Cloud quality: " + cloudQuality);
            }
            if (keyboard != null && keyboard.f5Key.wasPressedThisFrame)
            {
                motionBlur = !motionBlur;
                MotionBlurAllowed = motionBlur;
                PlayerPrefs.SetInt(BlurKey, motionBlur ? 1 : 0);
                Debug.Log("[JetWars] Motion blur: " + (motionBlur ? "on" : "off"));
            }
            if (keyboard != null && keyboard.f6Key.wasPressedThisFrame)
            {
                waterMirror = !waterMirror;
                WaterMirror.Allowed = waterMirror;
                PlayerPrefs.SetInt(MirrorKey, waterMirror ? 1 : 0);
                Debug.Log("[JetWars] Water reflections: " + (waterMirror ? "on" : "off"));
            }

            if (_blur == null) return;
            float strength = MotionBlurRule.Strength(motionBlur && GovernorBlur, input != null && input.AimHeld, blurIntensity);
            if (!Mathf.Approximately(strength, _blur.intensity.value)) _blur.intensity.value = strength;
        }
    }
}
