using JetWars.Combat;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    /// <summary>The world remembers where something blew up.</summary>
    public sealed class DamageMapTests
    {
        private DamageMap _map;

        [SetUp]
        public void Create()
        {
            _map = new DamageMap(4500f);
        }

        [Test]
        public void Damage_IsWorstInTheCore_AndEndsOutside()
        {
            _map.Add(new Vector3(100f, 20f, -300f), 90f, 1f, 0f);
            float core = _map.At(new Vector3(100f, 20f, -300f)), edge = _map.At(new Vector3(180f, 20f, -300f));
            Assert.Greater(core, 0.95f);
            Assert.Greater(edge, 0.1f);
            Assert.Less(edge, core);
            Assert.AreEqual(0f, _map.At(new Vector3(100f + 90f * DamageMap.Fallout + 1f, 20f, -300f)));
        }

        [Test]
        public void AnUntouchedWorld_HasNoDamage()
        {
            Assert.AreEqual(0f, _map.At(Vector3.zero));
            Assert.AreEqual(0f, _map.At(new Vector3(99999f, 0f, 0f)));
        }

        [Test]
        public void SecondHitAtTheSamePlace_DeepensTheOldOne()
        {
            _map.Add(Vector3.zero, 60f, 1f, 0f);
            for (int i = 0; i < 30; i++) _map.Add(new Vector3(5f, 0f, 0f), 60f, 1f, 1f + i);
            Assert.AreEqual(1, _map.Count);
            Assert.Greater(_map.Places[0].w, 60f);
            Assert.LessOrEqual(_map.Places[0].w, 60f * 1.4f + 0.01f);
            Assert.AreEqual(0f, _map.Hits[0].y, "The trees fell at the first hit.");
            Assert.AreEqual(30f, _map.Hits[0].z, "It burns again.");
        }

        [Test]
        public void WhenFull_TheSmallestMakesRoom()
        {
            _map.Add(new Vector3(-4000f, 0f, -4000f), 20f, 1f, 0f);
            for (int i = 1; i < DamageMap.Capacity; i++) _map.Add(Place(i), 90f, 1f, i);
            Assert.AreEqual(DamageMap.Capacity, _map.Count);
            _map.Add(new Vector3(4000f, 0f, 4000f), 90f, 1f, 999f);
            Assert.AreEqual(DamageMap.Capacity, _map.Count);
            Assert.AreEqual(0f, _map.At(new Vector3(-4000f, 0f, -4000f)));
            Assert.Greater(_map.At(new Vector3(4000f, 0f, 4000f)), 0.9f);
        }

        [Test]
        public void ManyHitsInOneCell_KeepTheLargest()
        {
            for (int i = 0; i < 20; i++) _map.Add(new Vector3(5f + i % 5 * 18f, i * 40f, 5f + i / 5 * 20f), 30f, 1f, i);
            _map.Add(new Vector3(45f, 0f, 45f), 95f, 1f, 50f);
            Assert.Greater(_map.At(new Vector3(45f, 0f, 45f)), 0.9f);
        }

        [Test]
        public void Clear_MakesTheWorldWhole()
        {
            _map.Add(Vector3.zero, 90f, 1f, 0f);
            _map.Clear();
            Assert.AreEqual(0, _map.Count);
            Assert.AreEqual(0f, _map.At(Vector3.zero));
        }

        private static Vector3 Place(int i)
        {
            return new Vector3(-3000f + i % 12 * 300f, 0f, -3000f + i / 12 * 300f);
        }
    }
}
