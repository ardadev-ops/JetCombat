using JetWars.Core;
using NUnit.Framework;

namespace JetWars.Tests
{
    public sealed class HealthPoolTests
    {
        [Test]
        public void Damage_ReportsTheKillExactlyOnce()
        {
            HealthPool health = new HealthPool(100f);
            Assert.IsFalse(health.Damage(60f));
            Assert.IsTrue(health.Damage(60f));
            Assert.IsFalse(health.Damage(60f), "a dead target must not count as a second kill");
            Assert.AreEqual(0f, health.Current);
        }

        [Test]
        public void Damage_IgnoresNegativeAmounts()
        {
            HealthPool health = new HealthPool(100f);
            health.Damage(-50f);
            Assert.AreEqual(100f, health.Current);
        }

        [Test]
        public void Repair_StopsAtTheMaximum()
        {
            HealthPool health = new HealthPool(100f);
            health.Damage(30f);
            health.Repair(500f);
            Assert.AreEqual(1f, health.Fraction);
        }

        [Test]
        public void Repair_DoesNotReviveButRefillDoes()
        {
            HealthPool health = new HealthPool(100f);
            health.Kill();
            health.Repair(50f);
            Assert.IsFalse(health.IsAlive);
            health.Refill();
            Assert.IsTrue(health.IsAlive);
        }
    }
}
