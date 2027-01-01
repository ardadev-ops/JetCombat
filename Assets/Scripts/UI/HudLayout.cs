using UnityEngine;

namespace JetWars.UI
{
    /// <summary>Places HUD panels on the virtual 1080p picture so that none covers another.</summary>
    public static class HudLayout
    {
        public const float Margin = 36f;
        public const float StatusWidth = 330f;
        public const float RadarRadius = 96f;

        private const float Gap = 24f;
        private const float HelpMaxWidth = 1300f;

        /// <summary>Between the status panel (left) and the radar (right), standing on the bottom edge.</summary>
        public static Rect Help(float width, float height, float textHeight)
        {
            float left = Margin + StatusWidth + Gap;
            float right = width - Margin - RadarRadius * 2f - Gap;
            float panel = HelpWidth(width);
            float x = left + (right - left - panel) * 0.5f;
            float tall = textHeight + 24f;
            return new Rect(x, height - Margin - tall, panel, tall);
        }

        public static float HelpWidth(float width)
        {
            float free = width - Margin * 2f - StatusWidth - RadarRadius * 2f - Gap * 2f;
            return Mathf.Clamp(free, 200f, HelpMaxWidth);
        }
    }
}
