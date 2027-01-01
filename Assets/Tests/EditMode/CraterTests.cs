using System.Collections.Generic;
using JetWars.Combat;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    public sealed class CraterTests
    {
        private static CraterShape Dig(float slope, out bool built)
        {
            CraterShape shape = new CraterShape();
            Vector2 size = CraterShape.SizeFor(62f);
            shape.Begin(size.x, size.y);
            for (int z = 0; z < CraterShape.Samples; z++)
                for (int x = 0; x < CraterShape.Samples; x++) shape.Ground[z * CraterShape.Samples + x] = shape.Offset(x) * slope;
            built = shape.Build(5);
            return shape;
        }

        [Test]
        public void Crater_IsDeepInTheMiddle_HasARim_AndMeetsTheOldGroundAtItsEdge()
        {
            CraterShape shape = Dig(0.2f, out bool built);
            Assert.IsTrue(built);
            Assert.Less(shape.FloorAt(0f, 0f), -shape.Depth * 0.75f);
            Assert.Greater(shape.FloorAt(0f, 0f), -shape.Depth * 1.4f);

            float highest = 0f;
            int edge = 0;
            foreach (Vector3 v in shape.Vertices)
            {
                float far = new Vector2(v.x, v.z).magnitude / shape.Radius, above = v.y - v.x * 0.2f;
                highest = Mathf.Max(highest, above);
                if (far < 0.98f) continue;
                edge++;
                Assert.AreEqual(0f, above, 0.02f);
            }
            Assert.Greater(edge, 50);
            Assert.Greater(highest, shape.Radius * 0.04f);
        }

        [Test]
        public void Crater_MeshAndFloor_SayTheSame()
        {
            CraterShape shape = Dig(0f, out _);
            int off = 0;
            foreach (Vector3 v in shape.Vertices) if (Mathf.Abs(shape.FloorAt(v.x, v.z) - v.y) > shape.Step * 0.5f) off++;
            Assert.Less(off, shape.Vertices.Count / 50);
            foreach (int i in shape.Triangles) Assert.Less(i, shape.Vertices.Count);
        }

        [Test]
        public void Crater_IsNotDugIntoACliff()
        {
            Dig(4f, out bool built);
            Assert.IsFalse(built);
        }

        [Test]
        public void Air_RisesInsideTheRing_AndSinksOutside()
        {
            SmokeSwirl still = new SmokeSwirl(), rolling = new SmokeSwirl();
            rolling.Roll(Vector3.zero, 100f);
            rolling.Step(0f);
            Vector3 centre = Vector3.up * 35f, inside = centre + Vector3.right * 25f, outside = centre + Vector3.right * 62f;
            Assert.Greater(rolling.At(inside).y - still.At(inside).y, 5f);
            Assert.Less(rolling.At(outside).y - still.At(outside).y, -5f);
        }

        [Test]
        public void Route_IsFollowedToItsEnd()
        {
            RouteFollower route = new RouteFollower();
            route.Path.AddRange(new List<Vector2> { Vector2.zero, new Vector2(300f, 0f), new Vector2(300f, 400f) });
            route.Restart();
            Assert.AreEqual(130f, route.Aim(Vector2.zero, 130f).x, 0.01f);
            Vector2 around = route.Aim(new Vector2(250f, 0f), 130f);
            Assert.AreEqual(300f, around.x, 0.01f);
            Assert.AreEqual(80f, around.y, 0.01f);
            Vector2 place = Vector2.zero;
            for (int i = 0; i < 400 && !route.IsDone; i++) place += (route.Aim(place, 60f) - place).normalized * 5f;
            Assert.IsTrue(route.IsDone);
        }

        [Test]
        public void Cover_CountsTheTowersAround()
        {
            const int side = 40;
            bool[] free = new bool[side * side];
            for (int i = 0; i < free.Length; i++) free[i] = true;
            free[20 * side + 20] = free[20 * side + 22] = false;
            byte[] cover = new byte[free.Length];
            FlightRoutes.MeasureCover(free, cover, side);
            Assert.AreEqual(2, cover[18 * side + 21]);
            Assert.AreEqual(1, cover[20 * side + 13]);
            Assert.AreEqual(0, cover[0]);
        }
    }
}
