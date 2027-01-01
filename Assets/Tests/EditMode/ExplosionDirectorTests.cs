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
            for (int i = 0; i < 130; i++) _director.Step(1f); // a wreck now burns for two minutes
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
        public void FrozenRubble_ShowsEachLumpOnce_HoweverManyStepsWereTaken()
        {
            _director.Explode(ExplosionKind.Ground, Vector3.up * 50f, Vector3.up, Vector3.zero);
            Mesh mesh = new Mesh();
            _director.FreezeRubble(mesh);
            int points = mesh.vertexCount;
            Assert.Greater(points, 0);
            for (int i = 0; i < 20; i++) _director.Step(1f / 60f);
            _director.FreezeRubble(mesh);
            Assert.LessOrEqual(mesh.vertexCount, points);
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Marks_StopAtTheirLimit()
        {
            for (int i = 0; i < 200; i++)
            {
                _director.Explode(ExplosionKind.Ground, Vector3.right * i, Vector3.up, Vector3.zero);
                _director.Step(0.5f);
            }
            Assert.LessOrEqual(_director.MarkCount, 48);
            Assert.Greater(_director.MarkCount, 20);
        }

        [Test]
        public void FallenPiece_IsReported_ButIsNoExplosion()
        {
            int pieces = 0, blasts = 0;
            _director.PieceLanded += (position, size, water) => pieces++;
            _director.Exploded += blast => blasts++;
            _director.LandPiece(new RaycastHit { point = Vector3.zero, normal = Vector3.up }, 3f);
            Assert.AreEqual(1, pieces);
            Assert.AreEqual(0, blasts);
        }

        [Test]
        public void Scaled_ChangesLengths_ButNotCounts()
        {
            ExplosionProfile profile = ExplosionProfile.CreateDefault(ExplosionKind.DroneKill), doubled = profile.Scaled(2f);
            Assert.AreEqual(profile.fireballSize * 2f, doubled.fireballSize, 0.01f);
            Assert.AreEqual(profile.smokeSize * 2f, doubled.smokeSize, 0.01f);
            Assert.AreEqual(profile.sparks, doubled.sparks);
            Assert.AreEqual(profile.fireballLife, doubled.fireballLife, 0f);
            Object.DestroyImmediate(profile);
            Object.DestroyImmediate(doubled);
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

        [Test]
        public void AtomicBomb_DestroysMoreThanAnyOther_AndLevelsHousesUntilReleased()
        {
            ExplosionProfile atomic = ExplosionProfile.CreateDefault(ExplosionKind.Atomic), crash = ExplosionProfile.CreateDefault(ExplosionKind.WreckCrash);
            Assert.Greater(atomic.damageRadius, crash.damageRadius * 4f);
            BoxCollider near = House(150f), far = House(2000f);
            Physics.SyncTransforms();
            int objects = _director.ObjectCount;
            _director.Explode(ExplosionKind.Atomic, Vector3.zero, Vector3.up, Vector3.zero);
            for (int i = 0; i < 400; i++) _director.Step(0.05f);
            Assert.IsFalse(near.enabled);
            Assert.IsTrue(far.enabled);
            Assert.AreEqual(objects, _director.ObjectCount);
            _director.Release();
            Assert.IsTrue(near.enabled);
            foreach (Object o in new Object[] { atomic, crash, near.gameObject, far.gameObject }) Object.DestroyImmediate(o);
            SetUpAgain();
        }

        [Test]
        public void AtomicBomb_OnARoof_GoesOffAtTheStreet_ButOnWaterAtItsSurface()
        {
            Assert.Greater(_director.Detonate(new RaycastHit { point = new Vector3(0f, 0.1f, 0f), normal = Vector3.up }).y, -1f);
            Assert.AreEqual(-1.2f, _director.Detonate(new RaycastHit { point = new Vector3(0f, -7f, 0f), normal = Vector3.up }).y, 0.001f);
        }

        private void SetUpAgain()
        {
            Object.DestroyImmediate(_director.gameObject);
            SetUp();
        }

        private static BoxCollider House(float x)
        {
            BoxCollider house = new GameObject("house").AddComponent<BoxCollider>();
            house.size = new Vector3(20f, 60f, 20f);
            house.transform.position = new Vector3(x, 30f, 0f);
            return house;
        }
    }
}
