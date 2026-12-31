using JetWars.Combat;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    public sealed class BallisticsTests
    {
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void CompensatedRound_PassesThroughTheAimPoint_AtEveryFrameRate(int fps)
        {
            Vector3 aim = new Vector3(100f, 60f, 1500f);
            const float speed = 1300f;
            Vector3 position = Vector3.zero;
            Vector3 velocity = Ballistics.CompensateDrop(position, aim, speed).normalized * speed;
            float closest = float.MaxValue;
            for (int i = 0; i < fps * 2; i++)
            {
                Vector3 step = Ballistics.Step(ref velocity, 1f / fps);
                Vector3 nearest = MissileGuidance.ClosestApproach(step.normalized, step.magnitude, aim - position);
                closest = Mathf.Min(closest, (aim - position - nearest).magnitude);
                position += step;
            }
            Assert.Less(closest, 0.5f);
        }

        [Test]
        public void WithoutCompensation_TheRoundFallsShort()
        {
            Vector3 position = Vector3.zero, velocity = Vector3.forward * 1000f;
            for (int i = 0; i < 60; i++) position += Ballistics.Step(ref velocity, 1f / 60f);
            Assert.AreEqual(-4.9f, position.y, 0.05f);
        }
    }
}
