using System.Collections.Generic;
using UnityEngine;
using Builder = JetWars.EditorTools.StructureMeshFactory.Builder;
using Surface = JetWars.EditorTools.StructureMeshFactory.Surface;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Builds whole cities from a street grid in the style of New York, London or Berlin: dense
    /// blocks, roads with traffic, rivers with bridges, parks and landmarks. Everything of a
    /// district is merged into one mesh plus a second one with small details (cars, trees,
    /// chimneys) that is only drawn nearby.
    /// </summary>
    public static partial class CityMeshFactory
    {
        /// <summary>Tallest roof including its mast; drones patrol above this.</summary>
        public const float MaxHeight = 430f;

        public enum Style { NewYork, London, Berlin }

        public enum Special
        {
            River, Park,
            EmpireState, Chrysler, OneWorldTrade, TimesSquare,
            Shard, Gherkin, StPauls, Parliament, LondonEye,
            TvTower, BrandenburgGate, Reichstag, Cathedral, Potsdamer,
        }

        /// <summary>Blocks taken out of the normal grid; the streets inside are removed.</summary>
        public struct Plot
        {
            public Special Kind;
            public int X, Z, Width, Depth;

            public Plot(Special kind, int x, int z, int width = 1, int depth = 1)
            {
                Kind = kind;
                X = x;
                Z = z;
                Width = width;
                Depth = depth;
            }
        }

        public sealed class CitySpec
        {
            public string Name;
            public Style Style;
            public int Columns;
            public int Rows;
            public int Seed;
            /// <summary>False for suburbs: no towers at all.</summary>
            public bool Skyline;
            /// <summary>How far streets wander from the straight grid (metres).</summary>
            public float Bend;
            public Plot[] Plots = new Plot[0];
            /// <summary>Built-up blocks; null means the full rectangle. See Shape.</summary>
            public bool[,] Blocks;
        }

        public struct Chunk
        {
            public StructureMeshFactory.Structure Main;
            public StructureMeshFactory.Structure Detail;
        }

        private const float BlockSize = 98f;
        private const float StreetWidth = 20f;
        private const float AvenueWidth = 34f;
        private const int AvenueEvery = 4;
        private const int BlocksPerChunk = 5;
        private const float RoadHeight = 0.5f;
        private const float PavementHeight = 1.1f;
        public const float WaterHeight = -1.2f;

        /// <summary>Both meshes of a chunk plus the shared random source.</summary>
        private sealed class Site
        {
            public Builder Main;
            public Builder Detail;
            public System.Random Rng;
            public CitySpec Spec;

            public void Place(Vector3 origin, int turns = 0)
            {
                Main.Place(origin, turns);
                Detail.Place(origin, turns);
            }

            public float Range(float min, float max)
            {
                return min + (float)Rng.NextDouble() * (max - min);
            }

            public bool Chance(double probability)
            {
                return Rng.NextDouble() < probability;
            }

            public Surface Pick(Surface[] options)
            {
                return options[Rng.Next(options.Length)];
            }
        }

        // ------------------------------------------------------------------ grid

        public static Vector2 Size(CitySpec spec)
        {
            return new Vector2(Total(spec.Columns), Total(spec.Rows));
        }

        private static bool IsAvenue(int line, int blocks)
        {
            return line % AvenueEvery == 0 || line == blocks;
        }

        private static float RoadWidth(int line, int blocks)
        {
            return IsAvenue(line, blocks) ? AvenueWidth : StreetWidth;
        }

        private static float Total(int blocks)
        {
            float total = blocks * BlockSize;
            for (int i = 0; i <= blocks; i++) total += RoadWidth(i, blocks);
            return total;
        }

        /// <summary>Centre of every road line; blocks lie between neighbouring lines.</summary>
        private static float[] RoadCenters(int blocks)
        {
            float[] centers = new float[blocks + 1];
            float cursor = -Total(blocks) * 0.5f;
            for (int i = 0; i <= blocks; i++)
            {
                float width = RoadWidth(i, blocks);
                centers[i] = cursor + width * 0.5f;
                cursor += width + BlockSize;
            }
            return centers;
        }

        /// <summary>Middle line of the river in town coordinates (z), if the town has one.</summary>
        public static bool TryGetRiver(CitySpec spec, out float z, out float width)
        {
            float[] zs = RoadCenters(spec.Rows);
            foreach (Plot plot in spec.Plots)
            {
                if (plot.Kind != Special.River) continue;
                float from = zs[plot.Z] + RoadWidth(plot.Z, spec.Rows) * 0.5f;
                float to = zs[plot.Z + plot.Depth] - RoadWidth(plot.Z + plot.Depth, spec.Rows) * 0.5f;
                z = (from + to) * 0.5f;
                width = to - from;
                return true;
            }
            z = 0f;
            width = 0f;
            return false;
        }

        /// <summary>
        /// Gives the town a grown outline instead of a rectangle. Landmarks, river banks and the
        /// approaches of all roads (points relative to the town centre) stay connected.
        /// </summary>
        public static void Shape(CitySpec spec, List<Vector2> approaches)
        {
            FastNoiseLite noise = new FastNoiseLite(spec.Seed + 7);
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFrequency(0.17f);
            bool[,] blocks = new bool[spec.Columns, spec.Rows];
            for (int x = 0; x < spec.Columns; x++)
            {
                for (int z = 0; z < spec.Rows; z++)
                {
                    float nx = (x + 0.5f) / spec.Columns * 2f - 1f, nz = (z + 0.5f) / spec.Rows * 2f - 1f;
                    float wobble = noise.GetNoise(x, z);
                    if (spec.Style == Style.NewYork && spec.Skyline)
                    {
                        // Manhattan: narrow southern tip, broad middle, slimmer north.
                        float half = Mathf.Lerp(0.42f, 0.90f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((nz + 1f) / 0.75f))) - Mathf.Clamp01((nz - 0.35f) / 0.65f) * 0.34f;
                        blocks[x, z] = Mathf.Abs(nx + 0.12f - (nz + 1f) * 0.06f) < half + wobble * 0.10f;
                    }
                    else
                    {
                        float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(nx), 2.3f) + Mathf.Pow(Mathf.Abs(nz), 2.3f), 1f / 2.3f);
                        blocks[x, z] = r < 0.96f + wobble * 0.20f;
                    }
                    foreach (Plot plot in spec.Plots)
                    {
                        int margin = plot.Kind == Special.Park && plot.X == 0 ? 0 : 1;
                        int marginX = plot.Kind == Special.River ? spec.Columns : margin;
                        if (x >= plot.X - marginX && x < plot.X + plot.Width + marginX && z >= plot.Z - margin && z < plot.Z + plot.Depth + margin) blocks[x, z] = true;
                    }
                }
            }

            Vector2 size = Size(spec);
            foreach (Vector2 approach in approaches)
            {
                float px = approach.x / size.x + 0.5f, pz = approach.y / size.y + 0.5f;
                if (px < -0.06f || px > 1.06f || pz < -0.06f || pz > 1.06f) continue;
                int x = Mathf.Min(spec.Columns - 1, Mathf.Max(0, (int)(px * spec.Columns))), z = Mathf.Min(spec.Rows - 1, Mathf.Max(0, (int)(pz * spec.Rows)));
                // Straight inwards from the nearer border until the town begins.
                bool fromSide = Mathf.Abs(px - 0.5f) > Mathf.Abs(pz - 0.5f);
                int step = fromSide ? (px < 0.5f ? 1 : -1) : (pz < 0.5f ? 1 : -1);
                while (x >= 0 && x < spec.Columns && z >= 0 && z < spec.Rows && !blocks[x, z])
                {
                    blocks[x, z] = true;
                    if (fromSide) x += step; else z += step;
                }
            }
            spec.Blocks = blocks;
        }

        private static bool Has(CitySpec spec, int x, int z)
        {
            return x >= 0 && z >= 0 && x < spec.Columns && z < spec.Rows && (spec.Blocks == null || spec.Blocks[x, z]);
        }

        private static bool AtEdge(CitySpec spec, int x, int z)
        {
            return !Has(spec, x - 1, z) || !Has(spec, x + 1, z) || !Has(spec, x, z - 1) || !Has(spec, x, z + 1);
        }

        /// <summary>Built-up area including its streets: runs of blocks along both axes.</summary>
        public static List<Vector4> Footprint(CitySpec spec)
        {
            float[] xs = RoadCenters(spec.Columns), zs = RoadCenters(spec.Rows);
            List<Vector4> result = new List<Vector4>();
            for (int axis = 0; axis < 2; axis++)
            {
                int lines = axis == 0 ? spec.Rows : spec.Columns, length = axis == 0 ? spec.Columns : spec.Rows;
                for (int line = 0; line < lines; line++)
                {
                    int start = -1;
                    for (int i = 0; i <= length; i++)
                    {
                        bool built = axis == 0 ? Has(spec, i, line) : Has(spec, line, i);
                        if (built && start < 0) start = i;
                        if (built || start < 0) continue;
                        int x0 = axis == 0 ? start : line, x1 = axis == 0 ? i : line + 1, z0 = axis == 0 ? line : start, z1 = axis == 0 ? line + 1 : i;
                        result.Add(new Vector4(xs[x0] - RoadWidth(x0, spec.Columns) * 0.5f, zs[z0] - RoadWidth(z0, spec.Rows) * 0.5f,
                            xs[x1] + RoadWidth(x1, spec.Columns) * 0.5f, zs[z1] + RoadWidth(z1, spec.Rows) * 0.5f));
                        start = -1;
                    }
                }
            }
            return result;
        }

        private static bool Inside(Plot plot, int x, int z)
        {
            return x >= plot.X && x < plot.X + plot.Width && z >= plot.Z && z < plot.Z + plot.Depth;
        }

        /// <summary>Road along Z on line x between rows z and z + 1 lies within a plot.</summary>
        private static bool CutsAlongZ(Plot plot, int x, int z)
        {
            bool river = plot.Kind == Special.River;
            return z >= plot.Z && z < plot.Z + plot.Depth && (river || (x > plot.X && x < plot.X + plot.Width));
        }

        private static bool CutsAlongX(Plot plot, int x, int z)
        {
            return z > plot.Z && z < plot.Z + plot.Depth && x >= plot.X && x < plot.X + plot.Width;
        }

        private static bool CutsCrossing(Plot plot, int x, int z)
        {
            bool river = plot.Kind == Special.River;
            return z > plot.Z && z < plot.Z + plot.Depth && (river || (x > plot.X && x < plot.X + plot.Width));
        }

        /// <summary>Chunks share the origin at the town centre, so all of them go to one position.</summary>
        public static List<Chunk> CreateCity(CitySpec spec)
        {
            float[] xs = RoadCenters(spec.Columns);
            float[] zs = RoadCenters(spec.Rows);
            System.Func<Vector3, Vector3> warp = CreateWarp(spec);
            FastNoiseLite density = new FastNoiseLite(spec.Seed);
            density.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            density.SetFrequency(0.28f);

            List<Site> sites = new List<Site>();
            System.Random rng = new System.Random(spec.Seed);

            for (int cx = 0; cx < spec.Columns; cx += BlocksPerChunk)
            {
                for (int cz = 0; cz < spec.Rows; cz += BlocksPerChunk)
                {
                    Site site = new Site
                    {
                        Main = new Builder { UseSwatches = true, Warp = warp },
                        Detail = new Builder { UseSwatches = true, Warp = warp },
                        Rng = rng,
                        Spec = spec,
                    };
                    site.Main.RoofDetails = site.Detail;
                    int endX = Mathf.Min(cx + BlocksPerChunk, spec.Columns);
                    int endZ = Mathf.Min(cz + BlocksPerChunk, spec.Rows);
                    // The last chunk also owns the closing road line of the grid.
                    int lastX = endX == spec.Columns ? endX : endX - 1;
                    int lastZ = endZ == spec.Rows ? endZ : endZ - 1;

                    for (int x = cx; x <= lastX; x++)
                    {
                        for (int z = cz; z <= lastZ; z++)
                        {
                            AddRoads(site, xs, zs, x, z);
                            if (x < endX && z < endZ) AddCell(site, xs, zs, x, z, density.GetNoise(x, z));
                        }
                    }

                    sites.Add(site);
                }
            }

            // The shade in a street also comes from houses of the neighbouring district.
            CityShade shade = new CityShade(Size(spec));
            foreach (Site site in sites) site.Main.AddRoofs(shade);
            List<Chunk> chunks = new List<Chunk>();
            foreach (Site site in sites)
            {
                site.Main.Paint(shade);
                site.Detail.Paint(shade);
                string name = "SM_" + spec.Name + "_" + chunks.Count.ToString("00");
                chunks.Add(new Chunk { Main = site.Main.Build(name), Detail = site.Detail.Build(name + "_Detail") });
            }
            return chunks;
        }

        /// <summary>
        /// Bends the ground plan so European streets are not dead straight. Fades out towards the
        /// town border, where the country roads and rivers connect.
        /// </summary>
        public static System.Func<Vector3, Vector3> CreateWarp(CitySpec spec)
        {
            if (spec.Bend <= 0f) return null;

            FastNoiseLite noise = new FastNoiseLite(spec.Seed + 1);
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFrequency(0.0009f);
            Vector2 half = Size(spec) * 0.5f;
            return p =>
            {
                float edge = Mathf.Min(half.x - Mathf.Abs(p.x), half.y - Mathf.Abs(p.z));
                float strength = spec.Bend * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 420f));
                return new Vector3(p.x + noise.GetNoise(p.x, p.z) * strength, p.y, p.z + noise.GetNoise(p.x + 5000f, p.z - 3000f) * strength);
            };
        }

        // ------------------------------------------------------------------ streets

        private static void AddRoads(Site site, float[] xs, float[] zs, int x, int z)
        {
            CitySpec spec = site.Spec;
            float widthX = RoadWidth(x, spec.Columns); // road running along Z at xs[x]
            float widthZ = RoadWidth(z, spec.Rows);    // road running along X at zs[z]
            bool alongZ = Has(spec, x - 1, z) || Has(spec, x, z), alongX = Has(spec, x, z - 1) || Has(spec, x, z);
            bool crossing = alongZ || alongX || Has(spec, x - 1, z - 1);
            foreach (Plot plot in spec.Plots)
            {
                crossing &= !CutsCrossing(plot, x, z);
                alongZ &= !CutsAlongZ(plot, x, z);
                alongX &= !CutsAlongX(plot, x, z);
                if (plot.Kind == Special.River && z == plot.Z && IsAvenue(x, spec.Columns)) AddBridge(site, xs[x], zs, plot, x);
            }

            site.Place(Vector3.zero);
            if (crossing) site.Main.Flat(new Vector3(xs[x], RoadHeight, zs[z]), widthX, widthZ, Surface.Asphalt);
            if (alongZ) AddRoadSection(site, new Vector3(xs[x], RoadHeight, zs[z] + widthZ * 0.5f), Vector3.forward, widthX);
            if (alongX) AddRoadSection(site, new Vector3(xs[x] + widthX * 0.5f, RoadHeight, zs[z]), Vector3.right, widthZ);
        }

        private static void AddRoadSection(Site site, Vector3 start, Vector3 direction, float width)
        {
            const float crossingDepth = 5f;
            Vector3 end = start + direction * BlockSize;
            site.Main.Strip(start, start + direction * crossingDepth, width, Surface.Crosswalk);
            site.Main.Strip(start + direction * crossingDepth, end - direction * crossingDepth, width, Surface.Road);
            site.Main.Strip(end - direction * crossingDepth, end, width, Surface.Crosswalk);
            AddTraffic(site, start, direction, BlockSize, width, width > StreetWidth ? 7 : 3);
        }

        private static readonly Surface[] CarPaints = { Surface.White, Surface.Metal, Surface.Dark, Surface.Red, Surface.Blue, Surface.Metal };

        private static void AddTraffic(Site site, Vector3 start, Vector3 direction, float length, float width, int maximum)
        {
            Vector3 right = new Vector3(direction.z, 0f, -direction.x);
            bool alongX = direction.x > 0.5f;
            int cars = site.Rng.Next(maximum / 2, maximum + 1);
            for (int i = 0; i < cars; i++)
            {
                float along = site.Range(9f, length - 9f);
                float side = site.Chance(0.5) ? 1f : -1f;
                Vector3 position = start + direction * along + right * (side * width * (width > StreetWidth ? 0.41f : 0.37f));
                Builder b = site.Detail;

                // The local colour: yellow cabs, red double-deckers, yellow Berlin buses.
                bool taxi = site.Spec.Style == Style.NewYork && site.Chance(0.45);
                bool bus = site.Spec.Style != Style.NewYork && site.Chance(0.04);
                if (bus)
                {
                    bool london = site.Spec.Style == Style.London;
                    b.Tower(position, Size2(alongX, 2.7f, 11.5f), Size2(alongX, 2.6f, 11.3f), london ? 4.5f : 3.2f,
                        london ? Surface.Red : Surface.Yellow, Surface.White, false);
                    continue;
                }

                Surface paint = taxi ? Surface.Yellow : site.Pick(CarPaints);
                b.Tower(position, Size2(alongX, 2.1f, 4.8f), Size2(alongX, 2f, 4.6f), 0.95f, paint, paint, false);
                b.Tower(position + Vector3.up * 0.95f, Size2(alongX, 1.9f, 2.8f), Size2(alongX, 1.6f, 2f), 0.7f, Surface.Dark, paint, false);
            }
        }

        /// <summary>Lanes of moving traffic, relative to the town centre, points every 40 m.</summary>
        public static List<List<Vector3>> TrafficLanes(CitySpec spec)
        {
            float[] xs = RoadCenters(spec.Columns), zs = RoadCenters(spec.Rows);
            System.Func<Vector3, Vector3> warp = CreateWarp(spec);
            List<List<Vector3>> lanes = new List<List<Vector3>>();
            for (int axis = 0; axis < 2; axis++)
            {
                bool alongZ = axis == 0;
                int lines = alongZ ? spec.Columns : spec.Rows, length = alongZ ? spec.Rows : spec.Columns;
                for (int line = 0; line <= lines; line++)
                {
                    int start = -1;
                    for (int i = 0; i <= length; i++)
                    {
                        bool open = i < length && (alongZ ? RoadExists(spec, line, i, true) : RoadExists(spec, i, line, false));
                        if (open && start < 0) start = i;
                        if (open || start < 0) continue;
                        float from = (alongZ ? zs : xs)[start], to = (alongZ ? zs : xs)[i], center = (alongZ ? xs : zs)[line];
                        start = -1;
                        float width = RoadWidth(line, lines);
                        // Drive on the left in London.
                        float side = spec.Style == Style.London ? -1f : 1f;
                        for (int lane = 0; lane < (width > StreetWidth ? 2 : 1); lane++)
                        {
                            float offset = side * width * (width > StreetWidth ? 0.13f + lane * 0.13f : 0.14f);
                            for (int direction = -1; direction <= 1; direction += 2)
                            {
                                int steps = Mathf.Max(1, Mathf.FloorToInt((to - from) / 40f + 0.5f));
                                List<Vector3> points = new List<Vector3>();
                                for (int s = 0; s <= steps; s++)
                                {
                                    float along = Mathf.Lerp(from, to, direction > 0 ? s / (float)steps : 1f - s / (float)steps);
                                    Vector3 p = alongZ ? new Vector3(center + offset * direction, RoadHeight, along) : new Vector3(along, RoadHeight, center - offset * direction);
                                    points.Add(warp != null ? warp(p) : p);
                                }
                                lanes.Add(points);
                            }
                        }
                    }
                }
            }
            return lanes;
        }

        private static bool RoadExists(CitySpec spec, int x, int z, bool alongZ)
        {
            foreach (Plot plot in spec.Plots)
            {
                // Avenues cross the river on bridges.
                if (alongZ && plot.Kind == Special.River && z >= plot.Z && z < plot.Z + plot.Depth) return IsAvenue(x, spec.Columns);
                if (alongZ ? CutsAlongZ(plot, x, z) : CutsAlongX(plot, x, z)) return false;
            }
            return alongZ ? Has(spec, x - 1, z) || Has(spec, x, z) : Has(spec, x, z - 1) || Has(spec, x, z);
        }

        private static Vector2 Size2(bool swap, float width, float depth)
        {
            return swap ? new Vector2(depth, width) : new Vector2(width, depth);
        }

        private static void AddBridge(Site site, float x, float[] zs, Plot river, int line)
        {
            CitySpec spec = site.Spec;
            float from = zs[river.Z] + RoadWidth(river.Z, spec.Rows) * 0.5f;
            float to = zs[river.Z + river.Depth] - RoadWidth(river.Z + river.Depth, spec.Rows) * 0.5f;
            float length = to - from;
            Vector3 start = new Vector3(x, RoadHeight, from);
            site.Place(Vector3.zero);

            // Short pieces, so the bridge follows the bend of the ground plan.
            int parts = Mathf.CeilToInt(length / 35f);
            for (int i = 0; i < parts; i++)
            {
                Vector3 a = start + Vector3.forward * (length * i / parts), b = start + Vector3.forward * (length * (i + 1) / parts);
                site.Main.Strip(a, b, AvenueWidth - 4f, Surface.Road);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 rail = Vector3.right * (side * (AvenueWidth * 0.5f - 1f));
                    site.Main.Beam(a + rail + Vector3.up * 0.7f, b + rail + Vector3.up * 0.7f, 2.4f, Surface.Stone);
                }
            }
            AddTraffic(site, start, Vector3.forward, length, AvenueWidth - 4f, 9);

            if (spec.Style == Style.London && line == 12) AddTowerBridge(site, new Vector3(x, 0f, (from + to) * 0.5f), length);
        }

        // ------------------------------------------------------------------ blocks

        private static void AddCell(Site site, float[] xs, float[] zs, int x, int z, float noise)
        {
            CitySpec spec = site.Spec;
            foreach (Plot plot in spec.Plots)
            {
                bool river = plot.Kind == Special.River;
                if (river ? z < plot.Z || z >= plot.Z + plot.Depth : !Inside(plot, x, z)) continue;
                if (z != plot.Z || (river ? x != 0 : x != plot.X)) return;

                float x0 = river ? xs[0] - AvenueWidth * 0.5f : xs[plot.X] + RoadWidth(plot.X, spec.Columns) * 0.5f;
                float x1 = river ? xs[spec.Columns] + AvenueWidth * 0.5f : xs[plot.X + plot.Width] - RoadWidth(plot.X + plot.Width, spec.Columns) * 0.5f;
                float z0 = zs[plot.Z] + RoadWidth(plot.Z, spec.Rows) * 0.5f;
                float z1 = zs[plot.Z + plot.Depth] - RoadWidth(plot.Z + plot.Depth, spec.Rows) * 0.5f;
                AddSpecial(site, plot, new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f), new Vector2(x1 - x0, z1 - z0));
                return;
            }

            if (!Has(spec, x, z)) return;

            Vector3 center = new Vector3(
                xs[x] + RoadWidth(x, spec.Columns) * 0.5f + BlockSize * 0.5f, 0f,
                zs[z] + RoadWidth(z, spec.Rows) * 0.5f + BlockSize * 0.5f);
            AddPavement(site, center, new Vector2(BlockSize, BlockSize));
            center.y = PavementHeight;

            // Pocket parks, more of them along the edge of the town.
            if (site.Chance(AtEdge(spec, x, z) ? 0.22 : 0.045))
            {
                AddPark(site, center, new Vector2(BlockSize, BlockSize), 22);
                return;
            }

            float height01 = spec.Skyline ? Mathf.Clamp01(SkylineAt(spec, x, z) + noise * 0.16f) : 0f;
            // Clusters of modern buildings break up the sea of roofs, also in the suburbs.
            if (noise > 0.58f && !AtEdge(spec, x, z)) height01 = Mathf.Max(height01, Mathf.Lerp(0.33f, 0.5f, (noise - 0.58f) / 0.4f));
            switch (spec.Style)
            {
                case Style.NewYork: AddManhattanBlock(site, center, height01); if (site.Chance(0.6)) AddStreetTrees(site, center); break;
                case Style.London: AddLondonBlock(site, center, height01); if (site.Chance(0.7)) AddStreetTrees(site, center); break;
                default: AddBerlinBlock(site, center, height01, x, z); break;
            }
        }

        /// <summary>0 = ordinary houses, 1 = heart of the business district.</summary>
        private static float SkylineAt(CitySpec spec, int x, int z)
        {
            switch (spec.Style)
            {
                // Midtown and the financial district, with lower quarters in between.
                case Style.NewYork: return Mathf.Max(Peak(x, z, 11f, 10f, 5f), Peak(x, z, 9f, 2.5f, 3.6f) * 0.9f);
                case Style.London: return Peak(x, z, 11.5f, 9.5f, 2.4f) * 0.8f;
                default: return Peak(x, z, 5.5f, 4f, 1.5f) * 0.6f;
            }
        }

        private static float Peak(float x, float z, float centerX, float centerZ, float radius)
        {
            float d = ((x - centerX) * (x - centerX) + (z - centerZ) * (z - centerZ)) / (radius * radius);
            return 1f / (1f + d * d * 0.9f + d * 0.35f);
        }

        private static void AddPavement(Site site, Vector3 center, Vector2 size)
        {
            site.Place(center);
            site.Main.Tower(Vector3.zero, size, size, PavementHeight, Surface.Pavement, Surface.Pavement, false);
        }

        // ---- New York: lots filled edge to edge, setbacks, water tanks

        private static readonly Surface[] NewYorkFacades = { Surface.Brick, Surface.Windows, Surface.Brick, Surface.Office, Surface.Windows, Surface.Stucco };

        private static void AddManhattanBlock(Site site, Vector3 center, float height01)
        {
            const float usable = BlockSize - 7f;
            if (height01 > 0.42f)
            {
                // Business district: two to four towers on full podiums.
                int columns = height01 > 0.75f && site.Chance(0.3) ? 1 : 2;
                float lotX = usable / columns, lotZ = usable * 0.5f;
                for (int i = 0; i < columns; i++)
                {
                    for (int j = 0; j < 2; j++)
                    {
                        Vector3 at = center + new Vector3((i + 0.5f) * lotX - usable * 0.5f, 0f, (j + 0.5f) * lotZ - usable * 0.5f);
                        site.Place(at);
                        float podium = site.Range(16f, 38f);
                        Vector2 lot = new Vector2(lotX - 1f, lotZ - 1f);
                        site.Main.Tower(Vector3.zero, lot, lot, podium, site.Pick(NewYorkFacades), Surface.Concrete, true);
                        float height = Mathf.Lerp(75f, 335f, (height01 - 0.42f) / 0.58f) * site.Range(0.6f, 1.08f);
                        site.Place(at + Vector3.up * podium, site.Rng.Next(4));
                        AddSkyscraper(site.Main, site.Rng.Next(12), Mathf.Min(lot.x, lot.y) * site.Range(0.72f, 0.86f), Mathf.Min(height, 360f) - podium);
                    }
                }
                return;
            }

            for (int row = -1; row <= 1; row += 2)
            {
                float cursor = -usable * 0.5f;
                while (cursor < usable * 0.5f - 1f)
                {
                    float width = site.Range(15f, 31f);
                    if (usable * 0.5f - cursor - width < 13f) width = usable * 0.5f - cursor;
                    float depth = usable * 0.5f - site.Range(0.5f, 6f);
                    float height = site.Range(12f, 34f) + height01 * site.Range(30f, 190f);
                    // Buildings stand at the street, the backyard is in the middle of the block.
                    site.Place(center + new Vector3(cursor + width * 0.5f, 0f, row * (usable * 0.5f - depth * 0.5f)));
                    AddSetbackBlock(site, new Vector2(width - 0.4f, depth), height, site.Pick(NewYorkFacades));
                    cursor += width;
                }
            }
        }

        private static void AddSetbackBlock(Site site, Vector2 size, float height, Surface facade)
        {
            Builder b = site.Main;
            float top = height;
            if (height > 42f)
            {
                // The zoning law's wedding cake.
                float y = height * site.Range(0.5f, 0.7f);
                bool chamfered = site.Chance(0.5);
                Vector2[] plan = chamfered ? Builder.RoundedPlan(size.x, size.y, 3.2f, site.Chance(0.4) ? 4 : 1) : Builder.CrossPlan(size.x, size.y, 2.6f);
                b.Extrude(plan, Vector3.zero, y, 1f, 0f, facade, Surface.Concrete, true);
                b.Collider(Vector3.up * (y * 0.5f), new Vector3(size.x, y, size.y));
                size = size * 0.78f;
                plan = Builder.RoundedPlan(size.x, size.y, 2.6f, 1);
                b.Extrude(plan, Vector3.up * y, height - y, 1f, 0f, facade, Surface.Concrete, true);
                b.Collider(Vector3.up * ((y + height) * 0.5f), new Vector3(size.x, height - y, size.y));
            }
            else if (size.x > 17f && size.y > 24f && site.Chance(0.45))
            {
                // Dumbbell tenement: light wells on both sides, wings of different height.
                float wing = size.y * 0.36f, rear = height * site.Range(0.7f, 1f);
                b.Tower(new Vector3(0f, 0f, -(size.y - wing) * 0.5f), new Vector2(size.x, wing), new Vector2(size.x, wing), height, facade, Surface.Concrete, true);
                b.Tower(new Vector3(0f, 0f, (size.y - wing) * 0.5f), new Vector2(size.x, wing), new Vector2(size.x, wing), rear, facade, Surface.Concrete, true);
                b.Tower(Vector3.zero, new Vector2(size.x * 0.55f, size.y - wing * 2f), new Vector2(size.x * 0.55f, size.y - wing * 2f), rear - 3.5f, facade, Surface.Concrete, true);
                return;
            }
            else if (site.Chance(0.4))
            {
                b.Extrude(Builder.RoundedPlan(size.x, size.y, 3f, site.Chance(0.5) ? 4 : 1), Vector3.zero, height, 1f, 0f, facade, Surface.Concrete, true);
                b.Collider(Vector3.up * (height * 0.5f), new Vector3(size.x, height, size.y));
            }
            else
            {
                b.Tower(Vector3.zero, size, size, height, facade, Surface.Concrete, true);
            }

            if (site.Chance(0.45))
            {
                // Wooden water tank on legs.
                Vector3 tank = new Vector3(size.x * 0.2f, top, size.y * site.Range(-0.25f, 0.25f));
                site.Detail.Tower(tank, new Vector2(3f, 3f), new Vector2(3f, 3f), 2.5f, Surface.Dark, Surface.Dark, false);
                site.Detail.Cylinder(tank + Vector3.up * 2.5f, 2.2f, 2.2f, 4f, 7, Surface.Wood, Surface.Wood, false);
                site.Detail.Cone(tank + Vector3.up * 6.5f, 2.5f, 1.8f, 7, Surface.Dark);
            }
            else
            {
                site.Detail.Tower(new Vector3(-size.x * 0.15f, top, 0f), size * 0.34f, size * 0.34f, 3.2f, Surface.Metal, Surface.Metal, false);
            }
        }

        // ---- London: narrow brick and stucco terraces, slate roofs, chimneys

        private static readonly Surface[] LondonFacades = { Surface.Brick, Surface.Brick, Surface.Stucco, Surface.Brick, Surface.Stucco };
        private static readonly Surface[] ModernFacades = { Surface.Glass, Surface.Office, Surface.Glass, Surface.Windows };

        private static void AddLondonBlock(Site site, Vector3 center, float height01)
        {
            if (height01 > 0.3f)
            {
                AddModernQuarter(site, center, Mathf.Lerp(35f, 190f, (height01 - 0.3f) / 0.6f));
                return;
            }

            Surface terrace = site.Pick(LondonFacades);
            AddPerimeter(site, center, 13f, 12f, 9f, 18f, 4.5f, LondonFacades, terrace, Surface.Slate, true);
            // Mews in the middle of the block.
            for (int i = 0; i < 4; i++)
            {
                site.Place(center + new Vector3((i - 1.5f) * 13f, 0f, 0f));
                site.Main.RowHouse(Vector3.zero, 12.6f, 13f, site.Range(7f, 9f), 3.5f, Surface.Brick, Surface.Slate);
            }
            AddCourtyardTrees(site, center, 24f, 4);
        }

        // ---- Berlin: closed perimeter blocks at the 22 m eaves line, courtyards, red roofs

        private static readonly Surface[] BerlinFacades = { Surface.Plaster, Surface.Stucco, Surface.Plaster, Surface.Brick, Surface.Stucco };

        private static void AddBerlinBlock(Site site, Vector3 center, float height01, int x, int z)
        {
            if (height01 > 0.3f)
            {
                AddModernQuarter(site, center, Mathf.Lerp(35f, 110f, (height01 - 0.3f) / 0.4f));
                return;
            }

            // Slab blocks of the eastern boulevards.
            if (site.Spec.Skyline && x >= 11 && z >= 8 && site.Chance(0.6))
            {
                for (int i = -1; i <= 1; i++)
                {
                    site.Place(center + new Vector3(0f, 0f, i * 32f));
                    Vector2 slab = new Vector2(84f, 13f);
                    site.Main.Tower(Vector3.zero, slab, slab, 34f, site.Chance(0.5) ? Surface.Office : Surface.Windows, Surface.Concrete, true);
                    if (i < 1) site.Main.Flat(new Vector3(0f, 0.5f, 16f), 84f, 14f, Surface.Grass);
                }
                AddCourtyardTrees(site, center, 34f, 8);
                return;
            }

            AddPerimeter(site, center, 21f, 14f, 14f, 27f, 5.5f, BerlinFacades, Surface.Plaster, Surface.Roof, false);
            site.Place(center + Vector3.up * 0.2f);
            site.Main.Flat(new Vector3(0f, 0.5f, 0f), 58f, 58f, Surface.Grass);
            // Rear building across the courtyard.
            site.Place(center, site.Rng.Next(2));
            site.Main.RowHouse(Vector3.zero, 60f, 12f, site.Range(16f, 20f), 4.5f, Surface.Plaster, Surface.Roof);
            AddCourtyardTrees(site, center, 20f, 6);
            AddStreetTrees(site, center);
        }

        private static void AddModernQuarter(Site site, Vector3 center, float height)
        {
            const float lot = 45f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = center + new Vector3((i % 2 - 0.5f) * lot, 0f, (i / 2 - 0.5f) * lot);
                float h = height * site.Range(0.45f, 1f);
                site.Place(at, site.Rng.Next(4));
                if (h > 75f)
                {
                    AddSkyscraper(site.Main, site.Rng.Next(8), lot * site.Range(0.7f, 0.84f), h);
                    continue;
                }
                Vector2 size = new Vector2(lot - 2f, lot - site.Range(2f, 9f));
                site.Main.Tower(Vector3.zero, size, size, h, site.Pick(ModernFacades), Surface.Concrete, true);
                site.Detail.Tower(Vector3.up * h, size * 0.4f, size * 0.4f, 4f, Surface.Metal, Surface.Metal, false);
            }
        }

        /// <summary>Closed ring of row houses along the edge of a block.</summary>
        private static void AddPerimeter(Site site, Vector3 center, float houseWidth, float depth, float minHeight, float maxHeight, float roofHeight,
            Surface[] facades, Surface preferred, Surface roof, bool chimneys)
        {
            const float half = BlockSize * 0.5f - 3.5f;
            for (int side = 0; side < 4; side++)
            {
                float length = side % 2 == 0 ? half * 2f : (half - depth) * 2f;
                int houses = Mathf.Max(2, Mathf.FloorToInt(length / houseWidth + 0.5f));
                float width = length / houses;
                for (int i = 0; i < houses; i++)
                {
                    Vector3 local = new Vector3((i + 0.5f) * width - length * 0.5f, 0f, -(half - depth * 0.5f));
                    site.Place(center + Builder.Turn(local, side), side);
                    if (site.Chance(0.035)) continue; // gap between the houses
                    float height = site.Range(minHeight, maxHeight);
                    Surface facade = site.Chance(0.4) ? preferred : site.Pick(facades);
                    site.Main.RowHouse(Vector3.zero, width, depth, height, roofHeight, facade, site.Chance(0.3) ? (roof == Surface.Roof ? Surface.Slate : Surface.Roof) : roof);
                    if (chimneys) site.Detail.Tower(new Vector3(width * 0.5f - 0.8f, height + 1f, 0f), new Vector2(1.4f, 3.2f), new Vector2(1.4f, 3.2f), roofHeight + 1.5f, Surface.Roof, Surface.Dark, false);
                }
                // One collider per wing is enough for tracers.
                site.Place(center + Builder.Turn(new Vector3(0f, 0f, -(half - depth * 0.5f)), side), side);
                site.Main.Collider(new Vector3(0f, maxHeight * 0.5f, 0f), new Vector3(length, maxHeight, depth));
            }
        }

        // ------------------------------------------------------------------ green

        private static void AddCourtyardTrees(Site site, Vector3 center, float radius, int count)
        {
            site.Place(center);
            for (int i = 0; i < count; i++)
            {
                AddTree(site.Detail, new Vector3(site.Range(-radius, radius), 0f, (i % 2 == 0 ? 1f : -1f) * site.Range(radius * 0.55f, radius)), site.Range(8f, 13f), false);
            }
        }

        private static void AddStreetTrees(Site site, Vector3 center)
        {
            const float edge = BlockSize * 0.5f - 1.6f;
            site.Place(center);
            for (int i = 0; i < 4; i++)
            {
                float along = (i - 1.5f) * 23f;
                AddTree(site.Detail, new Vector3(along, 0f, -edge), 8f, false);
                AddTree(site.Detail, new Vector3(along, 0f, edge), 8f, false);
            }
        }

        private static void AddPark(Site site, Vector3 center, Vector2 size, int trees)
        {
            site.Place(center);
            // In pieces, so large parks follow the bend of the ground plan.
            int nx = Mathf.CeilToInt(size.x / 120f), nz = Mathf.CeilToInt(size.y / 120f);
            Vector2 lawn = size - new Vector2(8f, 8f);
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nz; j++)
                {
                    site.Main.Flat(new Vector3(((i + 0.5f) / nx - 0.5f) * lawn.x, 0.35f, ((j + 0.5f) / nz - 0.5f) * lawn.y), lawn.x / nx, lawn.y / nz, Surface.Grass);
                }
            }
            for (int i = 0; i < trees; i++)
            {
                AddTree(site.Detail, new Vector3(site.Range(-0.47f, 0.47f) * lawn.x, 0f, site.Range(-0.47f, 0.47f) * lawn.y), site.Range(8f, 15f), false);
            }
        }

        private static void AddTree(Builder b, Vector3 foot, float height, bool conifer)
        {
            b.Tree(foot, height, conifer);
        }

        // ------------------------------------------------------------------ countryside

        /// <summary>Ribbon along the given points (x, z): country roads and rivers.</summary>
        public static void AddRibbon(Builder b, Vector2[] points, float width, float height, Surface surface)
        {
            b.Place(Vector3.zero, 0);
            List<Vector2> path = Smooth(points, 60f);
            float distance = 0f;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                float length = (path[i + 1] - path[i]).magnitude;
                Vector2 r0 = Side(path, i) * (width * 0.5f);
                Vector2 r1 = Side(path, i + 1) * (width * 0.5f);
                b.RoadQuad(Lift(path[i] - r0, height), Lift(path[i + 1] - r1, height), Lift(path[i + 1] + r1, height), Lift(path[i] + r0, height), distance, distance + length, surface);
                distance += length;
            }
        }

        private static Vector3 Lift(Vector2 p, float height)
        {
            return new Vector3(p.x, height, p.y);
        }

        private static Vector2 Side(List<Vector2> path, int i)
        {
            Vector2 a = path[Mathf.Max(0, i - 1)], c = path[Mathf.Min(path.Count - 1, i + 1)];
            Vector2 d = (c - a).normalized;
            return new Vector2(d.y, -d.x);
        }

        /// <summary>Catmull-Rom curve through all points.</summary>
        public static List<Vector2> Smooth(Vector2[] points, float spacing)
        {
            List<Vector2> path = new List<Vector2>();
            for (int i = 0; i + 1 < points.Length; i++)
            {
                Vector2 p0 = points[Mathf.Max(0, i - 1)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(points.Length - 1, i + 2)];
                int steps = Mathf.Max(1, Mathf.CeilToInt((p2 - p1).magnitude / spacing));
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    float t2 = t * t, t3 = t2 * t;
                    path.Add((p1 * 2f + (p2 - p0) * t + (p0 * 2f - p1 * 5f + p2 * 4f - p3) * t2 + (p1 * 3f - p0 - p2 * 3f + p3) * t3) * 0.5f);
                }
            }
            path.Add(points[points.Length - 1]);
            return path;
        }
    }
}
