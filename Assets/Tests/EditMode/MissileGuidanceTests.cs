using JetWars.Combat;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    public sealed class MissileGuidanceTests
    {
        private const float TurnRate = 85f;
        private const float Speed = 700f;

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void HitsATargetFlyingStraightAcross_AtEveryFrameRate(int fps)
        {
            Assert.IsTrue(Chase(new Vector3(300f, 40f, 1500f), new Vector3(-150f, 0f, 0f), fps));
        }

        [Test]
        public void HitsATargetFlyingAway()
        {
            Assert.IsTrue(Chase(new Vector3(0f, 0f, 2000f), new Vector3(0f, 0f, 150f), 60));
        }

        [Test]
        public void GivesUpOnATargetBehindIt()
        {
            Vector3 direction = Vector3.forward;
            Assert.IsFalse(MissileGuidance.TrySteer(ref direction, new Vector3(0f, 0f, -500f), Vector3.zero, Speed, TurnRate, 0.02f));
            Assert.AreEqual(1f, direction.z, 0.0001f);
        }

        [Test]
        public void NeverTurnsFasterThanItsTurnRate()
        {
            Vector3 direction = Vector3.forward;
            MissileGuidance.TrySteer(ref direction, new Vector3(1000f, 0f, 0f), Vector3.zero, Speed, TurnRate, 0.1f);
            Assert.AreEqual(8.5f, Vector3.Angle(Vector3.forward, direction), 0.05f);
        }

        [Test]
        public void TurnsGetWiderWithSpeed()
        {
            float slow = MissileGuidance.TurnRateAt(300f, 50f, 85f), fast = MissileGuidance.TurnRateAt(800f, 50f, 85f);
            Assert.AreEqual(85f, slow, 0.01f);
            Assert.AreEqual(35.1f, fast, 0.2f);
        }

        [Test]
        public void FastStepCannotJumpOverTheTarget()
        {
            Assert.IsTrue(MissileGuidance.PassesWithin(Vector3.forward, 60f, new Vector3(5f, 0f, 30f), 14f));
            Assert.IsFalse(MissileGuidance.PassesWithin(Vector3.forward, 60f, new Vector3(20f, 0f, 30f), 14f));
        }

        private static bool Chase(Vector3 target, Vector3 targetVelocity, int fps)
        {
            Vector3 position = Vector3.zero, direction = Vector3.forward;
            float dt = 1f / fps;
            for (float time = 0f; time < 9f; time += dt)
            {
                target += targetVelocity * dt;
                if (!MissileGuidance.TrySteer(ref direction, target - position, targetVelocity, Speed, TurnRate, dt)) return false;
                if (MissileGuidance.PassesWithin(direction, Speed * dt, target - position, 14f)) return true;
                position += direction * (Speed * dt);
            }
            return false;
        }
    }
}
