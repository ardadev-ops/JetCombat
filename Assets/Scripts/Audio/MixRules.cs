using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>Small rules of the mix that need no Unity scene.</summary>
    public static class MixRules
    {
        /// <summary>How much would be missed if this voice stopped now: 0 when finished, falling while it fades out.</summary>
        public static float VoiceWeight(float volume, double start, double end, double now)
        {
            if (now >= end) return 0f;
            if (now <= start) return volume;
            float left = (float)((end - now) / (end - start));
            return volume * left * left;
        }

        /// <summary>A rocket motor racing away: loud at the wing, still there a kilometre out.</summary>
        public static float MotorLoudness(float distance)
        {
            return 1f / (1f + Mathf.Pow(Mathf.Max(0f, distance) / 170f, 1.4f));
        }

        /// <summary>Air swallows the high notes first (cutoff in Hz).</summary>
        public static float AirCutoff(float distance)
        {
            return Mathf.Lerp(900f, 20000f, Mathf.Exp(-Mathf.Max(0f, distance) / 320f));
        }
    }
}
