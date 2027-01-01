using UnityEngine;

namespace JetWars.Audio
{
    public enum EchoSurface { None, Wall, Slope }

    /// <summary>One direction the probe has looked into.</summary>
    public struct EchoSample
    {
        public EchoSurface Surface;
        public float Distance;
        /// <summary>-1 left, 1 right of the jet.</summary>
        public float Side;
    }

    /// <summary>What the surroundings send back: how loud, how late and from which side.</summary>
    public struct EchoMix
    {
        public float City, CityDelay, CityPan;
        public float Hills, HillsDelay, HillsPan;
    }

    /// <summary>Turns measured distances into echoes. No Unity scene needed, so it can be tested.</summary>
    public static class EchoRules
    {
        public const float WallRange = 450f, SlopeRange = 2200f;
        private const float SpeedOfSound = 343f;
        // A later answer would be real, but no longer feel like part of the shot.
        private const float MaxDelay = 1.1f, MinDelay = 0.06f;
        // This many directions with an echo count as surrounded.
        private const float Surrounded = 4f;

        /// <summary>Flat ground answers with no echo of its own, whether it is a field or a street.</summary>
        public static EchoSurface Classify(bool natural, float normalUp, float height, float groundHeight)
        {
            if (!natural) return normalUp < 0.7f || height > groundHeight + 6f ? EchoSurface.Wall : EchoSurface.None;
            return normalUp < 0.8f || height > groundHeight + 60f ? EchoSurface.Slope : EchoSurface.None;
        }

        /// <summary>There and back again at the speed of sound.</summary>
        public static float Delay(float distance)
        {
            return Mathf.Clamp(2f * distance / SpeedOfSound, MinDelay, MaxDelay);
        }

        /// <summary>1 near the ground, almost 0 at 2000 m: how much of a shot rolls on over the land.</summary>
        public static float Ground(float height)
        {
            float x = Mathf.Max(0f, height) / 600f;
            return 1f / (1f + x * x);
        }

        public static EchoMix Mix(EchoSample[] samples)
        {
            EchoMix mix = default;
            mix.City = Gather(samples, EchoSurface.Wall, WallRange, out mix.CityDelay, out mix.CityPan);
            mix.Hills = Gather(samples, EchoSurface.Slope, SlopeRange, out mix.HillsDelay, out mix.HillsPan);
            mix.Hills *= 1f - 0.6f * mix.City; // the hard close echo covers the soft distant one
            return mix;
        }

        private static float Gather(EchoSample[] samples, EchoSurface surface, float range, out float delay, out float pan)
        {
            float nearest = range, side = 0f;
            int count = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                if (samples[i].Surface != surface || samples[i].Distance >= range) continue;
                count++;
                side += samples[i].Side;
                nearest = Mathf.Min(nearest, samples[i].Distance);
            }
            delay = Delay(nearest);
            pan = count > 0 ? 0.6f * side / count : 0f;
            float x = nearest / range;
            return (1f - x * x) * Mathf.Lerp(0.3f, 1f, count / Surrounded) * (count > 0 ? 1f : 0f);
        }
    }
}
