using UnityEngine;
using Builder = JetWars.EditorTools.StructureMeshFactory.Builder;
using Surface = JetWars.EditorTools.StructureMeshFactory.Surface;

namespace JetWars.EditorTools
{
    /// <summary>Skyscraper designs and the landmarks that make each city recognisable.</summary>
    public static partial class CityMeshFactory
    {
        private static Vector2 V2(float x, float z)
        {
            return new Vector2(x, z);
        }

        private static Vector3 V3(float x, float y, float z)
        {
            return new Vector3(x, y, z);
        }

        /// <summary>Box without underside, optionally tapering.</summary>
        private static void Block(Builder b, Vector3 bottom, float width, float depth, float height, Surface walls, Surface roof, float topScale = 1f, bool collider = true)
        {
            b.Tower(bottom, V2(width, depth), V2(width * topScale, depth * topScale), height, walls, roof, collider);
        }

        /// <summary>
        /// Twelve tower designs; the first eight are modern. The height includes everything except a slim spire.
        /// </summary>
        public static void AddSkyscraper(Builder b, int design, float width, float height)
        {
            const Surface glass = Surface.Glass, office = Surface.Office, flat = Surface.Concrete;
            switch (design)
            {
                case 0: // slab with round ends and two service floors
                    Vector2[] slab = Builder.RoundedPlan(width, width * 0.56f, width * 0.27f, 7);
                    b.Extrude(slab, Vector3.zero, height, 1f, 0f, glass, flat, true);
                    for (int i = 1; i <= 2; i++) b.Extrude(Builder.RoundedPlan(width + 0.8f, width * 0.56f + 0.8f, width * 0.27f + 0.4f, 7), V3(0f, height * i / 3f, 0f), 4f, 1f, 0f, Surface.Metal, Surface.Metal, true);
                    break;
                case 1: // tapering ellipse
                    b.Extrude(Builder.EllipsePlan(width, width * 0.78f, 28), Vector3.zero, height * 0.95f, 0.74f, 0f, glass, flat, true);
                    b.Extrude(Builder.EllipsePlan(width * 0.6f, width * 0.46f, 28), V3(0f, height * 0.95f, 0f), height * 0.05f, 0.9f, 0f, Surface.Metal, flat, true);
                    break;
                case 2: // twisted tower
                    b.Extrude(Builder.RoundedPlan(width * 0.86f, width * 0.86f, width * 0.2f, 4), Vector3.zero, height, 0.8f, 84f, glass, flat, true);
                    break;
                case 3: // rounded triangle
                    b.Extrude(Builder.TrianglePlan(width, 36), Vector3.zero, height * 0.92f, 0.93f, 0f, glass, flat, true);
                    b.Extrude(Builder.TrianglePlan(width * 0.7f, 36), V3(0f, height * 0.92f, 0f), height * 0.08f, 0.8f, 0f, glass, flat, true);
                    break;
                case 4: // shifted stack of boxes
                    float y = 0f;
                    for (int i = 0; i < 5; i++)
                    {
                        float h = height * (0.26f - i * 0.03f), w = width * (0.92f - i * 0.09f);
                        Vector3 shift = V3((i % 2 == 0 ? 1f : -1f) * width * 0.04f, y, (i % 3 - 1f) * width * 0.04f);
                        b.Extrude(Builder.RoundedPlan(w, w * 0.9f, 1.2f, 1), shift, h, 1f, 0f, i % 2 == 0 ? glass : office, flat, true);
                        y += h;
                    }
                    break;
                case 5: // swelling round tower
                    float[] profile = { 0.80f, 0.93f, 1f, 0.98f, 0.88f, 0.66f };
                    for (int i = 0; i < 5; i++)
                    {
                        b.Extrude(Builder.EllipsePlan(width * profile[i], width * profile[i], 24), V3(0f, height * i / 5f, 0f), height / 5f, profile[i + 1] / profile[i], 0f, glass, flat, i == 4);
                    }
                    break;
                case 6: // tapered glass tower with diagonal braces
                    Block(b, Vector3.zero, width * 0.94f, width * 0.94f, height, glass, flat, 0.66f, false);
                    for (int i = 0; i < 5; i++)
                    {
                        float y0 = height * i / 5f, y1 = height * (i + 1) / 5f;
                        float r0 = width * 0.478f * Mathf.Lerp(1f, 0.66f, i / 5f), r1 = width * 0.478f * Mathf.Lerp(1f, 0.66f, (i + 1) / 5f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            b.Beam(V3(-r0, y0, side * r0), V3(r1, y1, side * r1), 1.1f, Surface.Metal);
                            b.Beam(V3(r0, y0, side * r0), V3(-r1, y1, side * r1), 1.1f, Surface.Metal);
                            b.Beam(V3(side * r0, y0, -r0), V3(side * r1, y1, r1), 1.1f, Surface.Metal);
                            b.Beam(V3(side * r0, y0, r0), V3(side * r1, y1, -r1), 1.1f, Surface.Metal);
                        }
                    }
                    break;
                case 7: // glass prism with cut corners and a slanted crown
                    b.Extrude(Builder.RoundedPlan(width * 0.9f, width * 0.9f, width * 0.24f, 1), Vector3.zero, height * 0.9f, 0.82f, 0f, glass, flat, true);
                    b.Extrude(Builder.RoundedPlan(width * 0.7f, width * 0.7f, width * 0.18f, 1), V3(0f, height * 0.9f, 0f), height * 0.1f, 0.35f, 0f, glass, Surface.Metal, true);
                    break;
                case 8: // stone tower with set-back corners, copper crown and spire
                    b.Extrude(Builder.CrossPlan(width, width, width * 0.13f), Vector3.zero, height * 0.55f, 1f, 0f, Surface.Windows, flat, true);
                    b.Extrude(Builder.CrossPlan(width * 0.8f, width * 0.8f, width * 0.13f), V3(0f, height * 0.55f, 0f), height * 0.27f, 1f, 0f, Surface.Windows, flat, true);
                    b.Extrude(Builder.RoundedPlan(width * 0.58f, width * 0.58f, width * 0.14f, 1), V3(0f, height * 0.82f, 0f), height * 0.12f, 1f, 0f, Surface.Windows, flat, true);
                    b.Extrude(Builder.RoundedPlan(width * 0.46f, width * 0.46f, width * 0.13f, 1), V3(0f, height * 0.94f, 0f), height * 0.06f, 0.15f, 0f, Surface.Copper, Surface.Copper, true);
                    b.Cylinder(V3(0f, height, 0f), 0.8f, 0.2f, height * 0.09f, 6, Surface.Metal, Surface.Metal, false);
                    break;
                case 9: // brick tower with setbacks and buttresses
                    b.Extrude(Builder.RoundedPlan(width, width, width * 0.1f, 1), Vector3.zero, height * 0.62f, 1f, 0f, Surface.Brick, flat, true);
                    AddPiers(b, width, height * 0.62f);
                    b.Extrude(Builder.CrossPlan(width * 0.74f, width * 0.74f, width * 0.12f), V3(0f, height * 0.62f, 0f), height * 0.26f, 1f, 0f, Surface.Brick, flat, true);
                    b.Extrude(Builder.RoundedPlan(width * 0.46f, width * 0.46f, width * 0.1f, 1), V3(0f, height * 0.88f, 0f), height * 0.12f, 1f, 0f, Surface.Brick, flat, true);
                    break;
                case 10: // office tower with vertical piers and cut corners
                    b.Extrude(Builder.RoundedPlan(width * 0.94f, width * 0.94f, width * 0.1f, 1), Vector3.zero, height, 1f, 0f, office, flat, true);
                    AddPiers(b, width * 0.94f, height);
                    b.Extrude(Builder.RoundedPlan(width * 0.5f, width * 0.5f, width * 0.1f, 1), V3(0f, height, 0f), 7f, 1f, 0f, Surface.Metal, flat, true);
                    break;
                default: // stepped office tower with a mast
                    b.Extrude(Builder.RoundedPlan(width, width, width * 0.08f, 4), Vector3.zero, height * 0.45f, 1f, 0f, office, flat, true);
                    b.Extrude(Builder.RoundedPlan(width * 0.8f, width * 0.8f, width * 0.12f, 4), V3(0f, height * 0.45f, 0f), height * 0.32f, 1f, 0f, office, flat, true);
                    b.Extrude(Builder.RoundedPlan(width * 0.58f, width * 0.58f, width * 0.16f, 4), V3(0f, height * 0.77f, 0f), height * 0.23f, 1f, 0f, office, flat, true);
                    b.Cylinder(V3(0f, height, 0f), 1.2f, 0.3f, height * 0.1f, 6, Surface.Metal, Surface.Metal, false);
                    break;
            }
            b.Collider(V3(0f, height * 0.5f, 0f), V3(width * 0.85f, height, width * 0.7f));
        }

