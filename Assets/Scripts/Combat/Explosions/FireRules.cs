using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>How a fireball grows and cools, and how a smoke tower climbs. Pure numbers, no drawing.</summary>
    public static class FireRules
    {
        public const float BurstSeconds = 0.07f, BurstShare = 0.7f, BrightSeconds = 0.5f;

        /// <summary>Share of the full size: 70 % within a few frames, the rest in a slowing swell.</summary>
        public static float Growth(float age, float life)
        {
            if (age < BurstSeconds) return Mathf.Lerp(0.25f, BurstShare, Mathf.Sqrt(Mathf.Clamp01(age / BurstSeconds)));
            float swell = Mathf.Clamp01((age - BurstSeconds) / Mathf.Max(0.01f, life * 0.8f - BurstSeconds));
            return BurstShare + (1f - BurstShare) * (1f - (1f - swell) * (1f - swell));
        }

        /// <summary>
        /// 1.5 = white core, 1.2 = yellow, 0.8 = orange, 0.4 = dark red, below 0 = soot. The fuel burns
        /// brightly for about half a second whatever the size, then the fire cools down.
        /// </summary>
        public static float Heat(float age, float life)
        {
            float bright = Mathf.Min(BrightSeconds, life * 0.4f);
            if (age < bright) return Mathf.Lerp(1.4f, 1f, Mathf.Clamp01(age / bright));
            return Mathf.Lerp(1f, -0.15f, Mathf.Pow(Mathf.Clamp01((age - bright) / Mathf.Max(0.01f, life - bright)), 0.85f));
        }

        /// <summary>Height of the climbing head of a smoke tower, fast at first.</summary>
        public static float TowerHeight(float height, float age)
        {
            return height * (1f - Mathf.Exp(-age / 2.6f));
        }

        /// <summary>Height of the head of an atomic cloud. It starts inside the fireball.</summary>
        public static float MushroomHeight(float height, float age)
        {
            return height * (1f - 0.86f * Mathf.Exp(-age / MushroomPace));
        }

        /// <summary>How fast that head climbs (m/s).</summary>
        public static float MushroomSpeed(float height, float age)
        {
            return height * 0.86f / MushroomPace * Mathf.Exp(-age / MushroomPace);
        }

        private const float MushroomPace = 5f;
    }
}
