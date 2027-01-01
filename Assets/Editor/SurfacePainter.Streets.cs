using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>Streets, pavements, concrete, metal and paint: worn places differ most in gloss, not in colour.</summary>
    public static partial class SurfacePainter
    {
        /// <summary>1 on thin wandering lines, 0 elsewhere.</summary>
        private static float Crack(int x, int y, int scale, int size, int seed, float width)
        {
            float n = Noise(x, y, scale, size, seed) * 0.7f + Noise(x, y, scale / 4, size, seed + 1) * 0.3f;
            float only = Mathf.Clamp01((Noise(x, y, size / 4, size, seed + 2) - 0.5f) * 6f); // cracked areas, not everywhere
            return Mathf.Clamp01(1f - Mathf.Abs(n - 0.5f) / width) * only;
        }

        /// <summary>Old asphalt: bright stones, repaired rectangles, sealed cracks.</summary>
        private static Texel Tarmac(int x, int y, int size, int seed)
        {
            float grain = Hash(x, y, seed), cloud = Noise(x, y, size / 8, size, seed + 1);
            float tone = 0.235f + (grain - 0.5f) * 0.05f + (cloud - 0.5f) * 0.05f;
            float height = grain * 0.5f, gloss = 0.17f + cloud * 0.10f;

            // Patches: some cells hold a rectangle of newer, darker and smoother asphalt.
            int cell = size / 4, cx = x / cell, cy = y / cell;
            if (Hash(cx, cy, seed + 2) > 0.80f)
            {
                float w = 0.18f + Hash(cx, cy, seed + 3) * 0.28f, h = 0.15f + Hash(cx, cy, seed + 4) * 0.30f;
                float edge = Mathf.Max(Mathf.Abs((x % cell + 0.5f) / cell - 0.5f) - w, Mathf.Abs((y % cell + 0.5f) / cell - 0.5f) - h) * cell;
                if (edge < 0f) { tone = 0.20f + (grain - 0.5f) * 0.025f; gloss = 0.30f; height = 0.8f + grain * 0.2f; }
                if (Mathf.Abs(edge) < 1.5f) { tone = 0.12f; gloss = 0.45f; height = -0.4f; }
            }
            float crack = Crack(x, y, size / 8, size, seed + 5, 0.014f);
            tone = Mathf.Lerp(tone, 0.11f, crack);
            return new Texel(new Color(tone, tone, tone * 1.03f, 1f), height - crack, 0f, Mathf.Lerp(gloss, 0.48f, crack * 0.8f));
        }

        /// <summary>Wheels polish their tracks, engines drip between them. "off" is the distance from the middle of the lane.</summary>
        private static Texel Driven(Texel texel, float off, float lane, int x, int y, int size, int seed)
        {
            float track = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Abs(off) - lane * 0.25f) / (lane * 0.11f));
            float drip = Mathf.Clamp01(1f - Mathf.Abs(off) / (lane * 0.10f)) * Mathf.Clamp01((Noise(x, y, size / 32, size, seed) - 0.35f) * 2.2f);
            texel.Color = Shade(texel.Color, (1f + track * 0.10f) * (1f - drip * 0.42f));
            texel.Smoothness = Mathf.Clamp01(texel.Smoothness + track * 0.13f + drip * 0.30f);
            texel.Height *= 1f - track * 0.5f;
            return texel;
        }

        private static Texel Line(Texel below, int x, int y, int size, int seed)
        {
            // Old road paint is worn off on the highest stones.
            float worn = Noise(x, y, size / 64, size, seed) * 0.6f + Hash(x, y, seed + 1) * 0.4f;
            if (worn > 0.72f) return below;
            float tone = 0.74f - worn * 0.12f;
            return new Texel(new Color(tone, tone, tone * 0.96f, 1f), 1f, 0f, 0.34f);
        }

        /// <summary>Across: kerb lines, two lanes each way, solid double line. Along: 24 m with dashes.</summary>
        public static Texel Road(int x, int y, int size)
        {
            float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
            Texel road = Tarmac(x, y, size, 711);
            float[] lanes = { 0.147f, 0.375f, 0.625f, 0.853f };
            foreach (float lane in lanes)
            {
                if (Mathf.Abs(u - lane) < 0.11f) road = Driven(road, u - lane, 0.22f, x, y, size, 721);
            }
            bool kerb = Mathf.Abs(u - 0.035f) < 0.007f || Mathf.Abs(u - 0.965f) < 0.007f;
            bool middle = Mathf.Abs(u - 0.488f) < 0.005f || Mathf.Abs(u - 0.512f) < 0.005f;
            bool dashes = v < 0.4f && (Mathf.Abs(u - 0.26f) < 0.006f || Mathf.Abs(u - 0.74f) < 0.006f);
            if (kerb || middle || dashes) return Line(road, x, y, size, 731);
            if (u < 0.028f || u > 0.972f) { road.Color = Shade(road.Color, 0.72f); road.Smoothness = 0.12f; } // dust in the gutter
            return road;
        }

        public static Texel Crosswalk(int x, int y, int size)
        {
            float u = (x + 0.5f) / size;
            Texel road = Tarmac(x, y, size, 741);
            bool stripe = u > 0.05f && u < 0.95f && Mathf.Repeat(u * 12f, 1f) < 0.5f;
            return stripe ? Line(road, x, y, size, 751) : road;
        }

        /// <summary>Squares, crossings and taxiways.</summary>
        public static Texel Asphalt(int x, int y, int size)
        {
            Texel texel = Tarmac(x, y, size, 761);
            float oil = Mathf.Clamp01((Noise(x, y, size / 8, size, 764) - 0.86f) * 9f);
            texel.Color = Shade(texel.Color, 1f - oil * 0.4f);
            texel.Smoothness = Mathf.Lerp(texel.Smoothness, 0.55f, oil);
            return texel;
        }

        /// <summary>Across: the whole width of 64 m in eight paved lanes. Along: 64 m. Rubber lies where the wheels roll.</summary>
        public static Texel Runway(int x, int y, int size)
        {
            float u = (x + 0.5f) / size, side = Mathf.Abs(u - 0.5f) * 64f;
            Texel texel = Tarmac(x, y, size, 771);
            int lane = x / (size / 8);
            texel.Color = Shade(texel.Color, 0.94f + Hash(lane, 0, 774) * 0.16f);
            if (x % (size / 8) < 1) texel = new Texel(new Color(0.12f, 0.12f, 0.125f, 1f), -0.5f, 0f, 0.45f);
            float streaks = Noise(x, y / 8, 8, size, 775) * 0.6f + Noise(x, y / 16, 32, size, 776) * 0.4f;
            float rubber = Mathf.Clamp01(1f - Mathf.Abs(side - 5f) / 5.5f) * Mathf.Clamp01(streaks * 1.7f - 0.35f);
            texel.Color = Color.Lerp(texel.Color, new Color(0.10f, 0.10f, 0.105f, 1f), rubber * 0.7f);
            texel.Smoothness = Mathf.Lerp(texel.Smoothness, 0.42f, rubber);
            return texel;
        }

        public static Texel RunwayMark(int x, int y, int size)
        {
            float worn = Noise(x, y, size / 16, size, 781) * 0.55f + Noise(x, y, size / 64, size, 782) * 0.3f + Hash(x, y, 783) * 0.15f;
            float bare = Mathf.Clamp01((worn - 0.62f) * 9f);
            float tone = 0.72f - worn * 0.14f;
            return new Texel(Color.Lerp(new Color(tone, tone * 0.985f, tone * 0.93f, 1f), new Color(0.25f, 0.25f, 0.26f, 1f), bare), 1f - bare, 0f, Mathf.Lerp(0.36f, 0.18f, bare));
        }

        /// <summary>Slabs of one metre; the tile covers 12 m.</summary>
        public static Texel Pavement(int x, int y, int size)
        {
            float u = (x + 0.5f) / size * 12f, v = (y + 0.5f) / size * 12f;
            int column = (int)u, row = (int)v;
            float edge = Mathf.Min(Mathf.Min(u - column, column + 1 - u), Mathf.Min(v - row, row + 1 - v));
            float dirt = Noise(x, y, size / 8, size, 791), grain = Hash(x, y, 792);
            float tone = 0.47f + (Hash(column, row, 793) - 0.5f) * 0.09f + (dirt - 0.5f) * 0.10f + (grain - 0.5f) * 0.035f;
            if (edge < 0.025f) return new Texel(new Color(tone * 0.62f, tone * 0.61f, tone * 0.58f, 1f), -1.5f, 0f, 0.08f);
            float gum = Mathf.Clamp01((Noise(x, y, size / 64, size, 794) - 0.93f) * 14f);
            tone *= 1f - gum * 0.35f;
            float tilt = (Hash(column, row, 795) - 0.5f) * (u - column) * 1.2f + (Hash(column, row, 796) - 0.5f) * (v - row) * 1.2f;
            return new Texel(new Color(tone, tone * 0.99f, tone * 0.955f, 1f), tilt + grain * 0.15f, 0f, 0.13f + dirt * 0.20f + gum * 0.2f);
        }

        /// <summary>Cast panels of 6 x 3 m with stains; the tile covers 12 m.</summary>
        public static Texel Concrete(int x, int y, int size)
        {
            float u = (x + 0.5f) / size * 2f, v = (y + 0.5f) / size * 4f;
            int row = (int)v;
            float across = Mathf.Repeat(u + row % 2 * 0.5f, 1f), along = v - row;
            float stain = Noise(x, y, size / 4, size, 801) * 0.6f + Noise(x, y, size / 16, size, 802) * 0.4f, grain = Hash(x, y, 803);
            float panel = Hash((int)(u + row % 2 * 0.5f) % 2, row, 804);
            float tone = 0.50f + (stain - 0.5f) * 0.11f + (panel - 0.5f) * 0.05f + (grain - 0.5f) * 0.04f;
            if (across < 0.006f || along < 0.012f) return new Texel(new Color(tone * 0.60f, tone * 0.60f, tone * 0.60f, 1f), -2f, 0f, 0.08f);
            // Holes of the formwork ties.
            float hx = Mathf.Abs(Mathf.Abs(across - 0.5f) - 0.3f) * 6f, hy = Mathf.Abs(Mathf.Abs(along - 0.5f) - 0.28f) * 3f;
            bool tie = hx * hx + hy * hy < 0.0016f;
            if (tie) return new Texel(new Color(tone * 0.55f, tone * 0.55f, tone * 0.55f, 1f), -1.5f, 0f, 0.1f);
            return new Texel(new Color(tone, tone * 0.99f, tone * 0.965f, 1f), stain * 1.5f + grain * 0.12f, 0f, 0.10f + Mathf.Clamp01(1f - stain) * 0.24f);
        }

        /// <summary>Ribbed sheets of 4 m height; the tile covers 8 m. Crests are bare, rust runs down from the seams.</summary>
        public static Texel SheetMetal(int x, int y, int size)
        {
            float u = (x + 0.5f) / size, v = (y + 0.5f) / size * 2f;
            int row = (int)v;
            float along = v - row, rib = Mathf.Sin(u * Mathf.PI * 2f * 16f);
            float dull = Noise(x, y, size / 8, size, 811) * 0.6f + Noise(x, y, size / 32, size, 812) * 0.4f;
            int sheet = (int)(u * 8f);
            float tone = 0.56f + (Hash(sheet, row, 813) - 0.5f) * 0.06f + (dull - 0.5f) * 0.10f;
            float streak = Noise(x, 0, 8, size, 814 + row * 3);
            float rust = Mathf.Clamp01((streak - 0.62f) * 4f) * Mathf.Clamp01((along - 0.45f) * 1.8f);
            Color metal = Color.Lerp(new Color(tone * 0.95f, tone, tone * 1.03f, 1f), new Color(0.33f, 0.20f, 0.13f, 1f), rust * 0.75f);
            bool seam = along < 0.012f;
            if (seam) metal = Shade(metal, 0.55f);
            float gloss = 0.34f + dull * 0.22f + Mathf.Clamp01(rib) * 0.10f;
            metal.a = 1f;
            return new Texel(metal, rib * 5f - (seam ? 3f : 0f), 0.55f * (1f - rust), Mathf.Lerp(gloss, 0.1f, rust));
        }

        /// <summary>Grey pattern for any colour of paint: chalky areas, chips and dirt running down.</summary>
        public static Texel Paint(int x, int y, int size)
        {
            float chalk = Noise(x, y, size / 4, size, 821) * 0.6f + Noise(x, y, size / 16, size, 822) * 0.4f;
            float run = Noise(x, y / 16, 8, size, 823);
            float tone = 0.97f - Mathf.Clamp01(run - 0.55f) * 0.5f - (1f - chalk) * 0.10f;
            return new Texel(new Color(tone, tone, tone, 1f), chalk, 0f, 0.20f + chalk * 0.30f);
        }
    }
}
