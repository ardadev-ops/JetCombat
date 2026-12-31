using System.IO;
using JetWars.Audio;
using JetWars.Cameras;
using JetWars.Combat;
using JetWars.Flight;
using JetWars.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Generates everything the flight prototype scene needs from code:
    /// materials, the placeholder jet prefab, the world and the FlightPrototype scene.
    /// Menu: JetWars > Build Flight Prototype Scene. Also callable from batchmode via
    /// -executeMethod JetWars.EditorTools.PrototypeSceneBuilder.Build
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/FlightPrototype.unity";
        private const string JetPrefabPath = "Assets/Prefabs/PlayerJet.prefab";
        private const string TargetPrefabPath = "Assets/Prefabs/PracticeTarget.prefab";
        private const float GroundHalfSize = 4500f;

        // Shared by fog and sky, and by ground and foothills, so both transitions stay seamless.
        private static readonly Color HazeColor = new Color(0.60f, 0.69f, 0.78f, 1f);
        private static readonly Color ValleyColor = new Color(0.34f, 0.39f, 0.25f, 1f);

        // Practice drones along the route from the spawn point (0, 650, -2500) heading +Z.
        // They all float well above the tallest landmark.
        private static readonly Vector3[] TargetPositions =
        {
            new Vector3(0f, 650f, -1900f),
            new Vector3(-55f, 705f, -1450f),
            new Vector3(70f, 760f, -950f),
            new Vector3(-85f, 625f, -420f),
            new Vector3(140f, 720f, 300f),
            new Vector3(-150f, 800f, 760f),
            new Vector3(60f, 660f, 1160f),
            new Vector3(-80f, 740f, 1760f),
            new Vector3(180f, 820f, 2200f),
            new Vector3(0f, 900f, 2800f),
            new Vector3(320f, 700f, -200f),
            new Vector3(-330f, 860f, 950f),
        };

        private static readonly Vector2[] GateCenters =
        {
            new Vector2(0f, -1400f),
            new Vector2(-180f, -500f),
            new Vector2(200f, 450f),
            new Vector2(0f, 1400f),
            new Vector2(260f, 2400f),
        };

        private sealed class Palette
        {
            public Material Ground;
            public Material Mountain;
            public Material Skybox;
            public Material Runway;
            public Material RunwayMark;
            public Material JetBody;
            public Material JetAccent;
            public Material JetCockpit;
            public Material JetEngine;
            public Material JetFlame;
            public Material Tracer;
            public Material BlockLight;
            public Material BlockDark;
            public Material BlockAccent;
            public Material Gate;
            public Material TargetBody;
            public Material TargetAccent;
            public Material TargetCore;
            public Material Glow;
            public Material Cloud;
        }

        [MenuItem("JetWars/Build Flight Prototype Scene")]
        public static void Build()
        {
            // Replacing the open scene is not allowed while the editor is in Play mode;
            // abort before touching anything so the project never ends up half-built.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[JetWars] Scene build skipped: stop Play mode first, then run JetWars > Build Flight Prototype Scene again.");
                EditorUtility.DisplayDialog(
                    "JetWars",
                    "Bitte zuerst den Play-Modus beenden und danach 'JetWars > Build Flight Prototype Scene' erneut ausfuehren.",
                    "OK");
                return;
            }

            EnsureFolder("Assets/Art");
            EnsureFolder("Assets/Art/Materials");
            EnsureFolder("Assets/Art/Meshes");
            EnsureFolder("Assets/Art/Textures");
            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/Scenes");

            Palette palette = CreatePalette();

            GameObject jetPrefab = BuildJetPrefab(palette);
            if (jetPrefab == null)
            {
                Debug.LogError("[JetWars] Failed to build jet prefab.");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureSceneLighting(palette);
            BuildEnvironment(palette);
            BuildCombatFx();
            BuildPracticeTargets(palette);
            GameObject jet = InstantiateJet(jetPrefab);
            BuildCamera(jet);
            BuildHud(jet);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[JetWars] Failed to save scene " + ScenePath);
                return;
            }

            if (File.Exists("Assets/Scenes/SampleScene.unity"))
            {
                AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
            }

            AssetDatabase.SaveAssets();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            AssetDatabase.Refresh();

            Debug.Log("[JetWars] Flight prototype scene built: " + ScenePath);
        }

        // ------------------------------------------------------------------ palette

        private static Palette CreatePalette()
        {
            Texture2D groundMacro = CreateOrUpdateTexture("T_GroundMacro.png", 1024, PaintGroundMacro, true);
            Texture2D groundDetail = CreateOrUpdateTexture("T_GroundGrid.png", 512, PaintGroundDetail);
            Texture2D mountain = CreateOrUpdateTexture("T_Mountain.png", 512, PaintMountain);
            Texture2D jetPanel = CreateOrUpdateTexture("T_JetPanel.png", 512, PaintJetPanel);
            Texture2D concrete = CreateOrUpdateTexture("T_BlockConcrete.png", 256, PaintConcrete);
            Texture2D glow = CreateOrUpdateTexture("T_Glow.png", 128, PaintGlow);
            Texture2D cloud = CreateOrUpdateTexture("T_Cloud.png", 256, PaintCloud, true);
            Texture2D flame = CreateOrUpdateTexture("T_Flame.png", 64, PaintFlame, true);

            // One landscape texture across the whole 9 km field, plus a tiling detail map:
            // 45 tiles -> 200 m per tile -> faint 25 m survey grid as speed and scale reference.
            Material ground = CreateLitMaterial("M_Ground", Color.white, 0f, 0.08f, null, groundMacro);
            ground.SetTexture("_DetailAlbedoMap", groundDetail);
            ground.SetTextureScale("_DetailAlbedoMap", new Vector2(45f, 45f));
            ground.SetFloat("_DetailAlbedoMapScale", 1f);
            ground.EnableKeyword("_DETAIL_MULX2");

            return new Palette
            {
                Ground = ground,
                Mountain = CreateLitMaterial("M_Mountain", Color.white, 0f, 0.08f, null, mountain),
                Skybox = CreateSkyboxMaterial(),
                Runway = CreateLitMaterial("M_Runway", new Color(0.055f, 0.06f, 0.065f), 0f, 0.22f, null, concrete, new Vector2(2f, 16f)),
                RunwayMark = CreateLitMaterial("M_RunwayMark", new Color(0.78f, 0.76f, 0.68f), 0f, 0.25f),
                JetBody = CreateLitMaterial("M_JetBody", Color.white, 0.68f, 0.62f, null, jetPanel),
                JetAccent = CreateLitMaterial("M_JetAccent", new Color(0.78f, 0.19f, 0.03f), 0.30f, 0.58f),
                JetCockpit = CreateLitMaterial("M_JetCockpit", new Color(0.02f, 0.045f, 0.07f), 0.45f, 0.96f),
                JetEngine = CreateLitMaterial("M_JetEngine", new Color(0.035f, 0.038f, 0.045f), 0.85f, 0.55f),
                JetFlame = CreateParticleMaterial("M_JetFlame", flame, new Color(0.40f, 0.17f, 0.04f, 1f)),
                // HDR colour so the tracer glows through the bloom pass.
                Tracer = CreateUnlitMaterial("M_Tracer", new Color(6f, 2.6f, 0.55f, 1f)),
                BlockLight = CreateLitMaterial("M_BlockLight", new Color(0.55f, 0.57f, 0.58f), 0f, 0.14f, null, concrete, new Vector2(2f, 2f)),
                BlockDark = CreateLitMaterial("M_BlockDark", new Color(0.32f, 0.34f, 0.36f), 0f, 0.14f, null, concrete, new Vector2(2f, 2f)),
                BlockAccent = CreateLitMaterial("M_BlockAccent", new Color(0.62f, 0.16f, 0.03f), 0f, 0.20f, null, concrete, new Vector2(2f, 2f)),
                Gate = CreateLitMaterial("M_Gate", new Color(0.72f, 0.58f, 0.08f), 0.1f, 0.35f, null, concrete, new Vector2(1f, 4f)),
                // Target materials keep the emission keyword enabled so the hit flash can drive
                // _EmissionColor through a MaterialPropertyBlock. The idle value must not be pure
                // black: URP flags black emission as unused and strips the keyword again.
                TargetBody = CreateLitMaterial("M_TargetBody", new Color(0.15f, 0.16f, 0.18f), 0.5f, 0.6f, IdleEmission),
                TargetAccent = CreateLitMaterial("M_TargetAccent", new Color(0.62f, 0.13f, 0.03f), 0.25f, 0.5f, IdleEmission),
                TargetCore = CreateLitMaterial("M_TargetCore", new Color(0.12f, 0.03f, 0.01f), 0f, 0.3f, new Color(2.2f, 0.5f, 0.08f)),
                Glow = CreateParticleMaterial("M_Glow", glow, new Color(0.9f, 0.38f, 0.10f, 1f)),
                Cloud = CreateParticleMaterial("M_Cloud", cloud, Color.white),
            };
        }

        /// <summary>Invisible, but not black, so URP keeps the emission keyword.</summary>
        private static readonly Color IdleEmission = new Color(0.004f, 0.004f, 0.004f, 1f);

        private static Material CreateSkyboxMaterial()
        {
            const string path = "Assets/Art/Materials/M_Skybox.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Skybox/Procedural");
                if (shader == null)
                {
                    Debug.LogError("[JetWars] Skybox/Procedural shader not found.");
                    return null;
                }
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetFloat("_SunSize", 0.035f);
            material.SetFloat("_SunSizeConvergence", 6f);
            material.SetFloat("_AtmosphereThickness", 0.85f);
            material.SetFloat("_Exposure", 1.15f);
            material.SetColor("_SkyTint", new Color(0.46f, 0.50f, 0.56f));
            // Same tone as the fog so the horizon has no hard seam.
            material.SetColor("_GroundColor", HazeColor);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateLitMaterial(string name, Color baseColor, float metallic, float smoothness,
            Color? emission = null, Texture2D baseMap = null, Vector2? tiling = null)
        {
            string path = "Assets/Art/Materials/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    Debug.LogError("[JetWars] URP/Lit shader not found.");
                    return null;
                }
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);

            if (baseMap != null)
            {
                material.SetTexture("_BaseMap", baseMap);
                material.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            }

            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                // Since Unity 6.7 URP derives the _EMISSION keyword from RealtimeDirectEmission;
                // without that flag the keyword is removed on the next material validation.
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission
                                                 | MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateUnlitMaterial(string name, Color baseColor)
        {
            string path = "Assets/Art/Materials/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                {
                    Debug.LogError("[JetWars] URP/Unlit shader not found.");
                    return null;
                }
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", baseColor);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateParticleMaterial(string name, Texture2D texture, Color tint)
        {
            string path = "Assets/Art/Materials/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (name == "M_Cloud") shader = Shader.Find("JetWars/CloudPuff");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                Debug.LogError("[JetWars] Particle shader not found for " + name + ".");
                return null;
            }

            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                // Switch in place so existing references to the asset stay valid.
                material.shader = shader;
                material.renderQueue = -1;
            }

            material.mainTexture = texture;
            if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", tint);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            EditorUtility.SetDirty(material);
            return material;
        }

        private delegate Color PaintPixel(int x, int y, int size);

        private static Texture2D CreateOrUpdateTexture(string fileName, int size, PaintPixel paint, bool clamp = false)
        {
            string path = "Assets/Art/Textures/" + fileName;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = paint(x, y, size);
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = Mathf.Max(512, size);
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float Hash01(int x, int y, int seed)
        {
            int n = x * 374761393 + y * 668265263 + seed * 2147483647;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7fffffff) / (float)0x7fffffff;
        }

        private static float SmoothNoise(int x, int y, int scale, int seed)
        {
            float fx = x / (float)scale;
            float fy = y / (float)scale;
            int ix = Mathf.FloorToInt(fx);
            int iy = Mathf.FloorToInt(fy);
            float tx = fx - ix;
            float ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Mathf.Lerp(Hash01(ix, iy, seed), Hash01(ix + 1, iy, seed), tx);
            float b = Mathf.Lerp(Hash01(ix, iy + 1, seed), Hash01(ix + 1, iy + 1, seed), tx);
            return Mathf.Lerp(a, b, ty);
        }

        /// <summary>SmoothNoise that repeats seamlessly after <paramref name="size"/> pixels.</summary>
        private static float TileNoise(int x, int y, int scale, int size, int seed)
        {
            int period = size / scale;
            float fx = x / (float)scale;
            float fy = y / (float)scale;
            int ix = Mathf.FloorToInt(fx);
            int iy = Mathf.FloorToInt(fy);
            float tx = Mathf.SmoothStep(0f, 1f, fx - ix);
            float ty = Mathf.SmoothStep(0f, 1f, fy - iy);
            int x0 = ix % period, x1 = (ix + 1) % period;
            int y0 = iy % period, y1 = (iy + 1) % period;
            return Mathf.Lerp(
                Mathf.Lerp(Hash01(x0, y0, seed), Hash01(x1, y0, seed), tx),
                Mathf.Lerp(Hash01(x0, y1, seed), Hash01(x1, y1, seed), tx), ty);
        }

        /// <summary>Landscape seen from the air: grassland, dry earth and rectangular fields.</summary>
        private static Color PaintGroundMacro(int x, int y, int size)
        {
            float broad = SmoothNoise(x, y, 128, 51) * 0.6f + SmoothNoise(x, y, 48, 52) * 0.3f + SmoothNoise(x, y, 12, 53) * 0.1f;
            Color c = Color.Lerp(ValleyColor, new Color(0.46f, 0.41f, 0.29f), Mathf.SmoothStep(0f, 1f, (broad - 0.42f) * 3.2f));

            // Farmland: offset rows of rectangular plots, only where the broad noise allows it.
            int row = y / 15;
            int column = (x + (int)(Hash01(row, 0, 54) * 60f)) / (18 + (int)(Hash01(row, 1, 54) * 14f));
            float farmland = Mathf.SmoothStep(0f, 1f, (SmoothNoise(x, y, 160, 55) - 0.45f) * 5f);
            float plot = Hash01(column, row, 56);
            Color field = plot < 0.4f ? new Color(0.31f, 0.37f, 0.22f)
                        : plot < 0.7f ? new Color(0.44f, 0.42f, 0.27f)
                        : new Color(0.36f, 0.34f, 0.24f);
            c = Color.Lerp(c, field, farmland * 0.6f);

            float grain = 0.95f + Hash01(x, y, 57) * 0.1f;
            c = new Color(c.r * grain, c.g * grain, c.b * grain, 1f);

            // Blend into the mountain foothills along the outer edge.
            int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
            return Color.Lerp(ValleyColor, c, Mathf.Clamp01(edge / (size * 0.06f)));
        }

        /// <summary>Tiling detail for the ground. NeutralDetail leaves the landscape colour unchanged.</summary>
        private static Color PaintGroundDetail(int x, int y, int size)
        {
            // 0.5 in linear space: the detail map is multiplied by two in the shader.
            const float NeutralDetail = 0.735f;
            float tone = NeutralDetail
                + (TileNoise(x, y, 64, size, 11) - 0.5f) * 0.04f
                + (TileNoise(x, y, 16, size, 13) - 0.5f) * 0.06f
                + (Hash01(x, y, 12) - 0.5f) * 0.05f;
            if (x % 64 == 0 || y % 64 == 0) tone += 0.09f;
            return new Color(tone, tone, tone, 1f);
        }

        /// <summary>Height gradient for the backdrop: valley, forest, rock and snow from bottom to top.</summary>
        private static Color PaintMountain(int x, int y, int size)
        {
            float jitter = (TileNoise(x, y, 64, size, 61) - 0.5f) * 0.16f + (TileNoise(x, y, 16, size, 62) - 0.5f) * 0.08f;
            float h = y / (float)size;
            float height = h + jitter * Mathf.Clamp01(h * 8f);
            Color c = Color.Lerp(ValleyColor, new Color(0.19f, 0.25f, 0.17f), Mathf.InverseLerp(0.03f, 0.14f, height));
            c = Color.Lerp(c, new Color(0.37f, 0.35f, 0.33f), Mathf.InverseLerp(0.26f, 0.40f, height));
            return Color.Lerp(c, new Color(0.88f, 0.90f, 0.93f), Mathf.InverseLerp(0.60f, 0.70f, height));
        }

        private static Color PaintJetPanel(int x, int y, int size)
        {
            float brushed = Hash01(x, y, 21);
            float streak = SmoothNoise(x / 4, y, 32, 22);
            float tone = 0.85f + streak * 0.24f + (brushed - 0.5f) * 0.08f;
            Color c = new Color(0.23f * tone, 0.26f * tone, 0.30f * tone, 1f);

            bool panelSeam = (x % 64 == 0) || (y % 64 == 0);
            bool panelHighlight = (x % 64 == 2) || (y % 64 == 2);
            if (panelSeam) c = new Color(0.07f, 0.08f, 0.10f, 1f);
            else if (panelHighlight) c = new Color(0.33f * tone, 0.37f * tone, 0.41f * tone, 1f);

            // Rivets along the panel seams.
            bool rivet = ((x % 64 == 6 || x % 64 == 58) && y % 16 == 8)
                      || ((y % 64 == 6 || y % 64 == 58) && x % 16 == 8);
            if (rivet) c = new Color(0.45f, 0.48f, 0.52f, 1f);

            // Orange squadron band + stencil notches.
            if (y >= 244 && y <= 256 && x % 64 > 8) c = new Color(0.76f, 0.19f, 0.035f, 1f);

            return c;
        }

        private static Color PaintConcrete(int x, int y, int size)
        {
            float stain = SmoothNoise(x, y, 32, 31);
            float grain = Hash01(x, y, 32);
            float tone = 0.78f + stain * 0.28f + (grain - 0.5f) * 0.09f;
            Color c = new Color(0.56f * tone, 0.57f * tone, 0.56f * tone, 1f);
            if (y % 64 == 0 || (x + 64) % 128 == 0) c = new Color(0.34f * tone, 0.35f * tone, 0.35f * tone, 1f);
            if (y % 64 == 2) c = new Color(0.66f * tone, 0.67f * tone, 0.66f * tone, 1f);
            return c;
        }

        private static Color PaintGlow(int x, int y, int size)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(Mathf.Exp(-d * d * 7f) * (1f - d));
            return new Color(1f, 1f, 1f, a);
        }

        /// <summary>White puff with a noisy rim. The noise never reaches the texture border.</summary>
        private static Color PaintCloud(int x, int y, int size)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float noise = SmoothNoise(x, y, size / 5, 41) * 0.6f + SmoothNoise(x, y, size / 12, 42) * 0.3f + SmoothNoise(x, y, size / 28, 43) * 0.1f;
            float a = Mathf.SmoothStep(0f, 1f, (1f - d - noise * 0.45f) * 1.7f);
            return new Color(1f, 1f, 1f, a);
        }

        /// <summary>Exhaust plume along v: bright at the nozzle (0), fading out at the tip (1).</summary>
        private static Color PaintFlame(int x, int y, int size)
        {
            float v = (y + 0.5f) / size;
            float a = Mathf.Pow(1f - v, 1.6f);
            return new Color(1f, 1f, 1f, a);
        }

        // ------------------------------------------------------------------ scene setup

        private static void ConfigureSceneLighting(Palette palette)
        {
            RenderSettings.skybox = palette.Skybox;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            // Long, soft haze: landmarks stay readable, the mountains fade into the horizon.
            RenderSettings.fogStartDistance = 2500f;
            RenderSettings.fogEndDistance = 21000f;
            RenderSettings.fogColor = HazeColor;
        }

        private static void BuildEnvironment(Palette palette)
        {
            // Sun
            GameObject sunGo = new GameObject("Sun");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.8f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = sun;

            // Post processing (bloom, tonemapping, ...) from the template profile
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (profile != null)
            {
                ConfigureColorGrading(profile);
                GameObject volumeGo = new GameObject("Global Volume");
                Volume volume = volumeGo.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 1f;
                volume.sharedProfile = profile;
            }

            // Ground
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(900f, 1f, 900f);
            ground.GetComponent<Renderer>().sharedMaterial = palette.Ground;
            ground.isStatic = true;

            BuildMountains(palette);
            BuildRunway(palette);
            BuildLandmarks(palette);
            BuildGates(palette);
            BuildClouds(palette);
        }

        /// <summary>Brighter, clearer picture so targets stand out against ground and sky.</summary>
        private static void ConfigureColorGrading(VolumeProfile profile)
        {
            if (!profile.TryGet(out ColorAdjustments grading))
            {
                grading = profile.Add<ColorAdjustments>();
                grading.name = nameof(ColorAdjustments);
                AssetDatabase.AddObjectToAsset(grading, profile);
            }
            grading.postExposure.Override(0.35f);
            grading.contrast.Override(12f);
            grading.saturation.Override(14f);
            EditorUtility.SetDirty(grading);

            if (profile.TryGet(out Vignette vignette))
            {
                vignette.intensity.Override(0.1f);
                EditorUtility.SetDirty(vignette);
            }
            EditorUtility.SetDirty(profile);
        }

        private static void BuildMountains(Palette palette)
        {
            // Pure backdrop outside the respawn boundary: no collider, no shadows.
            GameObject mountains = new GameObject("Mountains");
            mountains.AddComponent<MeshFilter>().sharedMesh =
                ReplaceMeshAsset("Assets/Art/Meshes/SM_Mountains.asset", WorldMeshFactory.CreateMountainMesh(GroundHalfSize));
            MeshRenderer renderer = mountains.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = palette.Mountain;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            mountains.isStatic = true;
        }

        private static void BuildRunway(Palette palette)
        {
            // A long asphalt strip under the spawn corridor gives speed and scale reference.
            GameObject runway = new GameObject("Runway");
            const float length = 4400f;
            const float width = 64f;
            const float y = 0.6f;

            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = "Asphalt";
            strip.transform.SetParent(runway.transform, false);
            strip.transform.localPosition = new Vector3(0f, y * 0.5f, 0f);
            strip.transform.localScale = new Vector3(width, y, length);
            strip.GetComponent<Renderer>().sharedMaterial = palette.Runway;
            strip.isStatic = true;

            for (int z = (int)(-length * 0.5f + 160f); z < length * 0.5f - 120f; z += 140)
            {
                GameObject dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dash.name = "Centerline";
                dash.transform.SetParent(runway.transform, false);
                dash.transform.localPosition = new Vector3(0f, y + 0.25f, z);
                dash.transform.localScale = new Vector3(1.8f, 0.06f, 56f);
                dash.GetComponent<Renderer>().sharedMaterial = palette.RunwayMark;
                dash.isStatic = true;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bar.name = "Threshold";
                    bar.transform.SetParent(runway.transform, false);
                    bar.transform.localPosition = new Vector3(side * (8f + i * 6.5f), y + 0.25f, -length * 0.5f + 45f);
                    bar.transform.localScale = new Vector3(3.2f, 0.06f, 40f);
                    bar.GetComponent<Renderer>().sharedMaterial = palette.RunwayMark;
                    bar.isStatic = true;
                }
            }
        }

        private static void BuildClouds(Palette palette)
        {
            GameObject clouds = new GameObject("Clouds");
            clouds.AddComponent<MeshFilter>().sharedMesh =
                ReplaceMeshAsset("Assets/Art/Meshes/SM_Clouds.asset", WorldMeshFactory.CreateCloudMesh());
            MeshRenderer renderer = clouds.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = palette.Cloud;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void BuildLandmarks(Palette palette)
        {
            GameObject landmarks = new GameObject("Landmarks");
            System.Random rng = new System.Random(20261230);
            int placed = 0;
            int attempts = 0;

            while (placed < 110 && attempts < 800)
            {
                attempts++;
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 250f + Mathf.Sqrt((float)rng.NextDouble()) * 3900f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;

                // Keep the spawn corridor free.
                if (Mathf.Abs(x) < 260f && z > -2900f && z < 300f) continue;

                // Keep the gate approach free.
                if (IsNearGate(x, z, 170f, 130f)) continue;

                float height = 30f + Mathf.Pow((float)rng.NextDouble(), 2.2f) * 320f;
                float width = 28f + (float)rng.NextDouble() * 80f;
                float depth = 28f + (float)rng.NextDouble() * 80f;

                GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = "Block_" + placed.ToString("000");
                block.transform.SetParent(landmarks.transform, false);
                block.transform.position = new Vector3(x, height * 0.5f, z);
                block.transform.localScale = new Vector3(width, height, depth);

                Material mat;
                if (placed % 7 == 0) mat = palette.BlockAccent;
                else mat = (placed % 2 == 0) ? palette.BlockLight : palette.BlockDark;
                block.GetComponent<Renderer>().sharedMaterial = mat;
                block.isStatic = true;
                placed++;
            }
        }

        private static void BuildGates(Palette palette)
        {
            GameObject gates = new GameObject("Gates");
            const float halfSpacing = 120f;
            const float pylonWidth = 14f;
            const float pylonHeight = 420f;

            for (int i = 0; i < GateCenters.Length; i++)
            {
                Vector2 center = GateCenters[i];
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject pylon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pylon.name = "Gate_" + i + (side < 0 ? "_L" : "_R");
                    pylon.transform.SetParent(gates.transform, false);
                    pylon.transform.position = new Vector3(center.x + side * halfSpacing, pylonHeight * 0.5f, center.y);
                    pylon.transform.localScale = new Vector3(pylonWidth, pylonHeight, pylonWidth);
                    pylon.GetComponent<Renderer>().sharedMaterial = palette.Gate;
                    pylon.isStatic = true;
                }
            }
        }

        private static bool IsNearGate(float x, float z, float halfX, float halfZ)
        {
            for (int i = 0; i < GateCenters.Length; i++)
            {
                if (Mathf.Abs(x - GateCenters[i].x) < halfX && Mathf.Abs(z - GateCenters[i].y) < halfZ) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ jet prefab

        private static Mesh ReplaceMeshAsset(string path, Mesh mesh)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);

            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static GameObject BuildJetPrefab(Palette palette)
        {
            GameObject root = new GameObject("PlayerJet");

            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            // One procedural low-poly fighter hull with four material slots:
            // paneled metal, red trim, glossy canopy and dark engine/inlets.
            GameObject hullGo = new GameObject("Hull");
            hullGo.transform.SetParent(visual, false);
            MeshFilter filter = hullGo.AddComponent<MeshFilter>();
            filter.sharedMesh = ReplaceMeshAsset("Assets/Art/Meshes/SM_PlayerJet.asset", JetMeshFactory.CreateJetMesh());
            MeshRenderer hullRenderer = hullGo.AddComponent<MeshRenderer>();
            hullRenderer.sharedMaterials = new[] { palette.JetBody, palette.JetAccent, palette.JetCockpit, palette.JetEngine };
            hullRenderer.shadowCastingMode = ShadowCastingMode.On;
            hullRenderer.receiveShadows = true;

            // Twin exhaust nozzles, cannon barrels and afterburner flames.
            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "Left" : "Right";
                float x = side * 0.55f;
                CreatePrimitivePart(visual, "Nozzle" + suffix, PrimitiveType.Cylinder,
                    new Vector3(x, 0.02f, -6.32f), new Vector3(90f, 0f, 0f),
                    new Vector3(0.74f, 0.6f, 0.74f), palette.JetEngine);
                CreatePrimitivePart(visual, "Cannon" + suffix, PrimitiveType.Cylinder,
                    new Vector3(side * 0.85f, -0.15f, 3.05f), new Vector3(90f, 0f, 0f),
                    new Vector3(0.14f, 0.95f, 0.14f), palette.JetEngine);
            }

            Mesh flameMesh = ReplaceMeshAsset("Assets/Art/Meshes/SM_JetFlame.asset", JetMeshFactory.CreateFlameMesh());
            Transform flameLeft = CreateFlamePivot(visual, "FlamePivotLeft", new Vector3(-0.55f, 0.02f, -6.78f), flameMesh, palette.JetFlame);
            Transform flameRight = CreateFlamePivot(visual, "FlamePivotRight", new Vector3(0.55f, 0.02f, -6.78f), flameMesh, palette.JetFlame);
            Transform glowLeft = CreateGlowQuad(visual, "ExhaustGlowLeft", new Vector3(-0.55f, 0.02f, -6.8f), palette.Glow);
            Transform glowRight = CreateGlowQuad(visual, "ExhaustGlowRight", new Vector3(0.55f, 0.02f, -6.8f), palette.Glow);

            Light lightLeft = CreateEngineLight(visual, "EngineLightLeft", new Vector3(-0.55f, 0.02f, -7.1f));
            Light lightRight = CreateEngineLight(visual, "EngineLightRight", new Vector3(0.55f, 0.02f, -7.1f));

            // Cannon muzzles on both sides of the forward fuselage.
            Transform muzzleLeft = CreateMuzzle(visual, "MuzzleLeft", new Vector3(-0.85f, -0.15f, 3.6f));
            Transform muzzleRight = CreateMuzzle(visual, "MuzzleRight", new Vector3(0.85f, -0.15f, 3.6f));

            // Components.
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 9000f;
            rb.useGravity = false;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.None;

            JetInputReader input = root.AddComponent<JetInputReader>();
            JetFlightModel flight = root.AddComponent<JetFlightModel>();
            JetRespawn respawn = root.AddComponent<JetRespawn>();
            JetVisual jetVisual = root.AddComponent<JetVisual>();
            JetGun gun = root.AddComponent<JetGun>();
            JetAudio audio = root.AddComponent<JetAudio>();

            SetObjectReference(flight, "input", input);
            SetObjectReference(jetVisual, "flight", flight);
            SetObjectReferenceArray(jetVisual, "flamePivots", new Object[] { flameLeft, flameRight });
            SetObjectReferenceArray(jetVisual, "glowQuads", new Object[] { glowLeft, glowRight });
            SetObjectReferenceArray(jetVisual, "engineLights", new Object[] { lightLeft, lightRight });
            SetObjectReference(audio, "flight", flight);
            SetObjectReference(audio, "input", input);
            SetObjectReference(gun, "input", input);
            SetObjectReference(gun, "flight", flight);
            SetObjectReferenceArray(gun, "muzzles", new Object[] { muzzleLeft, muzzleRight });
            SetObjectReference(gun, "tracerMaterial", palette.Tracer);
            SetObjectReference(respawn, "flight", flight);
            SetObjectReference(respawn, "input", input);
            SetFloat(respawn, "spawnSpeed", 230f);
            SetFloat(respawn, "minAltitude", 2f);
            SetFloat(respawn, "maxAltitude", 3500f);
            SetFloat(respawn, "worldHalfExtent", GroundHalfSize - 100f);

            bool success;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, JetPrefabPath, out success);
            Object.DestroyImmediate(root);

            if (!success || prefab == null)
            {
                Debug.LogError("[JetWars] Failed to save prefab " + JetPrefabPath);
                return null;
            }
            return prefab;
        }

        private static Transform CreateFlamePivot(Transform parent, string name, Vector3 localPosition, Mesh flameMesh, Material flameMaterial)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPosition;
            pivot.localScale = new Vector3(1f, 1f, 0.4f);

            GameObject flame = new GameObject("FlameMesh");
            flame.transform.SetParent(pivot, false);
            flame.AddComponent<MeshFilter>().sharedMesh = flameMesh;
            MeshRenderer renderer = flame.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = flameMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return pivot;
        }

        private static Transform CreateGlowQuad(Transform parent, string name, Vector3 localPosition, Material glowMaterial)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPosition;
            quad.transform.localScale = Vector3.one * 1.6f;
            Renderer renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = glowMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return quad.transform;
        }

        private static Light CreateEngineLight(Transform parent, string name, Vector3 localPosition)
        {
            GameObject lightGo = new GameObject(name);
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.localPosition = localPosition;
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.58f, 0.22f);
            light.range = 34f;
            light.intensity = 2f;
            light.shadows = LightShadows.None;
            return light;
        }

        private static Transform CreateMuzzle(Transform parent, string name, Vector3 localPosition)
        {
            Transform muzzle = new GameObject(name).transform;
            muzzle.SetParent(parent, false);
            muzzle.localPosition = localPosition;
            return muzzle;
        }

        private static GameObject CreatePrimitivePart(Transform parent, string name, PrimitiveType type, Vector3 localPosition,
            Vector3 localEuler, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localEulerAngles = localEuler;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        // ------------------------------------------------------------------ scene objects

        private static GameObject InstantiateJet(GameObject jetPrefab)
        {
            GameObject jet = (GameObject)PrefabUtility.InstantiatePrefab(jetPrefab);
            jet.name = "PlayerJet";
            jet.transform.SetPositionAndRotation(new Vector3(0f, 650f, -2500f), Quaternion.identity);
            return jet;
        }

        private static void BuildCamera(GameObject jet)
        {
            GameObject camGo = new GameObject("ChaseCamera");
            camGo.tag = "MainCamera";

            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 1f; // depth precision: keeps the runway from flickering at range
            cam.farClipPlane = 40000f;
            cam.allowHDR = true;
            cam.allowMSAA = true;

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            camGo.AddComponent<AudioListener>();

            ChaseCamera chase = camGo.AddComponent<ChaseCamera>();
            SetObjectReference(chase, "target", jet.transform);
            SetObjectReference(chase, "targetBody", jet.GetComponent<Rigidbody>());
            chase.SnapToTarget();
        }

        private static void BuildHud(GameObject jet)
        {
            GameObject hudGo = new GameObject("FlightHud");
            FlightHud hud = hudGo.AddComponent<FlightHud>();
            SetObjectReference(hud, "flight", jet.GetComponent<JetFlightModel>());
            SetObjectReference(hud, "input", jet.GetComponent<JetInputReader>());
            SetObjectReference(hud, "gun", jet.GetComponent<JetGun>());
        }

        // ------------------------------------------------------------------ combat range

        private static void BuildCombatFx()
        {
            GameObject fxGo = new GameObject("CombatFx");
            fxGo.AddComponent<CombatFx>();
        }

        private static void BuildPracticeTargets(Palette palette)
        {
            GameObject prefab = BuildTargetPrefab(palette);
            if (prefab == null)
            {
                Debug.LogError("[JetWars] Failed to build practice target prefab.");
                return;
            }

            GameObject root = new GameObject("PracticeTargets");
            Vector3 spawn = new Vector3(0f, 650f, -2500f);

            for (int i = 0; i < TargetPositions.Length; i++)
            {
                Vector3 position = TargetPositions[i];
                Vector3 toSpawn = spawn - position;
                toSpawn.y = 0f;
                Quaternion rotation = toSpawn.sqrMagnitude > 1f ? Quaternion.LookRotation(toSpawn.normalized, Vector3.up) : Quaternion.identity;

                GameObject target = (GameObject)Object.Instantiate(prefab, position, rotation);
                target.name = "PracticeTarget_" + i.ToString("00");
                target.transform.SetParent(root.transform, true);
            }
        }

        private static GameObject BuildTargetPrefab(Palette palette)
        {
            GameObject root = new GameObject("PracticeTarget");

            // Two colliders so the whole silhouette (hull + wings) counts as a hit.
            SphereCollider hull = root.AddComponent<SphereCollider>();
            hull.center = new Vector3(0f, 0f, 0.2f);
            hull.radius = 3.2f;
            BoxCollider wings = root.AddComponent<BoxCollider>();
            wings.center = new Vector3(0f, 0.1f, -0.7f);
            wings.size = new Vector3(20f, 2.6f, 3.6f);

            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            // Dark hull with a glowing core visible from front and back, red wings and fin.
            CreatePrimitivePart(visual, "Hull", PrimitiveType.Sphere, Vector3.zero, Vector3.zero, new Vector3(5.6f, 4.4f, 5.0f), palette.TargetBody);
            CreatePrimitivePart(visual, "Core", PrimitiveType.Sphere, Vector3.zero, Vector3.zero, new Vector3(2.8f, 2.8f, 6.2f), palette.TargetCore);
            CreatePrimitivePart(visual, "WingLeft", PrimitiveType.Cube, new Vector3(-6.2f, 0f, -0.7f), Vector3.zero, new Vector3(6.4f, 0.45f, 2.8f), palette.TargetBody);
            CreatePrimitivePart(visual, "WingRight", PrimitiveType.Cube, new Vector3(6.2f, 0f, -0.7f), Vector3.zero, new Vector3(6.4f, 0.45f, 2.8f), palette.TargetBody);
            CreatePrimitivePart(visual, "WingTipLeft", PrimitiveType.Cube, new Vector3(-9.2f, 0.15f, -1.1f), Vector3.zero, new Vector3(1.4f, 0.55f, 3.0f), palette.TargetAccent);
            CreatePrimitivePart(visual, "WingTipRight", PrimitiveType.Cube, new Vector3(9.2f, 0.15f, -1.1f), Vector3.zero, new Vector3(1.4f, 0.55f, 3.0f), palette.TargetAccent);
            CreatePrimitivePart(visual, "Fin", PrimitiveType.Cube, new Vector3(0f, 2.6f, -1.5f), new Vector3(-15f, 0f, 0f), new Vector3(0.4f, 2.6f, 2.2f), palette.TargetAccent);

            PracticeTarget target = root.AddComponent<PracticeTarget>();
            SetObjectReference(target, "visual", visual);
            SetFloat(target, "maxHealth", 100f);
            SetFloat(target, "respawnDelay", 4f);

            bool success;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, TargetPrefabPath, out success);
            Object.DestroyImmediate(root);

            if (!success || prefab == null)
            {
                Debug.LogError("[JetWars] Failed to save prefab " + TargetPrefabPath);
                return null;
            }
            return prefab;
        }

        // ------------------------------------------------------------------ serialized field helpers

        private static void SetObjectReference(Object target, string propertyName, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogError("[JetWars] Serialized property not found: " + target.GetType().Name + "." + propertyName);
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectReferenceArray(Object target, string propertyName, Object[] values)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogError("[JetWars] Serialized property not found: " + target.GetType().Name + "." + propertyName);
                return;
            }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string propertyName, float value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogError("[JetWars] Serialized property not found: " + target.GetType().Name + "." + propertyName);
                return;
            }
            prop.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent)) parent = parent.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