        /// <summary>Stone ribs over the full height on all four sides.</summary>
        private static void AddPiers(Builder b, float width, float height)
        {
            for (int side = 0; side < 4; side++)
            {
                for (int i = -2; i <= 2; i++)
                {
                    Vector3 at = Builder.Turn(V3(i * width * 0.175f, 0f, width * 0.5f), side);
                    b.Tower(at, V2(1.1f, 1.1f), V2(1.1f, 1.1f), height + 1.5f, Surface.Stone, Surface.Stone, false);
                }
            }
        }

        private static void AddSpecial(Site site, Plot plot, Vector3 center, Vector2 size)
        {
            Builder b = site.Main;
            if (plot.Kind == Special.River)
            {
                site.Place(center);
                int parts = Mathf.CeilToInt(size.x / 60f);
                for (int i = 0; i < parts; i++)
                {
                    // Reaches under the embankment roads on both sides.
                    b.Flat(V3(((i + 0.5f) / parts - 0.5f) * size.x, WaterHeight, 0f), size.x / parts, size.y + 8f, Surface.Water);
                }
                for (int i = 0; i < 9; i++)
                {
                    // Barges and tour boats.
                    Vector3 boat = V3(site.Range(-0.45f, 0.45f) * size.x, WaterHeight, site.Range(-0.32f, 0.32f) * size.y);
                    Block(site.Detail, boat, 34f, 7f, 2.4f, Surface.Dark, Surface.Roof, 1.04f, false);
                    Block(site.Detail, boat + V3(-6f, 2.4f, 0f), 16f, 5f, 2.8f, Surface.White, Surface.White, 1f, false);
                }
                return;
            }

            AddPavement(site, center, size);
            center.y = PavementHeight;
            if (plot.Kind == Special.Park)
            {
                AddPark(site, center, size, Mathf.CeilToInt(size.x * size.y / 520f));
                AddParkFeatures(site, center, size);
                return;
            }

            site.Place(center);
            switch (plot.Kind)
            {
                case Special.EmpireState: EmpireState(b); break;
                case Special.Chrysler: Chrysler(b); break;
                case Special.OneWorldTrade: OneWorldTrade(b); break;
                case Special.TimesSquare: TimesSquare(site, center); break;
                case Special.Shard: Shard(b); break;
                case Special.Gherkin: Gherkin(b); break;
                case Special.StPauls: DomedChurch(b, 1f, Surface.Slate); break;
                case Special.Parliament: Parliament(b); break;
                case Special.LondonEye: LondonEye(site, center); break;
                case Special.TvTower: TvTower(b); break;
                case Special.BrandenburgGate: BrandenburgGate(site); break;
                case Special.Reichstag: Reichstag(site); break;
                case Special.Cathedral: DomedChurch(b, 0.85f, Surface.Copper); break;
                case Special.Potsdamer: Potsdamer(b); break;
            }
        }

