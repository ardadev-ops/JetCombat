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

        [Test]
        public void EveryRail_HasItsOwnPlace()
        {
            Vector3[] rails = JetMissiles.RailPositions;
            Assert.AreEqual(6, rails.Length);
            for (int i = 0; i < rails.Length; i += 2) Assert.AreEqual(0f, rails[i].x + rails[i + 1].x, 0.001f);
        }

        [Test]
        public void Bomb_HitsWhereTheSightSays()
        {
            GameObject floor = new GameObject("floor");
            floor.AddComponent<BoxCollider>().size = new Vector3(20000f, 2f, 20000f);
            Physics.SyncTransforms();
            Vector3 position = new Vector3(0f, 501f, 0f), velocity = BombRules.Release(Vector3.forward * 200f, Vector3.forward);
            Assert.IsTrue(BombRules.Predict(position, velocity, out RaycastHit expected, out float seconds));
            Assert.AreEqual(Mathf.Sqrt(2f * 500f / Ballistics.Gravity), seconds, 0.05f);
            RaycastHit hit;
            for (int i = 0; ; i++)
            {
                Assert.Less(i, 1000);
                Vector3 step = Ballistics.Step(ref velocity, 1f / 47f);
                if (BombRules.Blocked(position, step, out hit)) break;
                position += step;
            }
            Assert.Less(Vector3.Distance(expected.point, hit.point), 5f);
            Object.DestroyImmediate(floor);
        }

        [Test]
        public void BombWave_KillsLaterFurtherOut_AndNothingBeyondItsReach()
        {
            Assert.IsFalse(BombRules.Reaches(900f, 1f, 1000f));
            Assert.IsTrue(BombRules.Reaches(900f, 2f, 1000f));
            Assert.IsFalse(BombRules.Reaches(1100f, 60f, 1000f));
        }
    }
}
