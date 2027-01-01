using System.Collections.Generic;
using JetWars.Ports.Effekseer;
using JetWars.Ports.Jolt;
using JetWars.Ports.MeshOptimizer;
using JetWars.Ports.Ozz;
using JetWars.Ports.Recast;
using JetWars.Ports.Transvoxel;
using JetWars.Ports.WickedEngine;
using NUnit.Framework;
using UnityEngine;

namespace JetWars.Tests
{
    /// <summary>The libraries in Assets/ThirdParty/Ports keep the behaviour they were checked with against their originals.</summary>
    public sealed class LibraryPortTests
    {
        private static readonly Vector3 Gravity = new Vector3(0f, -9.81f, 0f);

        [Test]
        public void Jolt_TumblingBox_EndsWhereTheOriginalPutsIt()
        {
            DebrisBody body = new DebrisBody { Friction = 0.6f, Restitution = 0.2f };
            Quaternion turn = Quaternion.AngleAxis(0.7f * Mathf.Rad2Deg, new Vector3(1f, 2f, 3f));
            body.Launch(new Vector3(0f, 3f, 0f), turn, new Vector3(0.5f, 0.4f, 0.7f), new Vector3(8f, 0f, 2f), new Vector3(1f, 2f, 3f), 1000f);
            for (int i = 0; i < 300; i++) body.Step(1f / 60f, Gravity, Vector3.zero, Vector3.up);
            Assert.IsTrue(body.Asleep);
            // Jolt 5: (8.4700, 0.5000, 2.7955)
            Assert.AreEqual(8.47f, body.Position.x, 0.05f);
            Assert.AreEqual(0.5f, body.Position.y, 0.01f);
            Assert.AreEqual(2.8f, body.Position.z, 0.05f);
        }

        [Test]
        public void Jolt_SleepingBox_MovesAgainOnlyWhenWoken()
        {
            DebrisBody body = new DebrisBody();
            body.Launch(Vector3.up * 0.5f, Quaternion.identity, Vector3.one * 0.5f, Vector3.zero, Vector3.zero);
            for (int i = 0; i < 120; i++) body.Step(1f / 60f, Gravity, Vector3.zero, Vector3.up);
            Assert.IsTrue(body.Asleep);
            for (int i = 0; i < 30; i++) body.Step(1f / 60f, Gravity, Vector3.down * 5f, Vector3.up);
            Assert.AreEqual(0.5f, body.Position.y, 0.02f);
            body.Wake();
            for (int i = 0; i < 30; i++) body.Step(1f / 60f, Gravity, Vector3.down * 5f, Vector3.up);
            Assert.Less(body.Position.y, 0f);
        }

        [Test]
        public void Transvoxel_Ball_IsClosedAndRound()
        {
            VoxelBlock block = new VoxelBlock(new Vector3Int(20, 20, 20));
            Vector3 centre = new Vector3(8.3f, 8.2f, 8.1f);
            for (int z = 0; z < 20; z++)
                for (int x = 0; x < 20; x++)
                    for (int y = 0; y < 20; y++) block.Distance[block.Index(x, y, z)] = (new Vector3(x - 1, y - 1, z - 1) - centre).magnitude - 5.4f;
            TransvoxelMesher mesher = new TransvoxelMesher();
            mesher.Build(block);
            Assert.Greater(mesher.Indices.Count, 900);
            foreach (Vector3 v in mesher.Vertices) Assert.AreEqual(5.4f, (v - centre).magnitude, 0.08f);

            // On a closed surface every edge is used once in each direction.
            HashSet<(int, int)> edges = new HashSet<(int, int)>();
            for (int i = 0; i < mesher.Indices.Count; i += 3)
                for (int k = 0; k < 3; k++) Assert.IsTrue(edges.Add((mesher.Indices[i + k], mesher.Indices[i + (k + 1) % 3])));
            foreach ((int a, int b) in edges) Assert.IsTrue(edges.Contains((b, a)));
        }

        [Test]
        public void MeshOptimizer_KeepsEveryTriangle()
        {
            int[] triangles = { 0, 1, 2, 7, 8, 9, 2, 1, 3, 9, 8, 7 };
            int[] ordered = MeshOptimizer.OptimizeVertexCache(triangles, 10);
            List<int> order = MeshOptimizer.OptimizeVertexFetch(ordered, 10);
            Assert.AreEqual(7, order.Count); // 4, 5 and 6 were never used
            List<string> before = new List<string>(), after = new List<string>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                before.Add(triangles[i] + "," + triangles[i + 1] + "," + triangles[i + 2]);
                after.Add(order[ordered[i]] + "," + order[ordered[i + 1]] + "," + order[ordered[i + 2]]);
            }
            CollectionAssert.AreEquivalent(before, after);
        }

