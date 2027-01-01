using System.Collections.Generic;
using JetWars.Ports.MeshOptimizer;
using JetWars.Ports.Transvoxel;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// The shape of one crater: takes a dented ball out of the ground with signed distances, heaps up a
    /// rim and turns the result into a mesh. Knows no scene, so it runs on another thread.
    /// The outermost ring is the old ground again, so the crater fits into its hole without a step.
    /// </summary>
    public sealed class CraterShape
    {
        /// <summary>Cells across; the sample grid has three more.</summary>
        public const int Cells = 32, Samples = Cells + 3;
        private const int MostLayers = 56;
        /// <summary>The mesh reaches this far beyond the hole.</summary>
        public const float Overlap = 1.06f;

        /// <summary>Ground before the blast, row by row along x, relative to the centre.</summary>
        public readonly float[] Ground = new float[Samples * Samples];
        /// <summary>Ground after the blast.</summary>
        public readonly float[] Floor = new float[Samples * Samples];
        public readonly List<Vector3> Vertices = new List<Vector3>(), Normals = new List<Vector3>();
        public int[] Triangles { get; private set; }
        public float Radius { get; private set; }
        public float Depth { get; private set; }
        public float Step => Radius * Overlap * 2f / Cells;

        private readonly TransvoxelMesher _mesher = new TransvoxelMesher();
        private readonly FastNoiseLite _noise = new FastNoiseLite();

        /// <summary>Radius and depth of the hole (metres). Loose earth settles at about a fifth of the width.</summary>
        public static Vector2 SizeFor(float damageRadius)
        {
            // The atomic bomb digs wider, but flatter.
            if (damageRadius > 200f) return new Vector2(Mathf.Min(damageRadius * 0.16f, 90f), Mathf.Min(damageRadius * 0.16f, 90f) * 0.22f);
            float radius = Mathf.Clamp(damageRadius * 0.28f, 5f, 34f);
            return new Vector2(radius, radius * 0.34f);
        }

        /// <summary>Sets the size; afterwards <see cref="Ground"/> can be filled.</summary>
        public void Begin(float radius, float depth)
        {
            Radius = radius;
            Depth = depth;
        }

        /// <summary>Place of a sample relative to the centre.</summary>
        public float Offset(int index) => (index - 1 - Cells * 0.5f) * Step;

        /// <returns>False where the ground is too steep for a crater.</returns>
        public bool Build(int seed)
        {
            float low = float.MaxValue, high = float.MinValue, step = Step;
            foreach (float h in Ground)
            {
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
            }
            float bottom = low - Depth - 3f * step;
            int layers = Mathf.CeilToInt((high + Radius * 0.12f - bottom) / step) + 4;
            if (layers > MostLayers) return false;

            VoxelBlock block = new VoxelBlock(new Vector3Int(Samples, layers, Samples));
            Fill(block, bottom, seed);
            _mesher.Build(block);
            if (_mesher.Indices.Count == 0) return false;

            Triangles = MeshOptimizer.OptimizeVertexCache(_mesher.Indices, _mesher.Vertices.Count);
            List<int> order = MeshOptimizer.OptimizeVertexFetch(Triangles, _mesher.Vertices.Count);
            Vertices.Clear();
            Normals.Clear();
            Vector3 corner = new Vector3(Offset(1), bottom + step, Offset(1));
            foreach (int old in order)
            {
                Vertices.Add(corner + _mesher.Vertices[old] * step);
                Normals.Add(_mesher.Normals[old]);
            }
            return true;
        }

        private void Fill(VoxelBlock block, float bottom, int seed)
        {
            float hole = Radius * 0.70f, ball = (hole * hole + Depth * Depth) / (2f * Depth), step = Step;
            _noise.SetSeed(seed);
            _noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2S);
            _noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            _noise.SetFractalOctaves(3);
            _noise.SetFrequency(1.5f / Radius);
            for (int z = 0; z < Samples; z++)
            {
                for (int x = 0; x < Samples; x++)
                {
                    int at = z * Samples + x;
                    float px = Offset(x), pz = Offset(z), far = Mathf.Sqrt(px * px + pz * pz) / Radius;
                    // Nothing changes at the edge of the hole.
                    float inside = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.80f, 0.97f, far));
                    float lump = _noise.GetNoise(px, 0f, pz);
                    float rim = Radius * 0.085f * Mathf.Exp(-Mathf.Pow((far - 0.76f) / 0.13f, 2f)) * (1f + 0.9f * lump) * inside;
                    float ground = Ground[at] + rim, slope = Slope(x, z, step);
                    int first = block.Index(x, 0, z);
                    for (int y = 0; y < block.Size.y; y++)
                    {
                        float py = bottom + y * step, earth = (py - ground) * slope;
                        float up = py - (ball - Depth);
                        float air = Mathf.Sqrt(px * px + up * up + pz * pz) - ball + (_noise.GetNoise(px, py * 1.4f, pz) * 0.075f) * Radius;
                        float cut = VoxelBlock.SmoothSubtract(earth, air, Radius * 0.08f);
                        block.Distance[first + y] = Mathf.Lerp(earth, cut, inside);
                    }
                    Floor[at] = Top(block, first, bottom, step);
                }
            }
        }

        /// <summary>Turns a height difference into a distance to the slope.</summary>
        private float Slope(int x, int z, float step)
        {
            int x0 = Mathf.Max(0, x - 1), x1 = Mathf.Min(Samples - 1, x + 1), z0 = Mathf.Max(0, z - 1), z1 = Mathf.Min(Samples - 1, z + 1);
            float dx = (Ground[z * Samples + x1] - Ground[z * Samples + x0]) / ((x1 - x0) * step);
            float dz = (Ground[z1 * Samples + x] - Ground[z0 * Samples + x]) / ((z1 - z0) * step);
            return 1f / Mathf.Sqrt(1f + dx * dx + dz * dz);
        }

        /// <summary>Highest place of a column where earth begins.</summary>
        private static float Top(VoxelBlock block, int first, float bottom, float step)
        {
            for (int y = block.Size.y - 1; y > 0; y--)
            {
                float above = block.Distance[first + y], below = block.Distance[first + y - 1];
                if (above > 0f && below <= 0f) return bottom + (y - 1 + below / (below - above)) * step;
            }
            return bottom;
        }

        /// <summary>Height of the crater's surface at a place relative to the centre.</summary>
        public float FloorAt(float x, float z)
        {
            float gx = Mathf.Clamp(x / Step + 1f + Cells * 0.5f, 0f, Samples - 1.001f), gz = Mathf.Clamp(z / Step + 1f + Cells * 0.5f, 0f, Samples - 1.001f);
            int ix = (int)gx, iz = (int)gz, at = iz * Samples + ix;
            float near = Mathf.Lerp(Floor[at], Floor[at + 1], gx - ix), far = Mathf.Lerp(Floor[at + Samples], Floor[at + Samples + 1], gx - ix);
            return Mathf.Lerp(near, far, gz - iz);
        }
    }
}
