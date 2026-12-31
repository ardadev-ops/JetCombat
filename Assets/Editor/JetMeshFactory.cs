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

        /// <summary>Super-elliptic cross-section, higher above the centre line than below if needed.</summary>
        private struct Section
        {
            public float Z, HalfWidth, Top, Bottom, Y, Power, X;
            public Section(float z, float halfWidth, float top, float bottom, float y, float power, float x = 0f)
            {
                Z = z; HalfWidth = halfWidth; Top = top; Bottom = bottom; Y = y; Power = power; X = x;
            }
        }

        /// <summary>Skin over sections in order of rising z; falling z turns the surface inside out.</summary>
        private static void AddLoft(Builder b, Section[] sections, int segments, int submesh, float rake)
        {
            int baseIndex = b.Vertices.Count, stride = segments + 1;
            foreach (Section section in sections)
            {
                float v = section.Z / 5.7f;
                for (int s = 0; s <= segments; s++)
                {
                    float angle = s / (float)segments * Mathf.PI * 2f, cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                    float px = Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), 2f / section.Power) * section.HalfWidth;
                    float py = Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), 2f / section.Power) * (sin > 0f ? section.Top : section.Bottom);
                    b.AddVertex(new Vector3(section.X + px, section.Y + py, section.Z + py * rake), new Vector2(s / (float)segments, v));
                }
            }
            for (int r = 0; r < sections.Length - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = baseIndex + r * stride + s, c = a + stride;
                    b.AddQuad(a, a + 1, c + 1, c, submesh, false);
                }
            }
        }

        public static Mesh CreateJetMesh()
        {
            Builder b = new Builder();

            // Fuselage: rounded box between the engines, running into a slim round nose.
            // Section: z, half width, height above and below y, y, squareness.
            Section[] fuselage =
            {
                new Section(-6.10f, 0.98f, 0.40f, 0.40f, 0.02f, 3.4f),
                new Section(-5.20f, 1.10f, 0.52f, 0.52f, 0.02f, 3.2f),
                new Section(-4.00f, 1.18f, 0.66f, 0.60f, 0.02f, 3.0f),
                new Section(-2.60f, 1.22f, 0.78f, 0.64f, 0.02f, 2.9f),
                new Section(-1.20f, 1.20f, 0.87f, 0.66f, 0.01f, 2.7f),
                new Section( 0.20f, 1.12f, 0.90f, 0.66f, 0.00f, 2.5f),
                new Section( 1.50f, 0.96f, 0.84f, 0.64f,-0.01f, 2.35f),
                new Section( 2.70f, 0.76f, 0.72f, 0.58f,-0.02f, 2.2f),
                new Section( 3.90f, 0.56f, 0.55f, 0.49f,-0.04f, 2.1f),
                new Section( 5.00f, 0.35f, 0.34f, 0.34f,-0.07f, 2f),
                new Section( 5.90f, 0.16f, 0.15f, 0.17f,-0.11f, 2f),
                new Section( 6.40f, 0.03f, 0.03f, 0.03f,-0.14f, 2f),
            };
            AddLoft(b, fuselage, 32, 0, 0f);
            AddLoft(b, new[]
            {
                new Section(-6.12f, 0.01f, 0.01f, 0.01f, 0.02f, 2f),
                new Section(-6.10f, 0.98f, 0.40f, 0.40f, 0.02f, 3.4f),
            }, 32, 3, 0f); // bulkhead between the nozzles
            AddLoft(b, new[]
            {
                new Section(6.36f, 0.022f, 0.022f, 0.022f, -0.14f, 2f),
                new Section(7.10f, 0.010f, 0.010f, 0.010f, -0.14f, 2f),
            }, 6, 3, 0f); // pitot tube

            // Canopy sunk into the spine, with a frame.
            Section[] canopy =
            {
                new Section(0.10f, 0.10f, 0.12f, 0.10f, 0.76f, 2f),
                new Section(0.70f, 0.34f, 0.46f, 0.20f, 0.68f, 2.1f),
                new Section(1.40f, 0.45f, 0.64f, 0.20f, 0.60f, 2.1f),
                new Section(2.10f, 0.46f, 0.68f, 0.20f, 0.52f, 2.1f),
                new Section(2.80f, 0.39f, 0.56f, 0.20f, 0.44f, 2.1f),
                new Section(3.40f, 0.27f, 0.36f, 0.20f, 0.38f, 2f),
                new Section(3.95f, 0.08f, 0.13f, 0.10f, 0.34f, 2f),
            };
            AddLoft(b, canopy, 24, 2, 0f);
            AddLoft(b, new[]
            {
                new Section(2.72f, 0.415f, 0.585f, 0.20f, 0.45f, 2.1f),
                new Section(2.82f, 0.405f, 0.570f, 0.20f, 0.438f, 2.1f),
            }, 24, 0, 0f);
            AddLoft(b, new[]
            {
                new Section(0.66f, 0.345f, 0.465f, 0.20f, 0.685f, 2.1f),
                new Section(0.78f, 0.375f, 0.505f, 0.20f, 0.668f, 2.1f),
            }, 24, 0, 0f);

            for (int side = -1; side <= 1; side += 2)
            {
                AddIntake(b, side);
                AddNozzle(b, side * 0.55f);
                // Missile on the wing tip rail.
                AddLoft(b, new[]
                {
                    new Section(-2.95f, 0.085f, 0.085f, 0.085f, -0.26f, 2f, side * 5.80f),
                    new Section(-0.55f, 0.085f, 0.085f, 0.085f, -0.26f, 2f, side * 5.80f),
                }, 10, 0, 0f);
                AddLoft(b, new[]
                {
                    new Section(-0.55f, 0.085f, 0.085f, 0.085f, -0.26f, 2f, side * 5.80f),
                    new Section(-0.30f, 0.060f, 0.060f, 0.060f, -0.26f, 2f, side * 5.80f),
                    new Section(-0.15f, 0.005f, 0.005f, 0.005f, -0.26f, 2f, side * 5.80f),
                }, 10, 1, 0f);
            }

            // Fuselage and canopy stay smooth; wings and fins get crisp edges.
            b.HardEdges = true;
            for (int side = -1; side <= 1; side += 2)
            {
                // Leading edge extension from the cockpit to the wing.
                AddWing(b, side, 0.55f, 1.55f, 3.70f, -1.0f, 1.55f, -1.0f, 0.14f, 0.00f, 0.10f, 0.14f, 0);
                // Main wing, then the painted tip.
                AddWing(b, side, 1.05f, 5.20f, 1.85f, -2.35f, -0.95f, -2.62f, 0.00f, -0.24f, 0.26f, 0.11f, 0);
                AddWing(b, side, 5.20f, 5.75f, -0.95f, -2.62f, -1.24f, -2.72f, -0.24f, -0.26f, 0.11f, 0.08f, 1);
                AddWing(b, side, 0.95f, 3.35f, -3.75f, -5.55f, -5.00f, -6.20f, 0.02f, -0.04f, 0.16f, 0.06f, 0);
                AddFin(b, side, 0f, 0.80f, 0);
                AddFin(b, side, 0.80f, 1f, 1);
                // Small ventral strake.
                AddWing(b, side, 0.80f, 1.10f, -3.6f, -5.2f, -4.3f, -5.4f, -0.45f, -1.00f, 0.08f, 0.04f, 0);
            }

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

                // Planar mapping keeps the panel lines at the same scale as on the hull.
                Vector2 uvLead = new Vector2(x / 5.7f, zLead / 5.7f);
                Vector2 uvTop = new Vector2(x / 5.7f, zMid / 5.7f);
                Vector2 uvTrail = new Vector2(x / 5.7f, zTrail / 5.7f);
                Vector2 uvBottom = uvTop;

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

        /// <summary>Part of a canted fin between the heights t0 and t1 (0 = root, 1 = tip).</summary>
        private static void AddFin(Builder b, float sign, float t0, float t1, int submesh)
        {
            const int stations = 3;
            int baseIndex = b.Vertices.Count;
            for (int s = 0; s <= stations; s++)
            {
                float t = Mathf.Lerp(t0, t1, s / (float)stations);
                float y = Mathf.Lerp(0.42f, 2.45f, t);
                float x = sign * Mathf.Lerp(0.92f, 1.55f, t);
                float zLead = Mathf.Lerp(-2.95f, -5.05f, t);
                float zTrail = Mathf.Lerp(-5.70f, -6.20f, t);
                float thick = Mathf.Lerp(0.15f, 0.06f, t);
                float zMid = Mathf.Lerp(zLead, zTrail, 0.45f);

                b.AddVertex(new Vector3(x, y, zLead), new Vector2(zLead / 5.7f, y / 5.7f));
                b.AddVertex(new Vector3(x + sign * thick * 0.5f, y, zMid), new Vector2(zMid / 5.7f, y / 5.7f));
                b.AddVertex(new Vector3(x, y, zTrail), new Vector2(zTrail / 5.7f, y / 5.7f));
                b.AddVertex(new Vector3(x - sign * thick * 0.5f, y, zMid), new Vector2(zMid / 5.7f, y / 5.7f));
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
                    b.AddQuad(a, bIdx, c, d, submesh, sign < 0f);
                }
            }
            int tip = baseIndex + stations * 4;
            b.AddQuad(tip, tip + 1, tip + 2, tip + 3, submesh, sign < 0f);
        }

        /// <summary>Side intake with a raked mouth and a dark duct, fading into the hull towards the tail.</summary>
        private static void AddIntake(Builder b, float sign)
        {
            const float rake = 0.45f;
            float x = sign * 1.12f;
            AddLoft(b, new[]
            {
                new Section(-4.60f, 0.10f, 0.16f, 0.16f, -0.18f, 4f, sign * 1.00f),
                new Section(-3.00f, 0.32f, 0.32f, 0.32f, -0.22f, 4.5f, sign * 1.06f),
                new Section(-1.00f, 0.42f, 0.40f, 0.40f, -0.24f, 5f, x),
                new Section( 1.55f, 0.42f, 0.42f, 0.42f, -0.22f, 5f, x),
            }, 24, 0, rake);
            AddLoft(b, new[]
            {
                new Section(1.55f, 0.42f, 0.42f, 0.42f, -0.22f, 5f, x),
                new Section(1.57f, 0.375f, 0.375f, 0.375f, -0.22f, 5f, x),
            }, 24, 0, rake); // lip
            AddLoft(b, new[]
            {
                new Section(1.57f, 0.375f, 0.375f, 0.375f, -0.22f, 5f, x),
                new Section(0.20f, 0.32f, 0.32f, 0.32f, -0.22f, 4f, x),
                new Section(0.18f, 0.01f, 0.01f, 0.01f, -0.22f, 2f, x),
            }, 24, 3, rake); // duct
        }

        /// <summary>Round convergent nozzle with petals and a visible inside.</summary>
        private static void AddNozzle(Builder b, float x)
        {
            const float y = 0.02f;
            AddLoft(b, new[]
            {
                new Section(-6.32f, 0.440f, 0.440f, 0.440f, y, 2f, x),
                new Section(-6.05f, 0.465f, 0.465f, 0.465f, y, 2f, x),
                new Section(-5.60f, 0.470f, 0.470f, 0.470f, y, 2f, x),
            }, 28, 0, 0f); // painted ring
            b.HardEdges = true;
            AddLoft(b, new[]
            {
                new Section(-6.78f, 0.345f, 0.345f, 0.345f, y, 2f, x),
                new Section(-6.32f, 0.425f, 0.425f, 0.425f, y, 2f, x),
            }, 14, 3, 0f); // petals
            b.HardEdges = false;
            AddLoft(b, new[]
            {
                // Falling z: this surface faces inwards.
                new Section(-6.25f, 0.010f, 0.010f, 0.010f, y, 2f, x),
                new Section(-6.35f, 0.290f, 0.290f, 0.290f, y, 2f, x),
                new Section(-6.79f, 0.315f, 0.315f, 0.315f, y, 2f, x),
                new Section(-6.78f, 0.345f, 0.345f, 0.345f, y, 2f, x),
            }, 28, 3, 0f);
        }
    }
}