        [Test]
        public void Recast_Erosion_KeepsDistanceFromWallsAndEdge()
        {
            bool[] free = new bool[15 * 15];
            for (int i = 0; i < free.Length; i++) free[i] = i != 7 * 15 + 7;
            FlightMesh.Erode(free, 15, 15, 1);
            Assert.IsFalse(free[7 * 15 + 8]);
            Assert.IsTrue(free[7 * 15 + 9]);
            Assert.IsFalse(free[7 * 15]);
        }

        [Test]
        public void Recast_Path_GoesAroundTheWall_ByTheShortWay()
        {
            // A wall across the map with one gap on the right.
            const int side = 30;
            bool[] free = new bool[side * side];
            for (int i = 0; i < free.Length; i++) free[i] = i / side != 15 || i % side >= 27;
            FlightMesh mesh = new FlightMesh(free, side, side, 10f, Vector2.zero);
            List<Vector2> path = new List<Vector2>();
            Assert.IsTrue(mesh.FindPath(new Vector2(25f, 25f), new Vector2(25f, 275f), path));
            Assert.AreEqual(new Vector2(25f, 25f), path[0]);
            Assert.AreEqual(new Vector2(25f, 275f), path[path.Count - 1]);
            float length = 0f;
            for (int i = 1; i < path.Count; i++) length += Vector2.Distance(path[i - 1], path[i]);
            float shortest = Vector2.Distance(new Vector2(25f, 25f), new Vector2(270f, 150f)) + 10f + Vector2.Distance(new Vector2(270f, 160f), new Vector2(25f, 275f));
            Assert.AreEqual(shortest, length, 25f);

            for (int i = 0; i < side; i++) free[15 * side + i] = false;
            Assert.IsFalse(new FlightMesh(free, side, side, 10f, Vector2.zero).FindPath(new Vector2(25f, 25f), new Vector2(25f, 275f), path));
        }

        [Test]
        public void Ozz_LayerAddedAndTakenAway_LeavesTheRestPose()
        {
            JointPose[] rest = { JointPose.Identity }, output = new JointPose[1];
            rest[0].Rotation = Quaternion.AngleAxis(50f, new Vector3(1f, 1f, 0f));
            BlendLayer up = new BlendLayer(1) { Weight = 0.6f }, down = new BlendLayer(1) { Weight = -0.6f };
            up.Pose[0].Rotation = down.Pose[0].Rotation = Quaternion.AngleAxis(30f, Vector3.right);
            BlendingJob.Run(rest, new BlendLayer[0], new[] { up }, output);
            Assert.AreEqual(18f, Quaternion.Angle(rest[0].Rotation, output[0].Rotation), 0.3f);
            BlendingJob.Run(rest, new BlendLayer[0], new[] { up, down }, output);
            Assert.AreEqual(0f, Quaternion.Angle(rest[0].Rotation, output[0].Rotation), 0.1f);
        }

        [Test]
        public void Ozz_Track_IsStraightBetweenKeys()
        {
            FloatTrack track = new FloatTrack(new[] { 0f, 0.5f, 1f }, new[] { 0f, 2f, 1f });
            Assert.AreEqual(1f, track.Sample(0.25f), 1e-5f);
            Assert.AreEqual(1.5f, track.Sample(0.75f), 1e-5f);
            Assert.AreEqual(1f, track.Sample(3f), 1e-5f);
        }

        [Test]
        public void Effekseer_Vortex_TurnsAroundItsAxis_AndNoiseRepeats()
        {
            Vector3 speed = ForceFields.Vortex(Vector3.right * 50f, Vector3.zero, Vector3.up, 1f);
            Assert.AreEqual(1f, speed.magnitude, 1e-3f);
            Assert.AreEqual(0f, Vector3.Dot(speed, Vector3.right), 0.05f);
            LightCurlNoise noise = new LightCurlNoise(7, 1f, 2);
            Vector3 place = new Vector3(0.31f, 0.72f, 0.13f);
            Assert.Less((noise.Get(place) - noise.Get(place + new Vector3(1f, -2f, 3f))).magnitude, 1e-3f);
        }

        [Test]
        public void Ocean_HasTheSteepnessAskedFor_AndMovesSmoothly()
        {
            OceanWaves waves = new OceanWaves(64, 15000f, new Vector2(1f, 0.3f), 1400f, 0.07f, 1.3f, 0.1f, 3);
            waves.Update(0f);
            float sum = 0f;
            foreach (Vector4 w in waves.Output) sum += w.x * w.x + w.y * w.y;
            Assert.AreEqual(0.1f, Mathf.Sqrt(sum / waves.Output.Length), 0.035f);
            float before = waves.Output[1000].w;
            waves.Update(0.01f);
            Assert.AreEqual(before, waves.Output[1000].w, 20f); // centimetres
            Assert.AreNotEqual(before, waves.Output[1000].w);
        }
    }
}
