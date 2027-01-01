using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>When the air around the jet turns into visible vapour. Each value is 0..1.</summary>
    public static class VapourRules
    {
        /// <summary>Fog on the upper side of the wing: the harder the pull, the lower the pressure there.</summary>
        public static float Wing(float load, float startG, float fullG)
        {
            return Mathf.Clamp01((load - startG) / Mathf.Max(0.1f, fullG - startG));
        }

        /// <summary>
        /// Cone near the speed of sound. Full throttle alone already cruises at Mach 1, so the cone only
        /// shows while the jet accelerates through the range; otherwise it would never go away.
        /// </summary>
        public static float Cone(float speed, float acceleration, float fromSpeed, float toSpeed)
        {
            float middle = (fromSpeed + toSpeed) * 0.5f, half = Mathf.Max(1f, (toSpeed - fromSpeed) * 0.5f);
            float inRange = Mathf.Clamp01((1f - Mathf.Abs(speed - middle) / half) * 3f);
            return inRange * Mathf.Clamp01((acceleration - 5f) / 20f);
        }
    }
}
