using System.Collections.Generic;
using UnityEngine;
using Builder = JetWars.EditorTools.StructureMeshFactory.Builder;
using Structure = JetWars.EditorTools.StructureMeshFactory.Structure;
using Surface = JetWars.EditorTools.StructureMeshFactory.Surface;

namespace JetWars.EditorTools
{
    /// <summary>Villages, farms, woods, wind turbines and the castle between the cities.</summary>
    public static class CountrysideFactory
    {
        private static readonly Surface[] Walls = { Surface.Stucco, Surface.Plaster, Surface.Stucco, Surface.Brick };
        private static readonly Surface[] Paints = { Surface.White, Surface.Metal, Surface.Red, Surface.Blue, Surface.Dark };

        private static float Range(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        /// <summary>Village around a crossroads, about 340 x 260 m, with church, pond, farms and gardens.</summary>
        public static Structure Village(string name, int seed)
        {
            System.Random rng = new System.Random(seed);
            Builder b = new Builder { UseSwatches = true };
            b.Place(Vector3.zero, 0);
            b.Strip(new Vector3(-175f, 0.35f, 0f), new Vector3(175f, 0.35f, 0f), 9f, Surface.Asphalt);
            b.Strip(new Vector3(0f, 0.38f, -135f), new Vector3(0f, 0.38f, 135f), 8f, Surface.Asphalt);
            b.Strip(new Vector3(-110f, 0.33f, 62f), new Vector3(110f, 0.33f, 62f), 6f, Surface.Asphalt);

            // Houses along all three lanes, gable roofs in varying directions.
            HouseRow(b, rng, new Vector3(-165f, 0f, 0f), 330f, 0, 14f);
            HouseRow(b, rng, new Vector3(-102f, 0f, 62f), 204f, 0, 12f);
            HouseRow(b, rng, new Vector3(0f, 0f, -128f), 95f, 1, 13f);
            HouseRow(b, rng, new Vector3(0f, 0f, 82f), 50f, 1, 13f);

            // Church on the green.
            b.Place(new Vector3(30f, 0f, 32f), 0);
            b.Flat(new Vector3(0f, 0.25f, 0f), 46f, 32f, Surface.Grass);
            b.RowHouse(Vector3.zero, 25f, 11f, 9f, 6.5f, Surface.Stucco, Surface.Slate);
            b.Tower(new Vector3(-15f, 0f, 0f), new Vector2(7.5f, 7.5f), new Vector2(7.5f, 7.5f), 23f, Surface.Stone, Surface.Stone, true);
            b.Tower(new Vector3(-15f, 23f, 0f), new Vector2(8.6f, 8.6f), new Vector2(0.4f, 0.4f), 17f, Surface.Slate, Surface.Slate, false);
            b.Collider(new Vector3(0f, 6f, 0f), new Vector3(25f, 12f, 11f));

            // Pond.
            b.Place(new Vector3(-34f, 0f, 32f), 0);
            b.Cylinder(Vector3.zero, 15f, 14.5f, 0.3f, 14, Surface.Stone, Surface.Water, false);

            // Farmsteads at the edge.
            for (int i = 0; i < 4; i++)
            {
                AddFarm(b, rng, new Vector3(i % 2 == 0 ? -120f : 120f, 0f, i / 2 == 0 ? -55f : 98f), rng.Next(4));
            }

            b.Place(Vector3.zero, 0);
            for (int i = 0; i < 120; i++)
            {
                Vector3 at = new Vector3(Range(rng, -190f, 190f), 0f, Range(rng, -145f, 145f));
                bool street = Mathf.Abs(at.z) < 24f || Mathf.Abs(at.x) < 22f || Mathf.Abs(at.z - 62f) < 22f;
                if (!street) AddTree(b, at, Range(rng, 6f, 12f), false);
            }
            for (int i = 0; i < 14; i++)
            {
                Vector3 at = new Vector3(Range(rng, -160f, 160f), 0.4f, rng.Next(2) == 0 ? 2.4f : -2.4f);
                Surface paint = Paints[rng.Next(Paints.Length)];
                b.Tower(at, new Vector2(4.4f, 2f), new Vector2(3f, 1.7f), 1.5f, paint, paint, false);
            }
            return b.Build(name);
        }

        /// <summary>Houses on both sides of a lane that runs along x (turns = 0) or z (turns = 1).</summary>
        private static void HouseRow(Builder b, System.Random rng, Vector3 start, float length, int turns, float setback)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float along = Range(rng, 6f, 14f);
                while (along < length - 6f)
                {
                    float width = Range(rng, 10f, 14f), depth = Range(rng, 8.5f, 10.5f), height = Range(rng, 4.5f, 6.8f);
                    Vector3 offset = turns == 0 ? new Vector3(along, 0f, side * setback) : new Vector3(side * setback, 0f, along);
                    Vector3 at = start + offset;
                    // Keep the crossroads free.
                    bool blocked = turns == 0 ? Mathf.Abs(at.x) < 13f : false;
                    if (!blocked && rng.NextDouble() > 0.1)
                    {
                        b.Place(at, turns + (rng.Next(4) == 0 ? 1 : 0));
                        Surface roof = rng.Next(4) == 0 ? Surface.Slate : Surface.Roof;
                        b.RowHouse(Vector3.zero, width, depth, height, Range(rng, 3.6f, 5f), Walls[rng.Next(Walls.Length)], roof);
                        b.Tower(new Vector3(width * 0.25f, height + 2f, 0f), new Vector2(1.1f, 1.1f), new Vector2(1f, 1f), 4f, Surface.Brick, Surface.Dark, false);
                        b.Collider(new Vector3(0f, height * 0.6f, 0f), new Vector3(width, height * 1.2f, depth));
                    }
                    along += width + Range(rng, 5f, 12f);
                }
            }
        }

