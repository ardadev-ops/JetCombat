using JetWars.Audio;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    public sealed class AudioRulesTests
    {
        private static readonly Vector3 Ahead = new Vector3(0f, 0f, 500f);

        [Test]
        public void Doppler_SameVelocity_LeavesThePitchAlone()
        {
            Vector3 velocity = new Vector3(0f, 0f, 300f);
            Assert.AreEqual(1f, Doppler.Pitch(Ahead, velocity, Vector3.zero, velocity), 0.001f);
        }

        [Test]
        public void Doppler_Passing_DropsFromHighToLow()
        {
            Vector3 towards = new Vector3(0f, 0f, -100f);
            Assert.AreEqual(340f / 240f, Doppler.Pitch(Ahead, towards, Vector3.zero, Vector3.zero), 0.001f);
            Assert.AreEqual(340f / 440f, Doppler.Pitch(-Ahead, towards, Vector3.zero, Vector3.zero), 0.001f);
        }

        [Test]
        public void Doppler_Supersonic_StaysFinite()
        {
            Vector3 fast = new Vector3(0f, 0f, 700f);
            Assert.AreEqual(2f, Doppler.Pitch(Ahead, -fast, Vector3.zero, Vector3.zero), 0.001f);
            Assert.AreEqual(0.5f, Doppler.Pitch(Ahead, Vector3.zero, Vector3.zero, -fast), 0.001f);
        }

        [Test]
        public void Spool_LagsBehindTheThrottle()
        {
            EngineSpool spool = new EngineSpool();
            for (int i = 0; i < 30; i++) spool.Step(1f, 1f / 60f);
            Assert.Less(spool.Rpm, 0.5f);
            for (int i = 0; i < 120; i++) spool.Step(1f, 1f / 60f);
            Assert.AreEqual(1f, spool.Rpm, 0.001f);
        }

        [Test]
        public void Layers_KeepTheSamePower_AtEveryRpm()
        {
            for (int i = 0; i <= 20; i++)
            {
                EngineSpool spool = new EngineSpool();
                spool.Reset(i / 20f);
                Assert.AreEqual(1f, spool.LayerWeights().sqrMagnitude, 0.001f);
                Assert.LessOrEqual(spool.LayerPitch(0f), 1.19f);
                Assert.GreaterOrEqual(spool.LayerPitch(1f), 0.84f);
            }
        }
    }
}
