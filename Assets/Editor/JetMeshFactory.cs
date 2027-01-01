using System.Collections.Generic;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Builds the player's twin-engine fighter and its exhaust plume from code.
    /// Local axes: +Z forward, +Y up, +X right, in metres. The order of the submeshes is <see cref="Part"/>.
    /// </summary>
    public static class JetMeshFactory
    {
        public enum Part { Skin, Dark, Canopy, Engine, Cockpit, Missile, Marking }
        public const int PartCount = 7;

        /// <summary>Metres per repeat of the skin texture.</summary>
        private const float SkinTile = 5.7f;

        private sealed class Builder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _groups = new List<int>();
            private readonly List<int>[] _triangles = new List<int>[PartCount];
            private int _group;

            public Builder()
            {
                for (int i = 0; i < PartCount; i++) _triangles[i] = new List<int>();
            }

            public int Count => _vertices.Count;

            /// <summary>Surfaces of one group are shaded smoothly into each other; between groups the edge stays crisp.</summary>
            public void NewGroup()
            {
                _group++;
            }

            public int Vertex(Vector3 position, Vector2 uv)
            {
                _vertices.Add(position);
                _uvs.Add(uv);
                _groups.Add(_group);
                return _vertices.Count - 1;
            }

            public void Triangle(int a, int b, int c, Part part)
            {
                if ((_vertices[a] - _vertices[b]).sqrMagnitude < 1e-10f || (_vertices[b] - _vertices[c]).sqrMagnitude < 1e-10f
                    || (_vertices[c] - _vertices[a]).sqrMagnitude < 1e-10f) return;
                List<int> target = _triangles[(int)part];
                target.Add(a); target.Add(b); target.Add(c);
            }

            public void Quad(int a, int b, int c, int d, Part part)
            {
                Triangle(a, b, c, part);
                Triangle(a, c, d, part);
            }

            /// <summary>Quad whose front faces away from a point inside the body.</summary>
            public void QuadAwayFrom(Vector3 inside, int a, int b, int c, int d, Part part)
            {
                Vector3 normal = Vector3.Cross(_vertices[c] - _vertices[a], _vertices[d] - _vertices[b]);
                Vector3 middle = (_vertices[a] + _vertices[b] + _vertices[c] + _vertices[d]) * 0.25f;
                if (Vector3.Dot(normal, middle - inside) >= 0f) Quad(a, b, c, d, part);
                else Quad(a, d, c, b, part);
            }

            public Mesh ToMesh(string name, int parts)
            {
                // Vertices at the same place and of the same group share one normal, so closed
                // shapes show no seam where the texture starts over.
                Dictionary<(int, int, int, int), Vector3> sums = new Dictionary<(int, int, int, int), Vector3>();
                for (int part = 0; part < parts; part++)
                {
                    List<int> t = _triangles[part];
                    for (int i = 0; i < t.Count; i += 3)
                    {
                        Vector3 normal = Vector3.Cross(_vertices[t[i + 1]] - _vertices[t[i]], _vertices[t[i + 2]] - _vertices[t[i]]);
                        for (int k = 0; k < 3; k++)
                        {
                            (int, int, int, int) key = Key(t[i + k]);
                            sums.TryGetValue(key, out Vector3 sum);
                            sums[key] = sum + normal;
                        }
                    }
                }
                List<Vector3> normals = new List<Vector3>(_vertices.Count);
                for (int i = 0; i < _vertices.Count; i++)
                {
                    normals.Add(sums.TryGetValue(Key(i), out Vector3 sum) && sum.sqrMagnitude > 1e-20f ? sum * (1f / Mathf.Sqrt(sum.sqrMagnitude)) : Vector3.up);
                }

                Mesh mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, _uvs);
                mesh.subMeshCount = parts;
                for (int i = 0; i < parts; i++) mesh.SetTriangles(_triangles[i], i);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }

            private (int, int, int, int) Key(int index)
            {
                Vector3 p = _vertices[index];
                return (Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f), _groups[index]);
            }
        }

        // ------------------------------------------------------------------ round bodies

        /// <summary>Cross-section of a body. Power 2 is an ellipse, more is boxier, less gives sharp sides.</summary>
        private struct Section
        {
            public float Z, HalfWidth, Top, Bottom, Y, Power, X;

            public Section(float z, float halfWidth, float top, float bottom, float y, float power, float x = 0f)
            {
                Z = z; HalfWidth = halfWidth; Top = top; Bottom = bottom; Y = y; Power = power; X = x;
            }
        }

        private static Section Round(float z, float radius, float y, float x)
        {
            return new Section(z, radius, radius, radius, y, 2f, x);
        }

        /// <summary>Skin over sections in order of rising z; falling z turns the surface inside out.</summary>
        private static void Loft(Builder b, Section[] sections, int segments, Part part, float rake = 0f, float from = 0f, float to = 1f)
        {
            b.NewGroup();
            int first = b.Count, stride = segments + 1;
            foreach (Section section in sections)
            {
                for (int s = 0; s <= segments; s++)
                {
                    float turn = Mathf.Lerp(from, to, s / (float)segments);
                    float angle = turn * Mathf.PI * 2f, cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                    // Exact zeros keep the first and last point of the circle in one place.
                    if (Mathf.Abs(cos) < 1e-5f) cos = 0f;
                    if (Mathf.Abs(sin) < 1e-5f) sin = 0f;
                    float px = Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), 2f / section.Power) * section.HalfWidth;
                    float py = Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), 2f / section.Power) * (sin > 0f ? section.Top : section.Bottom);
                    b.Vertex(new Vector3(section.X + px, section.Y + py, section.Z + py * rake), new Vector2(turn, section.Z / SkinTile));
                }
            }
            for (int r = 0; r < sections.Length - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = first + r * stride + s, c = a + stride;
                    b.Quad(a, a + 1, c + 1, c, part);
                }
            }
        }

        // ------------------------------------------------------------------ wings and fins

        /// <summary>Wing-like body between a root and a tip profile.</summary>
        private struct Foil
        {
            public Vector3 RootLead, RootTrail, TipLead, TipTrail, Up;
            public float RootThickness, TipThickness;

            /// <param name="span">0 at the root, 1 at the tip.</param>
            /// <param name="chord">0 at the leading edge, 1 at the trailing edge.</param>
            public Vector3 Point(float span, float chord, float side)
            {
                Vector3 lead = Vector3.Lerp(RootLead, TipLead, span), trail = Vector3.Lerp(RootTrail, TipTrail, span);
                // Rounded nose, thickest at a third, thin trailing edge.
                float shape = 2.2f * (0.60f * Mathf.Sqrt(Mathf.Max(0f, chord)) - 0.27f * chord - 0.33f * chord * chord) + 0.03f;
                return Vector3.Lerp(lead, trail, chord) + Up * (side * shape * Mathf.Lerp(RootThickness, TipThickness, span) * 0.5f);
            }
        }

        /// <summary>Part of a foil. Cutting it along span and chord leaves real gaps for flaps and rudders.</summary>
        private static void AddFoil(Builder b, Foil foil, float span0, float span1, float chord0, float chord1, Part part, bool upright = false)
        {
            const int spans = 6, chords = 9;
            int[,,] index = new int[2, spans + 1, chords + 1];
            for (int side = 0; side < 2; side++)
            {
                b.NewGroup();
                for (int i = 0; i <= spans; i++)
                {
                    for (int k = 0; k <= chords; k++)
                    {
                        // Denser towards the leading edge, where the surface curves most.
                        float t = k / (float)chords;
                        float chord = Mathf.Lerp(chord0, chord1, t * t);
                        Vector3 p = foil.Point(Mathf.Lerp(span0, span1, i / (float)spans), chord, side == 0 ? 1f : -1f);
                        Vector2 uv = upright ? new Vector2(p.z / SkinTile, p.y / SkinTile) : new Vector2(p.x / SkinTile, p.z / SkinTile);
                        index[side, i, k] = b.Vertex(p, side == 0 ? uv : uv + new Vector2(0.37f, 0.21f));
                    }
                }
            }
            Vector3 inside = Vector3.zero;
            for (int i = 0; i < spans; i++)
            {
                for (int k = 0; k < chords; k++)
                {
                    inside = foil.Point(Mathf.Lerp(span0, span1, (i + 0.5f) / spans), Mathf.Lerp(chord0, chord1, (k + 0.5f) / chords * ((k + 0.5f) / chords)), 0f);
                    for (int side = 0; side < 2; side++)
                    {
                        b.QuadAwayFrom(inside, index[side, i, k], index[side, i, k + 1], index[side, i + 1, k + 1], index[side, i + 1, k], part);
                    }
                }
            }

            // Close front, back and both ends with their own crisp faces.
            inside = foil.Point((span0 + span1) * 0.5f, (chord0 + chord1) * 0.5f, 0f);
            for (int i = 0; i < spans; i++)
            {
                float s0 = Mathf.Lerp(span0, span1, i / (float)spans), s1 = Mathf.Lerp(span0, span1, (i + 1) / (float)spans);
                Strip(b, foil, inside, s0, s1, chord0, chord0, part);
                Strip(b, foil, inside, s0, s1, chord1, chord1, part);
            }
            for (int k = 0; k < chords; k++)
            {
                float t0 = k / (float)chords, t1 = (k + 1) / (float)chords;
                float c0 = Mathf.Lerp(chord0, chord1, t0 * t0), c1 = Mathf.Lerp(chord0, chord1, t1 * t1);
                Strip(b, foil, inside, span0, span0, c0, c1, part);
                Strip(b, foil, inside, span1, span1, c0, c1, part);
            }
        }

        private static void Strip(Builder b, Foil foil, Vector3 inside, float s0, float s1, float c0, float c1, Part part)
        {
            b.NewGroup();
            int[] i = new int[4];
            for (int n = 0; n < 4; n++)
            {
                Vector3 p = foil.Point(n == 0 || n == 3 ? s0 : s1, n == 0 || n == 3 ? c0 : c1, n < 2 ? 1f : -1f);
                i[n] = b.Vertex(p, new Vector2(p.x / SkinTile, p.z / SkinTile));
            }
            b.QuadAwayFrom(inside, i[0], i[1], i[2], i[3], part);
        }

        /// <summary>Painted sign lying on a foil; uv is the cell of the marking texture (x, y, width, height).</summary>
        private static void AddMarking(Builder b, Foil foil, float side, float span0, float span1, float chord0, float chord1, Vector4 cell, bool turned)
        {
            const int steps = 6;
            b.NewGroup();
            int[,] index = new int[steps + 1, steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                for (int k = 0; k <= steps; k++)
                {
                    float u = i / (float)steps, v = k / (float)steps;
                    Vector3 p = foil.Point(Mathf.Lerp(span0, span1, u), Mathf.Lerp(chord0, chord1, v), side) + foil.Up * (side * 0.008f);
                    // Text on fins always runs from left to right for the onlooker.
                    Vector2 uv = turned ? new Vector2(foil.Up.x * side > 0f ? 1f - v : v, u) : new Vector2(u, 1f - v);
                    index[i, k] = b.Vertex(p, new Vector2(cell.x + uv.x * cell.z, cell.y + uv.y * cell.w));
                }
            }
            for (int i = 0; i < steps; i++)
            {
                for (int k = 0; k < steps; k++)
                {
                    Vector3 inside = foil.Point(Mathf.Lerp(span0, span1, (i + 0.5f) / steps), Mathf.Lerp(chord0, chord1, (k + 0.5f) / steps), 0f);
                    b.QuadAwayFrom(inside, index[i, k], index[i, k + 1], index[i + 1, k + 1], index[i + 1, k], Part.Marking);
                }
            }
        }

        private static Vector3 V(float x, float y, float z)
        {
            return new Vector3(x, y, z);
        }

        // ------------------------------------------------------------------ the jet

        // Cells of the marking texture (see SurfacePainter.JetMarkings).
        private static readonly Vector4 Emblem = new Vector4(0f, 0.5f, 0.5f, 0.5f);
        private static readonly Vector4 Code = new Vector4(0.5f, 0.75f, 0.5f, 0.25f);
        private static readonly Vector4 Stripes = new Vector4(0.5f, 0.5f, 0.5f, 0.25f);

        public static Mesh CreateJetMesh()
        {
            Builder b = new Builder();
            AddFuselage(b);
            AddCockpit(b);
            for (int side = -1; side <= 1; side += 2)
            {
                AddIntake(b, side);
                AddNozzle(b, side * 0.55f);
                AddWing(b, side);
                AddTail(b, side);
                AddStores(b, side);
            }
            AddSmallParts(b);
            AddFoil(b, new Foil // pylon of the bomb
            {
                RootLead = V(0f, -0.55f, 0.25f), RootTrail = V(0f, -0.55f, -1.35f), TipLead = V(0f, -0.76f, 0.05f), TipTrail = V(0f, -0.76f, -1.2f),
                Up = Vector3.right, RootThickness = 0.14f, TipThickness = 0.12f,
            }, 0f, 1f, 0f, 1f, Part.Dark, true);
            return b.ToMesh("SM_PlayerJet", PartCount);
        }

        private static void AddFuselage(Builder b)
        {
            // Boxy between the engines, sharp-sided (power below 2) towards the nose.
            Section[] hull =
            {
                new Section(-6.10f, 0.98f, 0.38f, 0.38f, 0.02f, 3.4f),
                new Section(-5.20f, 1.12f, 0.50f, 0.50f, 0.02f, 3.2f),
                new Section(-4.00f, 1.22f, 0.64f, 0.58f, 0.02f, 3.0f),
                new Section(-2.60f, 1.28f, 0.77f, 0.62f, 0.02f, 2.8f),
                new Section(-1.20f, 1.27f, 0.88f, 0.64f, 0.01f, 2.6f),
                new Section( 0.20f, 1.20f, 0.92f, 0.64f, 0.00f, 2.3f),
                new Section( 1.00f, 1.12f, 0.88f, 0.63f, 0.00f, 2.1f),
                new Section( 1.80f, 1.02f, 0.80f, 0.61f, 0.00f, 1.9f),
                new Section( 2.70f, 0.88f, 0.69f, 0.56f,-0.01f, 1.75f),
                new Section( 3.60f, 0.71f, 0.56f, 0.49f,-0.03f, 1.65f),
                new Section( 4.50f, 0.52f, 0.42f, 0.40f,-0.06f, 1.62f),
                new Section( 5.15f, 0.375f, 0.31f, 0.31f,-0.09f, 1.65f),
            };
            Loft(b, hull, 48, Part.Skin);
            Loft(b, new[]
            {
                new Section(-6.12f, 0.01f, 0.01f, 0.01f, 0.02f, 2f),
                new Section(-6.10f, 0.98f, 0.38f, 0.38f, 0.02f, 3.4f),
            }, 48, Part.Dark); // bulkhead behind the nozzles
            // Fairing that fills the valley between the two engines and runs out to an edge.
            // Never wider than 0.25: further out it would show inside the nozzles.
            Loft(b, new[]
            {
                new Section(-6.86f, 0.003f, 0.003f, 0.003f, 0.02f, 2f),
                new Section(-6.84f, 0.05f, 0.10f, 0.10f, 0.02f, 2.2f),
                new Section(-6.50f, 0.17f, 0.27f, 0.27f, 0.02f, 2.8f),
                new Section(-6.08f, 0.25f, 0.375f, 0.375f, 0.02f, 5f),
            }, 32, Part.Skin);
            Loft(b, new[]
            {
                new Section(5.15f, 0.373f, 0.308f, 0.308f, -0.09f, 1.65f),
                new Section(5.70f, 0.255f, 0.210f, 0.220f, -0.115f, 1.75f),
                new Section(6.20f, 0.135f, 0.115f, 0.125f, -0.135f, 1.9f),
                new Section(6.50f, 0.050f, 0.045f, 0.050f, -0.15f, 2f),
                new Section(6.60f, 0.004f, 0.004f, 0.004f, -0.155f, 2f),
            }, 32, Part.Dark); // radome
            Loft(b, new[] { Round(6.55f, 0.018f, -0.155f, 0f), Round(7.25f, 0.007f, -0.155f, 0f) }, 8, Part.Engine);

            // Low spine from the canopy to the tail.
            Loft(b, new[]
            {
                new Section(-4.60f, 0.05f, 0.02f, 0.10f, 0.58f, 2f),
                new Section(-3.40f, 0.20f, 0.12f, 0.20f, 0.70f, 2.2f),
                new Section(-1.80f, 0.30f, 0.17f, 0.25f, 0.80f, 2.2f),
                new Section(-0.40f, 0.36f, 0.16f, 0.25f, 0.87f, 2.2f),
                new Section( 0.55f, 0.36f, 0.12f, 0.25f, 0.86f, 2.2f),
            }, 24, Part.Skin);
            // Exhaust grilles of the cooling system.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; i++) Box(b, V(side * 0.62f, 0.70f - i * 0.025f, -1.9f - i * 0.17f), V(0.20f, 0.05f, 0.09f), Part.Engine);
            }
        }

        private static void AddCockpit(Builder b)
        {
            Section[] glass =
            {
                new Section(0.28f, 0.02f, 0.02f, 0.02f, 0.93f, 2f),
                new Section(0.40f, 0.18f, 0.16f, 0.12f, 0.82f, 2f),
                new Section(0.75f, 0.34f, 0.42f, 0.20f, 0.74f, 2.1f),
                new Section(1.30f, 0.46f, 0.66f, 0.20f, 0.66f, 2.15f),
                new Section(1.90f, 0.49f, 0.76f, 0.20f, 0.58f, 2.15f),
                new Section(2.50f, 0.46f, 0.72f, 0.20f, 0.49f, 2.1f),
                new Section(3.10f, 0.38f, 0.56f, 0.20f, 0.41f, 2.1f),
                new Section(3.70f, 0.24f, 0.33f, 0.20f, 0.34f, 2f),
                new Section(4.15f, 0.06f, 0.12f, 0.10f, 0.30f, 2f),
            };
            Loft(b, glass, 40, Part.Canopy);
            // Tub: the same outline, lower and dark, so there is a cockpit under the glass.
            Section[] tub = (Section[])glass.Clone();
            for (int i = 0; i < tub.Length; i++)
            {
                tub[i].HalfWidth *= 0.94f;
                tub[i].Top = Mathf.Min(tub[i].Top * 0.6f, 0.30f);
            }
            Loft(b, tub, 32, Part.Cockpit);
            // Frame: rim along the fuselage and one bow in front of the pilot.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i + 1 < glass.Length; i++)
                {
                    Section p = glass[i], q = glass[i + 1];
                    Beam(b, V(side * p.HalfWidth * 0.985f, p.Y + p.Top * 0.20f, p.Z), V(side * q.HalfWidth * 0.985f, q.Y + q.Top * 0.20f, q.Z), 0.035f, Part.Dark);
                }
            }
            Loft(b, new[]
            {
                new Section(2.86f, 0.425f, 0.645f, 0.10f, 0.443f, 2.1f),
                new Section(2.94f, 0.415f, 0.625f, 0.10f, 0.433f, 2.1f),
            }, 24, Part.Dark, 0f, 0f, 0.5f);
            Loft(b, new[]
            {
                // Falling z: the inside of the bow, seen through the glass.
                new Section(2.94f, 0.412f, 0.620f, 0.10f, 0.433f, 2.1f),
                new Section(2.86f, 0.422f, 0.640f, 0.10f, 0.443f, 2.1f),
            }, 24, Part.Dark, 0f, 0f, 0.5f);

            // Ejection seat, pilot, instrument panel.
            Box(b, V(0f, 0.98f, 1.32f), V(0.34f, 0.46f, 0.12f), Part.Cockpit);
            Box(b, V(0f, 1.20f, 1.33f), V(0.24f, 0.10f, 0.14f), Part.Dark);
            Loft(b, new[]
            {
                new Section(1.36f, 0.05f, 0.05f, 0.05f, 0.86f, 2f),
                new Section(1.48f, 0.23f, 0.14f, 0.18f, 0.86f, 2.4f),
                new Section(1.66f, 0.21f, 0.10f, 0.18f, 0.84f, 2.4f),
                new Section(1.76f, 0.06f, 0.05f, 0.05f, 0.84f, 2f),
            }, 18, Part.Cockpit); // shoulders
            Sphere(b, V(0f, 1.09f, 1.58f), 0.135f, Part.Missile); // helmet
            Sphere(b, V(0f, 1.085f, 1.625f), 0.112f, Part.Engine); // visor
            Box(b, V(0f, 0.80f, 2.55f), V(0.52f, 0.20f, 0.30f), Part.Cockpit);
        }

        private static Foil WingFoil(int side)
        {
            return new Foil
            {
                RootLead = V(side * 1.05f, 0.00f, 2.00f), RootTrail = V(side * 1.05f, 0.00f, -2.95f),
                TipLead = V(side * 5.62f, -0.24f, -1.62f), TipTrail = V(side * 5.62f, -0.24f, -2.85f),
                Up = Vector3.up, RootThickness = 0.27f, TipThickness = 0.08f,
            };
        }

        private static Foil StabilatorFoil(int side)
        {
            return new Foil
            {
                RootLead = V(side * 1.18f, 0.02f, -4.05f), RootTrail = V(side * 1.18f, 0.02f, -6.05f),
                TipLead = V(side * 3.55f, -0.05f, -5.62f), TipTrail = V(side * 3.55f, -0.05f, -6.62f),
                Up = Vector3.up, RootThickness = 0.17f, TipThickness = 0.05f,
            };
        }

        private static Foil FinFoil(int side)
        {
            Vector3 lean = V(side * 0.42f, 1f, 0f).normalized;
            return new Foil
            {
                RootLead = V(side * 0.95f, 0.38f, -2.55f), RootTrail = V(side * 0.95f, 0.38f, -5.55f),
                TipLead = V(side * 0.95f, 0.38f, -4.78f) + lean * 2.45f, TipTrail = V(side * 0.95f, 0.38f, -6.10f) + lean * 2.45f,
                Up = V(side * lean.y, -side * lean.x, 0f), RootThickness = 0.20f, TipThickness = 0.06f,
            };
        }

        public enum ControlSurface { Aileron, Tailplane, Rudder }

        /// <summary>One moving surface, in the same coordinates as the hull so paint and soot still fit.</summary>
        public static Mesh CreateControlSurface(ControlSurface surface, int side)
        {
            Builder b = new Builder();
            if (surface == ControlSurface.Aileron) AddFoil(b, WingFoil(side), 0.54f, 0.95f, 0.78f, 1f, Part.Skin);
            else if (surface == ControlSurface.Tailplane) AddFoil(b, StabilatorFoil(side), 0f, 1f, 0f, 1f, Part.Skin);
            else AddFoil(b, FinFoil(side), 0.08f, 0.93f, 0.735f, 1f, Part.Skin, true);
            return b.ToMesh("SM_Jet" + surface + (side < 0 ? "Left" : "Right"), 1);
        }

        /// <summary>Hinge line; turning by a positive angle around it moves the trailing edge up (rudder: to the right).</summary>
        public static void GetHinge(ControlSurface surface, int side, out Vector3 position, out Vector3 axis)
        {
            Vector3 inner, outer;
            if (surface == ControlSurface.Aileron)
            {
                inner = WingFoil(side).Point(0.54f, 0.78f, 0f);
                outer = WingFoil(side).Point(0.95f, 0.78f, 0f);
            }
            else if (surface == ControlSurface.Tailplane)
            {
                // The whole tailplane turns around a straight shaft.
                inner = StabilatorFoil(side).Point(0f, 0.55f, 0f);
                outer = inner + Vector3.right * side;
            }
            else
            {
                outer = FinFoil(side).Point(0.08f, 0.735f, 0f);
                inner = FinFoil(side).Point(0.93f, 0.735f, 0f);
            }
            position = (inner + outer) * 0.5f;
            axis = (outer - inner).normalized;
            if (surface != ControlSurface.Rudder && side < 0) axis = -axis;
        }

        private static void AddWing(Builder b, int side)
        {
            Foil extension = new Foil
            {
                RootLead = V(side * 0.72f, 0.02f, 4.05f), RootTrail = V(side * 0.72f, 0.03f, -1.2f),
                TipLead = V(side * 1.62f, 0.00f, 1.42f), TipTrail = V(side * 1.62f, 0.00f, -1.2f),
                Up = Vector3.up, RootThickness = 0.16f, TipThickness = 0.17f,
            };
            AddFoil(b, extension, 0f, 1f, 0f, 1f, Part.Skin);

            Foil wing = WingFoil(side);
            // Slat, wing box, flap and aileron with gaps in between.
            AddFoil(b, wing, 0.14f, 0.97f, 0f, 0.085f, Part.Skin);
            AddFoil(b, wing, 0f, 0.14f, 0f, 0.095f, Part.Skin);
            AddFoil(b, wing, 0f, 1f, 0.095f, 0.765f, Part.Skin);
            AddFoil(b, wing, 0.05f, 0.525f, 0.78f, 1f, Part.Skin);
            // The aileron moves and is a mesh of its own, see CreateControlSurface.
            AddFoil(b, wing, 0.955f, 1f, 0.765f, 1f, Part.Skin);
            AddMarking(b, wing, 1f, 0.50f, 0.735f, 0.22f, 0.66f, Emblem, false);
            AddMarking(b, wing, -1f, 0.50f, 0.735f, 0.22f, 0.66f, Emblem, false);
            // Hinge fairings of the flaps.
            for (int i = 0; i < 3; i++)
            {
                float span = 0.16f + i * 0.26f;
                Vector3 p = wing.Point(span, 0.80f, -1f);
                Loft(b, new[]
                {
                    Round(p.z - 0.45f, 0.012f, p.y - 0.02f, p.x), Round(p.z - 0.10f, 0.060f, p.y - 0.035f, p.x),
                    Round(p.z + 0.35f, 0.055f, p.y - 0.03f, p.x), Round(p.z + 0.75f, 0.010f, p.y + 0.01f, p.x),
                }, 10, Part.Skin);
            }
        }

        private static void AddTail(Builder b, int side)
        {

            Foil fin = FinFoil(side);
            AddFoil(b, fin, 0f, 0.95f, 0f, 0.72f, Part.Skin, true);
            AddFoil(b, fin, 0f, 0.075f, 0.72f, 1f, Part.Skin, true);
            AddFoil(b, fin, 0.95f, 1f, 0f, 1f, Part.Dark, true);
            for (int face = -1; face <= 1; face += 2)
            {
                AddMarking(b, fin, face, 0.42f, 0.62f, 0.14f, 0.66f, Code, true);
                AddMarking(b, fin, face, 0.80f, 0.94f, 0.02f, 0.72f, Stripes, true);
            }

            Foil strake = new Foil
            {
                RootLead = V(side * 0.85f, -0.42f, -3.5f), RootTrail = V(side * 0.85f, -0.40f, -5.2f),
                TipLead = V(side * 1.18f, -0.98f, -4.4f), TipTrail = V(side * 1.18f, -0.98f, -5.35f),
                Up = V(side * 0.86f, 0.5f, 0f), RootThickness = 0.08f, TipThickness = 0.03f,
            };
            AddFoil(b, strake, 0f, 1f, 0f, 1f, Part.Skin, true);
        }

        /// <summary>One missile around its own middle; it hangs at JetMissiles.RailPositions.</summary>
        public static Mesh CreateMissileMesh(int rail)
        {
            Builder b = new Builder();
            int pair = rail / 2; // wing tip, outer pylon, inner pylon
            if (pair == 0) AddMissile(b, Vector3.zero, 2.9f, 0.065f, 0.24f);
            else if (pair == 1) AddMissile(b, Vector3.zero, 3.0f, 0.068f, 0.22f);
            else AddMissile(b, Vector3.zero, 3.6f, 0.090f, 0.24f);
            return b.ToMesh("SM_JetMissile" + pair, PartCount);
        }

        /// <summary>The atomic bomb: thick body, blunt nose, four square fins.</summary>
        public static Mesh CreateBombMesh()
        {
            Builder b = new Builder();
            Loft(b, new[]
            {
                Round(-1.85f, 0.004f, 0f, 0f), Round(-1.84f, 0.10f, 0f, 0f), Round(-1.1f, 0.21f, 0f, 0f), Round(-0.4f, 0.28f, 0f, 0f), Round(0.75f, 0.28f, 0f, 0f),
            }, 24, Part.Missile);
            Loft(b, new[]
            {
                Round(0.75f, 0.28f, 0f, 0f), Round(1.1f, 0.262f, 0f, 0f), Round(1.4f, 0.205f, 0f, 0f), Round(1.58f, 0.12f, 0f, 0f), Round(1.64f, 0.004f, 0f, 0f),
            }, 24, Part.Dark);
            Loft(b, new[] { Round(-0.25f, 0.286f, 0f, 0f), Round(-0.13f, 0.286f, 0f, 0f) }, 24, Part.Dark);
            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 outward = V(Mathf.Cos(angle), Mathf.Sin(angle), 0f), root = outward * 0.1f + V(0f, 0f, -1.1f), tip = outward * 0.46f + V(0f, 0f, -1.3f);
                AddFoil(b, new Foil
                {
                    RootLead = root, RootTrail = root + V(0f, 0f, -0.7f), TipLead = tip, TipTrail = tip + V(0f, 0f, -0.55f),
                    Up = V(-Mathf.Sin(angle), Mathf.Cos(angle), 0f), RootThickness = 0.035f, TipThickness = 0.02f,
                }, 0f, 1f, 0f, 1f, Part.Missile);
            }
            return b.ToMesh("SM_JetBomb", PartCount);
        }

        /// <summary>Rails on the wing tips and two pylons per side. The missiles on them are objects of their own.</summary>
        private static void AddStores(Builder b, int side)
        {
            Foil rail = new Foil
            {
                RootLead = V(side * 5.60f, -0.24f, -0.95f), RootTrail = V(side * 5.60f, -0.24f, -2.95f),
                TipLead = V(side * 5.74f, -0.24f, -1.05f), TipTrail = V(side * 5.74f, -0.24f, -2.90f),
                Up = Vector3.up, RootThickness = 0.10f, TipThickness = 0.10f,
            };
            AddFoil(b, rail, 0f, 1f, 0f, 1f, Part.Dark);

            float[] stations = { 2.55f, 3.75f };
            for (int i = 0; i < stations.Length; i++)
            {
                float x = side * stations[i], z = -0.75f - i * 0.75f, y = -0.10f - i * 0.055f;
                Foil pylon = new Foil
                {
                    RootLead = V(x, y, z + 0.95f), RootTrail = V(x, y, z - 0.95f),
                    TipLead = V(x, y - 0.40f, z + 0.60f), TipTrail = V(x, y - 0.40f, z - 0.85f),
                    Up = Vector3.right, RootThickness = 0.12f, TipThickness = 0.09f,
                };
                AddFoil(b, pylon, 0f, 1f, 0f, 1f, Part.Skin, true);
            }
        }

        private static void AddMissile(Builder b, Vector3 center, float length, float radius, float finSpan)
        {
            float tail = center.z - length * 0.5f, nose = center.z + length * 0.5f;
            Loft(b, new[]
            {
                // Light, slightly tapered end: a black disc here looked like a hole in the picture.
                Round(tail - 0.061f, 0.004f, center.y, center.x), Round(tail - 0.06f, radius * 0.74f, center.y, center.x), Round(tail, radius, center.y, center.x),
            }, 14, Part.Missile);
            Loft(b, new[] { Round(tail, radius, center.y, center.x), Round(nose - radius * 5f, radius, center.y, center.x) }, 14, Part.Missile);
            Loft(b, new[]
            {
                Round(nose - radius * 5f, radius, center.y, center.x), Round(nose - radius * 2.6f, radius * 0.82f, center.y, center.x),
                Round(nose - radius * 0.8f, radius * 0.42f, center.y, center.x), Round(nose, 0.004f, center.y, center.x),
            }, 14, Part.Dark);
            // Coloured bands mark motor and warhead.
            Loft(b, new[] { Round(center.z + length * 0.12f, radius * 1.03f, center.y, center.x), Round(center.z + length * 0.14f, radius * 1.03f, center.y, center.x) }, 14, Part.Dark);

            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 outward = V(Mathf.Cos(angle), Mathf.Sin(angle), 0f), across = V(-Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                for (int set = 0; set < 2; set++)
                {
                    float z = set == 0 ? tail + 0.38f : nose - radius * 9f, chord = set == 0 ? 0.36f : 0.20f, span = set == 0 ? finSpan : finSpan * 0.62f;
                    Vector3 root = V(center.x, center.y, z) + outward * (radius * 0.9f), tip = root + outward * span;
                    AddFoil(b, new Foil
                    {
                        RootLead = root, RootTrail = root + V(0f, 0f, -chord), TipLead = tip + V(0f, 0f, -chord * 0.45f), TipTrail = tip + V(0f, 0f, -chord),
                        Up = across, RootThickness = 0.022f, TipThickness = 0.012f,
                    }, 0f, 1f, 0f, 1f, Part.Missile);
                }
            }
        }

        /// <summary>Side intake standing off the hull behind a splitter plate, with a dark duct.</summary>
        private static void AddIntake(Builder b, int side)
        {
            const float rake = 0.5f;
            float x = side * 1.27f;
            Loft(b, new[]
            {
                new Section(-4.70f, 0.10f, 0.16f, 0.16f, -0.16f, 4f, side * 1.05f),
                new Section(-3.00f, 0.34f, 0.34f, 0.34f, -0.24f, 4.5f, side * 1.12f),
                new Section(-1.00f, 0.43f, 0.41f, 0.42f, -0.29f, 5f, side * 1.22f),
                new Section( 1.35f, 0.41f, 0.41f, 0.43f, -0.31f, 6f, x),
            }, 32, Part.Skin, rake);
            Loft(b, new[]
            {
                new Section(1.35f, 0.41f, 0.41f, 0.43f, -0.31f, 6f, x),
                new Section(1.39f, 0.375f, 0.375f, 0.395f, -0.31f, 6f, x),
            }, 32, Part.Dark, rake); // lip
            Loft(b, new[]
            {
                new Section(1.39f, 0.375f, 0.375f, 0.395f, -0.31f, 6f, x),
                new Section(0.20f, 0.33f, 0.33f, 0.34f, -0.30f, 4f, side * 1.22f),
                new Section(0.18f, 0.01f, 0.01f, 0.01f, -0.30f, 2f, side * 1.22f),
            }, 32, Part.Engine, rake); // duct
            Box(b, V(side * 0.845f, -0.27f, 1.40f), V(0.03f, 0.62f, 0.50f), Part.Skin); // splitter
        }

        /// <summary>Round nozzle of overlapping petals around a glowing-hot inside.</summary>
        private static void AddNozzle(Builder b, float x)
        {
            const float y = 0.02f;
            const int petals = 15;
            Loft(b, new[] { Round(-6.30f, 0.445f, y, x), Round(-6.05f, 0.468f, y, x), Round(-5.55f, 0.475f, y, x) }, 36, Part.Skin);
            for (int i = 0; i < petals; i++)
            {
                float from = (i + 0.06f) / petals, to = (i + 0.94f) / petals;
                Loft(b, new[] { Round(-6.92f, 0.325f, y, x), Round(-6.62f, 0.385f, y, x), Round(-6.28f, 0.432f, y, x) }, 3, Part.Engine, 0f, from, to);
            }
            // A cone right below closes the gaps between the petals.
            Loft(b, new[] { Round(-6.92f, 0.306f, y, x), Round(-6.62f, 0.360f, y, x), Round(-6.28f, 0.405f, y, x), Round(-6.27f, 0.450f, y, x) }, 36, Part.Engine);
            Loft(b, new[]
            {
                // Falling z: this surface faces inwards.
                Round(-5.95f, 0.010f, y, x), Round(-6.00f, 0.290f, y, x), Round(-6.45f, 0.290f, y, x),
                Round(-6.92f, 0.300f, y, x), Round(-6.925f, 0.325f, y, x),
            }, 36, Part.Engine);
        }

        private static void AddSmallParts(Builder b)
        {
            Sphere(b, V(0.16f, 0.36f, 4.25f), 0.085f, Part.Engine); // infrared sensor
            for (int side = -1; side <= 1; side += 2)
            {
                // Air data probes, antennas and the gun fairings.
                Beam(b, V(side * 0.44f, -0.12f, 4.55f), V(side * 0.56f, -0.14f, 4.78f), 0.022f, Part.Engine);
                Loft(b, new[]
                {
                    Round(1.20f, 0.02f, -0.02f, side * 0.93f), Round(2.00f, 0.11f, -0.05f, side * 0.90f),
                    Round(3.10f, 0.10f, -0.12f, side * 0.86f), Round(3.55f, 0.065f, -0.15f, side * 0.85f),
                }, 14, Part.Skin);
                Loft(b, new[] { Round(3.56f, 0.062f, -0.15f, side * 0.85f), Round(3.30f, 0.045f, -0.15f, side * 0.85f), Round(3.29f, 0.004f, -0.15f, side * 0.85f) }, 14, Part.Engine);
            }
            for (int i = 0; i < 3; i++)
            {
                float z = i == 0 ? -0.9f : i == 1 ? 3.2f : -2.6f, y = i == 0 ? 1.02f : -0.52f, up = i == 0 ? 0.24f : -0.20f;
                AddFoil(b, new Foil
                {
                    RootLead = V(0f, y, z), RootTrail = V(0f, y, z - 0.34f), TipLead = V(0f, y + up, z - 0.18f), TipTrail = V(0f, y + up, z - 0.36f),
                    Up = Vector3.right, RootThickness = 0.045f, TipThickness = 0.02f,
                }, 0f, 1f, 0f, 1f, Part.Dark, true);
            }
        }

        // ------------------------------------------------------------------ enemy drone

        /// <summary>
        /// Unmanned fighter with swept wings, canted fins and a top intake. Only the first three
        /// submeshes are used: hull, coloured parts and the glowing sensor and exhaust.
        /// </summary>
        public static Mesh CreateDroneMesh()
        {
            Builder b = new Builder();
            Loft(b, new[]
            {
                new Section(-5.00f, 0.95f, 0.45f, 0.35f, 0.05f, 2.6f),
                new Section(-3.60f, 1.35f, 0.85f, 0.55f, 0.05f, 2.2f),
                new Section(-1.20f, 1.70f, 1.25f, 0.75f, 0.03f, 1.8f),
                new Section( 1.20f, 1.60f, 1.20f, 0.75f, 0.00f, 1.6f),
                new Section( 3.20f, 1.20f, 0.95f, 0.65f,-0.05f, 1.5f),
                new Section( 5.00f, 0.66f, 0.52f, 0.42f,-0.12f, 1.5f),
                new Section( 6.30f, 0.16f, 0.12f, 0.12f,-0.20f, 1.7f),
                new Section( 6.50f, 0.01f, 0.01f, 0.01f,-0.21f, 2f),
            }, 40, Part.Skin);
            Loft(b, new[] { new Section(-5.001f, 0.01f, 0.01f, 0.01f, 0.05f, 2.6f), new Section(-5.00f, 0.95f, 0.45f, 0.35f, 0.05f, 2.6f) }, 40, Part.Skin);
            // Exhaust slot and the sensor eye under the nose glow.
            Loft(b, new[] { new Section(-5.03f, 0.01f, 0.01f, 0.01f, 0.08f, 2.6f), new Section(-5.00f, 0.86f, 0.36f, 0.26f, 0.06f, 2.6f) }, 40, Part.Canopy);
            Sphere(b, V(0f, -0.48f, 4.55f), 0.34f, Part.Canopy);
            // Raised intake behind the nose.
            Loft(b, new[]
            {
                new Section(-3.20f, 0.20f, 0.10f, 0.20f, 0.85f, 2f),
                new Section(-1.00f, 0.72f, 0.42f, 0.40f, 1.15f, 2.4f),
                new Section( 0.90f, 0.78f, 0.45f, 0.45f, 1.12f, 2.8f),
            }, 28, Part.Skin, -0.35f);
            Loft(b, new[]
            {
                new Section( 0.90f, 0.78f, 0.45f, 0.45f, 1.12f, 2.8f),
                new Section( 0.94f, 0.70f, 0.37f, 0.37f, 1.12f, 2.8f),
            }, 28, Part.Dark, -0.35f);
            Loft(b, new[]
            {
                new Section( 0.94f, 0.70f, 0.37f, 0.37f, 1.12f, 2.8f),
                new Section(-0.20f, 0.01f, 0.01f, 0.01f, 1.12f, 2f),
            }, 28, Part.Skin, -0.35f);

            for (int side = -1; side <= 1; side += 2)
            {
                Foil wing = new Foil
                {
                    RootLead = V(side * 1.0f, 0f, 3.6f), RootTrail = V(side * 1.0f, 0f, -3.9f),
                    TipLead = V(side * 9.6f, 0.15f, -2.3f), TipTrail = V(side * 9.6f, 0.15f, -4.0f),
                    Up = Vector3.up, RootThickness = 0.62f, TipThickness = 0.14f,
                };
                AddFoil(b, wing, 0f, 0.88f, 0f, 0.80f, Part.Skin);
                AddFoil(b, wing, 0.10f, 0.50f, 0.815f, 1f, Part.Skin);
                AddFoil(b, wing, 0.52f, 0.86f, 0.815f, 1f, Part.Skin);
                AddFoil(b, wing, 0.88f, 1f, 0f, 1f, Part.Dark);

                Vector3 lean = V(side * 0.75f, 1f, 0f).normalized;
                AddFoil(b, new Foil
                {
                    RootLead = V(side * 1.0f, 0.4f, -2.4f), RootTrail = V(side * 1.0f, 0.4f, -4.9f),
                    TipLead = V(side * 1.0f, 0.4f, -4.3f) + lean * 2.7f, TipTrail = V(side * 1.0f, 0.4f, -5.5f) + lean * 2.7f,
                    Up = V(side * lean.y, -side * lean.x, 0f), RootThickness = 0.30f, TipThickness = 0.08f,
                }, 0f, 1f, 0f, 1f, Part.Dark, true);
                AddDroneMissile(b, V(side * 3.6f, -0.55f, -0.4f), 4.2f, 0.16f, 0.36f);
            }
            return b.ToMesh("SM_Drone", 3);
        }

        private static void AddDroneMissile(Builder b, Vector3 center, float length, float radius, float finSpan)
        {
            float tail = center.z - length * 0.5f, nose = center.z + length * 0.5f;
            Loft(b, new[]
            {
                Round(tail - 0.02f, 0.01f, center.y, center.x), Round(tail, radius, center.y, center.x), Round(nose - radius * 4f, radius, center.y, center.x),
                Round(nose - radius * 1.5f, radius * 0.6f, center.y, center.x), Round(nose, 0.005f, center.y, center.x),
            }, 14, Part.Skin);
            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 outward = V(Mathf.Cos(angle), Mathf.Sin(angle), 0f), root = V(center.x, center.y, tail + 0.6f) + outward * (radius * 0.9f), tip = root + outward * finSpan;
                AddFoil(b, new Foil
                {
                    RootLead = root, RootTrail = root + V(0f, 0f, -0.55f), TipLead = tip + V(0f, 0f, -0.25f), TipTrail = tip + V(0f, 0f, -0.55f),
                    Up = V(-Mathf.Sin(angle), Mathf.Cos(angle), 0f), RootThickness = 0.04f, TipThickness = 0.02f,
                }, 0f, 1f, 0f, 1f, Part.Dark);
            }
            Box(b, V(center.x, center.y + 0.32f, center.z), V(0.14f, 0.45f, 1.5f), Part.Skin);
        }

        // ------------------------------------------------------------------ simple shapes

        private static void Box(Builder b, Vector3 center, Vector3 size, Part part)
        {
            Vector3 h = size * 0.5f;
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    b.NewGroup();
                    int[] i = new int[4];
                    for (int n = 0; n < 4; n++)
                    {
                        float p = n == 0 || n == 3 ? -1f : 1f, q = n < 2 ? -1f : 1f;
                        Vector3 v = axis == 0 ? V(sign * h.x, p * h.y, q * h.z) : axis == 1 ? V(p * h.x, sign * h.y, q * h.z) : V(p * h.x, q * h.y, sign * h.z);
                        i[n] = b.Vertex(center + v, new Vector2(p * 0.1f, q * 0.1f));
                    }
                    b.QuadAwayFrom(center, i[0], i[1], i[2], i[3], part);
                }
            }
        }

        private static void Beam(Builder b, Vector3 from, Vector3 to, float thickness, Part part)
        {
            Vector3 along = (to - from).normalized;
            Vector3 side = Vector3.Cross(Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up, along).normalized * (thickness * 0.5f);
            Vector3 up = Vector3.Cross(along, side).normalized * (thickness * 0.5f);
            Vector3 middle = (from + to) * 0.5f;
            Vector3[] corners = { side + up, side * -1f + up, side * -1f - up, side - up };
            for (int i = 0; i < 4; i++)
            {
                b.NewGroup();
                Vector3 p = corners[i], q = corners[(i + 1) % 4];
                b.QuadAwayFrom(middle, b.Vertex(from + p, Vector2.zero), b.Vertex(from + q, Vector2.zero), b.Vertex(to + q, Vector2.zero), b.Vertex(to + p, Vector2.zero), part);
            }
        }

        private static void Sphere(Builder b, Vector3 center, float radius, Part part)
        {
            const int rings = 10;
            Section[] sections = new Section[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float angle = (i / (float)rings - 0.5f) * Mathf.PI;
                sections[i] = Round(center.z + Mathf.Sin(angle) * radius, Mathf.Max(0.002f, Mathf.Cos(angle) * radius), center.y, center.x);
            }
            Loft(b, sections, 18, part);
        }

        // ------------------------------------------------------------------ exhaust

        /// <summary>
        /// Exhaust plume from z = 0 (nozzle) to z = -1; the flame pivot scales its length. v runs from
        /// the nozzle (0) to the tip (1), the shader does the rest.
        /// </summary>
        public static Mesh CreateFlameMesh()
        {
            Builder b = new Builder();
            const int rings = 28;
            Section[] plume = new Section[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float v = 1f - i / (float)rings;
                float radius = 0.30f * (1f + 0.22f * Mathf.Sin(Mathf.Min(1f, v * 4f) * Mathf.PI)) * Mathf.Pow(1f - v, 0.55f) + 0.004f;
                plume[i] = Round(-v, radius, 0f, 0f);
            }
            int first = b.Count;
            Loft(b, plume, 28, Part.Skin);
            return b.ToMesh("SM_JetFlame", 1);
        }
    }
}