        private static void AddParkFeatures(Site site, Vector3 center, Vector2 size)
        {
            site.Place(center + Vector3.up * 0.6f);
            if (site.Spec.Style == Style.Berlin)
            {
                // Tiergarten: avenue through the park with the Victory Column on a roundabout.
                site.Main.Strip(V3(-size.x * 0.5f, 0f, 0f), V3(-26f, 0f, 0f), 26f, Surface.Road);
                site.Main.Strip(V3(26f, 0f, 0f), V3(size.x * 0.5f, 0f, 0f), 26f, Surface.Road);
                site.Main.Cylinder(Vector3.zero, 34f, 34f, 0.3f, 24, Surface.Asphalt, Surface.Asphalt, false);
                Block(site.Main, Vector3.zero, 19f, 19f, 7f, Surface.Red, Surface.Stone);
                site.Main.Cylinder(V3(0f, 7f, 0f), 7.5f, 7.5f, 6f, 12, Surface.Stone, Surface.Stone, false);
                site.Main.Cylinder(V3(0f, 13f, 0f), 3.6f, 2.9f, 42f, 12, Surface.Stone, Surface.Yellow);
                site.Main.Cone(V3(0f, 55f, 0f), 2.6f, 9f, 6, Surface.Yellow);
                Block(site.Main, V3(0f, 60f, 0f), 8f, 1f, 3f, Surface.Yellow, Surface.Yellow, 1f, false);
                return;
            }

            // Lake of Central Park or Hyde Park.
            const int parts = 14;
            for (int i = 0; i < parts; i++)
            {
                float t = (i + 0.5f) / parts;
                float width = Mathf.Sin(t * Mathf.PI) * Mathf.Min(size.x, size.y) * 0.34f;
                bool longZ = size.y > size.x;
                float along = (t - 0.5f) * (longZ ? size.y : size.x) * 0.36f;
                float step = (longZ ? size.y : size.x) * 0.36f / parts;
                float shift = Mathf.Sin(t * 5f) * 14f;
                if (longZ) site.Main.Flat(V3(shift, 0f, along), width, step, Surface.Water);
                else site.Main.Flat(V3(along, 0f, shift), step, width, Surface.Water);
            }
        }

