using System.Collections.Generic;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Builds the distant mountain backdrop around the playable area. The mesh is flat (and
    /// slightly sunken) below the ground plane and only rises outside the respawn boundary,
    /// so it never affects flight or gunnery. UV.y encodes the height for the gradient texture.
    /// </summary>
    public static class WorldMeshFactory
    {
        // Far enough out that the haze hides the outer edge behind the mountains.
        public const float HalfSize = 20000f;
        public const float MaxHeight = 2000f;
        private const int Cells = 400; // 100 m; needs 32-bit indices
        private const float BaseY = -3f;
        private const float RiseWidth = 2500f;

        /// <param name="flatHalfSize">Half extent of the square that has to stay flat.</param>
        public static Mesh CreateMountainMesh(float flatHalfSize)
        {
            int stride = Cells + 1;
            List<Vector3> vertices = new List<Vector3>(stride * stride);
            List<Vector2> uvs = new List<Vector2>(stride * stride);
            List<int> triangles = new List<int>(Cells * Cells * 6);

            for (int iz = 0; iz < stride; iz++)
            {
                for (int ix = 0; ix < stride; ix++)
                {
                    float x = Mathf.Lerp(-HalfSize, HalfSize, ix / (float)Cells);
                    float z = Mathf.Lerp(-HalfSize, HalfSize, iz / (float)Cells);
                    float height = HeightAt(x, z, flatHalfSize);
                    vertices.Add(new Vector3(x, BaseY + height, z));
                    uvs.Add(new Vector2((x + z * 0.37f) / 2600f, Mathf.Lerp(0.02f, 0.98f, height / MaxHeight)));
                }
            }

            for (int iz = 0; iz < Cells; iz++)
            {
                for (int ix = 0; ix < Cells; ix++)
                {
                    int a = iz * stride + ix;
                    int c = a + stride;
                    // The playable area has its own ground; a second floor below would only poke through it.
                    if (InPlayArea(vertices[a], flatHalfSize) && InPlayArea(vertices[c + 1], flatHalfSize)) continue;
                    triangles.Add(a); triangles.Add(c); triangles.Add(a + 1);
                    triangles.Add(a + 1); triangles.Add(c); triangles.Add(c + 1);
                }
            }

            Mesh mesh = new Mesh { name = "SM_Mountains" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();

            // Normals of the full mesh are kept, so the shading does not change.
            // Allowed deviation: 0.01 % of 40 km = 4 m.
            if (MeshSimplifier.TrySimplify(vertices.ToArray(), triangles.ToArray(), 0.1f, 0.0001f, out int[] simplified, out List<int> remap))
            {
                Vector3[] fullNormals = mesh.normals;
                List<Vector3> v = new List<Vector3>(remap.Count), n = new List<Vector3>(remap.Count);
                List<Vector2> uv = new List<Vector2>(remap.Count);
                foreach (int old in remap)
                {
                    v.Add(vertices[old]);
                    n.Add(fullNormals[old]);
                    uv.Add(uvs[old]);
                }
                mesh.Clear();
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(simplified, 0);
                Debug.Log("[JetWars] Mountains simplified: " + triangles.Count / 3 + " -> " + simplified.Length / 3 + " triangles");
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Cloud banks for the JetWars/CloudPuff shader: every puff is a quad whose four vertices
        /// share the centre position; the shader turns it towards the camera.
        /// </summary>
        public static Mesh CreateCloudMesh()
        {
            const int banks = 58;
            const int puffsPerBank = 20;
            const float halfExtent = 6500f;
            Color lit = new Color(1f, 1f, 1f, 0.6f);
            Color shaded = new Color(0.68f, 0.74f, 0.82f, 0.55f);

            List<Vector3> centers = new List<Vector3>();
            List<Vector2> corners = new List<Vector2>();
            List<Vector2> sizeRotation = new List<Vector2>();
            List<Color> colors = new List<Color>();
            List<int> triangles = new List<int>();
            System.Random rng = new System.Random(20261231);

            for (int bank = 0; bank < banks; bank++)
            {
                Vector3 center = new Vector3(Range(rng, -halfExtent, halfExtent), Range(rng, 1250f, 2300f), Range(rng, -halfExtent, halfExtent));
                float length = Range(rng, 1f, 1.5f) * Range(rng, 230f, 640f);
                float width = length * Range(rng, 0.45f, 0.8f);
                float height = length * Range(rng, 0.2f, 0.36f);
                float yaw = Range(rng, 0f, Mathf.PI);

                for (int i = 0; i < puffsPerBank; i++)
                {
                    // Bottom to top, so the bright crowns are blended over the shaded base.
                    float level = i / (float)(puffsPerBank - 1);
                    float angle = Range(rng, 0f, Mathf.PI * 2f);
                    float radius = Mathf.Sqrt(Range(rng, 0f, 1f)) * (1f - level * 0.65f);
                    float lx = Mathf.Cos(angle) * radius * length;
                    float lz = Mathf.Sin(angle) * radius * width;
                    Vector3 position = center + new Vector3(
                        lx * Mathf.Cos(yaw) - lz * Mathf.Sin(yaw),
                        level * height,
                        lx * Mathf.Sin(yaw) + lz * Mathf.Cos(yaw));
                    float size = length * Mathf.Lerp(0.75f, 0.42f, radius) * Range(rng, 0.85f, 1.15f);
                    Vector2 data = new Vector2(size, Range(rng, 0f, Mathf.PI * 2f));
                    Color color = Color.Lerp(shaded, lit, Mathf.Clamp01(level * 1.5f));

                    int first = centers.Count;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        centers.Add(position);
                        corners.Add(new Vector2(corner == 1 || corner == 2 ? 1f : 0f, corner >= 2 ? 1f : 0f));
                        sizeRotation.Add(data);
                        colors.Add(color);
                    }
                    triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
                    triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
                }
            }

            Mesh mesh = new Mesh { name = "SM_Clouds" };
            mesh.SetVertices(centers);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, sizeRotation);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            // The quads only get their size in the shader, so pad the culling bounds.
            mesh.bounds = new Bounds(new Vector3(0f, 1800f, 0f), new Vector3(halfExtent * 2f + 2500f, 2500f, halfExtent * 2f + 2500f));
            return mesh;
        }

        private static float Range(System.Random rng, float min, float max)
        {
            return min + (max - min) * (float)rng.NextDouble();
        }

        private static bool InPlayArea(Vector3 p, float halfSize)
        {
            return Mathf.Abs(p.x) <= halfSize && Mathf.Abs(p.z) <= halfSize;
        }

        /// <summary>World height of the backdrop surface, interpolated like the mesh itself.</summary>
        public static float BackdropHeight(float x, float z, float flatHalfSize)
        {
            const float cell = 2f * HalfSize / Cells;
            float x0 = Mathf.FloorToInt((x + HalfSize) / cell) * cell - HalfSize, z0 = Mathf.FloorToInt((z + HalfSize) / cell) * cell - HalfSize;
            float fx = (x - x0) / cell, fz = (z - z0) / cell;
            float a = Mathf.Lerp(HeightAt(x0, z0, flatHalfSize), HeightAt(x0 + cell, z0, flatHalfSize), fx);
            float b = Mathf.Lerp(HeightAt(x0, z0 + cell, flatHalfSize), HeightAt(x0 + cell, z0 + cell, flatHalfSize), fx);
            return BaseY + Mathf.Lerp(a, b, fz);
        }

        private static float HeightAt(float x, float z, float flatHalfSize)
        {
            float outside = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - flatHalfSize;
            if (outside <= 0f) return 0f;

            float rise = Mathf.Clamp01(outside / RiseWidth);
            rise = rise * rise * (3f - 2f * rise);

            // Ridged noise: sharp crests with smaller ridges on top. The low-frequency mask
            // leaves gaps between massifs instead of one uniform wall.
            float ridge = 0f;
            float amplitude = 0.62f;
            float frequency = 1f / 3600f;
            for (int octave = 0; octave < 4; octave++)
            {
                float n = Mathf.PerlinNoise(x * frequency + 137.3f + octave * 19.1f, z * frequency + 81.7f + octave * 7.3f);
                float r = 1f - Mathf.Abs(n * 2f - 1f);
                ridge += r * r * amplitude;
                amplitude *= 0.42f;
                frequency *= 2.1f;
            }
            float mask = Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(Mathf.PerlinNoise(x / 7000f + 41f, z / 7000f + 63f) * 1.6f - 0.3f));
            return Mathf.Clamp01(ridge * mask) * rise * MaxHeight;
        }
    }
}
