using System.Collections.Generic;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Low-poly buildings for towns and the air base. UVs are measured in metres, so windows and
    /// concrete keep their real size on every building. Origin is the centre of the footprint at
    /// ground level; doors face +Z.
    /// </summary>
    public static class StructureMeshFactory
    {
        public enum Surface
        {
            Concrete, Windows, Metal, Red, White, Dark,
            Glass, Brick, Office, Roof, Asphalt, Road, Crosswalk, Pavement, Grass, Tree,
            Slate, Stucco, Plaster, Stone, Yellow, Copper, Blue, Water,
            /// <summary>All plain colours of a city in one material; the UV picks the swatch.</summary>
            Swatches,
            /// <summary>Shop fronts at street level.</summary>
            Shop,
            /// <summary>Atlas of tree pictures with transparent edges.</summary>
            Foliage,
            /// <summary>Weathered boards of water tanks.</summary>
            Wood,
            /// <summary>Tyre marks on the runway.</summary>
            Rubber,
        }

        public sealed class Structure
        {
            public Mesh Mesh;
            /// <summary>Surface of each submesh, in submesh order.</summary>
            public Surface[] Surfaces;
            /// <summary>Box colliders in local space.</summary>
            public Bounds[] Colliders;
        }

        private const int SurfaceCount = 29;
        // Metres covered by one texture tile, per surface.
        private static readonly float[] TileSize = 
        {
            12f, 28f, 8f, 12f, 12f, 12f,
            24f, 28f, 28f, 8f, 16f, 24f, 24f, 12f, 40f, 12f,
            8f, 28f, 28f, 12f, 12f, 12f, 12f, 60f, 1f,
            16.8f, 1f, 12f, 12f,
        };

        public const int SwatchColumns = 8;
        public const int SwatchRows = 4;

        private static bool HasTexture(Surface s)
        {
            return s == Surface.Windows || s == Surface.Glass || s == Surface.Brick || s == Surface.Office || s == Surface.Stucco
                || s == Surface.Plaster || s == Surface.Road || s == Surface.Crosswalk || s == Surface.Pavement || s == Surface.Water
                || s == Surface.Shop || s == Surface.Foliage || s == Surface.Roof || s == Surface.Grass
                || s == Surface.Concrete || s == Surface.Asphalt;
        }

        /// <summary>Walls with windows.</summary>
        private static bool IsFacade(Surface s)
        {
            return s == Surface.Windows || s == Surface.Glass || s == Surface.Brick || s == Surface.Office || s == Surface.Stucco || s == Surface.Plaster;
        }

        /// <summary>Rows of windows in one texture tile; 0 for everything without windows.</summary>
        public static float StoreysPerTile(Surface s)
        {
            return IsFacade(s) ? 8f : s == Surface.Shop ? 4f : 0f;
        }

        public sealed class Builder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int>[] _triangles = new List<int>[SurfaceCount];
            private readonly List<Bounds> _colliders = new List<Bounds>();
            private Vector3 _origin;
            private int _quarterTurns;
            private int _house;
            // For the shade between the houses, one entry per vertex (see CityShade).
            private readonly List<Vector3> _places = new List<Vector3>();
            private readonly List<Vector2> _facings = new List<Vector2>();
            private readonly List<int> _houses = new List<int>();
            private Color32[] _colors;

            /// <summary>Merge all untextured surfaces into one submesh (far fewer draw calls).</summary>
            public bool UseSwatches;
            /// <summary>Optional bend of the ground plan, applied to every finished point.</summary>
            public System.Func<Vector3, Vector3> Warp;
            /// <summary>City buildings get shops at street level, cornices and rooftop machinery (the latter in this mesh).</summary>
            public Builder RoofDetails;

            private const float ShopHeight = 4.2f;
            private readonly List<KeyValuePair<int, Vector3>> _fixedNormals = new List<KeyValuePair<int, Vector3>>();

            public int VertexCount => _vertices.Count;

            public Builder()
            {
                for (int i = 0; i < SurfaceCount; i++) _triangles[i] = new List<int>();
            }

            /// <summary>Position and rotation (in quarter turns) of everything added from now on.</summary>
            public void Place(Vector3 origin, int quarterTurns)
            {
                _origin = origin;
                _quarterTurns = quarterTurns & 3;
                // From the ground plan alone, so a tower matches the base it stands on.
                int x = Mathf.RoundToInt(origin.x), z = Mathf.RoundToInt(origin.z);
                unchecked
                {
                    int hash = x * 374761393 + z * 668265263;
                    hash = (hash ^ (hash >> 13)) * 1274126177;
                    _house = x == 0 && z == 0 ? 0 : (hash ^ (hash >> 16)) | 1;
                }
            }

            /// <summary>Notes from where the corners of a new face look up to the sky.</summary>
            private void Notice(int first, int count, Surface surface)
            {
                Vector3 a = _vertices[first], middle = Vector3.zero;
                Vector3 normal = Vector3.Cross(_vertices[first + 1] - a, _vertices[first + 2] - a).normalized;
                float foot = float.MaxValue;
                for (int i = first; i < first + count; i++)
                {
                    middle += _vertices[i] / count;
                    foot = Mathf.Min(foot, _vertices[i].y);
                }
                bool flat = Mathf.Abs(normal.y) > 0.6f, street = surface == Surface.Road || surface == Surface.Crosswalk || surface == Surface.Asphalt;
                Vector2 facing = flat ? Vector2.zero : new Vector2(normal.x, normal.z).normalized;
                for (int i = 0; i < count; i++)
                {
                    Vector3 corner = _vertices[first + i];
                    // Away from the crossing at the corner, towards the street canyon; pavements reach below the houses.
                    Vector3 place = surface == Surface.Pavement ? Vector3.Lerp(corner, _vertices[first + (i + 1) % count], 0.3f)
                        : Vector3.Lerp(corner, middle, street ? 0.25f : flat ? 0.3f : 0.1f);
                    place.y = flat ? corner.y : foot;
                    _places.Add(place + new Vector3(facing.x, 0f, facing.y) * 2f);
                    _facings.Add(facing);
                    _houses.Add(street || surface == Surface.Pavement || surface == Surface.Grass ? 0 : _house);
                }
            }

            /// <summary>Enters all roofs and streets of this mesh.</summary>
            internal void AddRoofs(CityShade shade)
            {
                for (int s = 0; s < SurfaceCount; s++)
                {
                    if (s == (int)Surface.Foliage) continue;
                    List<int> t = _triangles[s];
                    for (int i = 0; i < t.Count; i += 3) shade.AddRoof(_vertices[t[i]], _vertices[t[i + 1]], _vertices[t[i + 2]]);
                }
            }

            /// <summary>Shade and the tone of each house, once all roofs of the town are known.</summary>
            internal void Paint(CityShade shade)
            {
                _colors = shade.Colors(_places, _facings, _houses);
            }

            private Vector3 Transform(Vector3 p)
            {
                p = _origin + Turn(p, _quarterTurns);
                return Warp != null ? Warp(p) : p;
            }

            private List<int> Submesh(Surface surface, int firstVertex, int count)
            {
                if (!UseSwatches || HasTexture(surface)) return _triangles[(int)surface];
                Vector2 swatch = new Vector2(((int)surface % SwatchColumns + 0.5f) / SwatchColumns, ((int)surface / SwatchColumns + 0.5f) / SwatchRows);
                for (int i = 0; i < count; i++) _uvs[firstVertex + i] = swatch;
                return _triangles[(int)Surface.Swatches];
            }

            /// <summary>Clockwise rotation in steps of 90 degrees, seen from above.</summary>
            public static Vector3 Turn(Vector3 p, int quarterTurns)
            {
                switch (quarterTurns & 3)
                {
                    case 1: return new Vector3(p.z, p.y, -p.x);
                    case 2: return new Vector3(-p.x, p.y, -p.z);
                    case 3: return new Vector3(-p.z, p.y, p.x);
                    default: return p;
                }
            }

            /// <summary>Horizontal rectangle facing up.</summary>
            public void Flat(Vector3 center, float width, float depth, Surface surface)
            {
                float x = width * 0.5f, z = depth * 0.5f;
                Quad(center + new Vector3(-x, 0f, -z), center + new Vector3(-x, 0f, z), center + new Vector3(x, 0f, z), center + new Vector3(x, 0f, -z), new Vector2(width, depth), surface);
            }

            /// <summary>Straight road piece; the texture spans its full width once.</summary>
            public void Strip(Vector3 from, Vector3 to, float width, Surface surface)
            {
                Vector3 step = to - from;
                float length = step.magnitude;
                Vector3 side = new Vector3(step.z, 0f, -step.x) * (width * 0.5f / length);
                RoadQuad(from - side, to - side, to + side, from + side, 0f, length, surface);
            }

            /// <summary>Corners: start left, end left, end right, start right.</summary>
            public void RoadQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float startDistance, float endDistance, Surface surface)
            {
                float tile = TileSize[(int)surface];
                Quad(a, b, c, d, Vector2.zero, surface);
                if (UseSwatches && !HasTexture(surface)) return;
                int i = _uvs.Count - 4;
                _uvs[i] = new Vector2(0f, startDistance / tile);
                _uvs[i + 1] = new Vector2(0f, endDistance / tile);
                _uvs[i + 2] = new Vector2(1f, endDistance / tile);
                _uvs[i + 3] = new Vector2(1f, startDistance / tile);
            }

            /// <summary>Box or truncated pyramid without an underside; sizes are x and z.</summary>
            public void Tower(Vector3 bottom, Vector2 lower, Vector2 upper, float height, Surface walls, Surface roof, bool collider)
            {
                float x0 = lower.x * 0.5f, z0 = lower.y * 0.5f, x1 = upper.x * 0.5f, z1 = upper.y * 0.5f;
                Vector3 up = bottom + Vector3.up * height;
                Vector3 a0 = bottom + new Vector3(-x0, 0f, -z0), b0 = bottom + new Vector3(x0, 0f, -z0), c0 = bottom + new Vector3(x0, 0f, z0), d0 = bottom + new Vector3(-x0, 0f, z0);
                Vector3 a1 = up + new Vector3(-x1, 0f, -z1), b1 = up + new Vector3(x1, 0f, -z1), c1 = up + new Vector3(x1, 0f, z1), d1 = up + new Vector3(-x1, 0f, z1);
                Wall(a0, a1, b1, b0, lower.x, height, walls);
                Wall(b0, b1, c1, c0, lower.y, height, walls);
                Wall(c0, c1, d1, d0, lower.x, height, walls);
                Wall(d0, d1, a1, a0, lower.y, height, walls);
                Quad(a1, d1, c1, b1, new Vector2(upper.y, upper.x), roof);
                if (RoofDetails != null && roof == Surface.Concrete && IsFacade(walls) && Mathf.Min(upper.x, upper.y) > 9f) AddRoofDetails(up, upper);
                if (collider) Collider(bottom + Vector3.up * (height * 0.5f), new Vector3((lower.x + upper.x) * 0.5f, height, (lower.y + upper.y) * 0.5f));
            }

            /// <summary>Wall of a building; the lowest storey becomes a shop front where a street is outside.</summary>
            private void Wall(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width, float height, Surface walls)
            {
                if (RoofDetails == null || !IsFacade(walls) || height < 9f || (_origin + a).y > 1.5f)
                {
                    Quad(a, b, c, d, WholeBays(width, height, walls), walls);
                    return;
                }
                float t = ShopHeight / height;
                Vector3 e = a + (b - a) * t, f = d + (c - d) * t;
                Quad(a, e, f, d, new Vector2(width, ShopHeight), Surface.Shop);
                // One of four storeys of the texture, and a different first shop everywhere.
                int hash = Mathf.Abs((int)(_origin.x * 7.3f) + (int)(_origin.z * 13.7f) + (int)(a.x * 3.1f));
                Vector2 offset = new Vector2(hash % 4 * 0.25f, hash / 4 % 4 * 0.25f);
                for (int i = _uvs.Count - 4; i < _uvs.Count; i++) _uvs[i] = _uvs[i] + offset;
                Quad(e, b, c, f, WholeBays(width, height - ShopHeight, walls), walls);
            }

            /// <summary>Texture size rounded to complete windows, so none is cut off at a corner or roof.</summary>
            private static Vector2 WholeBays(float width, float height, Surface walls)
            {
                if (!IsFacade(walls)) return new Vector2(width, height);
                float bay = TileSize[(int)walls] / 8f;
                return new Vector2(Mathf.Max(1f, Mathf.Floor(width / bay + 0.5f)) * bay, Mathf.Max(1f, Mathf.Floor(height / bay + 0.5f)) * bay);
            }

            /// <summary>
            /// Building on any star-shaped ground plan (points counter-clockwise), optionally tapering and
            /// twisting. Gentle corners are shaded round, sharp ones stay crisp. Returns the plan at the top.
            /// </summary>
            public Vector2[] Extrude(Vector2[] plan, Vector3 bottom, float height, float topScale, float twist, Surface walls, Surface roof, bool cap)
            {
                int n = plan.Length;
                bool facade = IsFacade(walls);
                bool shops = facade && RoofDetails != null && (_origin + bottom).y <= 1.5f && height > 9f;
                float bay = facade ? TileSize[(int)walls] / 8f : 0f, perimeter = 0f;
                for (int i = 0; i < n; i++) perimeter += (plan[(i + 1) % n] - plan[i]).magnitude;
                float stretch = facade ? Mathf.Max(1f, Mathf.Floor(perimeter / bay + 0.5f)) * bay / perimeter : 1f;
                float facadeHeight = height - (shops ? ShopHeight : 0f);
                float storeys = facade ? Mathf.Max(1f, Mathf.Floor(facadeHeight / bay + 0.5f)) * bay / facadeHeight : 1f;

                int levels = Mathf.Abs(twist) > 1f ? Mathf.CeilToInt(Mathf.Abs(twist) / 6f) : 1;
                Vector2[] lower = plan;
                float y = 0f;
                for (int level = shops ? -1 : 0; level < levels; level++)
                {
                    bool shop = level < 0;
                    float next = shop ? ShopHeight : (shops ? ShopHeight : 0f) + facadeHeight * (level + 1) / levels;
                    Vector2[] upper = shop ? plan : Scale(plan, Mathf.Lerp(1f, topScale, next / height), twist * (level + 1) / levels);
                    Surface surface = shop ? Surface.Shop : walls;
                    float tile = TileSize[(int)surface], along = 0f;
                    float v0 = shop ? 0f : (y - (shops ? ShopHeight : 0f)) * storeys / tile, v1 = shop ? ShopHeight / tile : v0 + (next - y) * storeys / tile;
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        float width = (plan[j] - plan[i]).magnitude;
                        int first = _vertices.Count;
                        Quad(bottom + Lift(lower[i], y), bottom + Lift(upper[i], next), bottom + Lift(upper[j], next), bottom + Lift(lower[j], y), Vector2.zero, surface);
                        if (HasTexture(surface) || !UseSwatches)
                        {
                            // u falls along the counter-clockwise outline, so lettering is not mirrored.
                            float u0 = -along * stretch / tile, u1 = -(along + width) * stretch / tile;
                            _uvs[first] = new Vector2(u0, v0); _uvs[first + 1] = new Vector2(u0, v1);
                            _uvs[first + 2] = new Vector2(u1, v1); _uvs[first + 3] = new Vector2(u1, v0);
                        }
                        along += width;
                        FixNormal(first, lower, i, i); FixNormal(first + 1, upper, i, i);
                        FixNormal(first + 2, upper, i, j); FixNormal(first + 3, lower, i, j);
                    }
                    lower = upper;
                    y = next;
                }
                if (!cap) return lower;

                for (int i = 0; i < n; i++) Triangle(bottom + Vector3.up * height, bottom + Lift(lower[(i + 1) % n], height), bottom + Lift(lower[i], height), roof);
                float reach = 0f;
                foreach (Vector2 p in lower) reach = Mathf.Max(reach, p.magnitude);
                if (RoofDetails != null && facade && reach > 7f)
                {
                    // Cornice around a sunken gravel roof.
                    Vector2[] rim = Scale(lower, 1f + 0.5f / reach, 0f);
                    Vector3 top = bottom + Vector3.up * height;
                    Extrude(rim, top + Vector3.down * 0.4f, 1.2f, 1f, 0f, Surface.Concrete, Surface.Concrete, true);
                    Vector2[] gravel = Scale(lower, 1f - 0.8f / reach, 0f);
                    for (int i = 0; i < n; i++) Triangle(top + Vector3.up, top + Lift(gravel[(i + 1) % n], 1f), top + Lift(gravel[i], 1f), Surface.Slate);
                }
                return lower;
            }

            private static Vector3 Lift(Vector2 p, float y)
            {
                return new Vector3(p.x, y, p.y);
            }

            private static Vector2[] Scale(Vector2[] plan, float scale, float degrees)
            {
                float a = degrees * Mathf.PI / 180f, c = Mathf.Cos(a) * scale, s = Mathf.Sin(a) * scale;
                Vector2[] result = new Vector2[plan.Length];
                for (int i = 0; i < plan.Length; i++) result[i] = new Vector2(plan[i].x * c - plan[i].y * s, plan[i].x * s + plan[i].y * c);
                return result;
            }

            /// <summary>Normal of wall <paramref name="edge"/> at a corner, blended with its neighbour if they nearly align.</summary>
            private void FixNormal(int vertex, Vector2[] plan, int edge, int corner)
            {
                int n = plan.Length, other = corner == edge ? (edge + n - 1) % n : (edge + 1) % n;
                Vector2 a = EdgeNormal(plan, edge), b = EdgeNormal(plan, other);
                if (a.x * b.x + a.y * b.y > 0.72f) a = (a + b).normalized;
                _fixedNormals.Add(new KeyValuePair<int, Vector3>(vertex, Turn(new Vector3(a.x, 0f, a.y), _quarterTurns)));
            }

            private static Vector2 EdgeNormal(Vector2[] plan, int i)
            {
                Vector2 d = plan[(i + 1) % plan.Length] - plan[i];
                return new Vector2(d.y, -d.x) * (1f / Mathf.Max(0.001f, d.magnitude));
            }

            /// <summary>Rectangle with round corners; one segment gives chamfered corners.</summary>
            public static Vector2[] RoundedPlan(float width, float depth, float radius, int segments)
            {
                List<Vector2> plan = new List<Vector2>();
                for (int corner = 0; corner < 4; corner++)
                {
                    float cx = (corner == 0 || corner == 3 ? 1f : -1f) * (width * 0.5f - radius), cy = (corner < 2 ? 1f : -1f) * (depth * 0.5f - radius);
                    for (int s = 0; s <= segments; s++)
                    {
                        float a = (corner + s / (float)segments) * Mathf.PI * 0.5f;
                        plan.Add(new Vector2(cx + Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius));
                    }
                }
                return plan.ToArray();
            }

            public static Vector2[] EllipsePlan(float width, float depth, int segments)
            {
                Vector2[] plan = new Vector2[segments];
                for (int i = 0; i < segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    plan[i] = new Vector2(Mathf.Cos(a) * width * 0.5f, Mathf.Sin(a) * depth * 0.5f);
                }
                return plan;
            }

            /// <summary>Three-sided tower with bulging sides and round corners.</summary>
            public static Vector2[] TrianglePlan(float width, int segments)
            {
                Vector2[] plan = new Vector2[segments];
                for (int i = 0; i < segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f, r = width * (0.47f + 0.075f * Mathf.Cos(3f * a));
                    plan[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                }
                return plan;
            }

            /// <summary>Cross with set-back corners, typical of old high-rises.</summary>
            public static Vector2[] CrossPlan(float width, float depth, float notch)
            {
                float x = width * 0.5f, y = depth * 0.5f, a = x - notch, b = y - notch;
                return new[]
                {
                    new Vector2(x, -b), new Vector2(x, b), new Vector2(a, b), new Vector2(a, y), new Vector2(-a, y), new Vector2(-a, b),
                    new Vector2(-x, b), new Vector2(-x, -b), new Vector2(-a, -b), new Vector2(-a, -y), new Vector2(a, -y), new Vector2(a, -b),
                };
            }

            /// <summary>Oriel: slanted window bay on the street front of a row house.</summary>
            private void Oriel(Vector3 foot, float width, float depth, float height, Surface facade)
            {
                Vector3[] p =
                {
                    foot + new Vector3(-width * 0.5f, 0f, 0f), foot + new Vector3(-width * 0.3f, 0f, -depth),
                    foot + new Vector3(width * 0.3f, 0f, -depth), foot + new Vector3(width * 0.5f, 0f, 0f),
                };
                Vector3 h = Vector3.up * height;
                for (int i = 0; i < 3; i++) Quad(p[i], p[i] + h, p[i + 1] + h, p[i + 1], WholeBays(i == 1 ? 3.5f : 1.2f, height, facade), facade);
                Quad(p[1] + h, p[0] + h, p[3] + h, p[2] + h, new Vector2(1f, 1f), Surface.Copper);
                Quad(p[1], p[2], p[3], p[0], new Vector2(1f, 1f), Surface.Stone);
            }

            /// <summary>Projecting cornice, gravel roof and air conditioning.</summary>
            private void AddRoofDetails(Vector3 roof, Vector2 size)
            {
                Vector2 rim = size + new Vector2(0.9f, 0.9f);
                Tower(roof + Vector3.down * 0.4f, rim, rim, 1.2f, Surface.Concrete, Surface.Concrete, false);
                Flat(roof + Vector3.up * 1f, size.x - 0.8f, size.y - 0.8f, Surface.Slate);

                System.Random rng = new System.Random((int)(_origin.x * 31f) ^ (int)(_origin.z * 17f) ^ (int)(roof.y * 5f));
                RoofDetails.Place(_origin, _quarterTurns);
                int units = 2 + rng.Next(3);
                for (int i = 0; i < units; i++)
                {
                    // Along the edges, where setback towers leave room.
                    float side = i % 2 == 0 ? 1f : -1f;
                    Vector3 at = roof + new Vector3(((float)rng.NextDouble() - 0.5f) * size.x * 0.7f, 1f, side * size.y * 0.38f);
                    Vector2 box = new Vector2(1.6f + (float)rng.NextDouble() * 2.6f, 1.4f + (float)rng.NextDouble() * 1.4f);
                    RoofDetails.Tower(at, box, box, 1.1f + (float)rng.NextDouble() * 1.4f, rng.Next(3) == 0 ? Surface.White : Surface.Metal, Surface.Dark, false);
                }
            }

            /// <summary>
            /// Tree made of two crossed pictures and one seen from above: 12 vertices. The length of
            /// their normals is the height of the tree: Foliage.hlsl finds the foot again with it and
            /// can tip the whole tree over. Changes to the proportions here must be made there too.
            /// </summary>
            public void Tree(Vector3 foot, float height, bool conifer)
            {
                float angle = Mathf.Repeat((_origin.x + foot.x) * 0.37f + (_origin.z + foot.z) * 0.73f, 1f) * Mathf.PI;
                Vector3 d = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)), n = new Vector3(-d.z, 0f, d.x);
                float half = height * (conifer ? 0.55f : 0.52f);
                Vector3 up = Vector3.up * height, base0 = foot + Vector3.down * 0.15f;
                float u = conifer ? 0.5f : 0f;
                Picture(base0 - d * half, base0 - d * half + up, base0 + d * half + up, base0 + d * half, u, 0f, foot, height);
                Picture(base0 - n * half, base0 - n * half + up, base0 + n * half + up, base0 + n * half, u, 0f, foot, height);
                float r = height * (conifer ? 0.36f : 0.50f);
                Vector3 crown = foot + Vector3.up * (height * (conifer ? 0.28f : 0.62f));
                Picture(crown - (d + n) * r, crown + (n - d) * r, crown + (d + n) * r, crown + (d - n) * r, u, 0.5f, foot, height);
            }

            private void Picture(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u, float v, Vector3 foot, float height)
            {
                const float inset = 0.004f;
                int i = _vertices.Count;
                Quad(a, b, c, d, Vector2.zero, Surface.Foliage);
                _uvs[i] = new Vector2(u + inset, v + inset);
                _uvs[i + 1] = new Vector2(u + inset, v + 0.5f - inset);
                _uvs[i + 2] = new Vector2(u + 0.5f - inset, v + 0.5f - inset);
                _uvs[i + 3] = new Vector2(u + 0.5f - inset, v + inset);
                // Lit like a round crown instead of flat boards.
                for (int k = i; k < i + 4; k++)
                {
                    Vector3 corner = k == i ? a : k == i + 1 ? b : k == i + 2 ? c : d;
                    Vector3 outward = Turn(new Vector3(corner.x - foot.x, 0f, corner.z - foot.z), _quarterTurns).normalized;
                    _fixedNormals.Add(new KeyValuePair<int, Vector3>(k, (outward * 0.45f + Vector3.up).normalized * height));
                }
            }

            /// <summary>House in a row: ridge along x, front towards -z.</summary>
            public void RowHouse(Vector3 bottom, float width, float depth, float height, float roofHeight, Surface facade, Surface roof)
            {
                float x = width * 0.5f, z = depth * 0.5f;
                Vector3 a = bottom + new Vector3(-x, 0f, -z), b = bottom + new Vector3(x, 0f, -z), c = bottom + new Vector3(x, 0f, z), d = bottom + new Vector3(-x, 0f, z);
                Vector3 h = Vector3.up * height;
                Vector3 r0 = bottom + new Vector3(-x, height + roofHeight, 0f), r1 = bottom + new Vector3(x, height + roofHeight, 0f);
                Wall(a, a + h, b + h, b, width, height, facade);
                Quad(b, b + h, c + h, c, WholeBays(depth, height, facade), facade);
                Quad(c, c + h, d + h, d, WholeBays(width, height, facade), facade);
                Quad(d, d + h, a + h, a, WholeBays(depth, height, facade), facade);
                Quad(a + h, r0, r1, b + h, new Vector2(width, z), roof);
                Quad(c + h, r1, r0, d + h, new Vector2(width, z), roof);
                Triangle(b + h, r1, c + h, roof);
                Triangle(d + h, r0, a + h, roof);
                if (RoofDetails == null || roofHeight < 4f) return;

                // Eaves board and one or two dormers towards the street.
                Vector3 front = bottom + new Vector3(0f, height, -z);
                Tower(front + new Vector3(0f, -0.35f, -0.2f), new Vector2(width, 0.6f), new Vector2(width, 0.6f), 0.5f, Surface.White, Surface.White, false);
                int kind = Mathf.Abs((int)(_origin.x * 3.7f) + (int)(_origin.z * 5.3f)) % 5;
                if (kind < 3 && height > 9f)
                {
                    int oriels = width > 17f ? 2 : 1;
                    for (int i = 0; i < oriels; i++)
                    {
                        Oriel(bottom + new Vector3(((i + 0.5f) / oriels - 0.5f) * width * (kind == 0 ? 0.9f : 0.6f), ShopHeight, -z), 4.2f, 1.3f, height - ShopHeight - (kind == 1 ? 3.5f : 0.6f), facade);
                    }
                }
                RoofDetails.Place(_origin, _quarterTurns);
                int dormers = width > 17f ? 2 : 1;
                for (int i = 0; i < dormers; i++)
                {
                    Vector3 at = front + new Vector3(((i + 0.5f) / dormers - 0.5f) * width * 0.8f, 0.4f, depth * 0.2f);
                    RoofDetails.Tower(at, new Vector2(2.4f, 3.2f), new Vector2(2.4f, 3.2f), roofHeight * 0.62f, Surface.White, roof, false);
                    RoofDetails.Tower(at + new Vector3(0f, roofHeight * 0.14f, -1.65f), new Vector2(1.6f, 0.1f), new Vector2(1.6f, 0.1f), roofHeight * 0.38f, Surface.Dark, Surface.Dark, false);
                }
            }

            /// <summary>Upper half of a stretched sphere.</summary>
            public void Dome(Vector3 bottom, float radius, float height, int segments, Surface surface)
            {
                const int rows = 5;
                for (int r = 0; r < rows; r++)
                {
                    float p0 = Mathf.PI * 0.5f * r / rows, p1 = Mathf.PI * 0.5f * (r + 1) / rows;
                    Vector3 y0 = Vector3.up * (Mathf.Sin(p0) * height), y1 = Vector3.up * (Mathf.Sin(p1) * height);
                    float r0 = Mathf.Cos(p0) * radius, r1 = Mathf.Cos(p1) * radius;
                    for (int s = 0; s < segments; s++)
                    {
                        Vector3 d0 = Direction(s, segments), d1 = Direction(s + 1, segments);
                        Quad(bottom + y0 + d0 * r0, bottom + y1 + d0 * r1, bottom + y1 + d1 * r1, bottom + y0 + d1 * r0, new Vector2(4f, 4f), surface);
                    }
                }
            }

            /// <summary>Straight square beam between two points.</summary>
            public void Beam(Vector3 from, Vector3 to, float thickness, Surface surface)
            {
                Vector3 axis = (to - from).normalized;
                Vector3 side = Vector3.Cross(Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up, axis).normalized * (thickness * 0.5f);
                Vector3 up = Vector3.Cross(axis, side);
                Vector2 uv = new Vector2(thickness, 10f);
                Quad(from - side + up, to - side + up, to + side + up, from + side + up, uv, surface);
                Quad(from + side - up, to + side - up, to - side - up, from - side - up, uv, surface);
                Quad(from + side + up, to + side + up, to + side - up, from + side - up, uv, surface);
                Quad(from - side - up, to - side - up, to - side + up, from - side + up, uv, surface);
            }

            /// <summary>Open cone; a negative height points it downwards.</summary>
            public void Cone(Vector3 bottom, float radius, float height, int segments, Surface surface)
            {
                Vector3 tip = bottom + Vector3.up * height;
                for (int s = 0; s < segments; s++)
                {
                    Vector3 p0 = bottom + Direction(s, segments) * radius, p1 = bottom + Direction(s + 1, segments) * radius;
                    if (height > 0f) Triangle(p0, tip, p1, surface);
                    else Triangle(p1, tip, p0, surface);
                }
            }

            /// <summary>Quad with corners in clockwise order as seen from outside.</summary>
            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvSize, Surface surface)
            {
                float tile = TileSize[(int)surface];
                int i = _vertices.Count;
                _vertices.Add(Transform(a)); _vertices.Add(Transform(b)); _vertices.Add(Transform(c)); _vertices.Add(Transform(d));
                Vector2 size = new Vector2(uvSize.x / tile, uvSize.y / tile);
                _uvs.Add(new Vector2(0f, 0f)); _uvs.Add(new Vector2(0f, size.y));
                _uvs.Add(new Vector2(size.x, size.y)); _uvs.Add(new Vector2(size.x, 0f));
                List<int> t = Submesh(surface, i, 4);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
                Notice(i, 4, surface);
            }

            private void Triangle(Vector3 a, Vector3 b, Vector3 c, Surface surface)
            {
                float tile = TileSize[(int)surface];
                int i = _vertices.Count;
                _vertices.Add(Transform(a)); _vertices.Add(Transform(b)); _vertices.Add(Transform(c));
                // Seen along the axis it faces most, or a level roof would show a single line of the texture.
                Vector3 n = Vector3.Cross(b - a, c - a);
                float nx = Mathf.Abs(n.x), ny = Mathf.Abs(n.y), nz = Mathf.Abs(n.z);
                Vector2 Flatten(Vector3 p) => (ny >= nx && ny >= nz ? new Vector2(p.x, p.z) : nx > nz ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / tile;
                _uvs.Add(Flatten(a));
                _uvs.Add(Flatten(b));
                _uvs.Add(Flatten(c));
                List<int> t = Submesh(surface, i, 3);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                Notice(i, 3, surface);
            }

            public void Collider(Vector3 center, Vector3 size)
            {
                if ((_quarterTurns & 1) != 0) size = new Vector3(size.z, size.y, size.x);
                _colliders.Add(new Bounds(Transform(center), size));
            }

            /// <summary>Box standing on <paramref name="bottom"/> (centre of its lower face).</summary>
            public void Box(Vector3 bottom, Vector3 size, Surface walls, Surface roof, bool collider = true)
            {
                float x0 = bottom.x - size.x * 0.5f, x1 = bottom.x + size.x * 0.5f;
                float y0 = bottom.y, y1 = bottom.y + size.y;
                float z0 = bottom.z - size.z * 0.5f, z1 = bottom.z + size.z * 0.5f;
                Vector2 front = new Vector2(size.x, size.y), side = new Vector2(size.z, size.y), top = new Vector2(size.x, size.z);

                Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), front, walls);
                Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), front, walls);
                Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), side, walls);
                Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), side, walls);
                Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), top, roof);
                Quad(new Vector3(x0, y0, z1), new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), top, roof);
                if (collider) Collider(bottom + Vector3.up * (size.y * 0.5f), size);
            }

            /// <summary>Upright cylinder or cone frustum with a flat top.</summary>
            public void Cylinder(Vector3 bottom, float radiusBottom, float radiusTop, float height, int segments, Surface walls, Surface roof, bool collider = true)
            {
                Vector3 top = bottom + Vector3.up * height;
                for (int s = 0; s < segments; s++)
                {
                    Vector3 d0 = Direction(s, segments), d1 = Direction(s + 1, segments);
                    float width = 2f * Mathf.PI * Mathf.Max(radiusBottom, radiusTop) / segments;
                    Quad(bottom + d0 * radiusBottom, top + d0 * radiusTop, top + d1 * radiusTop, bottom + d1 * radiusBottom, new Vector2(width, height), walls);
                    Triangle(top, top + d1 * radiusTop, top + d0 * radiusTop, roof);
                }
                float r = Mathf.Max(radiusBottom, radiusTop) * 1.7f; // square with roughly the same area
                if (collider) Collider(bottom + Vector3.up * (height * 0.5f), new Vector3(r, height, r));
            }

            private static Vector3 Direction(int s, int segments)
            {
                float angle = s / (float)segments * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            }

            public void Sphere(Vector3 center, float radius, Surface surface)
            {
                const int rows = 8, columns = 14;
                for (int r = 0; r < rows; r++)
                {
                    float p0 = Mathf.PI * (r / (float)rows - 0.5f), p1 = Mathf.PI * ((r + 1) / (float)rows - 0.5f);
                    for (int s = 0; s < columns; s++)
                    {
                        Vector3 d0 = Direction(s, columns), d1 = Direction(s + 1, columns);
                        Vector3 a = center + (d0 * Mathf.Cos(p0) + Vector3.up * Mathf.Sin(p0)) * radius;
                        Vector3 b = center + (d0 * Mathf.Cos(p1) + Vector3.up * Mathf.Sin(p1)) * radius;
                        Vector3 c = center + (d1 * Mathf.Cos(p1) + Vector3.up * Mathf.Sin(p1)) * radius;
                        Vector3 d = center + (d1 * Mathf.Cos(p0) + Vector3.up * Mathf.Sin(p0)) * radius;
                        Quad(a, b, c, d, new Vector2(radius * 0.4f, radius * 0.4f), surface);
                    }
                }
                Collider(center, Vector3.one * radius * 1.6f);
            }

            /// <summary>Half-elliptic vault along Z with closed ends (hangar).</summary>
            public void Vault(float width, float height, float depth, Surface roof, Surface ends)
            {
                const int segments = 12;
                float z0 = -depth * 0.5f, z1 = depth * 0.5f;
                Vector3 back = new Vector3(0f, 0f, z0), front = new Vector3(0f, 0f, z1);
                for (int s = 0; s < segments; s++)
                {
                    float a0 = s / (float)segments * Mathf.PI, a1 = (s + 1) / (float)segments * Mathf.PI;
                    Vector3 p0 = new Vector3(-Mathf.Cos(a0) * width * 0.5f, Mathf.Sin(a0) * height, 0f);
                    Vector3 p1 = new Vector3(-Mathf.Cos(a1) * width * 0.5f, Mathf.Sin(a1) * height, 0f);
                    Quad(p0 + front, p1 + front, p1 + back, p0 + back, new Vector2(depth, width * 0.13f), roof);
                    Triangle(back, p0 + back, p1 + back, ends);
                    Triangle(front, p1 + front, p0 + front, ends);
                }
                Collider(new Vector3(0f, height * 0.45f, 0f), new Vector3(width * 0.92f, height * 0.9f, depth));
            }

            public Structure Build(string name)
            {
                Mesh mesh = new Mesh { name = name };
                if (_vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(_vertices);
                mesh.SetUVs(0, _uvs);
                if (_colors != null) mesh.SetColors(_colors);

                List<Surface> used = new List<Surface>();
                for (int i = 0; i < SurfaceCount; i++)
                {
                    if (_triangles[i].Count > 0) used.Add((Surface)i);
                }
                mesh.subMeshCount = used.Count;
                for (int i = 0; i < used.Count; i++) mesh.SetTriangles(_triangles[(int)used[i]], i);
                mesh.RecalculateNormals();
                if (_fixedNormals.Count > 0)
                {
                    Vector3[] normals = mesh.normals;
                    foreach (KeyValuePair<int, Vector3> pair in _fixedNormals) normals[pair.Key] = pair.Value;
                    mesh.normals = normals;
                }
                // Plain colours and plants have no normal maps.
                if (used.Exists(s => s != Surface.Swatches && s != Surface.Foliage && s != Surface.Grass && s != Surface.Tree)) mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return new Structure { Mesh = mesh, Surfaces = used.ToArray(), Colliders = _colliders.ToArray() };
            }
        }

        // ------------------------------------------------------------------ air base

        public static Structure Hangar()
        {
            Builder b = new Builder();
            b.Vault(56f, 21f, 62f, Surface.Metal, Surface.Concrete);
            // Dark door leaves in a red frame, slightly in front of the end wall.
            b.Box(new Vector3(0f, 0f, 31.2f), new Vector3(39f, 14f, 0.8f), Surface.Red, Surface.Red, false);
            b.Box(new Vector3(-9f, 0f, 31.6f), new Vector3(17.4f, 13f, 0.8f), Surface.Dark, Surface.Dark, false);
            b.Box(new Vector3(9f, 0f, 31.6f), new Vector3(17.4f, 13f, 0.8f), Surface.Dark, Surface.Dark, false);
            return b.Build("SM_Hangar");
        }

        public static Structure ControlTower()
        {
            Builder b = new Builder();
            b.Box(new Vector3(0f, 0f, 0f), new Vector3(34f, 9f, 24f), Surface.Windows, Surface.Concrete);
            b.Cylinder(new Vector3(0f, 9f, 0f), 5.5f, 4.5f, 33f, 10, Surface.White, Surface.Concrete);
            b.Cylinder(new Vector3(0f, 42f, 0f), 5f, 9f, 4f, 10, Surface.Concrete, Surface.Concrete);
            b.Cylinder(new Vector3(0f, 46f, 0f), 8f, 9.4f, 6f, 10, Surface.Dark, Surface.Concrete); // glazed cab
            b.Cylinder(new Vector3(0f, 52f, 0f), 10f, 9f, 1.6f, 10, Surface.Red, Surface.Concrete);
            b.Cylinder(new Vector3(0f, 53.6f, 0f), 0.5f, 0.2f, 12f, 6, Surface.Red, Surface.Red);
            return b.Build("SM_ControlTower");
        }

        public static Structure RadarStation()
        {
            Builder b = new Builder();
            b.Box(Vector3.zero, new Vector3(26f, 8f, 26f), Surface.Concrete, Surface.Concrete);
            b.Cylinder(new Vector3(0f, 8f, 0f), 7f, 6f, 9f, 12, Surface.Metal, Surface.Concrete);
            b.Sphere(new Vector3(0f, 27f, 0f), 12f, Surface.White);
            return b.Build("SM_RadarStation");
        }

        public static Structure FuelDepot()
        {
            Builder b = new Builder();
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = new Vector3(i % 2 == 0 ? -13f : 13f, 0f, i < 2 ? -13f : 13f);
                b.Cylinder(p, 10f, 10f, 13f, 16, Surface.White, Surface.Metal);
                b.Cylinder(p + Vector3.up * 13f, 10.3f, 10.3f, 1.2f, 16, Surface.Red, Surface.Metal);
            }
            return b.Build("SM_FuelDepot");
        }

        // ------------------------------------------------------------------ gate

        /// <summary>Two striped masts joined by a crossbar. The opening is the full width between the masts.</summary>
        public static Structure Gate(float halfSpacing, float height)
        {
            Builder b = new Builder();
            const int bands = 10;
            float band = height / bands;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 foot = new Vector3(side * halfSpacing, 0f, 0f);
                b.Box(foot, new Vector3(26f, 8f, 26f), Surface.Concrete, Surface.Concrete);
                for (int i = 0; i < bands; i++)
                {
                    // Tapers from 14 m to 8 m.
                    float width = Mathf.Lerp(14f, 8f, i / (float)(bands - 1));
                    Surface paint = i % 2 == 0 ? Surface.Red : Surface.White;
                    b.Box(foot + Vector3.up * (band * i), new Vector3(width, band, width), paint, paint);
                }
            }
            b.Box(new Vector3(0f, height, 0f), new Vector3(halfSpacing * 2f + 20f, 12f, 12f), Surface.Red, Surface.White);
            b.Box(new Vector3(0f, height - 5f, 0f), new Vector3(halfSpacing * 2f, 3f, 5f), Surface.White, Surface.White, false);
            return b.Build("SM_Gate");
        }
    }
}
