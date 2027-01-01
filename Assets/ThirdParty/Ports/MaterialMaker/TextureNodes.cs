// C# port of texture nodes of Material Maker (MIT, Copyright 2018-present Rodolphe Suescun and contributors,
// https://github.com/RodZill4/material-maker): rand, perlin.mmg, voronoi2.mmg, scratches.mmg, normal_map.mmg.
// All of them repeat without a seam over 0..1.
// Voronoi: based on https://www.shadertoy.com/view/ldl3W8, MIT, Copyright 2013 Inigo Quilez.
using UnityEngine;

namespace JetWars.Ports.MaterialMaker
{
    public static class TextureNodes
    {
        public static float Rand(Vector2 x) => Fract(Mathf.Cos(Mod(x.x * 13.9898f + x.y * 8.141f, 3.14f)) * 43758.5f);

        public static Vector2 Rand2(Vector2 x)
        {
            float a = Mathf.Cos(Mod(x.x * 13.9898f + x.y * 8.141f, 3.14f)), b = Mathf.Cos(Mod(x.x * 3.4562f + x.y * 17.398f, 3.14f));
            return new Vector2(Fract(a * 43758.5f), Fract(b * 43758.5f));
        }

        /// <summary>"Value Noise"</summary>
        public static float Perlin(Vector2 uv, Vector2 size, int iterations, float persistence, float seed)
        {
            Vector2 seed2 = Rand2(new Vector2(seed, 1f - seed));
            float value = 0f, strength = 1f, sum = 0f;
            for (int i = 0; i < iterations; i++)
            {
                Vector2 p = Vector2.Scale(uv, size), xy = Floor(p), f = p - xy;
                float f0 = Rand(seed2 + Mod(xy, size)), f1 = Rand(seed2 + Mod(xy + Vector2.right, size));
                float f2 = Rand(seed2 + Mod(xy + Vector2.up, size)), f3 = Rand(seed2 + Mod(xy + Vector2.one, size));
                float tx = f.x * f.x * (3f - 2f * f.x), ty = f.y * f.y * (3f - 2f * f.y);
                value += strength * Mathf.Lerp(Mathf.Lerp(f0, f1, tx), Mathf.Lerp(f2, f3, tx), ty);
                sum += strength;
                size *= 2f;
                strength *= persistence;
            }
            return value / sum;
        }

        /// <summary>"Voronoi": middle of the cell (xy), distance to it (z) and to the border (w).</summary>
        public static Vector4 Voronoi(Vector2 uv, Vector2 size, float randomness, float seed)
        {
            Vector2 x = Vector2.Scale(uv, size), n = Floor(x), f = x - n, seed2 = Rand2(new Vector2(seed, 1f - seed));
            Vector2 nearest = Vector2.zero, offset = Vector2.zero, cell = Vector2.zero;
            float least = 8f;
            for (int j = -1; j <= 1; j++)
            {
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 g = new Vector2(i, j), c = g + randomness * Rand2(seed2 + Mod(n + g + size, size)), r = c - f;
                    if (r.sqrMagnitude >= least) continue;
                    least = r.sqrMagnitude;
                    nearest = c;
                    offset = r;
                    cell = g;
                }
            }
            least = 8f;
            for (int j = -2; j <= 2; j++)
            {
                for (int i = -2; i <= 2; i++)
                {
                    Vector2 g = cell + new Vector2(i, j), r = g + randomness * Rand2(seed2 + Mod(n + g + size, size)) - f, between = r - offset;
                    if (between.sqrMagnitude > 0.00001f) least = Mathf.Min(least, Vector2.Dot(0.5f * (offset + r), between.normalized));
                }
            }
            Vector2 middle = nearest + n;
            return new Vector4(middle.x, middle.y, (x - middle).magnitude, least);
        }

        /// <summary>"Scratches"</summary>
        public static float Scratches(Vector2 uv, int layers, Vector2 size, float waviness, float angle, float randomness, Vector2 seed)
        {
            float value = 0f;
            for (int i = 0; i < layers; i++)
            {
                seed = Rand2(seed);
                value = Mathf.Max(value, Scratch(Fract(uv + seed), size, waviness, angle / 360f, randomness, seed));
            }
            return value;
        }

        private static float Scratch(Vector2 uv, Vector2 size, float waviness, float angle, float randomness, Vector2 seed)
        {
            float subdivide = Mathf.Floor(1f / size.x), cut = size.x * subdivide;
            uv *= subdivide;
            Vector2 r1 = Rand2(Floor(uv) + seed), r2 = Rand2(r1);
            uv = Fract(uv);
            float border = 10f * Mathf.Min(Mathf.Min(uv.x, 1f - uv.x), Mathf.Min(uv.y, 1f - uv.y));
            uv = 2f * uv - Vector2.one;
            float a = 2f * Mathf.PI * (angle + (r1.x - 0.5f) * randomness), c = Mathf.Cos(a), s = Mathf.Sin(a);
            uv = new Vector2(c * uv.x + s * uv.y, s * uv.x - c * uv.y);
            uv.y += 2f * r1.y - 1f;
            uv.y += 0.5f * waviness * Mathf.Cos(2f * uv.x + 2f * Mathf.PI * r2.y);
            uv.x /= cut;
            uv.y /= subdivide * size.y;
            return border * (1f - uv.x * uv.x) * Mathf.Max(0f, 1f - 1000f * uv.y * uv.y);
        }

        /// <summary>"Normal map" (OpenGL) of a square height picture that repeats; colours 0..1.</summary>
        public static Vector3[] NormalMap(float[] height, int size, float amount)
        {
            Vector3[] result = new Vector3[height.Length];
            float At(int x, int y) => height[(y & size - 1) * size + (x & size - 1)];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Rows run upwards here and downwards there, which turns the sign of y.
                    float dx = At(x + 1, y - 1) + 2f * At(x + 1, y) + At(x + 1, y + 1) - At(x - 1, y - 1) - 2f * At(x - 1, y) - At(x - 1, y + 1);
                    float dy = At(x - 1, y + 1) + 2f * At(x, y + 1) + At(x + 1, y + 1) - At(x - 1, y - 1) - 2f * At(x, y - 1) - At(x + 1, y - 1);
                    Vector3 n = (new Vector3(-dx, -dy, 0f) * (amount * size / 128f) + Vector3.forward).normalized;
                    result[y * size + x] = n * 0.5f + Vector3.one * 0.5f;
                }
            }
            return result;
        }

        private static float Fract(float x) => x - Mathf.Floor(x);
        private static Vector2 Fract(Vector2 x) => x - Floor(x);
        private static Vector2 Floor(Vector2 x) => new Vector2(Mathf.Floor(x.x), Mathf.Floor(x.y));
        private static float Mod(float x, float y) => x - y * Mathf.Floor(x / y);
        private static Vector2 Mod(Vector2 x, Vector2 y) => new Vector2(Mod(x.x, y.x), Mod(x.y, y.y));
    }
}