        // ------------------------------------------------------------------ New York

        private static void EmpireState(Builder b)
        {
            Block(b, Vector3.zero, 90f, 62f, 24f, Surface.Windows, Surface.Concrete);
            Block(b, V3(0f, 24f, 0f), 72f, 50f, 66f, Surface.Windows, Surface.Concrete);
            Block(b, V3(0f, 90f, 0f), 58f, 40f, 205f, Surface.Windows, Surface.Concrete);
            Block(b, V3(0f, 90f, 0f), 34f, 46f, 218f, Surface.Windows, Surface.Concrete, 1f, false);
            Block(b, V3(0f, 308f, 0f), 30f, 28f, 14f, Surface.Stone, Surface.Stone);
            b.Cylinder(V3(0f, 322f, 0f), 7.5f, 6f, 34f, 12, Surface.Metal, Surface.Metal);
            b.Cylinder(V3(0f, 356f, 0f), 6f, 1.5f, 9f, 12, Surface.Metal, Surface.Metal, false);
            b.Cylinder(V3(0f, 365f, 0f), 1.3f, 0.3f, 56f, 6, Surface.Metal, Surface.Metal, false);
        }

        private static void Chrysler(Builder b)
        {
            Block(b, Vector3.zero, 62f, 62f, 60f, Surface.Windows, Surface.Concrete);
            Block(b, V3(0f, 60f, 0f), 36f, 36f, 165f, Surface.Windows, Surface.Concrete);
            // Stainless steel crown in shrinking tiers.
            float y = 225f, width = 34f;
            for (int i = 0; i < 6; i++)
            {
                Block(b, V3(0f, y, 0f), width, width, 9f, Surface.Metal, Surface.Metal, 0.86f, false);
                y += 9f;
                width *= 0.78f;
            }
            b.Cone(V3(0f, y, 0f), 3.6f, 48f, 8, Surface.Metal);
        }

        private static void OneWorldTrade(Builder b)
        {
            Block(b, Vector3.zero, 62f, 62f, 56f, Surface.Glass, Surface.Concrete);
            // Eight tall triangles: square at the bottom, square turned by 45 degrees at the top.
            b.Cylinder(V3(0f, 56f, 0f), 42f, 30f, 290f, 8, Surface.Glass, Surface.Concrete);
            b.Cylinder(V3(0f, 346f, 0f), 13f, 13f, 5f, 12, Surface.Metal, Surface.Metal, false);
            b.Cylinder(V3(0f, 351f, 0f), 1.8f, 0.3f, 72f, 6, Surface.White, Surface.White, false);
        }

