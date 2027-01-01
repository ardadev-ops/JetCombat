using UnityEngine;

namespace JetWars.Rendering
{
    /// <summary>
    /// How much sky a place between houses sees. Every corner of a city mesh stores the height of the
    /// roofs around it and how far away they are; City.shader works out the rest per pixel with the
    /// same formula, because a wall 300 m high has corners only at its ends.
    /// </summary>
    public static class StreetShade
    {
        /// <summary>Largest values the vertex colour can hold (metres). City.shader has the same numbers.</summary>
        public const float HighestRoof = 434f, WidestGap = 255f;

        /// <summary>Meshes without colours are white: no houses around, plain colour.</summary>
        public static readonly Color32 Open = new Color32(255, 255, 255, 255);

        /// <summary>1 = sees the whole sky, 0 = at the bottom of a shaft.</summary>
        public static float Sky(float height, float roofs, float gap)
        {
            float rise = Mathf.Max(roofs - height, 0f);
            return 1f - rise / Mathf.Sqrt(rise * rise + gap * gap + 0.01f);
        }

        /// <summary>The distance at which roofs of this height leave exactly this share of the sky. Where that
        /// is further than can be stored, the roofs become lower instead.</summary>
        public static float Gap(ref float rise, float sky)
        {
            float hidden = Mathf.Clamp(1f - sky, 0.02f, 0.995f), slope = Mathf.Sqrt(1f - hidden * hidden) / hidden;
            rise = Mathf.Min(rise, WidestGap / slope);
            return rise * slope;
        }

        /// <param name="house">Any number of the house: its walls are a little lighter, darker, warmer or cooler.
        /// 0 = plain colour.</param>
        public static Color32 Pack(float roofs, float gap, int house)
        {
            byte high = (byte)(255 - Mathf.RoundToInt(Mathf.Clamp01(roofs / HighestRoof) * 255f));
            byte wide = (byte)Mathf.RoundToInt(Mathf.Clamp(gap, 0f, WidestGap));
            if (house == 0) return new Color32(high, wide, 255, 255);
            return new Color32(high, wide, (byte)((house & 0xffff) % 251), (byte)((house >> 16 & 0x7fff) % 251));
        }
    }
}
