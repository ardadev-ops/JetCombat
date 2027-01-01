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
        public const float ShakeRange = 1500f;
        /// <summary>Other sounds give way to an ordinary blast within this distance (metres).</summary>
        public const float DeafRange = 400f;
        // Fire of the blast the distances of the sound rules were made for (metres).
        private const float OrdinaryFire = 75f;

        /// <summary>Shock for the camera, 0..1. Full up to 120 m, still felt at 800 m, exactly 0 at the range.</summary>
        public static float Shake(float power, float distance)
        {
            float near = Mathf.Clamp01((ShakeRange - distance) / (ShakeRange - 120f));
            return Mathf.Clamp01(power) * Mathf.Pow(near, 1.35f);
        }

        /// <summary>How much further the atomic bomb shakes than every other blast. Divide the distance by it.</summary>
        public static float ShakeReach(float fireSize)
        {
            return Mathf.Clamp(fireSize / 160f, 1f, 3f);
        }

        /// <summary>
        /// How much a blast dazzles, 0..1: the share of the picture the fire takes up, less so when it
        /// is off to the side. "facing" is the cosine between view and blast.
        /// </summary>
        public static float Dazzle(float fireSize, float distance, float facing)
        {
            float share = fireSize / Mathf.Max(distance, fireSize * 0.5f);
            return Mathf.Clamp01(share * 2.2f) * Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(facing * 1.6f - 0.3f));
        }

        /// <summary>Trembling 0..1 inside hot, torn air; it calms down over eight seconds.</summary>
        public static float Tremble(float distance, float radius, float age)
        {
            return Mathf.Clamp01(1.4f - 1.4f * distance / radius) * Mathf.Clamp01(1f - age / 8f);
        }

        /// <summary>
        /// Seconds until a blast is heard and felt. Sound reaches the player late, but not as late as in
        /// reality (340 m/s): the kill must still feel linked to its bang.
        /// </summary>
        public static float SoundDelay(float distance)
        {
            return Mathf.Clamp(distance / 1000f, 0f, 0.6f);
        }

        /// <summary>
        /// How much further a big fire carries than an ordinary one. Divide the distance by it before
        /// asking for sound or deafening: "close" begins earlier next to a huge fireball.
        /// </summary>
        public static float Reach(float fireSize)
        {
            return Mathf.Clamp(Mathf.Pow(Mathf.Max(0f, fireSize) / OrdinaryFire, 0.5f), 0.7f, 2f);
        }

        /// <summary>What a blast leaves behind for <see cref="Crowding"/>. Small ones count little, so the big one that follows still hits.</summary>
        public static float Crowd(float loudness)
        {
            return loudness * loudness;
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

        /// <summary>How far a blast pushes all other sound away, 0..1. Nothing beyond <see cref="DeafRange"/>.</summary>
        public static float Deafening(float loudness, float distance)
        {
            return Mathf.Clamp01(loudness) * Mathf.Clamp01(1f - distance / DeafRange);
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
