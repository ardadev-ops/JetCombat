using System;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>Sounds calculated in code, for everything without a suitable recording.</summary>
    public static class ClipSynth
    {
        private const int SampleRate = 22050;

        public static AudioClip Gunshot() => Create("SFX_Cannon", BuildGunshot(SampleRate));
        public static AudioClip Rocket() => Create("SFX_Rocket", BuildRocket(SampleRate));
        public static AudioClip Impact() => Create("SFX_Impact", BuildImpact(SampleRate));
        /// <summary>Pressure of an explosion: a falling deep tone with enough overtones for small speakers.</summary>
        public static AudioClip BlastPunch() => Create("SFX_BlastPunch", BuildPunch(SampleRate));
        /// <summary>Stones and sheet metal raining down.</summary>
        public static AudioClip Rubble() => Create("SFX_Rubble", BuildRubble(SampleRate));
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

        private static float[] BuildGunshot(int sampleRate)
        {
            int length = Mathf.RoundToInt(0.2f * sampleRate);
            float[] data = new float[length];
            System.Random rng = new System.Random(101);
            float bright = 0f, body = 0f, low = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                bright = Mathf.Lerp(bright, noise, 0.75f);
                body = Mathf.Lerp(body, noise, 0.32f);
                low = Mathf.Lerp(low, noise, 0.05f);
                // The blast sits between 300 and 3000 Hz, where every speaker can play it.
                float blast = (body - low) * Mathf.Exp(-34f * t) * 2.6f;
                float crack = (bright - body) * Mathf.Exp(-130f * t) * 1.6f;
                float thump = Mathf.Sin(2f * Mathf.PI * (170f - 380f * t) * t) * Mathf.Exp(-24f * t) * 1.1f;
                float ring = Mathf.Sin(2f * Mathf.PI * 620f * t) * Mathf.Exp(-55f * t) * 0.35f;
                float fade = Mathf.Clamp01((0.2f - t) * 40f);
                data[i] = (float)Math.Tanh((blast + crack + thump + ring) * 1.5f) * (1f - Mathf.Exp(-3000f * t)) * fade * 0.95f;
            }
            return data;
        }

        private static float[] BuildRocket(int sampleRate)
        {
            float[] data = new float[Mathf.RoundToInt(2.2f * sampleRate)];
            System.Random rng = new System.Random(113);
            float low = 0f, body = 0f, crackle = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                float brightness = Mathf.Lerp(0.5f, 0.07f, t / 1.6f);
                body = Mathf.Lerp(body, noise, brightness);
                low = Mathf.Lerp(low, noise, 0.03f);
                crackle = rng.NextDouble() < 0.004 ? 1f : crackle * 0.985f;
                float envelope = (1f - Mathf.Exp(-60f * t)) * Mathf.Exp(-1.5f * t) * Mathf.Clamp01((2.2f - t) * 4f);
                data[i] = Mathf.Clamp((body * (0.8f + crackle * 0.7f) + low * 2.6f) * envelope, -1f, 1f);
            }
            return data;
        }

        private static float[] BuildPunch(int sampleRate)
        {
            float[] data = new float[Mathf.RoundToInt(1.3f * sampleRate)];
            System.Random rng = new System.Random(707);
            float phase = 0f, low = 0f, lower = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                phase += 2f * Mathf.PI * (38f + 85f * Mathf.Exp(-9f * t)) / sampleRate;
                low = Mathf.Lerp(low, (float)(rng.NextDouble() * 2f - 1f), 0.09f);
                lower = Mathf.Lerp(lower, low, 0.03f);
                float tone = Mathf.Sin(phase) + 0.45f * Mathf.Sin(phase * 2f) + 0.25f * Mathf.Sin(phase * 3f);
                float body = tone * Mathf.Exp(-4.2f * t) + (low - lower) * 5f * Mathf.Exp(-6f * t);
                float edge = (1f - Mathf.Exp(-900f * t)) * Mathf.Clamp01((1.3f - t) * 6f);
                data[i] = (float)Math.Tanh(body * 1.5f) * edge * 0.9f;
            }
            return data;
        }

        private static float[] BuildRubble(int sampleRate)
        {
            float[] data = new float[Mathf.RoundToInt(3f * sampleRate)];
            System.Random rng = new System.Random(808);
            // Single impacts, dense at first and then thinning out; each rings briefly at its own pitch.
            for (int n = 0; n < 150; n++)
            {
                double u = rng.NextDouble();
                int start = (int)((0.05 + 2.5 * u * u) * sampleRate);
                float pitch = 260f + 2400f * (float)Math.Pow(rng.NextDouble(), 2.0), decay = 26f + 90f * (float)rng.NextDouble();
                float loud = 0.08f + 0.5f * (float)Math.Pow(rng.NextDouble(), 4.0), grit = 0f;
                int length = Math.Min(data.Length - start, sampleRate / 6);
                for (int i = 0; i < length; i++)
                {
                    float t = i / (float)sampleRate;
                    grit = Mathf.Lerp(grit, (float)(rng.NextDouble() * 2f - 1f), 0.5f);
                    data[start + i] += (Mathf.Sin(2f * Mathf.PI * pitch * t) * 0.45f + grit) * Mathf.Exp(-decay * t) * loud * (1f - Mathf.Exp(-4000f * t));
                }
            }
            for (int i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] * 1.3f) * Mathf.Clamp01((data.Length - i) / (0.2f * sampleRate));
            return data;
        }

        private static float[] BuildImpact(int sampleRate)
        {
            int length = Mathf.RoundToInt(0.1f * sampleRate);
            float[] data = new float[length];
            System.Random rng = new System.Random(202);

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)sampleRate;
                float ping = Mathf.Sin(2f * Mathf.PI * (1150f - 550f * t / 0.1f) * t) * Mathf.Exp(-42f * t) * 0.7f;
                float noise = (float)(rng.NextDouble() * 2f - 1f) * Mathf.Exp(-110f * t) * 0.5f;
                data[i] = Mathf.Clamp(ping + noise, -1f, 1f);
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
