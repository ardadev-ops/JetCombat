using System;
using JetWars.Combat;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JetWars.Tests
{
    public sealed class ExplosionDirectorTests
    {
        private ExplosionDirector _director;

        [SetUp]
        public void SetUp()
        {
            _director = new GameObject("Explosions").AddComponent<ExplosionDirector>();
            _director.Setup();
        }

        [TearDown]
        public void TearDown()
        {
            _director.Release();
            Object.DestroyImmediate(_director.gameObject);
        }

        [Test]
        public void HundredsOfExplosions_CreateNoNewObjects_AndBurnOut()
        {
            int objects = _director.ObjectCount;
            for (int i = 0; i < 300; i++)
            {
                _director.Explode((ExplosionKind)(i % 8), Vector3.up * 100f, Vector3.up, Vector3.zero);
                _director.Step(2f); // ten minutes in all
                Assert.LessOrEqual(_director.FireCount, 8);
            }
            Assert.AreEqual(objects, _director.ObjectCount);
            for (int i = 0; i < 70; i++) _director.Step(1f);
            Assert.AreEqual(0, _director.FireCount);
        }

        [Test]
        public void EveryExplosion_IsReportedOnce_WithItsKind()
        {
            int reports = 0;
            ExplosionKind last = ExplosionKind.Water;
            _director.Exploded += blast => { reports++; last = blast.Kind; };
            foreach (ExplosionKind kind in Enum.GetValues(typeof(ExplosionKind)))
            {
                _director.ExplodeInAir(kind, Vector3.zero, Vector3.zero);
                Assert.AreEqual(kind, last);
            }
            Assert.AreEqual(Enum.GetValues(typeof(ExplosionKind)).Length, reports);
        }

        [Test]
        public void Profiles_TellAirGroundAndBuildingApart()
        {
            ExplosionProfile air = ExplosionProfile.CreateDefault(ExplosionKind.MissileAir), ground = ExplosionProfile.CreateDefault(ExplosionKind.Ground),
                building = ExplosionProfile.CreateDefault(ExplosionKind.Building);
            Assert.AreEqual(0, air.dust);
            Assert.AreEqual(0f, air.burnSeconds);
            Assert.Greater(ground.dustSpeed, building.dustSpeed);
            Assert.Greater(building.dustColor.grayscale, ground.dustColor.grayscale + 0.2f);
            Object.DestroyImmediate(air);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(building);
        }
    }
}
