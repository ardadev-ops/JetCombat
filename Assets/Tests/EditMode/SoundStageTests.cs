using System;
using JetWars.Audio;
using NUnit.Framework;

namespace JetWars.Tests
{
    public sealed class SoundStageTests
    {
        private const float Frame = 1f / 60f;

        private static EchoSample[] Around(EchoSurface surface, float distance, int count)
        {
            EchoSample[] samples = new EchoSample[16];
            for (int i = 0; i < count; i++) samples[i] = new EchoSample { Surface = surface, Distance = distance };
            return samples;
        }

        [Test]
        public void Echo_HighUp_IsAlmostSilent()
        {
            EchoMix mix = EchoRules.Mix(new EchoSample[16]);
            Assert.AreEqual(0f, mix.City + mix.Hills, 0f);
            Assert.Less(EchoRules.Ground(2000f), 0.1f);
            Assert.Greater(EchoRules.Ground(100f), 0.9f);
        }

        [Test]
        public void Echo_CityIsQuick_HillsAreLate()
        {
            EchoMix city = EchoRules.Mix(Around(EchoSurface.Wall, 80f, 6)), hills = EchoRules.Mix(Around(EchoSurface.Slope, 700f, 6));
            Assert.Greater(city.City, 0.9f);
            Assert.AreEqual(0f, city.Hills, 0f);
            Assert.Less(city.CityDelay, 0.5f);
            Assert.Greater(hills.Hills, 0.8f);
            Assert.AreEqual(1.1f, hills.HillsDelay, 0.001f);
        }

        [Test]
        public void Echo_OneLonelyHouse_AnswersSoftly()
        {
            Assert.Less(EchoRules.Mix(Around(EchoSurface.Wall, 80f, 1)).City, 0.55f);
        }

        [Test]
        public void Echo_FlatGround_IsNoWall()
        {
            Assert.IsTrue(EchoRules.Classify(true, 1f, 5f, 0f) == EchoSurface.None);
            Assert.IsTrue(EchoRules.Classify(false, 1f, 0.2f, 0f) == EchoSurface.None);
            Assert.IsTrue(EchoRules.Classify(false, 1f, 60f, 0f) == EchoSurface.Wall);
            Assert.IsTrue(EchoRules.Classify(true, 0.6f, 20f, 0f) == EchoSurface.Slope);
        }

        [Test]
        public void Limiter_NeverExceedsTheCeiling()
        {
            PeakLimiter limiter = new PeakLimiter(48000) { Ceiling = 0.89f };
            Random random = new Random(3);
            float highest = 0f;
            for (int block = 0; block < 200; block++)
            {
                float[] data = new float[2048];
                float level = block % 7 == 0 ? 6f : 0.3f;
                for (int i = 0; i < data.Length; i++) data[i] = level * (float)(random.NextDouble() * 2.0 - 1.0);
                limiter.Process(data, 2);
                foreach (float value in data) highest = Math.Max(highest, Math.Abs(value));
            }
            Assert.LessOrEqual(highest, 0.8901f);
            Assert.Greater(highest, 0.8f);
        }

        [Test]
        public void Limiter_LeavesQuietSoundAlone()
        {
            PeakLimiter limiter = new PeakLimiter(48000);
            float[] data = new float[4800];
            for (int i = 0; i < data.Length; i++) data[i] = 0.5f * (float)Math.Sin(i * 0.05);
            float[] original = (float[])data.Clone();
            limiter.Process(data, 1);
            int delay = Math.Max(8, (int)(48000 * 0.003f)) - 1;
            for (int i = delay; i < data.Length; i++) Assert.AreEqual(original[i - delay], data[i], 0.0001f);
        }

        [Test]
        public void Blast_PushesTheRestAway_WhenTheSoundArrives_AndLetsItReturn()
        {
            BlastDuck duck = new BlastDuck();
            duck.Add(1f, 0.3f);
            for (float t = 0f; t < 0.25f; t += Frame) duck.Step(false, Frame);
            Assert.AreEqual(1f, duck.Background, 0f);
            for (float t = 0f; t < 0.25f; t += Frame) duck.Step(false, Frame);
            Assert.Less(duck.Background, 0.2f);
            Assert.Greater(duck.Weapons, 0.5f);
            Assert.Greater(duck.Dull, 0.8f);
            for (float t = 0f; t < 2.5f; t += Frame) duck.Step(false, Frame);
            Assert.AreEqual(1f, duck.Background, 0.001f);
            Assert.AreEqual(0f, duck.Dull, 0.001f);
        }

        [Test]
        public void Blast_ManyInARow_DoNotKeepTheEarsShut()
        {
            BlastDuck duck = new BlastDuck();
            float dull = 0f;
            for (int i = 0; i < 600; i++)
            {
                if (i % 30 == 0) duck.Add(1f, 0f);
                duck.Step(true, Frame);
                if (duck.Dull > 0.5f) dull += Frame;
            }
            Assert.Less(dull, 5f);
        }

        [Test]
        public void Voices_FinishedOnesGoFirst_ThenFadingOnes()
        {
            Assert.AreEqual(0f, MixRules.VoiceWeight(1f, 0.0, 2.0, 3.0), 0f);
            Assert.AreEqual(0.5f, MixRules.VoiceWeight(0.5f, 1.0, 2.0, 0.5), 0f);
            Assert.Less(MixRules.VoiceWeight(1f, 0.0, 2.0, 1.5), 0.1f);
        }

        [Test]
        public void Motor_GetsQuieterAndDuller_WithDistance()
        {
            Assert.Greater(MixRules.MotorLoudness(20f), 0.9f);
            Assert.Less(MixRules.MotorLoudness(1000f), 0.12f);
            Assert.Greater(MixRules.AirCutoff(10f), 15000f);
            Assert.Less(MixRules.AirCutoff(1000f), 2000f);
        }
    }
}