        private static readonly Surface[] Billboards = { Surface.Red, Surface.Yellow, Surface.Blue, Surface.White };

        private static void TimesSquare(Site site, Vector3 center)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = center + V3((i % 2 - 0.5f) * 60f, 0f, (i / 2 - 0.5f) * 48f);
                site.Place(at);
                float height = site.Range(75f, 170f);
                Block(site.Main, Vector3.zero, 30f, 42f, height, Surface.Glass, Surface.Concrete);
                // Screens on the side facing the square.
                float inward = i % 2 == 0 ? 1f : -1f;
                for (int s = 0; s < 4; s++)
                {
                    Block(site.Main, V3(inward * 15.8f, 8f + s * 15f, site.Range(-8f, 8f)), 1.6f, site.Range(14f, 24f), site.Range(8f, 13f), site.Pick(Billboards), Surface.Dark, 1f, false);
                }
            }
        }

        /// <summary>Statue of Liberty on its star-shaped island (built on its own, placed in the harbour).</summary>
        public static StructureMeshFactory.Structure StatueOfLiberty()
        {
            Builder b = new Builder { UseSwatches = true };
            b.Cylinder(Vector3.zero, 78f, 74f, 2.5f, 20, Surface.Stone, Surface.Grass, false);
            b.Cylinder(V3(0f, 2.5f, 0f), 36f, 33f, 8f, 11, Surface.Stone, Surface.Stone);
            Block(b, V3(0f, 10.5f, 0f), 20f, 20f, 34f, Surface.Stone, Surface.Stone, 0.7f);
            b.Cylinder(V3(0f, 44.5f, 0f), 6.5f, 4f, 30f, 10, Surface.Copper, Surface.Copper);
            b.Sphere(V3(0f, 78f, 0f), 3.4f, Surface.Copper);
            for (int i = 0; i < 7; i++)
            {
                float a = (i / 6f - 0.5f) * 2.6f;
                b.Beam(V3(0f, 80f, 0f), V3(Mathf.Sin(a) * 7f, 80f + Mathf.Cos(a) * 6f, 0f), 0.6f, Surface.Copper);
            }
            b.Beam(V3(3f, 71f, 0f), V3(8f, 91f, 0f), 2.4f, Surface.Copper);
            b.Cylinder(V3(8f, 91f, 0f), 1.4f, 2.2f, 2.5f, 8, Surface.Copper, Surface.Copper, false);
            b.Cone(V3(8f, 93.5f, 0f), 1.7f, 5f, 6, Surface.Yellow);
            Block(b, V3(-4.5f, 60f, 2f), 3f, 1.4f, 8f, Surface.Copper, Surface.Copper, 1f, false);
            return b.Build("SM_StatueOfLiberty");
        }

        // ------------------------------------------------------------------ London

        private static void Shard(Builder b)
        {
            Block(b, Vector3.zero, 62f, 54f, 278f, Surface.Glass, Surface.Metal, 0.14f);
            // Open splinters at the top.
            Block(b, V3(-2.8f, 278f, 0f), 2.6f, 7f, 30f, Surface.Glass, Surface.Metal, 0.2f, false);
            Block(b, V3(2.8f, 278f, 0f), 2.6f, 7f, 22f, Surface.Glass, Surface.Metal, 0.2f, false);
            Block(b, V3(34f, 0f, 24f), 26f, 40f, 64f, Surface.Glass, Surface.Concrete);
        }

        private static void Gherkin(Builder b)
        {
            float[] radius = { 24.5f, 27f, 28.2f, 28f, 26f, 22f, 15.5f, 7f };
            float[] height = { 0f, 30f, 62f, 92f, 120f, 145f, 165f, 177f };
            for (int i = 0; i + 1 < radius.Length; i++)
            {
                b.Extrude(Builder.EllipsePlan(radius[i] * 2f, radius[i] * 2f, 28), V3(0f, height[i], 0f), height[i + 1] - height[i], radius[i + 1] / radius[i], 14f, Surface.Glass, Surface.Dark, false);
            }
            b.Dome(V3(0f, 177f, 0f), 7f, 4f, 18, Surface.Dark);
        }

        private static void DomedChurch(Builder b, float s, Surface dome)
        {
            Block(b, Vector3.zero, 86f * s, 34f * s, 30f * s, Surface.Stone, Surface.Slate);
            Block(b, V3(8f * s, 0f, 0f), 34f * s, 72f * s, 30f * s, Surface.Stone, Surface.Slate);
            b.Cylinder(V3(8f * s, 30f * s, 0f), 18f * s, 17f * s, 26f * s, 20, Surface.Stone, Surface.Stone);
            b.Dome(V3(8f * s, 56f * s, 0f), 17.5f * s, 24f * s, 20, dome);
            b.Cylinder(V3(8f * s, 79f * s, 0f), 3.5f * s, 3f * s, 12f * s, 8, Surface.Stone, Surface.Stone, false);
            b.Cone(V3(8f * s, 91f * s, 0f), 3f * s, 14f * s, 8, Surface.Yellow);
            for (int side = -1; side <= 1; side += 2)
            {
                Block(b, V3(-38f * s, 0f, side * 14f * s), 12f * s, 12f * s, 48f * s, Surface.Stone, Surface.Stone);
                b.Dome(V3(-38f * s, 48f * s, side * 14f * s), 6f * s, 11f * s, 10, dome);
            }
        }

        private static void Parliament(Builder b)
        {
            Block(b, Vector3.zero, 190f, 44f, 25f, Surface.Stone, Surface.Slate);
            for (int i = 0; i < 12; i++)
            {
                // Row of pinnacles along the river front.
                float x = (i - 5.5f) * 16.5f;
                Block(b, V3(x, 0f, -23f), 3f, 3f, 32f, Surface.Stone, Surface.Slate, 1f, false);
                b.Cone(V3(x, 32f, -23f), 2f, 7f, 4, Surface.Slate);
            }
            // Victoria Tower.
            Block(b, V3(-84f, 0f, 6f), 24f, 24f, 88f, Surface.Stone, Surface.Slate);
            for (int i = 0; i < 4; i++) b.Cone(V3(-84f + (i % 2 == 0 ? -11f : 11f), 88f, 6f + (i / 2 == 0 ? -11f : 11f)), 2.6f, 14f, 6, Surface.Stone);
            // Big Ben with clock faces on all four sides.
            const float bx = 90f;
            Block(b, V3(bx, 0f, 2f), 14f, 14f, 62f, Surface.Stone, Surface.Stone);
            Block(b, V3(bx, 62f, 2f), 16f, 16f, 14f, Surface.Stone, Surface.Slate);
            Block(b, V3(bx, 64f, 2f), 10f, 16.6f, 10f, Surface.White, Surface.White, 1f, false);
            Block(b, V3(bx, 64f, 2f), 16.6f, 10f, 10f, Surface.White, Surface.White, 1f, false);
            Block(b, V3(bx, 76f, 2f), 15f, 15f, 11f, Surface.Slate, Surface.Yellow, 0.5f, false);
            Block(b, V3(bx, 87f, 2f), 6f, 6f, 5f, Surface.Yellow, Surface.Slate, 1f, false);
            Block(b, V3(bx, 92f, 2f), 7f, 7f, 14f, Surface.Slate, Surface.Slate, 0.04f, false);
        }

        private static void LondonEye(Site site, Vector3 center)
        {
            Builder b = site.Main;
            site.Place(center + V3(0f, 0f, 30f));
            const float radius = 60f, hub = 67f;
            const int segments = 32;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 p0 = V3(Mathf.Cos(a0) * radius, hub + Mathf.Sin(a0) * radius, 0f), p1 = V3(Mathf.Cos(a1) * radius, hub + Mathf.Sin(a1) * radius, 0f);
                b.Beam(p0, p1, 2.2f, Surface.White);
                if (i % 2 == 0) b.Beam(V3(0f, hub, 0f), p0, 0.5f, Surface.White);
                // Passenger capsules outside the rim.
                Vector3 pod = V3(Mathf.Cos(a0) * (radius + 3.5f), hub + Mathf.Sin(a0) * (radius + 3.5f) - 2f, 0f);
                Block(site.Detail, pod, 4f, 7f, 4f, Surface.Glass, Surface.White, 1f, false);
            }
            b.Beam(V3(-26f, 0f, -26f), V3(0f, hub, -3f), 3.4f, Surface.White);
            b.Beam(V3(26f, 0f, -26f), V3(0f, hub, -3f), 3.4f, Surface.White);
            b.Beam(V3(0f, hub, -6f), V3(0f, hub, 5f), 5f, Surface.White);
            Block(b, V3(0f, 0f, -52f), 84f, 20f, 26f, Surface.Stone, Surface.Slate);
        }

        private static void AddTowerBridge(Site site, Vector3 center, float length)
        {
            Builder b = site.Main;
            site.Place(center);
            float offset = length * 0.17f;
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * offset;
                Block(b, V3(0f, 0f, z), 52f, 26f, 6f, Surface.Stone, Surface.Stone);
                // Two legs per tower, so the road runs through.
                for (int leg = -1; leg <= 1; leg += 2) Block(b, V3(leg * 19f, 0f, z), 8f, 18f, 52f, Surface.Stone, Surface.Stone);
                Block(b, V3(0f, 24f, z), 46f, 18f, 30f, Surface.Stone, Surface.Slate);
                Block(b, V3(0f, 54f, z), 34f, 16f, 13f, Surface.Slate, Surface.Slate, 0.2f, false);
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 p = V3(corner % 2 == 0 ? -21f : 21f, 0f, z + (corner / 2 == 0 ? -7.5f : 7.5f));
                    b.Cylinder(p, 3f, 3f, 58f, 8, Surface.Stone, Surface.Stone, false);
                    b.Cone(p + Vector3.up * 58f, 3.4f, 11f, 8, Surface.Slate);
                }
                // Suspension chains down to the banks.
                for (int cable = -1; cable <= 1; cable += 2)
                {
                    b.Beam(V3(cable * 16f, 44f, z), V3(cable * 16f, 11f, side * length * 0.36f), 1.8f, Surface.Blue);
                    b.Beam(V3(cable * 16f, 11f, side * length * 0.36f), V3(cable * 16f, 16f, side * length * 0.5f), 1.8f, Surface.Blue);
                }
            }
            for (int walk = -1; walk <= 1; walk += 2) b.Beam(V3(walk * 9f, 44f, -offset), V3(walk * 9f, 44f, offset), 4.5f, Surface.Blue);
        }

        // ------------------------------------------------------------------ Berlin

        private static void TvTower(Builder b)
        {
            for (int i = 0; i < 6; i++)
            {
                // Folded roofs of the pavilions at the foot.
                float a = i * Mathf.PI / 3f;
                b.Cone(V3(Mathf.Cos(a) * 34f, 0f, Mathf.Sin(a) * 34f), 15f, 13f, 4, Surface.White);
            }
            b.Cylinder(Vector3.zero, 16f, 8f, 28f, 16, Surface.Concrete, Surface.Concrete);
            b.Cylinder(V3(0f, 28f, 0f), 8f, 4.8f, 176f, 16, Surface.Concrete, Surface.Concrete);
            b.Sphere(V3(0f, 216f, 0f), 16f, Surface.Metal);
            b.Cylinder(V3(0f, 214f, 0f), 16.4f, 16.4f, 3.5f, 20, Surface.Dark, Surface.Dark, false);
            b.Cylinder(V3(0f, 230f, 0f), 4f, 3.2f, 22f, 10, Surface.Concrete, Surface.Concrete, false);
            for (int i = 0; i < 6; i++)
            {
                float r = 2.6f - i * 0.34f;
                b.Cylinder(V3(0f, 252f + i * 19f, 0f), r, r - 0.3f, 19f, 8, i % 2 == 0 ? Surface.Red : Surface.White, Surface.Red, false);
            }
        }

        private static void BrandenburgGate(Site site)
        {
            Builder b = site.Main;
            // Double size: at jet speed the real 26 m would go unnoticed.
            for (int row = -1; row <= 1; row += 2)
            {
                for (int i = 0; i < 6; i++) b.Cylinder(V3((i - 2.5f) * 14f, 0f, row * 9f), 2.3f, 2f, 27f, 12, Surface.Stone, Surface.Stone);
            }
            for (int i = 0; i < 6; i++) Block(b, V3((i - 2.5f) * 14f, 0f, 0f), 2.4f, 18f, 27f, Surface.Stone, Surface.Stone);
            b.Box(V3(0f, 27f, 0f), V3(78f, 7f, 24f), Surface.Stone, Surface.Stone);
            Block(b, V3(0f, 34f, 0f), 48f, 18f, 7f, Surface.Stone, Surface.Stone);
            // Quadriga: four horses, chariot and the goddess with her staff.
            for (int i = 0; i < 4; i++)
            {
                Block(b, V3((i - 1.5f) * 3.4f, 43f, -3f), 1.5f, 5.5f, 2.6f, Surface.Copper, Surface.Copper, 0.9f, false);
                b.Beam(V3((i - 1.5f) * 3.4f, 44.5f, -5f), V3((i - 1.5f) * 3.4f, 48.5f, -7f), 1.2f, Surface.Copper);
                Block(b, V3((i - 1.5f) * 3.4f, 41f, -3f), 1f, 4.4f, 2f, Surface.Copper, Surface.Copper, 1f, false);
            }
            Block(b, V3(0f, 41f, 4f), 5f, 4f, 4f, Surface.Copper, Surface.Copper, 1f, false);
            b.Cylinder(V3(0f, 45f, 4f), 1.4f, 0.8f, 6f, 8, Surface.Copper, Surface.Copper, false);
            b.Beam(V3(1.8f, 45f, 4f), V3(1.8f, 55f, 4f), 0.5f, Surface.Copper);
        }

        private static void Reichstag(Site site)
        {
            Builder b = site.Main;
            Block(b, Vector3.zero, 138f, 84f, 28f, Surface.Stone, Surface.Slate);
            for (int i = 0; i < 4; i++) Block(b, V3(i % 2 == 0 ? -62f : 62f, 0f, i / 2 == 0 ? -35f : 35f), 20f, 20f, 40f, Surface.Stone, Surface.Slate);
            // Portico with columns and pediment.
            for (int i = 0; i < 6; i++) b.Cylinder(V3((i - 2.5f) * 7f, 0f, -47f), 1.6f, 1.4f, 24f, 10, Surface.Stone, Surface.Stone, false);
            b.Box(V3(0f, 24f, -45f), V3(44f, 4f, 9f), Surface.Stone, Surface.Stone);
            b.Dome(V3(0f, 28f, 0f), 20f, 24f, 20, Surface.Glass);
            for (int i = 0; i < 4; i++)
            {
                Vector3 pole = V3(i % 2 == 0 ? -62f : 62f, 40f, i / 2 == 0 ? -35f : 35f);
                b.Beam(pole, pole + Vector3.up * 15f, 0.5f, Surface.White);
                Block(site.Detail, pole + V3(3.4f, 12.6f, 0f), 6f, 0.2f, 1.4f, Surface.Dark, Surface.Dark, 1f, false);
                Block(site.Detail, pole + V3(3.4f, 11.2f, 0f), 6f, 0.2f, 1.4f, Surface.Red, Surface.Red, 1f, false);
                Block(site.Detail, pole + V3(3.4f, 9.8f, 0f), 6f, 0.2f, 1.4f, Surface.Yellow, Surface.Yellow, 1f, false);
            }
        }

        private static void Potsdamer(Builder b)
        {
            // Bahntower, Kollhoff tower and the tent roof of the Sony Center.
            b.Cylinder(V3(-26f, 0f, -24f), 19f, 19f, 103f, 20, Surface.Glass, Surface.Concrete);
            Block(b, V3(26f, 0f, -26f), 34f, 34f, 78f, Surface.Brick, Surface.Concrete);
            Block(b, V3(26f, 78f, -26f), 22f, 26f, 23f, Surface.Brick, Surface.Concrete);
            Block(b, V3(0f, 0f, 24f), 84f, 38f, 34f, Surface.Glass, Surface.Concrete);
            b.Cone(V3(0f, 38f, 24f), 30f, 20f, 16, Surface.White);
            b.Cone(V3(0f, 38f, 24f), 30f, -4f, 16, Surface.White);
        }
    }
}
