using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Detailed procedural surfaces. Every painter returns colour, relief and gloss of one pixel;
    /// the scene builder turns them into colour, normal and metallic/smoothness maps.
    /// All painters are pure functions, so textures can be painted on several threads.
    /// </summary>
    public static partial class SurfacePainter
    {
        public struct Texel
        {
            public Color Color;
            /// <summary>Relief in arbitrary units; only differences matter.</summary>
            public float Height;
            public float Metallic;
            public float Smoothness;

            public Texel(Color color, float height, float metallic, float smoothness)
            {
                Color = color; Height = height; Metallic = metallic; Smoothness = smoothness;
            }
        }

        public delegate Texel Painter(int x, int y, int size);

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263 + seed * 1442695041;
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        /// <summary>Value noise that repeats after <paramref name="size"/> pixels.</summary>
        private static float Noise(int x, int y, int scale, int size, int seed)
        {
            int period = size / scale;
            float fx = x / (float)scale, fy = y / (float)scale;
            int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
            float tx = fx - ix, ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int x0 = ix % period, x1 = (ix + 1) % period, y0 = iy % period, y1 = (iy + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), tx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), tx), ty);
        }

        private static Color Shade(Color c, float f)
        {
            return new Color(c.r * f, c.g * f, c.b * f, 1f);
        }

        // ------------------------------------------------------------------ facades
        // One tile is 8 x 8 bays of 3.5 m; 1024 px give 128 px per bay.

        public static Texel Limestone(int x, int y, int size)
        {
            // Ashlar blocks.
            int row = y / 32, shift = row % 2 * 32;
            bool joint = y % 32 < 1 || (x + shift) % 64 < 1;
            Color wall = Shade(new Color(0.585f, 0.56f, 0.515f), (joint ? 0.84f : 1f) * (0.95f + Hash((x + shift) / 64, row, 70) * 0.09f));
            return Punched(x, y, size, wall, joint ? -0.6f : 0f, new Color(0.30f, 0.31f, 0.31f), new Color(0.66f, 0.64f, 0.595f), 71);
        }

        public static Texel Brick(int x, int y, int size)
        {
            int row = y / 4, shift = row % 2 * 5;
            bool joint = y % 4 == 0 || (x + shift) % 10 == 0;
            float tone = 0.80f + Hash((x + shift) / 10, row, 80) * 0.38f;
            Color wall = joint ? new Color(0.42f, 0.385f, 0.35f) : Shade(new Color(0.345f, 0.235f, 0.20f), tone);
            return Punched(x, y, size, wall, joint ? -0.5f : 0f, new Color(0.80f, 0.79f, 0.75f), new Color(0.63f, 0.605f, 0.555f), 81);
        }

        public static Texel Stucco(int x, int y, int size)
        {
            return Punched(x, y, size, new Color(0.72f, 0.71f, 0.67f), 0f, new Color(0.84f, 0.84f, 0.82f), new Color(0.79f, 0.775f, 0.735f), 131);
        }

        public static Texel Plaster(int x, int y, int size)
        {
            return Punched(x, y, size, new Color(0.62f, 0.555f, 0.455f), 0f, new Color(0.80f, 0.79f, 0.75f), new Color(0.73f, 0.69f, 0.61f), 141);
        }

        /// <summary>Wall with single windows: reveal, sash bars, sill, lintel, cornice and rain streaks.</summary>
        private static Texel Punched(int x, int y, int size, Color wall, float wallHeight, Color frame, Color trim, int seed)
        {
            int cell = size / 8;
            float u = (x % cell + 0.5f) / cell, v = (y % cell + 0.5f) / cell;
            int column = x / cell, storey = y / cell;
            const float left = 0.24f, right = 0.76f, bottom = 0.27f, top = 0.86f;

            float weather = 0.92f + Hash(x, y, seed) * 0.05f + (Noise(x, y, 128, size, seed + 1) - 0.5f) * 0.16f + (Noise(x, y, 16, size, seed + 2) - 0.5f) * 0.07f;
            Texel texel = new Texel(Shade(wall, weather), wallHeight, 0f, 0.14f);

            if (v < 0.055f) return new Texel(Shade(trim, weather * (v < 0.012f ? 0.55f : 1f)), 3f, 0f, 0.18f); // string course
            if (v < 0.085f) { texel.Color = Shade(texel.Color, 1.02f); return texel; }
            if (v > 0.965f) { texel.Color = Shade(texel.Color, 0.72f); return texel; } // shadow below the course above

            bool sill = u > left - 0.05f && u < right + 0.05f && v > bottom - 0.045f && v <= bottom;
            bool lintel = u > left - 0.04f && u < right + 0.04f && v >= top && v < top + 0.05f;
            if (sill || lintel) return new Texel(Shade(trim, weather * 1.02f), 3.5f, 0f, 0.2f);

            if (u <= left || u >= right || v <= bottom || v >= top)
            {
                // Dirt washed down from the sills.
                if (v < bottom && u > left - 0.05f && u < right + 0.05f)
                {
                    float streak = Hash(x / 3, storey, seed + 5);
                    texel.Color = Shade(texel.Color, 1f - 0.22f * streak * Mathf.Clamp01(v / bottom));
                    if (v > bottom - 0.075f) texel.Color = Shade(texel.Color, 0.72f);
                }
                return texel;
            }

            float edge = Mathf.Min(Mathf.Min(u - left, right - u), Mathf.Min(v - bottom, top - v));
            bool bars = edge < 0.028f || Mathf.Abs(u - 0.5f) < 0.011f || Mathf.Abs(v - 0.655f) < 0.011f;
            float reveal = v > top - 0.07f ? 0.45f : u < left + 0.035f ? 0.7f : 1f; // shadow of the deep opening
            if (bars) return new Texel(Shade(frame, weather * Mathf.Max(0.6f, reveal)), -2.5f, 0f, 0.4f);
            return Pane((u - left) / (right - left), (v - bottom) / (top - bottom), column, storey, reveal, seed + 3, true);
        }

        /// <summary>Glass with curtains, blinds or lit rooms behind it.</summary>
        private static Texel Pane(float u, float v, int column, int storey, float shadow, int seed, bool curtains)
        {
            float room = Hash(column, storey, seed), kind = Hash(column, storey, seed + 1);
            // Sky reflection grows towards the top; a slanted streak breaks it up.
            float sky = 0.55f + v * 0.65f + (Mathf.Repeat(u * 0.7f + v * 0.5f + room, 1f) < 0.22f ? 0.25f : 0f);
            Color glass = new Color(0.115f * sky, 0.15f * sky, 0.185f * sky, 1f);
            float metallic = 0.12f, smoothness = 0.92f;
            if (curtains && kind < 0.34f && (u < 0.24f || u > 0.76f))
            {
                float fold = 0.8f + 0.2f * Mathf.Sin(u * 90f);
                glass = Shade(new Color(0.46f, 0.44f, 0.40f), fold);
                metallic = 0.05f;
                smoothness = 0.75f;
            }
            else if (kind > 0.70f && v > 1f - (kind - 0.70f) * 2.6f)
            {
                float slat = Mathf.Repeat(v * 16f, 1f) < 0.25f ? 0.72f : 1f;
                glass = Shade(new Color(0.42f, 0.42f, 0.40f), slat);
                metallic = 0.05f;
                smoothness = 0.7f;
            }
            else if (room > 0.985f)
            {
                glass = new Color(0.42f, 0.36f, 0.26f, 1f);
                metallic = 0f;
            }
            return new Texel(Shade(glass, shadow), -3.5f, metallic, smoothness);
        }

        /// <summary>Post-war office block: ribbon windows between precast spandrels.</summary>
        public static Texel Office(int x, int y, int size)
        {
            int cell = size / 8, half = cell / 2;
            float v = (y % cell + 0.5f) / cell, u = (x % half + 0.5f) / half;
            float weather = 0.94f + Hash(x, y, 91) * 0.04f + (Noise(x, y, 128, size, 92) - 0.5f) * 0.12f;
            if (v < 0.36f)
            {
                bool joint = x % cell < 2 || v < 0.02f;
                float streak = 1f - 0.12f * Hash(x / 4, y / cell, 93) * (1f - v / 0.36f);
                return new Texel(Shade(new Color(0.58f, 0.575f, 0.555f), weather * streak * (joint ? 0.6f : 1f)), joint ? 1.5f : 3f, 0f, 0.2f);
            }
            if (u < 0.07f || u > 0.96f) return new Texel(Shade(new Color(0.36f, 0.37f, 0.38f), weather), 1.5f, 0.5f, 0.5f);
            if (v < 0.39f || v > 0.975f) return new Texel(new Color(0.20f, 0.21f, 0.22f), -1f, 0.4f, 0.5f);
            return Pane(u, (v - 0.36f) / 0.64f, x / half, y / cell, v > 0.92f ? 0.5f : 1f, 94, false);
        }

        /// <summary>Curtain wall of coated glass: hardly any colour of its own, but a strong reflection. 16 x 8 panels; each one leans a little, which breaks up the reflection.</summary>
        public static Texel Glass(int x, int y, int size)
        {
            int panelX = size / 16, panelY = size / 8;
            float u = (x % panelX + 0.5f) / panelX, v = (y % panelY + 0.5f) / panelY;
            int column = x / panelX, storey = y / panelY;
            if (u < 0.05f || v < 0.025f) return new Texel(new Color(0.33f, 0.345f, 0.355f), 3f, 0.7f, 0.52f);
            float tone = 0.90f + Hash(column, storey, 101) * 0.16f + v * 0.12f;
            float tilt = (Hash(column, storey, 102) - 0.5f) * 5f * u + (Hash(column, storey, 103) - 0.5f) * 7f * v;
            if (v < 0.24f) return new Texel(Shade(new Color(0.31f, 0.35f, 0.375f), tone), tilt, 0.6f, 0.8f); // slab edge behind the glass
            if (Hash(column, storey, 104) > 0.975f) return new Texel(Shade(new Color(0.44f, 0.44f, 0.42f), tone), tilt, 0.35f, 0.85f);
            return new Texel(Shade(new Color(0.475f, 0.535f, 0.57f), tone), tilt, 0.8f, 0.93f);
        }

        // ------------------------------------------------------------------ shops

        private static readonly Color[] Signs =
        {
            new Color(0.55f, 0.08f, 0.07f), new Color(0.07f, 0.20f, 0.36f), new Color(0.08f, 0.26f, 0.15f), new Color(0.10f, 0.10f, 0.11f),
            new Color(0.70f, 0.50f, 0.10f), new Color(0.72f, 0.70f, 0.66f), new Color(0.35f, 0.15f, 0.28f), new Color(0.60f, 0.27f, 0.08f),
        };

        /// <summary>Street level, 16.8 m wide with four shops; the tile holds four storeys to choose from.</summary>
        public static Texel Shops(int x, int y, int size)
        {
            int cell = size / 4;
            float u = (x % cell + 0.5f) / cell, v = (y % cell + 0.5f) / cell;
            int shop = x / cell, row = y / cell;
            Color sign = Signs[(int)(Hash(shop, row, 201) * 7.99f)];
            float weather = 0.92f + Hash(x, y, 202) * 0.08f;

            if (v > 0.95f) return new Texel(Shade(new Color(0.60f, 0.57f, 0.51f), weather), 3f, 0f, 0.2f);
            if (u < 0.05f || u > 0.95f || v < 0.05f) return new Texel(Shade(new Color(0.42f, 0.40f, 0.37f), weather), 2f, 0f, 0.25f);
            if (v > 0.76f)
            {
                // Lettering: blocks of varying width in a contrasting tone.
                bool band = v > 0.81f && v < 0.90f && u > 0.2f && u < 0.8f;
                bool letter = band && Hash((int)(u * 34f), shop + row * 4, 203) > 0.32f && Mathf.Repeat(u * 34f, 1f) < 0.78f;
                float brightness = sign.r + sign.g + sign.b;
                Color text = brightness > 1f ? new Color(0.08f, 0.08f, 0.09f) : new Color(0.86f, 0.84f, 0.76f);
                return new Texel(letter ? text : Shade(sign, weather), 4f, 0f, 0.45f);
            }
            if (Hash(shop, row, 204) > 0.45f && v > 0.62f)
            {
                // Striped awning.
                bool stripe = Mathf.Repeat(u * 9f, 1f) < 0.5f;
                float slope = 0.75f + (v - 0.62f) * 2.2f;
                return new Texel(Shade(stripe ? sign : new Color(0.80f, 0.78f, 0.72f), weather * slope), 8f - (v - 0.62f) * 30f, 0f, 0.15f);
            }
            bool door = u > 0.42f && u < 0.60f;
            if (!door && v < 0.18f) return new Texel(Shade(sign, 0.7f * weather), 2f, 0f, 0.35f);
            bool profile = Mathf.Abs(u - 0.42f) < 0.012f || Mathf.Abs(u - 0.60f) < 0.012f || (!door && v < 0.20f) || Mathf.Abs(u - 0.24f) < 0.006f || Mathf.Abs(u - 0.78f) < 0.006f;
            if (profile) return new Texel(new Color(0.13f, 0.13f, 0.14f), 1f, 0.5f, 0.5f);
            // Display: warm light and goods behind the glass.
            float goods = Hash((int)(u * 26f), (int)(v * 9f) + shop * 31, row + 205);
            Color inside = Color.Lerp(new Color(0.10f, 0.10f, 0.11f), new Color(0.56f, 0.44f, 0.27f), goods * Mathf.Clamp01(1.2f - v) * (door ? 0.3f : 0.9f));
            return new Texel(inside, -2f, 0.1f, 0.88f);
        }

        // ------------------------------------------------------------------ jet
        // The hull repeats the tile about every 5.7 m.

        public static Texel JetSkin(int x, int y, int size)
        {
            // Two-tone grey camouflage with a crisp edge.
            float shape = Noise(x, y, size / 4, size, 301) * 0.65f + Noise(x, y, size / 8, size, 302) * 0.35f;
            Color paint = Color.Lerp(new Color(0.345f, 0.372f, 0.400f), new Color(0.445f, 0.470f, 0.492f), Mathf.Clamp01((shape - 0.49f) * 45f));
            float streak = Noise(x, y, 8, size, 303) * 0.35f + Noise(x, y / 8, 16, size, 304) * 0.65f;
            float tone = 0.90f + streak * 0.16f + (Hash(x, y, 305) - 0.5f) * 0.03f;

            // Irregular panels: rows of different length, each split at its own places.
            int row = 0, start = 0;
            while (row < 7 && y >= start + RowHeight(row, size)) { start += RowHeight(row, size); row++; }
            int height = row < 7 ? RowHeight(row, size) : size - start;
            int columns = 3 + (int)(Hash(row, 0, 306) * 4f);
            int width = size / columns;
            int column = Mathf.Min(columns - 1, x / width);
            int px = x - column * width, py = y - start;
            tone *= 0.955f + Hash(column, row, 307) * 0.09f;

            bool seam = px < 2 || py < 2;
            float edge = Mathf.Min(Mathf.Min(px, width - px), Mathf.Min(py, height - py));
            bool rivet = edge > 7f && edge < 11f && ((Mathf.Min(px, width - px) < 11 ? py : px) % 18) < 3;
            float dirt = Mathf.Clamp01(1f - edge / 16f) * 0.12f;

            // Access hatch in some panels.
            bool hatch = false;
            if (Hash(column, row, 308) > 0.82f && width > 90 && height > 90)
            {
                float hx = Mathf.Abs(px - width * 0.5f) - width * 0.16f, hy = Mathf.Abs(py - height * 0.5f) - height * 0.18f;
                float border = Mathf.Max(hx, hy);
                hatch = Mathf.Abs(border) < 1.2f;
                if (border < 0f) tone *= 0.93f;
            }

            if (seam || hatch) return new Texel(Shade(paint, 0.42f), -2f, 0.25f, 0.3f);
            if (rivet) return new Texel(Shade(paint, tone * 0.78f), 0.7f, 0.5f, 0.5f);
            return new Texel(Shade(paint, tone * (1f - dirt)), 0f, 0.28f, 0.50f + streak * 0.10f);
        }

        private static int RowHeight(int row, int size)
        {
            return (int)(size * (0.09f + Hash(row, 9, 309) * 0.06f));
        }

        // ------------------------------------------------------------------ water, meadow

        private static readonly string[] Glyphs =
        {
            // 5 x 7 dots per sign, top row first: "J", "W", "-", "0", "7".
            "00111 00010 00010 00010 00010 10010 01100",
            "10001 10001 10001 10101 10101 11011 10001",
            "00000 00000 00000 11111 00000 00000 00000",
            "01110 10001 10011 10101 11001 10001 01110",
            "11111 00001 00010 00100 01000 01000 01000",
        };

        /// <summary>
        /// Markings of the jet: emblem in the upper left quarter, code number right above the
        /// coloured fin stripes in the upper right one. Alpha 0 where the skin shows.
        /// </summary>
        public static Color JetMarkings(int x, int y, int size)
        {
            float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
            Color dark = new Color(0.13f, 0.145f, 0.16f, 0.92f), clear = new Color(0.13f, 0.145f, 0.16f, 0f);
            float worn = Noise(x, y, 6, size, 321) * 0.5f + Hash(x, y, 322) * 0.5f > 0.9f ? 0.4f : 1f;
            if (v < 0.5f) return clear;
            if (u < 0.5f)
            {
                // Ring with a stylised arrowhead.
                float px = (u - 0.25f) * 4.6f, py = (v - 0.75f) * 4.6f, d = Mathf.Sqrt(px * px + py * py);
                bool ring = d < 1f && d > 0.84f;
                float wing = 0.62f - Mathf.Abs(px) * 1.75f, notch = -0.12f - Mathf.Abs(px) * 0.75f;
                bool arrow = py < wing && py > notch - 0.28f && !(py < notch && Mathf.Abs(px) < 0.12f) && d < 0.78f;
                return Fade(dark, ring || arrow ? worn : 0f);
            }
            if (v < 0.75f)
            {
                float band = (v - 0.5f) * 4f;
                Color orange = new Color(0.70f, 0.24f, 0.07f, 0.95f);
                if (band > 0.12f && band < 0.62f) return Fade(orange, worn);
                return Fade(dark, band > 0.72f && band < 0.90f ? worn : 0f);
            }

            int[] text = { 0, 1, 2, 3, 4 };
            float across = (u - 0.52f) / 0.46f * text.Length, down = (0.96f - v) / 0.17f * 7f;
            int sign = (int)Mathf.Floor(across);
            if (sign < 0 || sign >= text.Length || down < 0f || down >= 7f) return clear;
            int column = (int)((across - sign) * 6f);
            bool ink = column < 5 && Glyphs[text[sign]][(int)down * 6 + column] == '1';
            return Fade(dark, ink ? worn : 0f);
        }

        private static Color Fade(Color c, float alpha)
        {
            return new Color(c.r, c.g, c.b, c.a * alpha);
        }

        public static Texel Water(int x, int y, int size)
        {
            float wave = Noise(x, y, 32, size, 401) * 2f + Noise(x, y, 16, size, 402) + Noise(x, y, 8, size, 403) * 0.5f;
            float tone = 0.88f + Noise(x, y, 64, size, 404) * 0.24f;
            return new Texel(Shade(new Color(0.05f, 0.14f, 0.175f), tone), wave * 2.2f, 0f, 0.92f);
        }

        /// <summary>Light that reaches the ground below scattered clouds (repeats).</summary>
        public static Color CloudShadow(int x, int y, int size)
        {
            float n = Noise(x, y, size / 4, size, 601) * 0.55f + Noise(x, y, size / 8, size, 602) * 0.28f + Noise(x, y, size / 16, size, 603) * 0.17f;
            float shade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n - 0.52f) / 0.13f));
            float light = 1f - shade * 0.62f;
            return new Color(light, light, light, light);
        }

        /// <summary>Foam behind a boat: two spreading arms and a churned middle, fading with distance (v = 1 at the boat).</summary>
        public static Color Wake(int x, int y, int size)
        {
            float u = Mathf.Abs((x + 0.5f) / size * 2f - 1f), v = (y + 0.5f) / size;
            float spread = Mathf.Lerp(0.85f, 0.16f, v);
            float arms = Mathf.Clamp01(1f - Mathf.Abs(u - spread) / Mathf.Lerp(0.16f, 0.07f, v));
            float middle = Mathf.Clamp01(1f - u / Mathf.Lerp(0.5f, 0.17f, v)) * v;
            float foam = Mathf.Max(arms * 0.7f, middle) * Mathf.Lerp(0.45f, 1.2f, Noise(x, y, 8, size, 611)) * Mathf.Clamp01(v * 1.6f) * Mathf.Clamp01((1f - v) * 12f);
            return new Color(0.86f, 0.93f, 0.96f, Mathf.Clamp01(foam * 0.8f));
        }

        /// <summary>Clay tiles in rows, weathered and slightly uneven.</summary>
        public static Texel RoofTiles(int x, int y, int size)
        {
            int row = size / 32, column = size / 32;
            int r = y / row, shifted = (x + (r % 2) * column / 2) % size, c = shifted / column;
            float across = (shifted % column + 0.5f) / column, along = (y % row + 0.5f) / row;
            float curve = Mathf.Sin(across * Mathf.PI);
            float tone = 0.78f + Hash(c, r, 621) * 0.30f + (Noise(x, y, size / 8, size, 622) - 0.5f) * 0.35f;
            tone *= Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(along * 4f)) * Mathf.Lerp(0.8f, 1f, curve);
            float moss = Mathf.Clamp01((Noise(x, y, size / 4, size, 623) - 0.62f) * 2.5f);
            Color clay = Color.Lerp(new Color(0.40f, 0.255f, 0.20f), new Color(0.27f, 0.255f, 0.20f), moss) * tone;
            clay.a = 1f;
            return new Texel { Color = clay, Height = curve * 0.8f + (1f - along) * 0.6f, Smoothness = 0.14f, Metallic = 0f };
        }

        /// <summary>Close-up of the ground, multiplied by two onto the landscape texture.</summary>
        public static Color GroundDetail(int x, int y, int size)
        {
            const float neutral = 0.735f; // 0.5 in linear space
            float clumps = (Noise(x, y, 64, size, 11) - 0.5f) * 0.10f + (Noise(x, y, 16, size, 13) - 0.5f) * 0.16f + (Noise(x, y, 4, size, 14) - 0.5f) * 0.14f;
            float tone = neutral + clumps + (Hash(x, y, 12) - 0.5f) * 0.09f;
            // Dry and lush tufts.
            float dry = (Noise(x, y, 32, size, 15) - 0.5f) * 0.10f;
            return new Color(tone + dry, tone, tone - Mathf.Abs(dry) * 0.6f, 1f);
        }

        // ------------------------------------------------------------------ trees
        // Atlas of four squares: broadleaf / conifer, below the side view, above the view from the top.

        private const int Blobs = 90;

        public static Color Foliage(int x, int y, int size)
        {
            int half = size / 2;
            bool conifer = x >= half, fromTop = y >= half;
            float u = (x % half + 0.5f) / half, v = (y % half + 0.5f) / half;
            float ragged = (Noise(x, y, 8, size, 501) - 0.5f) * 0.7f + (Noise(x, y, 4, size, 502) - 0.5f) * 0.8f;
            return conifer ? Conifer(u, v, fromTop, ragged) : Broadleaf(u, v, fromTop, ragged);
        }

        private static Color Broadleaf(float u, float v, bool fromTop, float ragged)
        {
            Color none = new Color(0.13f, 0.20f, 0.07f, 0f);
            float centerY = fromTop ? 0.5f : 0.61f, radiusY = fromTop ? 0.36f : 0.29f;
            float best = -10f, shade = 0f;
            for (int i = 0; i < Blobs; i++)
            {
                // Leaf clusters on the visible half of an ellipsoid.
                float angle = Hash(i, 1, 503) * Mathf.PI * 2f, distance = Mathf.Sqrt(Hash(i, 2, 503));
                float bx = Mathf.Cos(angle) * distance, by = Mathf.Sin(angle) * distance;
                float bz = Mathf.Sqrt(Mathf.Max(0f, 1f - distance * distance));
                float radius = 0.065f + Hash(i, 3, 503) * 0.055f;
                float dx = (u - 0.5f - bx * 0.36f) / radius, dy = (v - centerY - by * radiusY) / radius;
                float d = dx * dx + dy * dy + ragged * 0.75f;
                if (d > 1f) continue;
                float depth = bz + (1f - d) * 0.22f + Hash(i, 4, 503) * 0.3f;
                if (depth <= best) continue;
                best = depth;
                float light = fromTop ? 0.62f + bz * 0.30f + dy * 0.10f - dx * 0.10f : 0.60f + by * 0.26f + dy * 0.17f - dx * 0.07f;
                shade = light * (0.86f + Hash(i, 5, 503) * 0.28f) * (1f - Mathf.Clamp01(d - 0.55f) * 0.55f);
            }
            if (best > -10f)
            {
                float s = shade * (1f + ragged * 0.25f);
                return new Color(0.245f * s, 0.375f * s, 0.115f * s, 1f);
            }
            float trunk = 0.022f + Mathf.Max(0f, 0.08f - v) * 0.25f;
            if (!fromTop && v < 0.42f && Mathf.Abs(u - 0.5f) < trunk) return new Color(0.17f, 0.125f, 0.085f, 1f);
            return none;
        }

        private static Color Conifer(float u, float v, bool fromTop, float ragged)
        {
            Color none = new Color(0.06f, 0.11f, 0.055f, 0f);
            float dx = u - 0.5f, dy = v - 0.5f;
            float light;
            if (fromTop)
            {
                float radius = Mathf.Sqrt(dx * dx + dy * dy) / 0.44f, angle = Mathf.Atan2(dy, dx);
                float reach = 0.78f + 0.20f * Mathf.Sin(angle * 11f + radius * 5f) + ragged * 0.16f;
                if (radius > reach) return none;
                light = 0.62f + (1f - radius) * 0.5f + 0.16f * Mathf.Sin(radius * 26f + angle * 3f);
            }
            else
            {
                if (v < 0.07f) return Mathf.Abs(dx) < 0.018f ? new Color(0.15f, 0.11f, 0.08f, 1f) : none;
                float up = (v - 0.05f) / 0.94f;
                const float whorls = 11f;
                float saw = Mathf.Repeat(up * whorls, 1f); // 0 = tips of a branch layer, 1 = next layer above
                float lean = 1f + 0.12f * Mathf.Sin(up * whorls * 2.1f + (dx > 0f ? 1.7f : 0f));
                float reach = (1f - up) * 0.29f * (1f - saw * 0.45f) * lean + 0.008f;
                if (Mathf.Abs(dx) > reach * (1f + ragged * 0.40f)) return none;
                light = 0.62f + saw * 0.22f - dx * 0.55f + up * 0.24f;
                if (saw > 0.84f) light *= 0.66f; // shadow below the next layer
            }
            light *= 1f + ragged * 0.32f;
            return new Color(0.115f * light, 0.225f * light, 0.105f * light, 1f);
        }
    }
}
