using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>Repeating noise textures from which the atmosphere shader shapes its clouds.</summary>
    public static class CloudNoiseFactory
    {
        private const int VolumeSize = 64;
        private const int MapSize = 256;

        /// <summary>R = billowy base shape, G/B/A = cells of falling size.</summary>
        public static Texture3D CreateVolume(string path)
        {
            Color32[] pixels = new Color32[VolumeSize * VolumeSize * VolumeSize];
            Parallel.For(0, VolumeSize, z =>
            {
                for (int y = 0; y < VolumeSize; y++)
                {
                    for (int x = 0; x < VolumeSize; x++)
                    {
                        float a = x / (float)VolumeSize, b = y / (float)VolumeSize, c = z / (float)VolumeSize;
                        float smooth = Value(a, b, c, 4, 11) * 0.55f + Value(a, b, c, 8, 12) * 0.3f + Value(a, b, c, 16, 13) * 0.15f;
                        float large = Cells(a, b, c, 4, 21), medium = Cells(a, b, c, 8, 31), small = Cells(a, b, c, 16, 41);
                        float shape = (smooth - 0.25f) / 0.5f * 0.55f + large * 0.62f - 0.08f;
                        pixels[(z * VolumeSize + y) * VolumeSize + x] = Pack(shape, large, medium, small);
                    }
                }
            });
            Texture3D texture = new Texture3D(VolumeSize, VolumeSize, VolumeSize, TextureFormat.RGBA32, false)
            {
                name = "CloudNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return Replace(texture, path);
        }

        /// <summary>Seen from above: R = where clouds stand, G = how high they grow, B = fine strands.</summary>
        public static Texture2D CreateWeatherMap(string path)
        {
            Color32[] pixels = new Color32[MapSize * MapSize];
            Parallel.For(0, MapSize, y =>
            {
                for (int x = 0; x < MapSize; x++)
                {
                    float a = x / (float)MapSize, b = y / (float)MapSize;
                    float cover = Value(a, b, 0f, 5, 51) * 0.5f + Value(a, b, 0f, 11, 52) * 0.3f + Value(a, b, 0f, 23, 53) * 0.2f;
                    float height = Value(a, b, 0f, 7, 61) * 0.6f + Value(a, b, 0f, 15, 62) * 0.4f;
                    float strands = Value(a, b, 0f, 9, 71) * 0.4f + Value(a, b, 0f, 19, 72) * 0.3f + Value(a, b, 0f, 41, 73) * 0.2f + Value(a, b, 0f, 83, 74) * 0.1f;
                    pixels[y * MapSize + x] = Pack((cover - 0.27f) / 0.46f, (height - 0.2f) / 0.6f, (strands - 0.25f) / 0.5f, 1f);
                }
            });
            Texture2D texture = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false, true)
            {
                name = "CloudWeather", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return Replace(texture, path);
        }

        /// <summary>Keeps the asset's identity, so references survive a rebuild.</summary>
        private static T Replace<T>(T texture, string path) where T : Texture
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(texture, path);
                return texture;
            }
            EditorUtility.CopySerialized(texture, existing);
            Object.DestroyImmediate(texture);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static Color32 Pack(float r, float g, float b, float a)
        {
            return new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f), (byte)(Mathf.Clamp01(b) * 255f), (byte)(Mathf.Clamp01(a) * 255f));
        }

        private static float Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263 + z * 1274126177 + seed * 1442695041;
                n = (n ^ (int)((uint)n >> 13)) * 1103515245;
                n = (n ^ (int)((uint)n >> 16)) * 1540483477;
                return ((n ^ (int)((uint)n >> 15)) & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        private static float Value(float x, float y, float z, int cells, int seed)
        {
            x *= cells; y *= cells; z *= cells;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float fx = Fade(x - ix), fy = Fade(y - iy), fz = Fade(z - iz), sum = 0f;
            for (int k = 0; k < 2; k++)
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                        sum += Hash((ix + i) % cells, (iy + j) % cells, (iz + k) % cells, seed)
                             * (i == 1 ? fx : 1f - fx) * (j == 1 ? fy : 1f - fy) * (k == 1 ? fz : 1f - fz);
            return sum;
        }

        private static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        /// <summary>Round bumps: 1 at scattered points, falling off to the cell borders.</summary>
        private static float Cells(float x, float y, float z, int cells, int seed)
        {
            x *= cells; y *= cells; z *= cells;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float nearest = 9f;
            for (int k = -1; k <= 1; k++)
            {
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        int cx = (ix + i + cells) % cells, cy = (iy + j + cells) % cells, cz = (iz + k + cells) % cells;
                        float dx = ix + i + Hash(cx, cy, cz, seed) - x, dy = iy + j + Hash(cx, cy, cz, seed + 1) - y, dz = iz + k + Hash(cx, cy, cz, seed + 2) - z;
                        nearest = Mathf.Min(nearest, dx * dx + dy * dy + dz * dz);
                    }
                }
            }
            return 1f - Mathf.Min(1f, Mathf.Sqrt(nearest));
        }
    }
}
