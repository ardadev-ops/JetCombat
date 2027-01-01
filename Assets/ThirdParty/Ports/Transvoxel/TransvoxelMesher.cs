// C# port of build_regular_mesh from godot_voxel (MIT, Copyright 2016-2024 Marc Gilleron, https://github.com/Zylann/godot_voxel,
// 6e52093, meshers/transvoxel/transvoxel.cpp) and of its signed distance tools (util/math/sdf.h).
// One level of detail, no transition cells. Tables: TransvoxelTables.cs.
using System.Collections.Generic;
using UnityEngine;

namespace JetWars.Ports.Transvoxel
{
    /// <summary>Signed distances on a grid: negative inside the ground, positive in the air.</summary>
    public sealed class VoxelBlock
    {
        public readonly Vector3Int Size;
        public readonly float[] Distance;

        public VoxelBlock(Vector3Int size)
        {
            Size = size;
            Distance = new float[size.x * size.y * size.z];
        }

        /// <summary>Y runs fastest, as in godot_voxel (ZXY order).</summary>
        public int Index(int x, int y, int z) => y + Size.y * (x + Size.x * z);

        /// <summary>sdf_smooth_subtract: takes the solid "a" out of "b", with a rounded edge of width "s".</summary>
        public static float SmoothSubtract(float b, float a, float s)
        {
            float h = Mathf.Clamp01(0.5f - 0.5f * (b + a) / s);
            return Mathf.Lerp(b, -a, h) + s * h * (1f - h);
        }

        /// <summary>sdf_smooth_union</summary>
        public static float SmoothUnion(float a, float b, float s)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / s);
            return Mathf.Lerp(b, a, h) - s * h * (1f - h);
        }
    }

    /// <summary>
    /// Turns a voxel block into a smooth surface with shared vertices. The outermost layer on each side only
    /// serves the normals: the surface covers the cells 1 .. size - 3, in voxels counted from sample 1.
    /// </summary>
    public sealed class TransvoxelMesher
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<int> Indices = new List<int>();

        private readonly float[] _sample = new float[8];
        private readonly int[] _data = new int[8], _cell = new int[12];
        private readonly Vector3[] _corner = new Vector3[8];
        private int[] _reuse = new int[0];
        private VoxelBlock _block;

        public void Build(VoxelBlock block)
        {
            _block = block;
            Vertices.Clear();
            Normals.Clear();
            Indices.Clear();
            Vector3Int size = block.Size;
            int stepX = size.y, stepZ = size.y * size.x;
            // Two layers of cells remember their vertices, four each.
            int layer = size.x * size.y * 4;
            if (_reuse.Length < layer * 2) _reuse = new int[layer * 2];
            for (int i = 0; i < _reuse.Length; i++) _reuse[i] = -1;

            for (int z = 1; z < size.z - 2; z++)
            {
                System.Array.Fill(_reuse, -1, (z & 1) * layer, layer);
                for (int y = 1; y < size.y - 2; y++)
                {
                    for (int x = 1; x < size.x - 2; x++)
                    {
                        int at = block.Index(x, y, z), code = 0;
                        for (int i = 0; i < 8; i++)
                        {
                            _data[i] = at + (i & 1) * stepX + (i >> 1 & 1) + (i >> 2) * stepZ;
                            _sample[i] = -block.Distance[_data[i]];
                            if (_sample[i] < 0f) code |= 1 << i;
                        }
                        if (code == 0 || code == 255) continue;
                        for (int i = 0; i < 8; i++) _corner[i] = new Vector3(x - 1 + (i & 1), y - 1 + (i >> 1 & 1), z - 1 + (i >> 2));
                        Cell(code, x, y, z, layer);
                    }
                }
            }
        }

        private void Cell(int code, int x, int y, int z, int layer)
        {
            int kind = TransvoxelTables.CellClass[code], vertices = TransvoxelTables.Counts[kind] >> 4;
            int valid = (x > 1 ? 1 : 0) | (y > 1 ? 2 : 0) | (z > 1 ? 4 : 0);
            ushort[] edges = TransvoxelTables.Vertices[code];
            for (int i = 0; i < vertices; i++)
            {
                int v0 = edges[i] >> 4 & 15, v1 = edges[i] & 15, direction = edges[i] >> 12, slot = edges[i] >> 8 & 15;
                float t = Mathf.Clamp01(_sample[v1] / (_sample[v1] - _sample[v0]));
                int index = -1;
                if (t > 0f && t < 1f)
                {
                    // The code says which earlier cell shares this edge.
                    if ((direction & valid) == direction) index = _reuse[Slot(x - (direction & 1), y - (direction >> 1 & 1), z - (direction >> 2 & 1), slot, layer)];
                    if (index < 0)
                    {
                        index = Add(_corner[v0] * t + _corner[v1] * (1f - t), Gradient(_data[v0]) * t + Gradient(_data[v1]) * (1f - t));
                        if ((direction & 8) != 0) _reuse[Slot(x, y, z, slot, layer)] = index;
                    }
                }
                else
                {
                    int corner = t <= 0f ? v1 : v0;
                    index = Add(_corner[corner], Gradient(_data[corner]));
                    if (t <= 0f && v1 == 7) _reuse[Slot(x, y, z, 0, layer)] = index;
                }
                _cell[i] = index;
            }
            byte[] triangles = TransvoxelTables.Triangles[kind];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = _cell[triangles[i]], b = _cell[triangles[i + 1]], c = _cell[triangles[i + 2]];
                if (Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]).sqrMagnitude < 1e-14f) continue;
                // Godot and Unity use opposite hands, so the corners go round the other way.
                Indices.Add(a);
                Indices.Add(c);
                Indices.Add(b);
            }
        }

        private int Slot(int x, int y, int z, int slot, int layer) => (z & 1) * layer + (y * _block.Size.x + x) * 4 + slot;

        private int Add(Vector3 position, Vector3 normal)
        {
            Vertices.Add(position);
            Normals.Add(normal.sqrMagnitude > 0f ? normal.normalized : Vector3.up);
            return Vertices.Count - 1;
        }

        private Vector3 Gradient(int at)
        {
            float[] d = _block.Distance;
            int stepX = _block.Size.y, stepZ = _block.Size.y * _block.Size.x;
            return new Vector3(d[at + stepX] - d[at - stepX], d[at + 1] - d[at - 1], d[at + stepZ] - d[at - stepZ]);
        }
    }
}
