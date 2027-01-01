using System;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>Sounds calculated in code, for everything without a suitable recording.</summary>
    public static class ClipSynth
    {
        private const int SampleRate = 22050;

        public static AudioClip Airbrake() => Create("SFX_Airbrake", BuildAirbrakeLoop(SampleRate));
        public static AudioClip Buffet() => Create("SFX_Buffet", BuildNoiseLoop(SampleRate, 606, 0.08f, 4f));
        public static AudioClip SeekerTone() => Create("SFX_Seeker", BuildTone(0.07f, 1150f, 1150f, 0f));
        /// <summary>Two rising sweeps and a short pause.</summary>
        public static AudioClip PullUp() => Create("SFX_PullUp", BuildTone(0.24f, 620f, 1250f, 0.06f, 2, 0.2f));
        public static AudioClip StallHorn() => Create("SFX_Stall", BuildTone(0.16f, 420f, 420f, 0.1f, 1, 0.08f));

        private static AudioClip Create(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float[] BuildTone(float seconds, float from, float to, float gap, int repeats = 1, float pause = 0f)
        {
            int tone = Mathf.RoundToInt(seconds * SampleRate), step = tone + Mathf.RoundToInt(gap * SampleRate);
            float[] data = new float[step * repeats + Mathf.RoundToInt(pause * SampleRate)];
            for (int r = 0; r < repeats; r++)
            {
                float phase = 0f;
                for (int i = 0; i < tone; i++)
                {
                    float edge = Mathf.Clamp01(Mathf.Min(i, tone - 1 - i) / (0.008f * SampleRate));
                    phase += 2f * Mathf.PI * Mathf.Lerp(from, to, i / (float)tone) / SampleRate;
                    data[r * step + i] = Mathf.Sin(phase) * 0.5f * edge;
                }
            }
            return data;
        }

        private static float[] BuildNoiseLoop(int sampleRate, int seed, float cutoff, float gain)
        {
            int length = sampleRate * 2;
            int overlap = Mathf.RoundToInt(0.1f * sampleRate);
            float[] data = new float[length + overlap];
            System.Random rng = new System.Random(seed);
            float first = 0f, second = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                first = Mathf.Lerp(first, (float)(rng.NextDouble() * 2f - 1f), cutoff);
                second = Mathf.Lerp(second, first, cutoff * 2f);
                data[i] = Mathf.Clamp(second * gain, -1f, 1f);
            }
            return CloseLoop(data, length, overlap);
        }

        private static float[] BuildAirbrakeLoop(int sampleRate)
        {
            int length = sampleRate;
            int overlap = Mathf.RoundToInt(0.05f * sampleRate);
            float[] data = new float[length + overlap];
            System.Random rng = new System.Random(505);
            float lp = 0f;

            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                lp = Mathf.Lerp(lp, noise, 0.25f);
                float hiss = (noise - lp) * (0.75f + 0.15f * Mathf.Sin(2f * Mathf.PI * 6f * t));
                data[i] = Mathf.Clamp(hiss * 0.55f, -1f, 1f);
            }
            return CloseLoop(data, length, overlap);
        }

        private static float[] CloseLoop(float[] data, int length, int overlap)
        {
            for (int i = 0; i < overlap; i++)
            {
                data[i] = Mathf.Lerp(data[length + i], data[i], i / (float)overlap);
            }
            Array.Resize(ref data, length);
            return data;
        }
    }
}