        private static void AddFarm(Builder b, System.Random rng, Vector3 at, int turns)
        {
            b.Place(at, turns);
            b.Flat(new Vector3(0f, 0.2f, 0f), 44f, 34f, Surface.Concrete);
            b.RowHouse(new Vector3(0f, 0f, 14f), 15f, 9f, 6f, 4.5f, Surface.Stucco, Surface.Roof);
            b.RowHouse(new Vector3(-4f, 0f, -14f), 34f, 13f, 7f, 5f, Surface.Red, Surface.Slate);
            b.Collider(new Vector3(-4f, 5f, -14f), new Vector3(34f, 10f, 13f));
            for (int i = 0; i < 2; i++)
            {
                b.Cylinder(new Vector3(20f, 0f, -2f + i * 7f), 2.8f, 2.8f, 13f, 9, Surface.Metal, Surface.Metal, false);
                b.Dome(new Vector3(20f, 13f, -2f + i * 7f), 2.8f, 1.8f, 9, Surface.Metal);
            }
            for (int i = 0; i < 6; i++) b.Cylinder(new Vector3(-26f, 0f, -12f + i * 3.2f), 1.4f, 1.4f, 1.6f, 7, Surface.Yellow, Surface.Yellow, false); // straw bales
        }

        /// <summary>Lonely farm with a few trees around the yard.</summary>
        public static Structure Farm(string name, int seed)
        {
            System.Random rng = new System.Random(seed);
            Builder b = new Builder { UseSwatches = true };
            AddFarm(b, rng, Vector3.zero, 0);
            b.Place(Vector3.zero, 0);
            for (int i = 0; i < 12; i++)
            {
                float angle = Range(rng, 0f, Mathf.PI * 2f), radius = Range(rng, 34f, 50f);
                AddTree(b, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius), Range(rng, 8f, 14f), false);
            }
            return b.Build(name);
        }

        public static Structure TurbineTower()
        {
            Builder b = new Builder { UseSwatches = true };
            // Starts below the surface because it stands on slopes.
            b.Cylinder(new Vector3(0f, -8f, 0f), 2.6f, 1.5f, 86f, 10, Surface.White, Surface.White);
            b.Tower(new Vector3(0f, 77f, 0.5f), new Vector2(3.4f, 9f), new Vector2(3.2f, 8.6f), 3.6f, Surface.White, Surface.White, false);
            return b.Build("SM_TurbineTower");
        }

        /// <summary>Three blades around the local z axis.</summary>
        public static Structure TurbineRotor()
        {
            Builder b = new Builder { UseSwatches = true };
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                Vector3 d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                b.Beam(Vector3.zero, d * 14f, 2.2f, Surface.White);
                b.Beam(d * 14f, d * 28f, 1.5f, Surface.White);
                b.Beam(d * 28f, d * 38f, 0.9f, Surface.Red);
            }
            return b.Build("SM_TurbineRotor");
        }

        // ------------------------------------------------------------------ things that move

        public static Structure Car(string name, Surface paint)
        {
            Builder b = new Builder { UseSwatches = true };
            b.Tower(new Vector3(0f, 0.25f, 0f), new Vector2(2f, 4.7f), new Vector2(1.95f, 4.5f), 0.65f, paint, paint, false);
            b.Tower(new Vector3(0f, 0.9f, -0.2f), new Vector2(1.85f, 2.9f), new Vector2(1.5f, 1.8f), 0.65f, Surface.Dark, paint, false);
            b.Tower(new Vector3(0f, 0f, 1.45f), new Vector2(2.02f, 0.75f), new Vector2(2.02f, 0.75f), 0.6f, Surface.Dark, Surface.Dark, false);
            b.Tower(new Vector3(0f, 0f, -1.45f), new Vector2(2.02f, 0.75f), new Vector2(2.02f, 0.75f), 0.6f, Surface.Dark, Surface.Dark, false);
            return b.Build(name);
        }

        public static Structure Bus(string name, Surface paint, float height)
        {
            Builder b = new Builder { UseSwatches = true };
            b.Tower(new Vector3(0f, 0.3f, 0f), new Vector2(2.6f, 11.4f), new Vector2(2.6f, 11.4f), height * 0.4f, paint, paint, false);
            b.Tower(new Vector3(0f, 0.3f + height * 0.4f, 0f), new Vector2(2.5f, 11.2f), new Vector2(2.5f, 11.2f), height * 0.22f, Surface.Dark, Surface.Dark, false);
            b.Tower(new Vector3(0f, 0.3f + height * 0.62f, 0f), new Vector2(2.6f, 11.4f), new Vector2(2.5f, 11.2f), height * 0.38f, paint, Surface.White, false);
            return b.Build(name);
        }

        /// <summary>Boat with a bow; the traffic system adds the wake.</summary>
        public static Structure Boat(string name, float length, Surface hull)
        {
            Builder b = new Builder { UseSwatches = true };
            float width = length * 0.24f;
            Vector2[] plan =
            {
                new Vector2(width * 0.5f, -length * 0.5f), new Vector2(width * 0.5f, length * 0.22f), new Vector2(0f, length * 0.5f),
                new Vector2(-width * 0.5f, length * 0.22f), new Vector2(-width * 0.5f, -length * 0.5f),
            };
            b.Extrude(plan, new Vector3(0f, -0.4f, 0f), length * 0.09f + 0.4f, 1.06f, 0f, hull, Surface.White, true);
            b.Tower(new Vector3(0f, length * 0.09f, -length * 0.1f), new Vector2(width * 0.72f, length * 0.5f), new Vector2(width * 0.66f, length * 0.46f), length * 0.07f, Surface.White, Surface.White, false);
            b.Tower(new Vector3(0f, length * 0.16f, -length * 0.02f), new Vector2(width * 0.6f, length * 0.24f), new Vector2(width * 0.5f, length * 0.2f), length * 0.06f, Surface.Dark, Surface.White, false);
            return b.Build(name);
        }

        public static Structure Helicopter(Surface paint)
        {
            Builder b = new Builder { UseSwatches = true };
            b.Extrude(Builder.RoundedPlan(2.6f, 6.4f, 1.2f, 4), new Vector3(0f, -1.2f, 0f), 1.5f, 1.02f, 0f, paint, paint, true);
            b.Extrude(Builder.RoundedPlan(2.5f, 5.6f, 1.2f, 4), new Vector3(0f, 0.3f, 0.2f), 1.1f, 0.68f, 0f, Surface.Dark, paint, true);
            b.Beam(new Vector3(0f, 0.6f, -2.4f), new Vector3(0f, 0.9f, -9f), 0.7f, paint);
            b.Tower(new Vector3(0f, 0.7f, -9f), new Vector2(0.2f, 1.5f), new Vector2(0.15f, 0.8f), 2.2f, Surface.White, Surface.White, false);
            b.Cylinder(new Vector3(0f, 1.3f, 0f), 0.35f, 0.25f, 0.8f, 8, Surface.Metal, Surface.Metal, false);
            for (int side = -1; side <= 1; side += 2) b.Beam(new Vector3(side * 1.3f, -2f, -2.4f), new Vector3(side * 1.3f, -2f, 2.6f), 0.2f, Surface.Dark);
            return b.Build("SM_Helicopter");
        }

        /// <summary>Four blades around the local z axis.</summary>
        public static Structure HelicopterRotor()
        {
            Builder b = new Builder { UseSwatches = true };
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                b.Beam(Vector3.zero, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 7f, 0.35f, Surface.Dark);
            }
            return b.Build("SM_HelicopterRotor");
        }

        /// <summary>Hull stands upright (nose up); the scene builder lays it down.</summary>
        public static Structure Airship()
        {
            Builder b = new Builder { UseSwatches = true };
            float[] radius = { 1f, 6f, 9.5f, 11.5f, 12f, 11.4f, 9.6f, 6.4f, 1f };
            for (int i = 0; i + 1 < radius.Length; i++)
            {
                Surface paint = i == 4 ? Surface.Red : Surface.White;
                b.Extrude(Builder.EllipsePlan(radius[i] * 2f, radius[i] * 2f, 24), new Vector3(0f, -38f + i * 9.5f, 0f), 9.5f, radius[i + 1] / radius[i], 0f, paint, paint, false);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = Builder.Turn(Vector3.right, i);
                b.Beam(new Vector3(0f, -33f, 0f) + d * 4f, new Vector3(0f, -29f, 0f) + d * 15f, 5f, Surface.Red);
            }
            b.Tower(new Vector3(0f, -8f, 12.6f), new Vector2(3.4f, 3f), new Vector2(3.4f, 3f), 16f, Surface.Dark, Surface.White, false);
            return b.Build("SM_Airship");
        }

        /// <summary>Power station with two cooling towers and a striped chimney.</summary>
        public static Structure PowerStation()
        {
            Builder b = new Builder { UseSwatches = true };
            b.Place(Vector3.zero, 0);
            b.Flat(new Vector3(0f, 0.3f, 0f), 250f, 150f, Surface.Concrete);
            float[] radius = { 40f, 34.5f, 30f, 27f, 25.5f, 26f, 27.5f };
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i + 1 < radius.Length; i++)
                {
                    b.Extrude(Builder.EllipsePlan(radius[i] * 2f, radius[i] * 2f, 32), new Vector3(side * 55f - 20f, i * 18f, 0f), 18f, radius[i + 1] / radius[i], 0f, Surface.Concrete, Surface.Dark, i == 5);
                }
                b.Collider(new Vector3(side * 55f - 20f, 54f, 0f), new Vector3(52f, 108f, 52f));
            }
            for (int i = 0; i < 8; i++) b.Cylinder(new Vector3(95f, i * 17f, 30f), 6f - i * 0.4f, 5.6f - i * 0.4f, 17f, 14, i % 2 == 1 && i > 4 ? Surface.Red : Surface.White, Surface.Dark, false);
            b.Tower(new Vector3(90f, 0f, -20f), new Vector2(44f, 66f), new Vector2(44f, 66f), 34f, Surface.Metal, Surface.Slate, true);
            b.Tower(new Vector3(66f, 0f, -52f), new Vector2(60f, 22f), new Vector2(60f, 22f), 16f, Surface.Brick, Surface.Slate, true);
            return b.Build("SM_PowerStation");
        }

        public static Structure Castle()
        {
            Builder b = new Builder { UseSwatches = true };
            const float deep = 45f; // foundations reach into the hillside
            b.Tower(new Vector3(0f, -deep, 0f), new Vector2(86f, 66f), new Vector2(78f, 58f), deep + 1f, Surface.Stone, Surface.Pavement, true);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -38f : 38f, z = i / 2 == 0 ? -28f : 28f;
                b.Cylinder(new Vector3(x, -deep, z), 8f, 7f, deep + 27f, 12, Surface.Stone, Surface.Stone);
                b.Cone(new Vector3(x, 27f, z), 8.6f, 15f, 12, Surface.Slate);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                b.Tower(new Vector3(0f, 1f, side * 28f), new Vector2(66f, 3.5f), new Vector2(66f, 3.5f), 14f, Surface.Stone, Surface.Stone, true);
                b.Tower(new Vector3(side * 38f, 1f, 0f), new Vector2(3.5f, 46f), new Vector2(3.5f, 46f), 14f, Surface.Stone, Surface.Stone, true);
            }
            b.Tower(new Vector3(-10f, 1f, 4f), new Vector2(17f, 17f), new Vector2(16f, 16f), 46f, Surface.Stone, Surface.Stone, true);
            b.Tower(new Vector3(-10f, 47f, 4f), new Vector2(18.5f, 18.5f), new Vector2(0.6f, 0.6f), 17f, Surface.Slate, Surface.Slate, false);
            b.RowHouse(new Vector3(15f, 1f, 10f), 32f, 15f, 14f, 9f, Surface.Stucco, Surface.Roof);
            b.Beam(new Vector3(-10f, 63f, 4f), new Vector3(-10f, 72f, 4f), 0.5f, Surface.Metal);
            b.Tower(new Vector3(-6.5f, 68f, 4f), new Vector2(7f, 0.3f), new Vector2(7f, 0.3f), 3.5f, Surface.Red, Surface.Red, false);
            return b.Build("SM_Castle");
        }

        private static void AddTree(Builder b, Vector3 foot, float height, bool conifer)
        {
            b.Tree(foot, height, conifer);
        }

        /// <summary>All trees of a square; positions are relative to its centre.</summary>
        public static Structure Woods(string name, Vector2 center, float size, int attempts, int seed, Landscape land)
        {
            System.Random rng = new System.Random(seed);
            Builder b = new Builder { UseSwatches = true };
            for (int i = 0; i < attempts; i++)
            {
                float x = Range(rng, -0.5f, 0.5f) * size, z = Range(rng, -0.5f, 0.5f) * size;
                float wx = center.x + x, wz = center.y + z;
                // A few lonely trees also stand in the fields.
                if (rng.NextDouble() > land.WoodDensity(wx, wz) + 0.02f || !land.IsFree(wx, wz, 24f) || land.Slope(wx, wz) > 0.95f) continue;
                float ground = land.Height(wx, wz);
                bool conifer = ground > 45f || rng.Next(2) == 0;
                AddTree(b, new Vector3(x, ground - 1f, z), Range(rng, 12f, 22f), conifer);
            }
            return b.VertexCount > 0 ? b.Build(name) : null;
        }

        /// <summary>Poplars on both sides of the country roads.</summary>
        public static Structure Avenues(string name, List<List<Vector2>> roads, float offset, Landscape land)
        {
            Builder b = new Builder { UseSwatches = true };
            System.Random rng = new System.Random(5);
            foreach (List<Vector2> road in roads)
            {
                for (int i = 1; i + 1 < road.Count; i++)
                {
                    Vector2 d = (road[i + 1] - road[i - 1]).normalized;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 p = road[i] + new Vector2(d.y, -d.x) * (side * offset);
                        float ground = land.Height(p.x, p.y);
                        if (ground < -0.05f || !land.IsFree(p.x, p.y, 4f)) continue;
                        float height = Range(rng, 11f, 16f);
                        b.Tree(new Vector3(p.x, ground, p.y), height, false);
                    }
                }
            }
            return b.Build(name);
        }

        /// <summary>Conifers on the lower slopes of the mountains outside the playable area.</summary>
        public static Structure MountainWoods(string name, int sector, int sectors, float flatHalfSize, int attempts)
        {
            System.Random rng = new System.Random(900 + sector);
            FastNoiseLite noise = new FastNoiseLite(2029);
            noise.SetFrequency(1f / 900f);
            Builder b = new Builder { UseSwatches = true };
            for (int i = 0; i < attempts; i++)
            {
                float angle = (sector + (float)rng.NextDouble()) / sectors * Mathf.PI * 2f;
                float radius = flatHalfSize * Range(rng, 1f, 2.1f);
                float x = Mathf.Cos(angle) * radius, z = Mathf.Sin(angle) * radius;
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < flatHalfSize + 20f) continue;
                float ground = WorldMeshFactory.BackdropHeight(x, z, flatHalfSize);
                if (ground > 620f || noise.GetNoise(x, z) < -0.25f) continue;
                AddTree(b, new Vector3(x, ground - 5f, z), Range(rng, 22f, 36f), true);
            }
            return b.Build(name);
        }
    }
}
