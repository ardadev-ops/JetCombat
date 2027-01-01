using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>Volumes of the parts of an explosion sound.</summary>
    public struct BlastLayers
    {
        public float Near, Mid, Far, Pressure, Debris;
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

        /// <summary>
        /// Seconds until a blast is heard and felt. Sound reaches the player late, but not as late as in
        /// reality (340 m/s): the kill must still feel linked to its bang.
        /// </summary>
        public static float SoundDelay(float distance)
        {
            return Mathf.Clamp(distance / 1000f, 0f, 0.6f);
        }

        /// <summary>Three recordings fade into each other with constant power; pressure and debris are only close by.</summary>
        public static BlastLayers Sound(float loudness, float rubble, float distance)
        {
            float toMid = Blend(distance, 90f, 450f), toFar = Blend(distance, 700f, 2000f);
            float total = loudness / (1f + Mathf.Pow(Mathf.Max(0f, distance) / 1700f, 1.5f));
            return new BlastLayers
            {
                Near = total * Mathf.Cos(toMid),
                Mid = total * Mathf.Sin(toMid) * Mathf.Cos(toFar),
                Far = total * Mathf.Sin(toFar),
                Pressure = loudness * 0.8f * Falloff(distance, 420f),
                Debris = loudness * rubble * 0.55f * Falloff(distance, 260f),
            };
        }

        /// <summary>How far a blast pushes all other sound away, 0..1. Nothing beyond the shaking range.</summary>
        public static float Deafening(float loudness, float distance)
        {
            return Mathf.Clamp01(loudness) * Mathf.Clamp01(1f - distance / ShakeRange);
        }

        /// <summary>Several blasts at once must not add up to a distorted mess.</summary>
        public static float Crowding(float recentLoudness)
        {
            return 1f / (1f + 0.45f * Mathf.Max(0f, recentLoudness));
        }

        /// <summary>Angle from 0 to a quarter turn; cosine and sine of it share the power.</summary>
        private static float Blend(float distance, float from, float to)
        {
            return Mathf.Clamp01((distance - from) / (to - from)) * Mathf.PI * 0.5f;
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
