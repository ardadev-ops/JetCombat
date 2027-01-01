using JetWars.Cameras;
using JetWars.Combat;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    public sealed class ExplosionRulesTests
    {
        [Test]
        public void Shake_IsStrongCloseBy_AndZeroFrom400Metres()
        {
            Assert.Greater(BlastRules.Shake(1f, 20f), 0.85f);
            Assert.Less(BlastRules.Shake(1f, 250f), BlastRules.Shake(1f, 100f));
            Assert.AreEqual(0f, BlastRules.Shake(1f, 400f), 0f);
            Assert.AreEqual(0f, BlastRules.Shake(1f, 3000f), 0f);
            Assert.Less(BlastRules.Shake(0.5f, 50f), BlastRules.Shake(1f, 50f));
        }

        [Test]
        public void Shaking_StaysInLimits_AndDiesAwayWithinASecond()
        {
            BlastShake shake = new BlastShake();
            for (int i = 0; i < 10; i++) shake.Add(1f, Vector3.up);
            float time = 0f, largest = 0f;
            while (shake.Shock > 0f && time < 5f)
            {
                shake.Step(0.01f);
                largest = Mathf.Max(largest, shake.Offset.magnitude);
                Assert.LessOrEqual(shake.Offset.magnitude, BlastShake.MaxOffset + 0.001f);
                Assert.LessOrEqual(Mathf.Max(shake.Roll, -shake.Roll), BlastShake.MaxRoll + 0.001f);
                time += 0.01f;
            }
            Assert.Greater(largest, 0.3f);
            Assert.Less(time, 1f);
            shake.Step(0.01f);
            Assert.AreEqual(0f, shake.Offset.magnitude, 0f);
        }

        [Test]
        public void Sound_FadesFromNearOverMidToFar()
        {
            BlastLayers near = BlastRules.Sound(1f, 1f, 30f), mid = BlastRules.Sound(1f, 1f, 600f), far = BlastRules.Sound(1f, 1f, 2200f);
            Assert.AreEqual(1f, near.Near, 0.01f);
            Assert.AreEqual(0f, near.Mid + near.Far, 0.001f);
            Assert.Greater(mid.Mid, 5f * (mid.Near + mid.Far));
            Assert.Greater(far.Far, 0.3f);
            Assert.AreEqual(0f, far.Near + far.Mid, 0.001f);
            Assert.Less(far.Pressure + far.Debris, 0.1f);
        }

        [Test]
        public void Sound_NeverJumps_WithDistance()
        {
            float last = Power(0f);
            for (float d = 10f; d < 4000f; d += 10f)
            {
                float power = Power(d);
                Assert.LessOrEqual(power, last + 0.0001f);
                Assert.Less(last - power, 0.03f);
                last = power;
            }
        }

        private static float Power(float distance)
        {
            BlastLayers s = BlastRules.Sound(1f, 1f, distance);
            return Mathf.Sqrt(s.Near * s.Near + s.Mid * s.Mid + s.Far * s.Far);
        }

        [Test]
        public void Bang_StaysCloseToTheKill()
        {
            Assert.AreEqual(0.3f, BlastRules.SoundDelay(300f), 0.001f);
            Assert.AreEqual(0.6f, BlastRules.SoundDelay(5000f), 0.001f);
            Assert.AreEqual(0f, BlastRules.Deafening(1f, BlastRules.ShakeRange), 0f);
        }

        [Test]
        public void ManyBlasts_GetQuieterEach_ButLouderTogether()
        {
            Assert.AreEqual(1f, BlastRules.Crowding(0f), 0f);
            Assert.Greater(4f * BlastRules.Crowding(3f), BlastRules.Crowding(0f));
            Assert.Less(BlastRules.Crowding(3f), 0.5f);
        }

        [Test]
        public void Surface_TellsGroundBuildingAndWaterApart()
        {
            Vector3 wall = Vector3.right, up = Vector3.up;
            Assert.AreEqual(ExplosionKind.Ground, BlastRules.Surface(true, up, 40f, -1.2f, false));
            Assert.AreEqual(ExplosionKind.Ground, BlastRules.Surface(false, up, 0.2f, -1.2f, false)); // runway
            Assert.AreEqual(ExplosionKind.Building, BlastRules.Surface(false, wall, 1f, -1.2f, false));
            Assert.AreEqual(ExplosionKind.Building, BlastRules.Surface(false, up, 80f, -1.2f, true)); // roof
            Assert.AreEqual(ExplosionKind.WreckCrash, BlastRules.Surface(true, up, 5f, -1.2f, true));
            Assert.AreEqual(ExplosionKind.Water, BlastRules.Surface(true, up, -6f, -1.2f, true));
        }

        [Test]
        public void KillSequence_IsAnEvent_AndNeverTheSame()
        {
            System.Random random = new System.Random(5);
            KillSequence sequence = new KillSequence();
            float firstBreak = 0f;
            bool varies = false;
            for (int run = 0; run < 200; run++)
            {
                sequence.Start(random);
                Assert.IsTrue(sequence.Count >= 2 && sequence.Count <= KillSequence.MaxBlasts);
                Assert.Greater(sequence.BlastTime(0), 0.3f); // the pause after the hit
                for (int i = 1; i < sequence.Count; i++) Assert.Greater(sequence.BlastTime(i), sequence.BlastTime(i - 1));
                Assert.Greater(sequence.BreakUp, sequence.BlastTime(sequence.Count - 1));
                Assert.Less(sequence.BreakUp, 2.6f);
                if (run == 0) firstBreak = sequence.BreakUp;
                else if (Mathf.Max(sequence.BreakUp - firstBreak, firstBreak - sequence.BreakUp) > 0.2f) varies = true;
            }
            Assert.IsTrue(varies);
        }

        [Test]
        public void KillSequence_ReportsEveryBlastOnce()
        {
            KillSequence sequence = new KillSequence();
            sequence.Start(new System.Random(9));
            int blasts = 0, breaks = 0;
            for (float age = 0f; age < 5f; age += 0.02f)
            {
                while (sequence.TakeBlast(age)) blasts++;
                if (sequence.TakeBreakUp(age)) breaks++;
            }
            Assert.AreEqual(sequence.Count, blasts);
            Assert.AreEqual(1, breaks);
        }

        [Test]
        public void Fires_NeverExceedTheLimit_InTenMinutesOfFighting()
        {
            BurnSlots fires = new BurnSlots(8);
            int lit = 0;
            for (int second = 0; second < 600; second++)
            {
                if (second % 2 == 0)
                {
                    int slot = fires.Ignite(60f);
                    Assert.IsTrue(slot >= 0 && slot < 8);
                    Assert.Less(fires.Age(slot), 0.01f);
                    lit++;
                }
                fires.Step(1f);
                Assert.IsTrue(fires.Burning <= 8);
            }
            Assert.AreEqual(300, lit);
            for (int i = 0; i < 61; i++) fires.Step(1f);
            Assert.AreEqual(0, fires.Burning);
        }

        [Test]
        public void OldestFire_FadesOut_InsteadOfVanishing()
        {
            BurnSlots fires = new BurnSlots(3);
            int oldest = fires.Ignite(60f);
            fires.Step(5f);
            fires.Ignite(60f);
            fires.Step(5f);
            Assert.AreEqual(1f, fires.Strength(oldest), 0.001f);
            fires.Ignite(60f); // the last free slot: the oldest starts to die down
            fires.Step(BurnSlots.FadeSeconds * 0.5f);
            Assert.AreEqual(0.5f, fires.Strength(oldest), 0.01f);
            fires.Step(BurnSlots.FadeSeconds * 0.5f + 0.01f);
            Assert.AreEqual(2, fires.Burning);
        }
    }
}
