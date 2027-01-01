using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace JetWars.Rendering
{
    /// <summary>
    /// The colour mood of one weather. Everything is a difference to the common look, so an empty one changes nothing.
    /// </summary>
    [Serializable]
    public struct Mood
    {
        [Tooltip("Added to the common exposure, contrast and saturation.")]
        public float Exposure, Contrast, Saturation;
        [Tooltip("Tint of dark and bright parts. Only the hue counts, brightness stays.")]
        [ColorUsage(false)] public Color Shadows, Highlights;

        public static Mood Lerp(in Mood a, in Mood b, float t)
        {
            return new Mood
            {
                Exposure = Mathf.Lerp(a.Exposure, b.Exposure, t),
                Contrast = Mathf.Lerp(a.Contrast, b.Contrast, t),
                Saturation = Mathf.Lerp(a.Saturation, b.Saturation, t),
                Shadows = Color.Lerp(Tint(a.Shadows), Tint(b.Shadows), t),
                Highlights = Color.Lerp(Tint(a.Highlights), Tint(b.Highlights), t),
            };
        }

        /// <summary>The hue with the brightness of white. No colour at all means no tint.</summary>
        public static Color Tint(Color color)
        {
            float luma = color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;
            if (luma < 0.01f) return Color.white;
            return new Color(color.r / luma, color.g / luma, color.b / luma, 1f);
        }
    }

    /// <summary>
    /// Lays the mood of the weather over the common colour grading. Owns a volume in memory, so no
    /// asset is touched, neither in Play mode nor by the picture tools.
    /// </summary>
    public sealed class WeatherGrade : IDisposable
    {
        /// <summary>The common look; the scene builder writes the same values into the profile.</summary>
        public const float Exposure = 0.15f, Contrast = 18f, Saturation = 12f;

        private readonly GameObject _holder;
        private readonly VolumeProfile _profile;
        private readonly ColorAdjustments _adjust;
        private readonly ShadowsMidtonesHighlights _tones;

        public WeatherGrade()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.hideFlags = HideFlags.HideAndDontSave;
            _adjust = _profile.Add<ColorAdjustments>();
            _tones = _profile.Add<ShadowsMidtonesHighlights>();

            // Meadows are the largest coloured area: a little less green makes them grass instead of plastic.
            ColorCurves curves = _profile.Add<ColorCurves>();
            curves.hueVsSat.Override(new TextureCurve(new[]
            {
                new Keyframe(0.12f, 0.5f, 0f, 0f), new Keyframe(0.25f, 0.41f, 0f, 0f),
                new Keyframe(0.36f, 0.41f, 0f, 0f), new Keyframe(0.46f, 0.5f, 0f, 0f),
            }, 0.5f, true, new Vector2(0f, 1f)));

            _holder = new GameObject("WeatherGrade") { hideFlags = HideFlags.HideAndDontSave };
            Volume volume = _holder.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 2f; // above the common volume
            volume.sharedProfile = _profile;
        }

        public void Apply(in Mood mood)
        {
            _adjust.postExposure.Override(Exposure + mood.Exposure);
            _adjust.contrast.Override(Contrast + mood.Contrast);
            _adjust.saturation.Override(Saturation + mood.Saturation);
            _tones.shadows.Override(Wheel(mood.Shadows));
            _tones.highlights.Override(Wheel(mood.Highlights));
        }

        /// <summary>
        /// URP expects gamma values and reads the fourth number as extra brightness, not as alpha: it has to be 0.
        /// </summary>
        public static Vector4 Wheel(Color color)
        {
            Color tint = Mood.Tint(color).gamma;
            return new Vector4(tint.r, tint.g, tint.b, 0f);
        }

        public void Dispose()
        {
            foreach (VolumeComponent part in _profile.components) CoreUtils.Destroy(part);
            CoreUtils.Destroy(_profile);
            CoreUtils.Destroy(_holder);
        }
    }
}
