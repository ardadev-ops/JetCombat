using System.Collections.Generic;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Shapes for the vapour around the jet. Thin layers stacked above the wing and nested bells for the
    /// cone; the shader tears them into threads. uv = (edge fade across, position along the air flow),
    /// where 1 along the flow is the trailing edge. uv2 = (height of the layer, density of the part).
    /// </summary>
    public static class VapourMeshFactory
    {
        private const int WingLayers = 12;
        /// <summary>How far the vapour hangs behind the trailing edge, in shares of the wing depth.</summary>
        public const float Tail = 0.85f;

        private sealed class Sheets
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<Vector2> Layers = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();

            public void Grid(int first, int columns, int rows)
            {
                for (int i = 0; i < columns; i++)
                {
                    for (int k = 0; k < rows; k++)
                    {
                        int a = first + i * (rows + 1) + k, b = a + rows + 1;
                        Triangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
                    }
                }
            }

            public Mesh ToMesh(string name)
            {
                Mesh mesh = new Mesh { name = name };
                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, Uvs);
                mesh.SetUVs(1, Layers);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public static Mesh CreateWingVapour()
        {
            Sheets sheets = new Sheets();
            // Far layers first, so the usual view from above blends them in order.
            for (int layer = 0; layer < WingLayers; layer++)
            {
                float height = layer / (WingLayers - 1f);
                for (int side = -1; side <= 1; side += 2)
                {
                    // Over the wing from the fuselage almost to the tip.
                    AddSheet(sheets, height, 1f, 1.15f,
                        new Vector3(side * 0.95f, 0.10f, 2.3f), new Vector3(side * 0.95f, 0.06f, -2.95f),
                        new Vector3(side * 5.55f, -0.18f, -1.55f), new Vector3(side * 5.55f, -0.22f, -2.85f), Vector3.up);
                    // A little behind the tailplanes.
                    if (layer % 2 == 0)
                    {
                        AddSheet(sheets, height, 0.6f, 0.45f,
                            new Vector3(side * 1.25f, 0.10f, -4.2f), new Vector3(side * 1.25f, 0.06f, -6.05f),
                            new Vector3(side * 3.5f, 0f, -5.6f), new Vector3(side * 3.5f, -0.04f, -6.6f), Vector3.up);
                    }
                }
            }
            return sheets.ToMesh("SM_WingVapour");
        }

        private static void AddSheet(Sheets sheets, float height, float density, float thickness,
            Vector3 rootLead, Vector3 rootTrail, Vector3 tipLead, Vector3 tipTrail, Vector3 up)
        {
            const int spans = 20, flows = 18;
            int first = sheets.Vertices.Count;
            for (int i = 0; i <= spans; i++)
            {
                float span = i / (float)spans;
                Vector3 lead = Vector3.Lerp(rootLead, tipLead, span), trail = Vector3.Lerp(rootTrail, tipTrail, span);
                // The short tip still sheds a long rag, otherwise the cloud would end in a point.
                float depth = Mathf.Max(1.6f, lead.z - trail.z);
                for (int k = 0; k <= flows; k++)
                {
                    float flow = k / (float)flows * (1f + Tail);
                    Vector3 p = flow <= 1f
                        ? Vector3.Lerp(lead, trail, flow)
                        : trail + Vector3.back * ((flow - 1f) * depth);
                    // Hugs the leading edge, swells over the wing and stays thick behind it.
                    float rise = Mathf.Lerp(0.05f, 1f, Mathf.Clamp01(flow * 1.3f)) * Mathf.Lerp(1f, 0.55f, span);
                    sheets.Vertices.Add(p + up * (0.05f + height * thickness * rise));
                    sheets.Normals.Add(up);
                    sheets.Uvs.Add(new Vector2(span, flow));
                    sheets.Layers.Add(new Vector2(height, density));
                }
            }
            sheets.Grid(first, spans, flows);
        }

        /// <summary>Bell that opens towards the rear and ends in a sharp edge, where the shock wave dries the air.</summary>
        public static Mesh CreateCone()
        {
            const int segments = 48, rows = 14, layers = 8;
            Sheets sheets = new Sheets();
            for (int layer = 0; layer < layers; layer++)
            {
                float height = layer / (layers - 1f);
                int first = sheets.Vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i / (float)segments * Mathf.PI * 2f;
                    Vector3 outward = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    for (int k = 0; k <= rows; k++)
                    {
                        float flow = k / (float)rows;
                        float radius = Mathf.Lerp(0.9f, 5.7f - 1.1f * height, Mathf.Pow(flow, 0.75f));
                        sheets.Vertices.Add(outward * radius + Vector3.forward * (Mathf.Lerp(2.4f, -2.6f, flow) - height * 0.5f));
                        sheets.Normals.Add((outward + Vector3.forward * 0.8f).normalized);
                        // Around the cone there is no edge to fade, so uv.x stays in the middle.
                        sheets.Uvs.Add(new Vector2(0.5f, flow));
                        sheets.Layers.Add(new Vector2(height, 1f));
                    }
                }
                sheets.Grid(first, segments, rows);
            }
            return sheets.ToMesh("SM_VapourCone");
        }
    }
}
