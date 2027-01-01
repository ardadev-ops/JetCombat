using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Volumes of the four sound layers of an explosion.</summary>
    public struct BlastLayers
    {
        public float Crack, Punch, Rumble, Rubble;
    }

    /// <summary>Distance rules of explosions: what shakes, what is heard, what kind of hit it was.</summary>
    public static class BlastRules
    {
        /// <summary>Nothing shakes beyond this distance (metres).</summary>
        public const float ShakeRange = 400f;

        /// <summary>Shock for the camera, 0..1. Strong close by, falling off fast, exactly 0 at the range.</summary>
        public static float Shake(float power, float distance)
        {
            float near = Mathf.Clamp01(1f - distance / ShakeRange);
            return Mathf.Clamp01(power) * near * near;
        }

        /// <summary>Distance eats the high crack first; the deep roll carries for kilometres.</summary>
        public static BlastLayers Sound(float loudness, float rubble, float distance)
        {
            return new BlastLayers
            {
                Crack = loudness * Falloff(distance, 320f),
                Punch = loudness * 0.85f * Falloff(distance, 520f),
                Rumble = loudness * Mathf.Lerp(0.45f, 0.8f, Mathf.Clamp01(distance / 900f)) * Falloff(distance, 2600f),
                Rubble = loudness * rubble * 0.55f * Falloff(distance, 260f),
            };
        }

        /// <summary>Several blasts at once must not add up to a distorted mess.</summary>
        public static float Crowding(float recentLoudness)
        {
            return 1f / (1f + 0.45f * Mathf.Max(0f, recentLoudness));
        }

        private static float Falloff(float distance, float range)
        {
            float x = distance / range;
            return 1f / (1f + x * x);
        }

        /// <summary>Flat and low is ground even without natural terrain (runways); below the surface it is water.</summary>
        public static ExplosionKind Surface(bool terrain, Vector3 normal, float height, float waterHeight, bool wreck)
        {
            if (height < waterHeight) return ExplosionKind.Water;
            if (!terrain && (normal.y < 0.7f || height > 3f)) return ExplosionKind.Building;
            return wreck ? ExplosionKind.WreckCrash : ExplosionKind.Ground;
        }
    }
}
