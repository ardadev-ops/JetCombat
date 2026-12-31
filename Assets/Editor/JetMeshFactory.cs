using System.Collections.Generic;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Builds the placeholder jet's low-poly hull mesh procedurally so the prototype has a
    /// recognizable swept-wing fighter silhouette without external model assets.
    /// Local axes: +Z forward, +Y up, +X right. Submeshes: 0 body, 1 accent, 2 canopy, 3 engine.
    /// </summary>
    public static class JetMeshFactory
    {
        private sealed class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<int>[] Triangles =
            {
                new List<int>(), new List<int>(), new List<int>(), new List<int>()
            };

            /// <summary>Gives every quad its own vertices, so its edges are shaded crisply.</summary>
            public bool HardEdges;

            public int AddVertex(Vector3 position, Vector2 uv)
            {
                int index = Vertices.Count;
                Vertices.Add(position);
                Uvs.Add(uv);
                return index;
            }

            public void AddQuad(int a, int b, int c, int d, int submesh, bool flip)
            {
                if (HardEdges)
                {
                    a = AddVertex(Vertices[a], Uvs[a]);
                    b = AddVertex(Vertices[b], Uvs[b]);
                    c = AddVertex(Vertices[c], Uvs[c]);
                    d = AddVertex(Vertices[d], Uvs[d]);
                }

                List<int> target = Triangles[submesh];
                if (flip)
                {
                    target.Add(a); target.Add(c); target.Add(b);
                    target.Add(a); target.Add(d); target.Add(c);
                }
                else
                {
                    target.Add(a); target.Add(b); target.Add(c);
                    target.Add(a); target.Add(c); target.Add(d);
                }
            }

            public Mesh ToMesh(string name, int submeshes = 4)
            {
                // Drop vertices that hard-edged quads replaced with their own copies.
                Dictionary<int, int> remap = new Dictionary<int, int>();
                List<Vector3> vertices = new List<Vector3>();
                List<Vector2> uvs = new List<Vector2>();
                foreach (List<int> indices in Triangles)
                {
                    for (int i = 0; i < indices.Count; i++)
                    {
                        int source = indices[i];
                        if (!remap.TryGetValue(source, out int index))
                        {
                            index = vertices.Count;
                            remap.Add(source, index);
                            vertices.Add(Vertices[source]);
                            uvs.Add(Uvs[source]);
                        }
                        indices[i] = index;
                    }
                }

                Mesh mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = submeshes;
                for (int i = 0; i < submeshes; i++)
                {
                    mesh.SetTriangles(Triangles[i], i);
                }
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private struct Ring
        {
            public float Z;
            public float HalfWidth;
            public float HalfHeight;
            public float Y;
            public Ring(float z, float halfWidth, float halfHeight, float y)
            {
                Z = z; HalfWidth = halfWidth; HalfHeight = halfHeight; Y = y;
            }
        }

        public static Mesh CreateJetMesh()
        {
            Builder b = new Builder();

            // Main fuselage: smooth elliptical loft from the twin-nozzle tail to a sharp nose.
            Ring[] fuselage =
            {
                new Ring(-6.25f, 0.85f, 0.70f, 0.02f),
                new Ring(-5.55f, 0.98f, 0.82f, 0.04f),
                new Ring(-4.40f, 1.18f, 0.96f, 0.06f),
                new Ring(-3.00f, 1.36f, 1.10f, 0.06f),
                new Ring(-1.50f, 1.50f, 1.18f, 0.02f),
                new Ring( 0.20f, 1.54f, 1.22f, 0.00f),
                new Ring( 1.80f, 1.34f, 1.10f, 0.00f),
                new Ring( 3.00f, 1.02f, 0.86f,-0.04f),
                new Ring( 4.20f, 0.56f, 0.52f,-0.06f),
                new Ring( 5.25f, 0.04f, 0.05f,-0.08f),
            };
            AddLoft(b, fuselage, 16, 0, 0f);

            // Dark bulkhead closing the tail between the nozzles.
            Ring[] bulkhead =
            {
                new Ring(-6.27f, 0.01f, 0.01f, 0.02f),
                new Ring(-6.25f, 0.85f, 0.70f, 0.02f),
            };
            AddLoft(b, bulkhead, 16, 3, 0f);

            // Raised bubble canopy over the forward fuselage.
            Ring[] canopy =
            {
                new Ring(0.10f, 0.06f, 0.06f, 1.02f),
                new Ring(0.55f, 0.56f, 0.42f, 1.06f),
                new Ring(1.30f, 0.70f, 0.52f, 1.08f),
                new Ring(2.20f, 0.62f, 0.46f, 0.99f),
                new Ring(2.95f, 0.40f, 0.30f, 0.84f),
                new Ring(3.35f, 0.04f, 0.04f, 0.70f),
            };
            AddLoft(b, canopy, 12, 2, 0f);

            // Fuselage and canopy stay smooth; wings, fins and intakes get crisp edges.
            b.HardEdges = true;

            // Swept main wings with a thin cambered airfoil and red accent tips.
            AddWing(b, +1f, 1.25f, 5.15f, 1.75f, -2.30f, -0.95f, -2.60f, -0.06f, -0.24f, 0.32f, 0.12f, 0);
            AddWing(b, -1f, 1.25f, 5.15f, 1.75f, -2.30f, -0.95f, -2.60f, -0.06f, -0.24f, 0.32f, 0.12f, 0);
            AddWing(b, +1f, 5.15f, 5.75f, -0.95f, -2.60f, -1.22f, -2.72f, -0.24f, -0.26f, 0.12f, 0.09f, 1);
            AddWing(b, -1f, 5.15f, 5.75f, -0.95f, -2.60f, -1.22f, -2.72f, -0.24f, -0.26f, 0.12f, 0.09f, 1);

            // All-moving horizontal stabilizers.
            AddWing(b, +1f, 0.85f, 3.35f, -3.65f, -5.45f, -4.65f, -5.85f, 0.15f, 0.28f, 0.20f, 0.08f, 0);
            AddWing(b, -1f, 0.85f, 3.35f, -3.65f, -5.45f, -4.65f, -5.85f, 0.15f, 0.28f, 0.20f, 0.08f, 0);

            // Twin canted vertical fins.
            AddFin(b, +1f);
            AddFin(b, -1f);

            // Angular side intakes below the wing roots.
            AddIntake(b, +1f);
            AddIntake(b, -1f);

            return b.ToMesh("SM_PlayerJet");
        }

        /// <summary>
        /// Tapered exhaust plume from z = 0 (nozzle) to z = -2. The flame pivot scales it along z.
        /// </summary>
        public static Mesh CreateFlameMesh()
        {
            Builder b = new Builder();
            Ring[] plume =
            {
                new Ring(-2.00f, 0.01f, 0.01f, 0f),
                new Ring(-1.50f, 0.10f, 0.10f, 0f),
                new Ring(-0.90f, 0.21f, 0.21f, 0f),
                new Ring(-0.35f, 0.31f, 0.31f, 0f),
                new Ring( 0.00f, 0.27f, 0.27f, 0f),
            };
            Ring[] core =
            {
                new Ring(-1.15f, 0.01f, 0.01f, 0f),
                new Ring(-0.70f, 0.09f, 0.09f, 0f),
                new Ring(-0.25f, 0.18f, 0.18f, 0f),
                new Ring( 0.00f, 0.17f, 0.17f, 0f),
            };
            AddLoft(b, plume, 14, 0, 0f);
            AddLoft(b, core, 14, 0, 0f); // additive, so the overlap reads as a hot centre
            // v runs from the nozzle (0) to the tip (1) for the fade-out texture.
            for (int i = 0; i < b.Uvs.Count; i++)
            {
                b.Uvs[i] = new Vector2(b.Uvs[i].x, b.Vertices[i].z / -2f);
            }
            // Single material: only the first submesh is used.
            return b.ToMesh("SM_JetFlame", 1);
        }

        private static void AddLoft(Builder b, Ring[] rings, int segments, int submesh, float uOffset)
        {
            int count = rings.Length;
            int baseIndex = b.Vertices.Count;
            for (int r = 0; r < count; r++)
            {
                Ring ring = rings[r];
                float v = (ring.Z + 6.25f) / 11.5f * 2f;
                for (int s = 0; s <= segments; s++)
                {
                    float angle = s / (float)segments * Mathf.PI * 2f;
                    Vector3 position = new Vector3(
                        Mathf.Cos(angle) * ring.HalfWidth,
                        ring.Y + Mathf.Sin(angle) * ring.HalfHeight,
                        ring.Z);
                    b.AddVertex(position, new Vector2(uOffset + s / (float)segments * 2f, v));
                }
            }

            int stride = segments + 1;
            for (int r = 0; r < count - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = baseIndex + r * stride + s;
                    int c = baseIndex + (r + 1) * stride + s;
                    b.AddQuad(a, a + 1, c + 1, c, submesh, false);
                }
            }
        }

        /// <summary>
        /// Swept wing / stabilizer built from four chord stations (leading edge, top ridge,
        /// trailing edge, bottom ridge) extruded along the span. sign = +1 right, -1 left.
        /// </summary>
        private static void AddWing(Builder b, float sign, float xRoot, float xTip,
            float zLeadRoot, float zTrailRoot, float zLeadTip, float zTrailTip,
            float yRoot, float yTip, float thickRoot, float thickTip, int submesh)
        {
            const int stations = 4;
            int baseIndex = b.Vertices.Count;
            for (int s = 0; s <= stations; s++)
            {
                float t = s / (float)stations;
                float x = Mathf.Lerp(xRoot, xTip, t) * sign;
                float zLead = Mathf.Lerp(zLeadRoot, zLeadTip, t);
                float zTrail = Mathf.Lerp(zTrailRoot, zTrailTip, t);
                float y = Mathf.Lerp(yRoot, yTip, t);
                float thick = Mathf.Lerp(thickRoot, thickTip, t);
                float zMid = Mathf.Lerp(zLead, zTrail, 0.42f);

                Vector2 uvLead = new Vector2(t, 0f);
                Vector2 uvTop = new Vector2(t, 0.5f);
                Vector2 uvTrail = new Vector2(t, 1f);
                Vector2 uvBottom = new Vector2(t, 1.5f);

                b.AddVertex(new Vector3(x, y, zLead), uvLead);
                b.AddVertex(new Vector3(x, y + thick * 0.55f, zMid), uvTop);
                b.AddVertex(new Vector3(x, y - thick * 0.08f, zTrail), uvTrail);
                b.AddVertex(new Vector3(x, y - thick * 0.45f, zMid), uvBottom);
            }

            for (int s = 0; s < stations; s++)
            {
                for (int p = 0; p < 4; p++)
                {
                    int next = (p + 1) % 4;
                    int a = baseIndex + s * 4 + p;
                    int bIdx = baseIndex + s * 4 + next;
                    int c = baseIndex + (s + 1) * 4 + next;
                    int d = baseIndex + (s + 1) * 4 + p;
                    b.AddQuad(a, bIdx, c, d, submesh, sign > 0f);
                }
            }

            // Cap the outer tip.
            int tip = baseIndex + stations * 4;
            b.AddQuad(tip, tip + 1, tip + 2, tip + 3, submesh, sign > 0f);
        }

        private static void AddFin(Builder b, float sign)
        {
            const int stations = 3;
            int baseIndex = b.Vertices.Count;
            for (int s = 0; s <= stations; s++)
            {
                float t = s / (float)stations;
                float y = Mathf.Lerp(0.55f, 2.55f, t);
                float x = sign * Mathf.Lerp(0.95f, 1.45f, t);
                float zLead = Mathf.Lerp(-3.75f, -4.85f, t);
                float zTrail = Mathf.Lerp(-5.75f, -6.05f, t);
                float thick = Mathf.Lerp(0.16f, 0.07f, t);
                float zMid = Mathf.Lerp(zLead, zTrail, 0.45f);

                b.AddVertex(new Vector3(x, y, zLead), new Vector2(t, 0f));
                b.AddVertex(new Vector3(x + sign * thick * 0.5f, y, zMid), new Vector2(t, 0.5f));
                b.AddVertex(new Vector3(x, y, zTrail), new Vector2(t, 1f));
                b.AddVertex(new Vector3(x - sign * thick * 0.5f, y, zMid), new Vector2(t, 1.5f));
            }

            for (int s = 0; s < stations; s++)
            {
                for (int p = 0; p < 4; p++)
                {
                    int next = (p + 1) % 4;
                    int a = baseIndex + s * 4 + p;
                    int bIdx = baseIndex + s * 4 + next;
                    int c = baseIndex + (s + 1) * 4 + next;
                    int d = baseIndex + (s + 1) * 4 + p;
                    // Fin spans upward instead of outward, so flip relative to the wing.
                    b.AddQuad(a, bIdx, c, d, 1, sign < 0f);
                }
            }
            int tip = baseIndex + stations * 4;
            b.AddQuad(tip, tip + 1, tip + 2, tip + 3, 1, sign < 0f);
        }

        private static void AddIntake(Builder b, float sign)
        {
            float xInner = 0.95f * sign;
            float xOuter = 1.78f * sign;
            // The top stays inside the wing root; higher and it pokes through the upper wing skin.
            float yTop = -0.14f;
            float yBottom = -0.78f;
            float zFront = 0.55f;
            float zBack = -2.75f;

            int i0 = b.AddVertex(new Vector3(xInner, yTop, zFront), new Vector2(0f, 0f));
            int i1 = b.AddVertex(new Vector3(xOuter, yTop, zFront), new Vector2(1f, 0f));
            int i2 = b.AddVertex(new Vector3(xOuter, yBottom, zFront), new Vector2(1f, 1f));
            int i3 = b.AddVertex(new Vector3(xInner, yBottom, zFront), new Vector2(0f, 1f));
            int i4 = b.AddVertex(new Vector3(xInner * 0.8f, yTop, zBack), new Vector2(0f, 0f));
            int i5 = b.AddVertex(new Vector3(xOuter * 0.72f, yTop, zBack), new Vector2(1f, 0f));
            int i6 = b.AddVertex(new Vector3(xOuter * 0.72f, yBottom + 0.4f, zBack), new Vector2(1f, 1f));
            int i7 = b.AddVertex(new Vector3(xInner * 0.8f, yBottom + 0.4f, zBack), new Vector2(0f, 1f));

            bool flip = sign > 0f;
            b.AddQuad(i0, i1, i2, i3, 3, flip); // front lip
            b.AddQuad(i4, i7, i6, i5, 3, flip); // back
            b.AddQuad(i0, i4, i5, i1, 3, flip); // top
            b.AddQuad(i3, i2, i6, i7, 3, flip); // bottom
            b.AddQuad(i1, i5, i6, i2, 3, flip); // outer
            b.AddQuad(i0, i3, i7, i4, 3, flip); // inner
        }
    }
}
