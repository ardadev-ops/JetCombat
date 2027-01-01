using System.IO;
using JetWars.Ports.MaterialMaker;
using UnityEditor;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Paints broken concrete and baked earth out of Material Maker's nodes: two sizes of cells for the
    /// breaks, value noise for grain, scratches, and a normal map from the height. Repeats without a seam.
    /// </summary>
    public static class RubbleTextures
    {
        public const string ColourPath = "Assets/Art/Textures/T_Rubble.png", NormalPath = "Assets/Art/Textures/T_Rubble_Normal.png", MaskPath = "Assets/Art/Textures/T_Rubble_Mask.png";

        [MenuItem("JetWars/Paint Rubble Textures")]
        public static void Bake()
        {
            const int size = 512;
            Paint(size, out Vector3[] colour, out Vector3[] normal, out float[] smoothness);
            Color32[] a = new Color32[colour.Length], b = new Color32[colour.Length], c = new Color32[colour.Length];
            for (int i = 0; i < colour.Length; i++)
            {
                a[i] = new Color(colour[i].x, colour[i].y, colour[i].z);
                b[i] = new Color(normal[i].x, normal[i].y, normal[i].z);
                c[i] = new Color(0f, 0f, 0f, smoothness[i]);
            }
            Save(ColourPath, size, a);
            Save(NormalPath, size, b);
            Save(MaskPath, size, c);
            AssetDatabase.Refresh(); // the import settings come from the .meta files next to them
        }

        private static void Save(string path, int size, Color32[] pixels)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        /// <summary>Colours 0..1 row by row from below. Needs no editor, so it can run anywhere.</summary>
        public static void Paint(int size, out Vector3[] colour, out Vector3[] normal, out float[] smoothness)
        {
            int count = size * size;
            float[] height = new float[count];
            colour = new Vector3[count];
            smoothness = new float[count];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    Vector2 uv = new Vector2(x + 0.5f, y + 0.5f) / size;
                    // Noise bends the cells, or their edges would be ruler-straight.
                    Vector2 bend = new Vector2(TextureNodes.Perlin(uv, Vector2.one * 6f, 4, 0.55f, 0.13f), TextureNodes.Perlin(uv, Vector2.one * 6f, 4, 0.55f, 0.71f)) - Vector2.one * 0.5f;
                    Vector2 bent = uv + bend * 0.09f;
                    Vector4 large = TextureNodes.Voronoi(bent, Vector2.one * 4f, 0.9f, 0.37f), fine = TextureNodes.Voronoi(bent, Vector2.one * 15f, 1f, 0.52f);
                    float broad = TextureNodes.Perlin(uv, Vector2.one * 3f, 5, 0.6f, 0.44f), grain = TextureNodes.Perlin(uv, Vector2.one * 48f, 3, 0.65f, 0.29f);
                    float scratch = TextureNodes.Scratches(uv, 4, new Vector2(0.25f, 0.5f), 0.3f, 20f, 1f, new Vector2(0.3f, 0f));
                    // Every piece lies at its own height; the cracks between them are deep.
                    Vector2 cell = new Vector2(Mathf.Repeat(Mathf.Floor(large.x), 4f), Mathf.Repeat(Mathf.Floor(large.y), 4f));
                    float piece = TextureNodes.Rand(cell * 0.37f + Vector2.one * 0.11f);
                    // Cracks run out here and there, or it would look like paving.
                    float crack = (1f - Mathf.SmoothStep(0f, 1f, large.w / 0.05f)) * Mathf.Clamp01(broad * 2.6f - 0.75f), hair = 1f - Mathf.SmoothStep(0f, 1f, fine.w / 0.07f);
                    height[i] = 0.45f + piece * 0.22f + broad * 0.30f + grain * 0.10f - crack * 0.42f - hair * 0.09f * broad - scratch * 0.02f;

                    float light = 0.50f + piece * 0.16f + (broad - 0.5f) * 0.55f + (grain - 0.5f) * 0.28f + scratch * 0.045f;
                    light *= 1f - crack * 0.62f - hair * 0.16f;
                    // Some pieces are grey concrete, the rest is earth.
                    Vector3 tint = Vector3.Lerp(new Vector3(1.04f, 0.90f, 0.74f), new Vector3(0.97f, 0.96f, 0.93f), Mathf.Clamp01(piece * 2f - 0.6f));
                    colour[i] = new Vector3(Mathf.Clamp01(light * tint.x), Mathf.Clamp01(light * tint.y), Mathf.Clamp01(light * tint.z));
                    smoothness[i] = Mathf.Clamp01(0.10f + piece * 0.12f + (grain - 0.5f) * 0.12f - crack * 0.1f);
                }
            }
            normal = TextureNodes.NormalMap(height, size, 1.3f);
        }
    }
}
