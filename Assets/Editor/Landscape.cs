using System.Collections.Generic;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Height map of the playable area. Hills and mountains rise wherever there is enough room
    /// between towns, roads and rivers; water gets a real bed and natural banks.
    /// </summary>
    public sealed class Landscape
    {
        /// <summary>Highest summit; drones patrol above this.</summary>
        public const float MaxHill = 430f;
        public const int Cells = 360;
        public const int CellsPerTile = 60;

        private const float FlatMargin = 45f;
        private const float SlopeWidth = 620f;

        private struct Area
        {
            public Vector2 Min, Max;
            public bool Water;
            public float Floor;
        }

        private struct Path
        {
            public List<Vector2> Points;
            public float HalfWidth;
            public bool Water;
            public Vector2 Min, Max;
        }

        /// <summary>Built-up blocks of a town as rectangles in its straight ground plan.</summary>
        private sealed class TownArea
        {
            public Vector2 Center, Half;
            public List<Vector4> Blocks;
            public System.Func<Vector3, Vector3> Warp;
        }

        private readonly List<TownArea> _towns = new List<TownArea>();
        private readonly float _half;
        private readonly List<Area> _areas = new List<Area>();
        private readonly List<Path> _paths = new List<Path>();
        private readonly FastNoiseLite _ridges = new FastNoiseLite(2026);
        private readonly FastNoiseLite _rolling = new FastNoiseLite(2027);
        private readonly FastNoiseLite _woods = new FastNoiseLite(2028);
        private float[] _heights;

        public Landscape(float halfSize)
        {
            _half = halfSize;
            _ridges.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _ridges.SetFractalType(FastNoiseLite.FractalType.Ridged);
            _ridges.SetFractalOctaves(3);
            _ridges.SetFrequency(1f / 2400f);
            _rolling.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _rolling.SetFrequency(1f / 520f);
            _woods.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _woods.SetFractalType(FastNoiseLite.FractalType.FBm);
            _woods.SetFractalOctaves(3);
            _woods.SetFrequency(1f / 700f);
        }

        /// <summary>Keeps a rectangle flat; a negative floor hides the ground below streets.</summary>
        public void AddArea(Vector2 min, Vector2 max, float floor, bool water = false)
        {
            _areas.Add(new Area { Min = min, Max = max, Floor = floor, Water = water });
        }

        /// <summary>Blocks: min x, min z, max x, max z relative to the centre.</summary>
        public void AddTown(Vector2 center, Vector2 size, List<Vector4> blocks, System.Func<Vector3, Vector3> warp)
        {
            _towns.Add(new TownArea { Center = center, Half = size * 0.5f, Blocks = blocks, Warp = warp });
        }

        public void AddPath(List<Vector2> points, float width, bool water)
        {
            Vector2 min = points[0], max = points[0];
            foreach (Vector2 p in points)
            {
                min = new Vector2(Mathf.Min(min.x, p.x), Mathf.Min(min.y, p.y));
                max = new Vector2(Mathf.Max(max.x, p.x), Mathf.Max(max.y, p.y));
            }
            _paths.Add(new Path { Points = points, HalfWidth = width * 0.5f, Water = water, Min = min, Max = max });
        }

        /// <summary>Levels a round building site on a summit; call after Build.</summary>
        public void Flatten(Vector2 center, float radius, float height)
        {
            for (int iz = 0; iz <= Cells; iz++)
            {
                for (int ix = 0; ix <= Cells; ix++)
                {
                    float x = ix / (float)Cells * 2f * _half - _half, z = iz / (float)Cells * 2f * _half - _half;
                    float distance = (new Vector2(x, z) - center).magnitude;
                    if (distance > radius * 3f) continue;
                    int i = iz * (Cells + 1) + ix;
                    _heights[i] = Mathf.Lerp(height, _heights[i], Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((distance - radius) / (radius * 2f))));
                }
            }
        }

        /// <summary>Highest point at least <paramref name="border"/> away from the edge of the map.</summary>
        public Vector2 FindSummit(float border)
        {
            int best = -1;
            for (int i = 0; i < _heights.Length; i++)
            {
                float x = i % (Cells + 1) / (float)Cells * 2f * _half - _half, z = i / (Cells + 1) / (float)Cells * 2f * _half - _half;
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) > _half - border) continue;
                if (best < 0 || _heights[i] > _heights[best]) best = i;
            }
            return new Vector2(best % (Cells + 1) / (float)Cells * 2f * _half - _half, best / (Cells + 1) / (float)Cells * 2f * _half - _half);
        }

        /// <summary>Call once after all areas and paths are known.</summary>
        public void Build()
        {
            int stride = Cells + 1;
            _heights = new float[stride * stride];
            for (int iz = 0; iz < stride; iz++)
            {
                for (int ix = 0; ix < stride; ix++)
                {
                    _heights[iz * stride + ix] = Compute(ix / (float)Cells * 2f * _half - _half, iz / (float)Cells * 2f * _half - _half);
                }
            }
        }

        private float Compute(float x, float z)
        {
            float clearance = Clearance(x, z, out float bed);
            if (bed < 0f) return bed;

            float edge = _half - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float room = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((clearance - FlatMargin) / SlopeWidth))
                       * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 420f));
            if (room <= 0f) return 0f;

            float ridge = Mathf.Clamp01(_ridges.GetNoise(x, z) * 0.5f + 0.5f);
            float rolling = _rolling.GetNoise(x, z) * 0.5f + 0.5f;
            return Mathf.Min(MaxHill, room * (22f + rolling * 60f + ridge * ridge * 470f));
        }

        /// <summary>
        /// Distance to the nearest town, road or river (0 inside). <paramref name="bed"/> is below
        /// zero where the ground is lowered for water or streets.
        /// </summary>
        private float Clearance(float x, float z, out float bed)
        {
            float nearest = float.MaxValue;
            bed = 0f;
            float sea = 0f, townDistance = float.MaxValue;
            Vector2 p = new Vector2(x, z);
            foreach (Area area in _areas)
            {
                float dx = Mathf.Max(area.Min.x - x, x - area.Max.x), dz = Mathf.Max(area.Min.y - z, z - area.Max.y);
                float signed = Mathf.Max(dx, dz) > 0f ? new Vector2(Mathf.Max(0f, dx), Mathf.Max(0f, dz)).magnitude : Mathf.Max(dx, dz);
                if (area.Water) signed += _rolling.GetNoise(x * 1.7f, z * 1.7f) * 55f; // natural shoreline
                nearest = Mathf.Min(nearest, Mathf.Max(0f, signed));
                if (area.Water)
                {
                    if (signed < 0f) sea = area.Floor * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-signed - 4f) / 40f));
                    continue;
                }
                if (area.Floor < 0f && signed < 0f) bed = Mathf.Min(bed, area.Floor * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-signed - 4f) / 40f)));
            }
            foreach (TownArea town in _towns)
            {
                Vector2 local = p - town.Center;
                if (Mathf.Max(Mathf.Abs(local.x) - town.Half.x, Mathf.Abs(local.y) - town.Half.y) > FlatMargin + SlopeWidth) continue;
                if (town.Warp != null)
                {
                    // Undo the bend of the streets (first order is close enough).
                    Vector3 bent = town.Warp(new Vector3(local.x, 0f, local.y));
                    local = new Vector2(2f * local.x - bent.x, 2f * local.y - bent.z);
                }
                float depth = 0f;
                foreach (Vector4 block in town.Blocks)
                {
                    float dx = Mathf.Max(block.x - local.x, local.x - block.z), dz = Mathf.Max(block.y - local.y, local.y - block.w);
                    float signed = Mathf.Max(dx, dz);
                    if (signed > 0f) signed = new Vector2(Mathf.Max(0f, dx), Mathf.Max(0f, dz)).magnitude;
                    nearest = Mathf.Min(nearest, Mathf.Max(0f, signed));
                    townDistance = Mathf.Min(townDistance, signed);
                    depth = Mathf.Max(depth, -signed);
                }
                if (depth > 0f) bed = Mathf.Min(bed, -2.6f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((depth - 4f) / 40f)));
            }
            if (sea < 0f)
            {
                // A strip of land with a winding shore surrounds towns in the water.
                float strip = 62f + _rolling.GetNoise(x * 1.9f, z * 1.9f) * 38f;
                bed = Mathf.Min(bed, sea * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((townDistance - strip) / 45f)));
            }
            foreach (Path path in _paths)
            {
                // Skip paths that cannot matter here.
                float reach = Mathf.Min(nearest, FlatMargin + SlopeWidth) + path.HalfWidth;
                if (x < path.Min.x - reach || x > path.Max.x + reach || z < path.Min.y - reach || z > path.Max.y + reach) continue;
                float center = float.MaxValue;
                for (int i = 0; i + 1 < path.Points.Count; i++) center = Mathf.Min(center, SegmentDistance(p, path.Points[i], path.Points[i + 1]));
                float signed = center - path.HalfWidth;
                nearest = Mathf.Min(nearest, Mathf.Max(0f, signed));
                if (path.Water && signed < 0f) bed = Mathf.Min(bed, -7f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-signed / 28f)));
            }
            return nearest;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a, ap = p - a;
            float length = ab.sqrMagnitude;
            float t = length > 1e-4f ? Mathf.Clamp01((ap.x * ab.x + ap.y * ab.y) / length) : 0f;
            return (ap - ab * t).magnitude;
        }

        // ------------------------------------------------------------------ queries

        public float Height(float x, float z)
        {
            float gx = Mathf.Clamp01((x + _half) / (2f * _half)) * Cells, gz = Mathf.Clamp01((z + _half) / (2f * _half)) * Cells;
            int ix = Mathf.Min(Cells - 1, (int)gx), iz = Mathf.Min(Cells - 1, (int)gz);
            float fx = gx - ix, fz = gz - iz;
            int i = iz * (Cells + 1) + ix;
            float a = Mathf.Lerp(_heights[i], _heights[i + 1], fx);
            float b = Mathf.Lerp(_heights[i + Cells + 1], _heights[i + Cells + 2], fx);
            return Mathf.Lerp(a, b, fz);
        }

        /// <summary>Rise per metre.</summary>
        public float Slope(float x, float z)
        {
            const float d = 25f;
            float dx = Height(x + d, z) - Height(x - d, z), dz = Height(x, z + d) - Height(x, z - d);
            return Mathf.Sqrt(dx * dx + dz * dz) / (2f * d);
        }

        public bool IsFree(float x, float z, float clearance)
        {
            return Clearance(x, z, out float _) > clearance;
        }

        /// <summary>0 = open land, 1 = dense wood. Hills are wooded more often than plains.</summary>
        public float WoodDensity(float x, float z)
        {
            float height = Height(x, z);
            if (height < -0.1f || height > 330f) return 0f;
            float noise = _woods.GetNoise(x, z) + Mathf.Clamp01(height / 90f) * 0.38f;
            return Mathf.Clamp01((noise - 0.05f) * 3f);
        }

        // ------------------------------------------------------------------ meshes

        public static int TileCount => Cells / CellsPerTile;

        /// <summary>One square of the ground in world coordinates; the UV spans the whole area once.</summary>
        public Mesh CreateTile(int tileX, int tileZ)
        {
            int stride = CellsPerTile + 1;
            List<Vector3> vertices = new List<Vector3>(stride * stride);
            List<Vector3> normals = new List<Vector3>(stride * stride);
            List<Vector2> uvs = new List<Vector2>(stride * stride);
            List<int> triangles = new List<int>(CellsPerTile * CellsPerTile * 6);
            float step = 2f * _half / Cells;

            for (int iz = 0; iz < stride; iz++)
            {
                for (int ix = 0; ix < stride; ix++)
                {
                    int gx = tileX * CellsPerTile + ix, gz = tileZ * CellsPerTile + iz;
                    vertices.Add(new Vector3(gx * step - _half, At(gx, gz), gz * step - _half));
                    // From the shared grid, so there are no seams between tiles.
                    normals.Add(new Vector3(At(gx - 1, gz) - At(gx + 1, gz), 2f * step, At(gx, gz - 1) - At(gx, gz + 1)).normalized);
                    uvs.Add(new Vector2(gx / (float)Cells, gz / (float)Cells));
                }
            }
            for (int iz = 0; iz < CellsPerTile; iz++)
            {
                for (int ix = 0; ix < CellsPerTile; ix++)
                {
                    int a = iz * stride + ix, c = a + stride;
                    triangles.Add(a); triangles.Add(c); triangles.Add(a + 1);
                    triangles.Add(a + 1); triangles.Add(c); triangles.Add(c + 1);
                }
            }

            Mesh mesh = new Mesh { name = "SM_Ground_" + tileX + tileZ };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private float At(int gx, int gz)
        {
            gx = Mathf.Max(0, Mathf.Min(Cells, gx));
            gz = Mathf.Max(0, Mathf.Min(Cells, gz));
            return _heights[gz * (Cells + 1) + gx];
        }
    }
}
