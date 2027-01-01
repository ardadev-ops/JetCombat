using JetWars.Cameras;
using JetWars.Combat;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    public sealed class ExplosionRulesTests
    {
        /// <summary>Was 400 m until v0.24; explosions should now be felt much further away.</summary>
        [Test]
        public void Shake_IsBrutalClose_NoticeableAt800_AndZeroFrom1500Metres()
        {
            Assert.Greater(BlastRules.Shake(1f, 20f), 0.95f);
            Assert.Greater(BlastRules.Shake(1f, 300f), 0.75f);
            Assert.Greater(BlastRules.Shake(1f, 800f), 0.25f);
            Assert.Less(BlastRules.Shake(1f, 800f), 0.55f);
            Assert.AreEqual(0f, BlastRules.Shake(1f, 1500f), 0f);
            Assert.AreEqual(0f, BlastRules.Shake(1f, 3000f), 0f);
            Assert.Less(BlastRules.Shake(0.5f, 50f), BlastRules.Shake(1f, 50f));
        }

        [Test]
        public void Dazzle_IsFullForACloseKill_AndWeakFarAwayOrBehind()
        {
            Assert.Greater(BlastRules.Dazzle(150f, 250f, 1f), 0.95f);
            Assert.Less(BlastRules.Dazzle(150f, 3000f, 1f), 0.15f);
            Assert.Less(BlastRules.Dazzle(150f, 250f, -1f), 0.3f);
        }

        [Test]
        public void Flashes_AreNeverMoreThanThreePerSecond()
        {
            FlashLimiter limiter = new FlashLimiter();
            System.Collections.Generic.List<float> shown = new System.Collections.Generic.List<float>();
            for (int i = 0; i < 1000; i++) if (limiter.Allow(i * 0.01f)) shown.Add(i * 0.01f);
            Assert.Greater(shown.Count, 20);
            for (int i = 3; i < shown.Count; i++) Assert.Greater(shown[i] - shown[i - 3], 1f);
        }

        [Test]
        public void HotAir_TremblesInside_AndCalmsDown()
        {
            Assert.AreEqual(1f, BlastRules.Tremble(0f, 150f, 0f), 0.001f);
            Assert.AreEqual(0f, BlastRules.Tremble(151f, 150f, 0f), 0.001f);
            Assert.AreEqual(0f, BlastRules.Tremble(0f, 150f, 8f), 0.001f);
        }

        [Test]
        public void Fireball_IsAtSeventyPercentAtOnce_ThenOnlyGrowsAndCools()
        {
            Assert.AreEqual(0.7f, FireRules.Growth(FireRules.BurstSeconds, 2.5f), 0.01f);
            float size = 0f, heat = 10f;
            for (float age = 0f; age <= 2.5f; age += 0.02f)
            {
                Assert.GreaterOrEqual(FireRules.Growth(age, 2.5f), size - 0.0001f);
                Assert.LessOrEqual(FireRules.Heat(age, 2.5f), heat);
                size = FireRules.Growth(age, 2.5f);
                heat = FireRules.Heat(age, 2.5f);
            }
            Assert.AreEqual(1f, size, 0.01f);
            Assert.Less(heat, 0.1f);
        }

        [Test]
        public void Fireball_StaysBright_ForHalfASecond_WhateverItsLife()
        {
            foreach (float life in new[] { 1.25f, 1.7f, 2.8f })
            {
                Assert.GreaterOrEqual(FireRules.Heat(0.49f, life), 0.95f);
                Assert.Less(FireRules.Heat(life, life), 0f);
            }
        }

        [Test]
        public void Variants_NeverRepeat_AndAllAppear()
        {
            Assert.IsTrue(ExplosionVariant.All.Length >= 4);
            VariantPicker picker = new VariantPicker(2, new System.Random(3));
            bool[] seen = new bool[ExplosionVariant.All.Length];
            int last = -1;
            for (int i = 0; i < 300; i++)
            {
                int pick = picker.Next(1);
                Assert.IsTrue(pick != last);
                seen[pick] = true;
                last = pick;
            }
            foreach (bool variant in seen) Assert.IsTrue(variant);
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
        public void BreakUp_IsLouderThanTheSmallBlastsBeforeIt()
        {
            // First hit, then six small explosions within two seconds; the memory fades by 1.6 a second.
            float recent = BlastRules.Crowd(1f) + 6f * BlastRules.Crowd(0.6f) - 1.6f * 1.5f;
            Assert.Greater(BlastRules.Crowding(recent), 0.6f / 0.9f);
            Assert.Less(BlastRules.Crowd(0.6f), 0.6f);
        }

        [Test]
        public void BigFire_CarriesFurther_WithinLimits()
        {
            Assert.AreEqual(1f, BlastRules.Reach(75f), 0.001f);
            Assert.Greater(BlastRules.Reach(150f), 1.3f);
            Assert.AreEqual(0.7f, BlastRules.Reach(0f), 0.001f);
            Assert.AreEqual(2f, BlastRules.Reach(5000f), 0.001f);
            // A kill at 500 m pushes other sounds away, an ordinary blast does not.
            Assert.Greater(BlastRules.Deafening(1f, 500f / BlastRules.Reach(150f)), 0.05f);
            Assert.AreEqual(0f, BlastRules.Deafening(1f, 500f), 0f);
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
                Assert.IsTrue(sequence.Count >= 3 && sequence.Count <= KillSequence.MaxBlasts);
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
