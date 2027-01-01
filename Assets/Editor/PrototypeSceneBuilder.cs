using System.Collections.Generic;
using System.IO;
using JetWars.Rendering;
using JetWars.Audio;
using JetWars.Cameras;
using JetWars.Combat;
using JetWars.Flight;
using JetWars.UI;
using JetWars.World;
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

        private static readonly Color ValleyColor = new Color(0.34f, 0.39f, 0.25f, 1f);

        // Practice drones along the route from the spawn point (0, 650, -2500) heading +Z.
        // They all patrol well above the tallest building and gate.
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
            /// <summary>Materials of the jet model, indexed by JetMeshFactory.Part.</summary>
            public Material[] Jet;
            public Material HeatHaze;
            public Material Condensation;
            public Material WingVapour;
            public Material VapourCone;
            public Material JetFlame;
            public Material Tracer;
            /// <summary>Building materials, indexed by StructureMeshFactory.Surface.</summary>
            public Material[] Surfaces;
            public Material EnemyTracer;
            public Material Vapour;
            public Material AirStreak;
            public Material TargetBody;
            public Material TargetAccent;
            public Material TargetCore;
            public Material Glow;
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
            ExplosionDirector explosions = BuildCombatFx(palette);
            BuildPracticeTargets(palette);
            GameObject jet = InstantiateJet(jetPrefab);
            BuildCamera(jet);
            BuildHud(jet);
            ExplosionSetup.ConnectScene(explosions, jet);
            AudioSetup.ConnectScene(AudioSetup.LoadBank(), jet);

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
            // Pictures of every build, so changes can be compared without an extra step.
            EditorApplication.delayCall += DesignShotTool.Capture;
            EditorApplication.delayCall += PictureCheck.Run;
        }

        // ------------------------------------------------------------------ palette

        private static Palette CreatePalette()
        {
            _land = CreateLandscape(); // the ground texture is painted to match hills, woods and shores
            Texture2D groundMacro = CreateOrUpdateTexture("T_GroundMacro.png", 2048, PaintGroundMacro, true);
            Texture2D groundDetail = CreateOrUpdateTexture("T_GroundGrid.png", 512, SurfacePainter.GroundDetail);
            Texture2D mountain = CreateOrUpdateTexture("T_Mountain.png", 1024, PaintMountain);
            Texture2D swatchTexture = CreateOrUpdateTexture("T_Swatches.png", 256, PaintSwatch, true);
            Material swatches = CreateLitMaterial("M_CitySwatches", Color.white, 0.05f, 0.28f, null, swatchTexture);
            Texture2D vapour = CreateOrUpdateTexture("T_Vapour.png", 64, PaintVapour, true);
            Texture2D glow = CreateOrUpdateTexture("T_Glow.png", 128, PaintGlow);

            // The painted map gives the colours of the whole 9 km field, photographs the structure.
            Material ground = CreateTerrainMaterial("M_Terrain", groundMacro, 1f);

            Material[] jet = CreateJetMaterials();
            Texture2D jetSkin = (Texture2D)jet[(int)JetMeshFactory.Part.Skin].GetTexture("_BaseMap");
            return new Palette
            {
                Ground = ground,
                // Larger pattern: these slopes are seen from kilometres away.
                Mountain = CreateTerrainMaterial("M_TerrainFar", mountain, 3.5f),
                Skybox = CreateSkyboxMaterial(),
                Runway = CreateDetailedMaterial("Runway", 1024, SurfacePainter.Runway, 0.5f, null, new Vector2(1f, 69f)),
                RunwayMark = CreateDetailedMaterial("RunwayMark", 512, SurfacePainter.RunwayMark, 0.5f, null, new Vector2(1f, 8f)),
                Jet = jet,
                HeatHaze = CreateShaderMaterial("M_HeatHaze", "JetWars/HeatHaze"),
                Condensation = CreateSmokeMaterial("M_Condensation", glow),
                WingVapour = CreateVapourMaterial("M_WingVapour", false),
                VapourCone = CreateVapourMaterial("M_VapourCone", true),
                JetFlame = CreateShaderMaterial("M_Exhaust", "JetWars/Exhaust"),
                // HDR colour so the tracer glows through the bloom pass.
                Tracer = CreateUnlitMaterial("M_Tracer", new Color(6f, 2.6f, 0.55f, 1f)),
                // Order must match StructureMeshFactory.Surface. Tiling is 1 because the UVs are in metres.
                Surfaces = new[]
                {
                    CreateDetailedMaterial("Concrete", 512, SurfacePainter.Concrete, 0.5f),
                    CreateDetailedMaterial("Windows", 1024, SurfacePainter.Limestone, 0.5f),
                    CreateDetailedMaterial("SheetMetal", 512, SurfacePainter.SheetMetal, 0.25f),
                    CreatePaint("M_PaintRed", new Color(0.62f, 0.14f, 0.08f)),
                    CreatePaint("M_PaintWhite", new Color(0.86f, 0.87f, 0.86f)),
                    CreateLitMaterial("M_DarkGlass", new Color(0.05f, 0.07f, 0.09f), 0.2f, 0.85f),
                    CreateDetailedMaterial("GlassFacade", 1024, SurfacePainter.Glass, 0.1f),
                    CreateDetailedMaterial("Brick", 1024, SurfacePainter.Brick, 0.5f),
                    CreateDetailedMaterial("Office", 1024, SurfacePainter.Office, 0.5f),
                    CreateDetailedMaterial("RoofTiles", 512, SurfacePainter.RoofTiles, 0.5f),
                    CreateDetailedMaterial("Asphalt", 512, SurfacePainter.Asphalt, 0.5f),
                    CreateDetailedMaterial("Road", 1024, SurfacePainter.Road, 0.5f),
                    CreateDetailedMaterial("Crosswalk", 512, SurfacePainter.Crosswalk, 0.5f),
                    CreateDetailedMaterial("Pavement", 512, SurfacePainter.Pavement, 0.5f),
                    CreateLitMaterial("M_ParkGrass", new Color(0.31f, 0.40f, 0.20f), 0f, 0.08f, null, groundDetail),
                    CreateLitMaterial("M_Tree", new Color(0.09f, 0.20f, 0.07f), 0f, 0.05f),
                    swatches, // Slate
                    CreateDetailedMaterial("Stucco", 1024, SurfacePainter.Stucco, 0.5f),
                    CreateDetailedMaterial("Plaster", 1024, SurfacePainter.Plaster, 0.5f),
                    swatches, // Stone
                    swatches, // Yellow
                    swatches, // Copper
                    swatches, // Blue
                    CreateWaterMaterial(),
                    swatches,
                    CreateDetailedMaterial("Shops", 1024, SurfacePainter.Shops, 0.5f),
                    CreateFoliageMaterial(),
                    swatches, // Wood
                    CreateLitMaterial("M_TyreRubber", new Color(0.13f, 0.13f, 0.135f), 0f, 0.38f),
                },
                EnemyTracer = CreateUnlitMaterial("M_TracerEnemy", new Color(7f, 0.7f, 0.35f, 1f)),
                Vapour = CreateParticleMaterial("M_Vapour", vapour, new Color(0.5f, 0.5f, 0.5f, 0.5f)),
                AirStreak = CreateParticleMaterial("M_AirStreak", glow, new Color(0.5f, 0.5f, 0.5f, 0.5f)),
                // Target materials keep the emission keyword enabled so the hit flash can drive
                // _EmissionColor through a MaterialPropertyBlock. The idle value must not be pure
                // black: URP flags black emission as unused and strips the keyword again.
                TargetBody = CreateLitMaterial("M_TargetBody", new Color(0.42f, 0.42f, 0.45f), 0.3f, 0.5f, IdleEmission, jetSkin),
                TargetAccent = CreateLitMaterial("M_TargetAccent", new Color(0.62f, 0.13f, 0.03f), 0.25f, 0.5f, IdleEmission),
                TargetCore = CreateLitMaterial("M_TargetCore", new Color(0.12f, 0.03f, 0.01f), 0f, 0.3f, new Color(2.2f, 0.5f, 0.08f)),
                Glow = CreateParticleMaterial("M_Glow", glow, new Color(0.9f, 0.38f, 0.10f, 1f)),
            };
        }

        /// <summary>Invisible, but not black, so URP keeps the emission keyword.</summary>
        private static readonly Color IdleEmission = new Color(0.004f, 0.004f, 0.004f, 1f);

        private static Material CreateSkyboxMaterial()
        {
            return CreateShaderMaterial("M_Sky", "JetWars/Sky");
        }

        /// <summary>Material with one of the project's own shaders; settings come from the shader's defaults.</summary>
        private static Material CreateShaderMaterial(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError("[JetWars] Shader not found: " + shaderName);
                return null;
            }
            string path = "Assets/Art/Materials/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
                material.renderQueue = -1;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateTerrainMaterial(string name, Texture2D painted, float scale)
        {
            Material material = CreateShaderMaterial(name, "JetWars/Terrain");
            if (material == null) return null;
            material.SetTexture("_BaseMap", painted);
            foreach (string layer in new[] { "Grass", "Hill", "Cliff" })
            {
                material.SetTexture("_" + layer + "Map", LoadPhoto("T_" + layer, false));
                material.SetTexture("_" + layer + "Normal", LoadPhoto("T_" + layer + "_Normal", true));
            }
            material.SetFloat("_Scale", scale);
            return material;
        }

        /// <summary>Tells the city shader where rows of windows have to blur in the distance, and what is tinted glass.</summary>
        private static void ConfigureFacades(Palette palette)
        {
            for (int i = 0; i < palette.Surfaces.Length; i++)
            {
                StructureMeshFactory.Surface surface = (StructureMeshFactory.Surface)i;
                float storeys = StructureMeshFactory.StoreysPerTile(surface);
                if (storeys <= 0f) continue;
                palette.Surfaces[i].SetFloat("_ClearCoatMask", storeys);
                palette.Surfaces[i].SetFloat("_ClearCoatSmoothness", surface == StructureMeshFactory.Surface.Glass ? 1f : 0f);
                EditorUtility.SetDirty(palette.Surfaces[i]);
            }
        }

        private static Texture2D LoadPhoto(string name, bool normalMap)
        {
            string path = "Assets/Art/Textures/Terrain/" + name + ".jpg";
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("[JetWars] Missing texture: " + path);
                return null;
            }
            TextureImporterType type = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.anisoLevel != 8)
            {
                importer.textureType = type;
                importer.sRGBTexture = !normalMap;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material CreateSmokeMaterial(string name, Texture2D texture)
        {
            Material material = CreateShaderMaterial(name, "JetWars/Smoke");
            if (material == null) return null;
            material.mainTexture = texture;
            // The condensation hugs the wing; a long soft edge would erase it.
            material.SetFloat("_SoftDistance", 0.35f);
            return material;
        }

        private static Material CreateVapourMaterial(string name, bool cone)
        {
            Material material = CreateShaderMaterial(name, "JetWars/Vapour");
            if (material == null) return null;
            material.SetFloat("_Cone", cone ? 1f : 0f);
            material.SetFloat("_Opacity", cone ? 0.26f : 0.30f);
            material.SetFloat("_Tail", VapourMeshFactory.Tail);
            return material;
        }

        private static Material CreateWaterMaterial()
        {
            // Painting the old water surface still delivers the wave relief.
            Material painted = CreateDetailedMaterial("Water", 512, SurfacePainter.Water, 0.12f);
            Material water = CreateShaderMaterial("M_WaterSurface", "JetWars/Water");
            if (water == null) return painted;
            water.SetTexture("_WaveMap", painted.GetTexture("_BumpMap"));
            // Material colours are gamma values; Unity converts them, so these look brighter than they render.
            water.SetColor("_Deep", new Color(0.11f, 0.22f, 0.25f));
            water.SetColor("_Shallow", new Color(0.25f, 0.32f, 0.29f));
            return water;
        }

        private static Material CreateJetPaint()
        {
            Material paint = CreateDetailedMaterial("JetBody", 2048, SurfacePainter.JetSkin, 0.6f);
            Shader shader = Shader.Find("JetWars/JetPaint");
            if (shader == null) Debug.LogError("[JetWars] Shader not found: JetWars/JetPaint");
            else paint.shader = shader; // maps and keywords have the same names as in URP/Lit
            EditorUtility.SetDirty(paint);
            return paint;
        }

        private static Material[] CreateJetMaterials()
        {
            Material[] materials = new Material[JetMeshFactory.PartCount];
            materials[(int)JetMeshFactory.Part.Skin] = CreateJetPaint();
            materials[(int)JetMeshFactory.Part.Dark] = CreateLitMaterial("M_JetDark", new Color(0.17f, 0.18f, 0.195f), 0.1f, 0.42f);
            materials[(int)JetMeshFactory.Part.Engine] = CreateLitMaterial("M_JetEngine", new Color(0.13f, 0.125f, 0.12f), 0.85f, 0.48f);
            materials[(int)JetMeshFactory.Part.Cockpit] = CreateLitMaterial("M_JetInterior", new Color(0.075f, 0.085f, 0.08f), 0f, 0.25f);
            materials[(int)JetMeshFactory.Part.Missile] = CreateLitMaterial("M_JetMissile", new Color(0.72f, 0.73f, 0.72f), 0.05f, 0.5f);

            // Lightly smoked glass: nearly clear, but with full reflections of the sky.
            Material canopy = CreateLitMaterial("M_JetCanopy", new Color(0.10f, 0.105f, 0.085f, 0.30f), 0f, 0.96f);
            MakeTransparent(canopy, true);
            materials[(int)JetMeshFactory.Part.Canopy] = canopy;

            Texture2D paint = SaveMap("T_JetMarkings.png", 512, PaintAll(512, SurfacePainter.JetMarkings), MapKind.Cutout);
            Material marking = CreateLitMaterial("M_JetMarkings", Color.white, 0.1f, 0.45f, null, paint);
            MakeTransparent(marking, false);
            materials[(int)JetMeshFactory.Part.Marking] = marking;
            return materials;
        }

        /// <summary>Does what choosing "Transparent" in the URP/Lit inspector does.</summary>
        private static void MakeTransparent(Material material, bool keepReflections)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_BlendModePreserveSpecular", keepReflections ? 1f : 0f);
            float source = (float)(keepReflections ? BlendMode.One : BlendMode.SrcAlpha);
            material.SetFloat("_SrcBlend", source);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (keepReflections) material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            else material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("SHADOWCASTER", false);
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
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
            if (name == "M_Vapour" || name == "M_AirStreak") shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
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
            Color[] pixels = PaintAll(size, paint);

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

        /// <summary>The painters are pure functions, so every row can be painted on another thread.</summary>
        private static Color[] PaintAll(int size, PaintPixel paint)
        {
            Color[] pixels = new Color[size * size];
            System.Threading.Tasks.Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++) pixels[y * size + x] = paint(x, y, size);
            });
            return pixels;
        }

        private enum MapKind { Color, Normal, Mask, Cutout }

        private static Texture2D SaveMap(string fileName, int size, Color[] pixels, MapKind kind)
        {
            string path = "Assets/Art/Textures/" + fileName;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.textureType = kind == MapKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = kind == MapKind.Color || kind == MapKind.Cutout;
                importer.wrapMode = kind == MapKind.Cutout ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.mipmapEnabled = true;
                // Without this, distant trees dissolve because their edges average out.
                importer.mipMapsPreserveCoverage = kind == MapKind.Cutout;
                importer.alphaTestReferenceValue = FoliageCutoff;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.maxTextureSize = Mathf.Max(512, size);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Material with colour, relief and gloss, all from one painter.</summary>
        private static Material CreateDetailedMaterial(string name, int size, SurfacePainter.Painter painter, float relief,
            Color? tint = null, Vector2? tiling = null)
        {
            SurfacePainter.Texel[] texels = new SurfacePainter.Texel[size * size];
            Color[] colors = new Color[size * size], normals = new Color[size * size], masks = new Color[size * size];
            System.Threading.Tasks.Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++) texels[y * size + x] = painter(x, y, size);
            });
            System.Threading.Tasks.Parallel.For(0, size, y =>
            {
                int below = (y + size - 1) % size * size, above = (y + 1) % size * size;
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x, left = (x + size - 1) % size, right = (x + 1) % size;
                    Vector3 n = new Vector3((texels[y * size + left].Height - texels[y * size + right].Height) * relief * 0.5f,
                        (texels[below + x].Height - texels[above + x].Height) * relief * 0.5f, 1f).normalized;
                    colors[i] = texels[i].Color;
                    normals[i] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                    masks[i] = new Color(texels[i].Metallic, 0f, 0f, texels[i].Smoothness);
                }
            });

            Material material = CreateLitMaterial("M_" + name, tint ?? Color.white, 0f, 1f, null, SaveMap("T_" + name + ".png", size, colors, MapKind.Color), tiling);
            material.SetTexture("_BumpMap", SaveMap("T_" + name + "_Normal.png", size, normals, MapKind.Normal));
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", SaveMap("T_" + name + "_Mask.png", size, masks, MapKind.Mask));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>One set of maps for every colour of paint.</summary>
        private static Material CreatePaint(string name, Color color)
        {
            Material pattern = CreateDetailedMaterial("Paint", 512, SurfacePainter.Paint, 0.5f);
            Material paint = CreateLitMaterial(name, color, 0f, 1f, null, (Texture2D)pattern.GetTexture("_BaseMap"));
            foreach (string map in new[] { "_BumpMap", "_MetallicGlossMap" }) paint.SetTexture(map, pattern.GetTexture(map));
            paint.EnableKeyword("_NORMALMAP");
            paint.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(paint);
            return paint;
        }

        private const float FoliageCutoff = 0.45f;

        private static Material CreateFoliageMaterial()
        {
            Texture2D atlas = SaveMap("T_Foliage.png", 1024, PaintAll(1024, SurfacePainter.Foliage), MapKind.Cutout);
            Material material = CreateLitMaterial("M_Foliage", Color.white, 0f, 0.05f, null, atlas);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", FoliageCutoff);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_AlphaToMask", 1f); // smooth edges through MSAA
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.doubleSidedGI = true;
            DamageSetup.MakeTrees(material);
            EditorUtility.SetDirty(material);
            return material;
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
            float worldX = ((x + 0.5f) / size * 2f - 1f) * GroundHalfSize, worldZ = ((y + 0.5f) / size * 2f - 1f) * GroundHalfSize;
            float broad = SmoothNoise(x, y, 220, 51) * 0.65f + SmoothNoise(x, y, 60, 52) * 0.35f;
            Color c = Color.Lerp(new Color(0.26f, 0.34f, 0.16f), new Color(0.38f, 0.41f, 0.22f), broad);

            float height = _land.Height(worldX, worldZ), slope = _land.Slope(worldX, worldZ);

            // Patchwork of fields with hedges on the plains; rows are shifted against each other.
            int row = y / 34;
            int shifted = x + (int)(Hash01(row, 0, 54) * 90f);
            int plotWidth = 38 + (int)(Hash01(row, 1, 54) * 34f);
            int column = shifted / plotWidth;
            float farmland = Mathf.Clamp01((SmoothNoise(x, y, 260, 55) - 0.30f) * 6f) * Mathf.Clamp01(1f - height / 30f);
            if (farmland > 0f)
            {
                float plot = Hash01(column, row, 56);
                Color field = plot < 0.28f ? new Color(0.29f, 0.38f, 0.17f)
                            : plot < 0.48f ? new Color(0.50f, 0.45f, 0.27f)
                            : plot < 0.64f ? new Color(0.43f, 0.48f, 0.20f)
                            : plot < 0.78f ? new Color(0.41f, 0.32f, 0.21f)
                            : plot < 0.88f ? new Color(0.48f, 0.46f, 0.25f)
                            : new Color(0.24f, 0.36f, 0.13f);
                // Ploughing direction alternates from plot to plot.
                int line = plot * 10f % 1f < 0.5f ? x : y;
                field = field * (line % 4 < 2 ? 1.04f : 0.95f);
                bool hedge = y % 34 < 2 || shifted % plotWidth < 2;
                c = Color.Lerp(c, hedge ? new Color(0.13f, 0.21f, 0.08f) : field, farmland);
            }

            // Forest floor under the trees makes loose groups read as closed woods.
            c = Color.Lerp(c, new Color(0.12f, 0.20f, 0.08f), _land.WoodDensity(worldX, worldZ) * 0.85f);

            // Rock on steep faces and summits, sand at the water.
            float rockNoise = (SmoothNoise(x, y, 9, 58) - 0.5f) * 0.25f;
            float rock = Mathf.Max(Mathf.InverseLerp(0.85f, 1.1f, slope + rockNoise), Mathf.InverseLerp(290f, 360f, height + rockNoise * 160f));
            c = Color.Lerp(c, Color.Lerp(new Color(0.36f, 0.34f, 0.31f), new Color(0.52f, 0.50f, 0.47f), SmoothNoise(x, y, 14, 59)), rock);
            if (height < -0.15f) c = Color.Lerp(new Color(0.62f, 0.56f, 0.40f), new Color(0.20f, 0.23f, 0.18f), Mathf.Clamp01(-height / 3.5f));
            c.a = 1f;

            // Blend into the mountain foothills along the outer edge.
            int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
            return Color.Lerp(ValleyColor, c, Mathf.Clamp01(edge / (size * 0.04f)));
        }

        /// <summary>Height gradient for the backdrop: valley, forest, rock and snow from bottom to top.</summary>
        private static Color PaintMountain(int x, int y, int size)
        {
            float jitter = (TileNoise(x, y, 64, size, 61) - 0.5f) * 0.16f + (TileNoise(x, y, 16, size, 62) - 0.5f) * 0.08f;
            float h = y / (float)size;
            float height = h + jitter * Mathf.Clamp01(h * 8f);
            // Fine rock structure, stronger with height.
            float grain = ((TileNoise(x, y, 8, size, 63) - 0.5f) * 0.30f + (TileNoise(x, y, 4, size, 64) - 0.5f) * 0.22f) * Mathf.Clamp01(h * 4f);
            Color c = Color.Lerp(ValleyColor, new Color(0.19f, 0.25f, 0.17f), Mathf.InverseLerp(0.03f, 0.14f, height));
            c = Color.Lerp(c, new Color(0.37f, 0.35f, 0.33f), Mathf.InverseLerp(0.26f, 0.40f, height));
            c *= 1f + grain;
            c = Color.Lerp(c, new Color(0.88f, 0.90f, 0.93f) * (1f + grain * 0.25f), Mathf.InverseLerp(0.60f, 0.70f, height + grain * 0.12f));
            c.a = 1f;
            return c;
        }

        // Same order as StructureMeshFactory.Surface.
        private static readonly Color[] SwatchColors =
        {
            new Color(0.58f, 0.57f, 0.55f), Color.gray, new Color(0.47f, 0.51f, 0.54f), new Color(0.55f, 0.12f, 0.08f),
            new Color(0.86f, 0.87f, 0.86f), new Color(0.08f, 0.09f, 0.11f), Color.gray, Color.gray,
            Color.gray, new Color(0.52f, 0.24f, 0.16f), new Color(0.19f, 0.19f, 0.20f), Color.gray,
            Color.gray, Color.gray, new Color(0.25f, 0.38f, 0.14f), new Color(0.13f, 0.25f, 0.09f),
            new Color(0.25f, 0.27f, 0.31f), Color.gray, Color.gray, new Color(0.60f, 0.565f, 0.50f),
            new Color(0.85f, 0.62f, 0.12f), new Color(0.31f, 0.48f, 0.42f), new Color(0.21f, 0.31f, 0.41f), Color.gray,
            Color.gray, Color.gray, Color.gray, new Color(0.29f, 0.225f, 0.17f),
        };

        private static Color PaintSwatch(int x, int y, int size)
        {
            int index = x * StructureMeshFactory.SwatchColumns / size + y * StructureMeshFactory.SwatchRows / size * StructureMeshFactory.SwatchColumns;
            return index < SwatchColors.Length ? SwatchColors[index] : Color.gray;
        }

        /// <summary>Trail cross section: soft on both sides, constant along the trail.</summary>
        private static Color PaintVapour(int x, int y, int size)
        {
            float d = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
            float a = Mathf.SmoothStep(0f, 1f, 1f - d);
            return new Color(1f, 1f, 1f, a);
        }

        private static Color PaintGlow(int x, int y, int size)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(Mathf.Exp(-d * d * 7f) * (1f - d));
            return new Color(1f, 1f, 1f, a);
        }

        // ------------------------------------------------------------------ scene setup

        private static void ConfigureSceneLighting(Palette palette)
        {
            RenderSettings.skybox = palette.Skybox;
            // Ambient light comes from SkyWeather, haze from AtmosphereFeature.
            RenderSettings.fog = false;
        }

        /// <summary>Glare around the sun and faint ghosts across the lens; hidden behind mountains and towers.</summary>
        private static LensFlareComponentSRP AddSunFlare(Light sun)
        {
            const string path = "Assets/Art/Materials/SunFlare.asset";
            LensFlareDataSRP data = AssetDatabase.LoadAssetAtPath<LensFlareDataSRP>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<LensFlareDataSRP>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.elements = new[]
            {
                FlareElement(0f, 14f, 0.55f, new Color(1f, 0.88f, 0.68f), 0.95f),
                FlareElement(0f, 4f, 1.6f, new Color(1f, 0.95f, 0.85f), 0.9f),
                FlareElement(0.55f, 0.7f, 0.05f, new Color(0.55f, 0.8f, 1f), 0.25f),
                FlareElement(0.9f, 0.35f, 0.07f, new Color(1f, 0.75f, 0.45f), 0.25f),
                FlareElement(1.35f, 1.3f, 0.035f, new Color(0.6f, 1f, 0.8f), 0.25f),
                FlareElement(1.8f, 2.2f, 0.03f, new Color(0.8f, 0.7f, 1f), 0.25f),
            };
            EditorUtility.SetDirty(data);

            LensFlareComponentSRP flare = sun.gameObject.AddComponent<LensFlareComponentSRP>();
            flare.lensFlareData = data;
            flare.intensity = 0.55f;
            flare.useOcclusion = true;
            flare.occlusionRadius = 0.15f;
            flare.sampleCount = 16;
            flare.allowOffScreen = false;
            return flare;
        }

        private static LensFlareDataElementSRP FlareElement(float position, float scale, float intensity, Color tint, float softness)
        {
            return new LensFlareDataElementSRP
            {
                visible = true,
                flareType = SRPLensFlareType.Circle,
                blendMode = SRPLensFlareBlendMode.Additive,
                position = position,
                uniformScale = scale,
                localIntensity = intensity,
                tint = tint,
                fallOff = softness,
                edgeOffset = softness,
                modulateByLightColor = false,
            };
        }

        private static void BuildEnvironment(Palette palette)
        {
            // Sun
            GameObject sunGo = new GameObject("Sun");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.95f;
            // Shadows of the drifting clouds.
            sun.cookie = SaveMap("T_CloudShadow.png", 512, PaintAll(512, SurfacePainter.CloudShadow), MapKind.Mask);
            sun.GetUniversalAdditionalLightData().lightCookieSize = new Vector2(5200f, 5200f);
            RenderSettings.sun = sun;
            BuildWeather(sun, AddSunFlare(sun));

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

            DamageSetup.MakeDamageable(palette.Surfaces);
            DamageSetup.MakeDamageable(palette.Runway, palette.RunwayMark);
            ConfigureFacades(palette);
            CreateMeshLibrary();
            BuildGround(palette);
            BuildMountains(palette);
            BuildRunway(palette);
            BuildTowns(palette);
            BuildCountryside(palette);
            BuildAirBase(palette);
            if (TrainingGates) BuildGates(palette);
            BuildLife(palette, sun);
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
            // AgX is neutral by itself, so a little contrast and colour comes back here.
            grading.postExposure.Override(WeatherGrade.Exposure);
            grading.contrast.Override(WeatherGrade.Contrast);
            grading.saturation.Override(WeatherGrade.Saturation);
            EditorUtility.SetDirty(grading);

            if (profile.TryGet(out Tonemapping tonemapping))
            {
                // Bright colours fade to white as on film instead of turning neon.
                tonemapping.mode.Override(TonemappingMode.AgX);
                tonemapping.agxContrast.Override(1.5f);
                tonemapping.agxMidGrey.Override(0.18f);
                EditorUtility.SetDirty(tonemapping);
            }
            if (profile.TryGet(out Bloom bloom))
            {
                // Sunlit clouds and white walls must not glow, flames and the sun should.
                bloom.threshold.Override(1.6f);
                bloom.intensity.Override(0.35f);
                bloom.scatter.Override(0.62f);
                // Brighter than the sun disc is always a fault; this keeps such a pixel from flooding the picture.
                bloom.clamp.Override(200f);
                EditorUtility.SetDirty(bloom);
            }

            if (!profile.TryGet(out MotionBlur blur))
            {
                blur = profile.Add<MotionBlur>();
                blur.name = nameof(MotionBlur);
                AssetDatabase.AddObjectToAsset(blur, profile);
            }
            // With the motion of objects: otherwise the jet, which flies along with the camera, would smear.
            blur.active = true;
            blur.mode.Override(MotionBlurMode.CameraAndObjects);
            blur.quality.Override(MotionBlurQuality.Medium);
            blur.intensity.Override(0f); // off until the player asks for it (GraphicsOptions, F5)
            blur.clamp.Override(0.03f);
            EditorUtility.SetDirty(blur);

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

            // Tyre marks where aircraft touch down, at both ends.
            StructureMeshFactory.Builder marks = new StructureMeshFactory.Builder();
            System.Random rng = new System.Random(77);
            for (int i = 0; i < 260; i++)
            {
                float Next(float from, float to) => from + (float)rng.NextDouble() * (to - from);
                float end = i % 2 == 0 ? 1f : -1f, along = length * 0.5f - 210f - (Next(0f, 1f) + Next(0f, 1f)) * 260f;
                float gear = (rng.Next(2) == 0 ? -1f : 1f) * Next(2.2f, 5.5f) + Next(-3f, 3f);
                marks.Flat(new Vector3(gear, y + 0.02f + i * 0.0002f, end * along), Next(0.35f, 0.7f), Next(25f, 95f), StructureMeshFactory.Surface.Rubber);
            }
            PlaceStructure(runway.transform, SaveStructure(marks.Build("SM_TyreMarks")), palette, Vector3.zero, 0f);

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

        private static void BuildWeather(Light sun, LensFlareComponentSRP flare)
        {
            GameObject go = new GameObject("SkyWeather");
            // Shows only the sky, so metal and glass reflect the current weather.
            ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.cullingMask = 0;
            probe.resolution = 128;
            probe.hdr = true;
            probe.size = new Vector3(90000f, 20000f, 90000f);

            SkyWeather weather = go.AddComponent<SkyWeather>();
            SetObjectReference(weather, "sun", sun);
            SetObjectReference(weather, "flare", flare);
            SetObjectReference(weather, "skyProbe", probe);
            SetObjectReference(weather, "cloudNoise", CloudNoiseFactory.CreateVolume("Assets/Art/Textures/T_CloudNoise.asset"));
            SetObjectReference(weather, "weatherMap", CloudNoiseFactory.CreateWeatherMap("Assets/Art/Textures/T_CloudWeather.asset"));
            // Applies the weather now that everything is assigned.
            weather.enabled = false;
            weather.enabled = true;

            RegisterAtmosphere();
        }

        /// <summary>Adds the haze and cloud pass to the renderer once and switches the pipeline to HDR grading.</summary>
        private static void RegisterAtmosphere()
        {
            Shader shader = Shader.Find("Hidden/JetWars/AtmospherePass");
            ScriptableRendererData renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/PC_Renderer.asset");
            if (renderer == null || shader == null)
            {
                Debug.LogError("[JetWars] Atmosphere not registered: renderer or shader missing.");
                return;
            }

            AtmosphereFeature feature = null;
            foreach (ScriptableRendererFeature existing in renderer.rendererFeatures)
            {
                if (existing is AtmosphereFeature found) feature = found;
            }
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<AtmosphereFeature>();
                feature.name = "Atmosphere";
                AssetDatabase.AddObjectToAsset(feature, renderer);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);

                SerializedObject data = new SerializedObject(renderer);
                SerializedProperty features = data.FindProperty("m_RendererFeatures"), map = data.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize = features.arraySize;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            SetObjectReference(feature, "shader", shader);
            feature.Create();
            EditorUtility.SetDirty(feature);
            // Older versions of PerformanceGuard could leave ambient occlusion switched off in the asset.
            foreach (ScriptableRendererFeature other in renderer.rendererFeatures)
            {
                if (other == null || other.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                other.SetActive(true);
                EditorUtility.SetDirty(other);
            }
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);

            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (pipeline != null)
            {
                pipeline.colorGradingMode = ColorGradingMode.HighDynamicRange;
                UseTemporalUpscaling(pipeline);
                EditorUtility.SetDirty(pipeline);
            }
        }

        /// <summary>
        /// Draws fewer pixels and lets STP put the full picture together over several frames. STP smooths
        /// edges as well and refuses to run with MSAA. PerformanceGuard moves the scale while playing.
        /// </summary>
        private static void UseTemporalUpscaling(UniversalRenderPipelineAsset pipeline)
        {
            pipeline.msaaSampleCount = 1;
            pipeline.renderScale = 0.6f;
            SerializedObject data = new SerializedObject(pipeline); // URP offers no public way to choose the upscaler in an asset
            data.FindProperty("m_ScalingMode").intValue = 1;
            SerializedProperty list = data.FindProperty("m_UpscalerPriority");
            list.arraySize = 2;
            SetUpscaler(list.GetArrayElementAtIndex(0), "unity.stp", "Spatial-Temporal Post-Processing");
            SetUpscaler(list.GetArrayElementAtIndex(1), "unity.auto", "Auto (Bilinear or Nearest-Neighbor)");
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetUpscaler(SerializedProperty entry, string id, string label)
        {
            entry.FindPropertyRelative("upscalerId").stringValue = id;
            entry.FindPropertyRelative("upscalerName").stringValue = label;
        }

        /// <summary>Everything that moves on its own: traffic, boats, air traffic, steam and the wind.</summary>
        private static void BuildLife(Palette palette, Light sun)
        {
            Transform root = new GameObject("Life").transform;
            Material swatches = palette.Surfaces[(int)StructureMeshFactory.Surface.Swatches];
            swatches.enableInstancing = true;
            EditorUtility.SetDirty(swatches);

            WeatherMotion weather = root.gameObject.AddComponent<WeatherMotion>();
            SetObjectReference(weather, "sun", sun);

            // --- vehicles; taxis and buses only where they belong
            List<Object> meshes = new List<Object>();
            StructureMeshFactory.Structure[] vehicles =
            {
                CountrysideFactory.Car("SM_CarTaxi", StructureMeshFactory.Surface.Yellow),
                CountrysideFactory.Car("SM_CarTaxi2", StructureMeshFactory.Surface.Yellow),
                CountrysideFactory.Car("SM_CarWhite", StructureMeshFactory.Surface.White),
                CountrysideFactory.Car("SM_CarDark", StructureMeshFactory.Surface.Dark),
                CountrysideFactory.Car("SM_CarSilver", StructureMeshFactory.Surface.Metal),
                CountrysideFactory.Car("SM_CarRed", StructureMeshFactory.Surface.Red),
                CountrysideFactory.Car("SM_CarBlue", StructureMeshFactory.Surface.Blue),
                CountrysideFactory.Bus("SM_BusLondon", StructureMeshFactory.Surface.Red, 4.3f),
                CountrysideFactory.Bus("SM_BusBerlin", StructureMeshFactory.Surface.Yellow, 3.1f),
                CountrysideFactory.Boat("SM_BoatSmall", 16f, StructureMeshFactory.Surface.White),
                CountrysideFactory.Boat("SM_BoatFerry", 34f, StructureMeshFactory.Surface.Blue),
                CountrysideFactory.Boat("SM_BoatBarge", 46f, StructureMeshFactory.Surface.Dark),
            };
            foreach (StructureMeshFactory.Structure vehicle in vehicles) meshes.Add(AddToLibrary(vehicle, _library).Mesh);

            List<TrafficSystem.Lane> lanes = new List<TrafficSystem.Lane>();
            foreach (Town town in Towns)
            {
                int first = town.Spec.Style == CityMeshFactory.Style.NewYork ? 0 : 2, count = town.Spec.Style == CityMeshFactory.Style.London ? 6 : town.Spec.Style == CityMeshFactory.Style.NewYork ? 7 : 5;
                foreach (List<Vector3> lane in CityMeshFactory.TrafficLanes(town.Spec))
                {
                    for (int i = 0; i < lane.Count; i++) lane[i] += new Vector3(town.Center.x, 0f, town.Center.y);
                    AddLane(lanes, lane, 13f + lanes.Count % 5, town.Spec.Skyline ? 44f : 85f, 2200f, first, count);
                    // Berlin's buses run in their own thin stream because their mesh follows London's.
                    if (town.Spec.Style == CityMeshFactory.Style.Berlin && lanes.Count % 3 == 0) AddLane(lanes, lane, 11f, 420f, 2200f, 8, 1);
                }
            }
            for (int i = 0; i < CountryRoads.Length; i++)
            {
                List<Vector2> path = CityMeshFactory.Smooth(CountryRoads[i], 40f);
                AddLane(lanes, Beside(path, 5f, 0.5f + i * 0.02f, false), 24f, 95f, 2600f, 2, 5);
                AddLane(lanes, Beside(path, 5f, 0.5f + i * 0.02f, true), 23f, 95f, 2600f, 2, 5);
            }

            // --- boats
            foreach (Vector2[] river in Rivers())
            {
                List<Vector2> path = CityMeshFactory.Smooth(river, 40f);
                AddLane(lanes, Beside(path, 20f, CityMeshFactory.WaterHeight, false), 7f, 330f, 4000f, 9, 3);
                AddLane(lanes, Beside(path, 20f, CityMeshFactory.WaterHeight, true), 6f, 400f, 4000f, 9, 3);
            }
            for (int t = 1; t <= 2; t++)
            {
                CityMeshFactory.TryGetRiver(Towns[t].Spec, out float riverZ, out float _);
                System.Func<Vector3, Vector3> warp = CityMeshFactory.CreateWarp(Towns[t].Spec);
                float half = CityMeshFactory.Size(Towns[t].Spec).x * 0.5f;
                for (int direction = -1; direction <= 1; direction += 2)
                {
                    List<Vector3> lane = new List<Vector3>();
                    int steps = Mathf.CeilToInt(half / 20f);
                    for (int i = 0; i <= steps; i++)
                    {
                        Vector3 p = warp(new Vector3(Mathf.Lerp(-half, half, i / (float)steps) * direction, CityMeshFactory.WaterHeight, riverZ + direction * 17f));
                        lane.Add(p + new Vector3(Towns[t].Center.x, 0f, Towns[t].Center.y));
                    }
                    AddLane(lanes, lane, 6.5f, 260f, 4000f, 9, 3);
                }
            }
            // Ferries around Manhattan, only where the water is deep enough.
            Vector2[] ferry =
            {
                new Vector2(-3560f, 1700f), new Vector2(-3570f, 200f), new Vector2(-3540f, -1300f), new Vector2(-2300f, -1420f),
                new Vector2(-1000f, -1430f), new Vector2(-640f, -1200f), new Vector2(-630f, 200f), new Vector2(-640f, 1700f),
            };
            List<Vector2> run = new List<Vector2>();
            foreach (Vector2 p in CityMeshFactory.Smooth(ferry, 40f))
            {
                if (_land.Height(p.x, p.y) < -3f) { run.Add(p); continue; }
                AddFerries(lanes, run);
                run = new List<Vector2>();
            }
            AddFerries(lanes, run);

            TrafficSystem traffic = new GameObject("Traffic").AddComponent<TrafficSystem>();
            traffic.transform.SetParent(root, false);
            SetObjectReferenceArray(traffic, "meshes", meshes.ToArray());
            SetObjectReference(traffic, "material", swatches);
            traffic.SetLanes(lanes.ToArray());
            SetObjectReference(traffic, "wakeMesh", SaveWakeMesh());
            SetObjectReference(traffic, "wakeMaterial", CreateWakeMaterial());

            BuildAirTraffic(root, palette);
            BuildSteam(root, palette);
        }

        /// <summary>Unit quad on the water from the stern (z = -0.2) backwards.</summary>
        private static Mesh SaveWakeMesh()
        {
            Mesh mesh = new Mesh { name = "SM_Wake" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0.15f, -1f), new Vector3(-0.5f, 0.15f, 0.05f), new Vector3(0.5f, 0.15f, 0.05f), new Vector3(0.5f, 0.15f, -1f) });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, _library);
            return mesh;
        }

        private static Material CreateWakeMaterial()
        {
            const string path = "Assets/Art/Materials/M_Wake.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", CreateOrUpdateTexture("T_Wake.png", 256, SurfacePainter.Wake, true));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void AddFerries(List<TrafficSystem.Lane> lanes, List<Vector2> run)
        {
            if (run.Count < 5) return;
            AddLane(lanes, Beside(run, 14f, CityMeshFactory.WaterHeight, false), 9f, 300f, 5000f, 9, 3);
            AddLane(lanes, Beside(run, 14f, CityMeshFactory.WaterHeight, true), 8f, 360f, 5000f, 10, 1);
        }

        /// <summary>Lane to the right of a path, optionally in the opposite direction.</summary>
        private static List<Vector3> Beside(List<Vector2> path, float offset, float height, bool reverse)
        {
            List<Vector3> lane = new List<Vector3>();
            for (int k = 0; k < path.Count; k++)
            {
                int i = reverse ? path.Count - 1 - k : k;
                Vector2 d = (path[Mathf.Min(path.Count - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized * (reverse ? -1f : 1f);
                lane.Add(new Vector3(path[i].x + d.y * offset, height, path[i].y - d.x * offset));
            }
            return lane;
        }

        /// <summary>Resamples the points to equal distances, which the traffic system relies on.</summary>
        private static void AddLane(List<TrafficSystem.Lane> lanes, List<Vector3> points, float speed, float spacing, float visible, int firstMesh, int meshCount)
        {
            float length = 0f;
            for (int i = 1; i < points.Count; i++) length += (points[i] - points[i - 1]).magnitude;
            if (length < 50f) return;
            int count = Mathf.Max(2, Mathf.CeilToInt(length / 40f) + 1);
            float step = length / (count - 1), walked = 0f;
            Vector3[] even = new Vector3[count];
            even[0] = points[0];
            int next = 1;
            for (int i = 1; i < points.Count; i++)
            {
                float segment = (points[i] - points[i - 1]).magnitude;
                while (next < count && next * step <= walked + segment + 0.001f)
                {
                    even[next] = Vector3.Lerp(points[i - 1], points[i], (next * step - walked) / Mathf.Max(0.001f, segment));
                    next++;
                }
                walked += segment;
            }
            while (next < count) even[next++] = points[points.Count - 1];
            lanes.Add(new TrafficSystem.Lane { points = even, step = step, speed = speed, spacing = spacing, visibleDistance = visible, firstMesh = firstMesh, meshCount = meshCount });
        }

        private static void BuildAirTraffic(Transform root, Palette palette)
        {
            StructureMeshFactory.Structure body = AddToLibrary(CountrysideFactory.Helicopter(StructureMeshFactory.Surface.Yellow), _library);
            StructureMeshFactory.Structure rotor = AddToLibrary(CountrysideFactory.HelicopterRotor(), _library);
            // Centre, radius, speed, phase. Below the drones and beside the tallest towers.
            float[,] routes =
            {
                { -2050f, 290f, -300f, 1450f, 48f, 0.5f }, { -2100f, 410f, 700f, 900f, 42f, 3.1f }, { 1650f, 190f, 250f, 700f, 40f, 1.2f },
                { 1650f, 330f, 2900f, 850f, 45f, 4.4f }, { 150f, 170f, -1800f, 420f, 34f, 2f },
            };
            for (int i = 0; i < routes.GetLength(0); i++)
            {
                GameObject helicopter = PlaceStructure(root, body, palette, Vector3.zero, 0f);
                GameObject blades = PlaceStructure(helicopter.transform, rotor, palette, new Vector3(0f, 2.2f, 0f), 0f);
                blades.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                SetFloat(blades.AddComponent<Spin>(), "degreesPerSecond", 1500f);
                Circle(helicopter, new Vector3(routes[i, 0], routes[i, 1], routes[i, 2]), routes[i, 3], routes[i, 4], routes[i, 5], -10f);
            }

            StructureMeshFactory.Structure hull = AddToLibrary(CountrysideFactory.Airship(), _library);
            for (int i = 0; i < 2; i++)
            {
                GameObject airship = new GameObject("Airship" + i);
                airship.transform.SetParent(root, false);
                PlaceStructure(airship.transform, hull, palette, Vector3.zero, 0f).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Circle(airship, i == 0 ? new Vector3(-1500f, 455f, 300f) : new Vector3(1700f, 400f, 1500f), i == 0 ? 1500f : 1300f, 13f, i * 2f + 0.8f, 0f);
            }
        }

        private static void Circle(GameObject target, Vector3 center, float radius, float speed, float phase, float bank)
        {
            CirclingFlight flight = target.AddComponent<CirclingFlight>();
            SetFloat(flight, "radius", radius);
            SetFloat(flight, "speed", speed);
            SetFloat(flight, "phase", phase);
            SetFloat(flight, "bank", bank);
            SerializedObject serialized = new SerializedObject(flight);
            serialized.FindProperty("center").vector3Value = center;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            target.transform.position = center + new Vector3(Mathf.Cos(phase), 0f, Mathf.Sin(phase)) * radius;
        }

        /// <summary>Power station with steaming cooling towers, and steam on some roofs of New York.</summary>
        private static void BuildSteam(Transform root, Palette palette)
        {
            System.Random rng = new System.Random(91);
            for (int attempt = 0; attempt < 6000; attempt++)
            {
                Vector2 p = new Vector2(((float)rng.NextDouble() - 0.5f) * 7600f, ((float)rng.NextDouble() - 0.5f) * 7600f);
                float height = _land.Height(p.x, p.y);
                if (height < 0f || height > 9f || _land.Slope(p.x, p.y) > 0.05f || !_land.IsFree(p.x, p.y, 60f)) continue;
                Vector3 at = new Vector3(p.x, height, p.y);
                PlaceStructure(root, AddToLibrary(CountrysideFactory.PowerStation(), _library), palette, at, 0f);
                CreateSteam(root, palette.Vapour, at + new Vector3(-75f, 106f, 0f), 34f, 150f, 12f, 1.6f);
                CreateSteam(root, palette.Vapour, at + new Vector3(35f, 106f, 0f), 34f, 150f, 12f, 1.6f);
                CreateSteam(root, palette.Vapour, at + new Vector3(95f, 136f, 30f), 6f, 50f, 9f, 2.5f);
                break;
            }

            int plumes = 0;
            GameObject newYork = GameObject.Find("Towns/" + Towns[0].Spec.Name);
            foreach (BoxCollider box in newYork.GetComponentsInChildren<BoxCollider>())
            {
                float top = box.center.y + box.size.y * 0.5f;
                if (top < 35f || top > 190f || rng.Next(26) != 0) continue;
                CreateSteam(root, palette.Vapour, box.transform.TransformPoint(new Vector3(box.center.x + box.size.x * 0.25f, top, box.center.z)), 3f, 17f, 5f, 2f);
                if (++plumes == 28) break;
            }
        }

        private static void CreateSteam(Transform parent, Material material, Vector3 position, float startSize, float endSize, float rise, float rate)
        {
            GameObject go = new GameObject("Steam");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(-90f, 0f, 0f));
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 13f);
            main.startSpeed = rise;
            main.startSize = new ParticleSystem.MinMaxCurve(endSize * 0.8f, endSize * 1.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 1f, 1f, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5f;
            shape.radius = startSize * 0.3f;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, startSize / endSize), new Keyframe(1f, 1f)));
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            ParticleSystem.VelocityOverLifetimeModule wind = system.velocityOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = 6f;
            wind.y = 0f;
            wind.z = 2.5f;

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.maxParticleSize = 3f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private struct Town
        {
            public Vector2 Center;
            public CityMeshFactory.CitySpec Spec;

            public Town(float x, float z, CityMeshFactory.CitySpec spec)
            {
                Center = new Vector2(x, z);
                Spec = spec;
            }
        }

        // New York fills the west side of the route, Berlin lies east of it and London north-east.
        // All of them stay clear of the runway (x = 0) and of the gates.
        private static readonly Town[] Towns =
        {
            new Town(-2050f, 350f, new CityMeshFactory.CitySpec
            {
                Name = "NewYork", Style = CityMeshFactory.Style.NewYork, Columns = 22, Rows = 25, Seed = 41, Skyline = true,
                Plots = new[]
                {
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Park, 9, 14, 4, 9),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.EmpireState, 11, 8),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Chrysler, 14, 11),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.TimesSquare, 9, 11),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.OneWorldTrade, 8, 2),
                },
            }),
            new Town(1650f, 250f, new CityMeshFactory.CitySpec
            {
                Name = "Berlin", Style = CityMeshFactory.Style.Berlin, Columns = 14, Rows = 15, Seed = 42, Skyline = true, Bend = 38f,
                Plots = new[]
                {
                    new CityMeshFactory.Plot(CityMeshFactory.Special.River, 0, 8, 14, 1),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Park, 0, 4, 4, 3),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.BrandenburgGate, 4, 5),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Reichstag, 3, 7, 2, 1),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Potsdamer, 5, 3),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Cathedral, 8, 7),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.TvTower, 9, 9),
                },
            }),
            new Town(1650f, 2900f, new CityMeshFactory.CitySpec
            {
                Name = "London", Style = CityMeshFactory.Style.London, Columns = 15, Rows = 15, Seed = 43, Skyline = true, Bend = 48f,
                Plots = new[]
                {
                    new CityMeshFactory.Plot(CityMeshFactory.Special.River, 0, 6, 15, 2),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Park, 0, 10, 3, 3),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Parliament, 2, 5, 2, 1),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.LondonEye, 5, 5),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Shard, 10, 4),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.StPauls, 8, 8),
                    new CityMeshFactory.Plot(CityMeshFactory.Special.Gherkin, 11, 9),
                },
            }),
            new Town(-1900f, 3150f, new CityMeshFactory.CitySpec { Name = "NorthTown", Style = CityMeshFactory.Style.NewYork, Columns = 14, Rows = 7, Seed = 44 }),
            new Town(-1500f, -3350f, new CityMeshFactory.CitySpec { Name = "SouthTown", Style = CityMeshFactory.Style.London, Columns = 9, Rows = 7, Seed = 45, Bend = 25f }),
            new Town(2700f, -2700f, new CityMeshFactory.CitySpec { Name = "SouthEastTown", Style = CityMeshFactory.Style.Berlin, Columns = 9, Rows = 8, Seed = 46, Bend = 25f }),
            new Town(3500f, 750f, new CityMeshFactory.CitySpec { Name = "EastTown", Style = CityMeshFactory.Style.London, Columns = 7, Rows = 9, Seed = 47, Bend = 25f }),
        };

        // Country roads (x, z); they start and end inside the towns' outer avenues.
        private static readonly Vector2[][] CountryRoads =
        {
            new[] { new Vector2(-1500f, -1150f), new Vector2(-1450f, -1900f), new Vector2(-1500f, -2990f) },
            new[] { new Vector2(-1000f, -3300f), new Vector2(-400f, -2900f), new Vector2(0f, -2700f), new Vector2(700f, -2600f), new Vector2(1500f, -2850f), new Vector2(2200f, -2700f) },
            new[] { new Vector2(420f, -2620f), new Vector2(440f, -2250f), new Vector2(520f, -1500f), new Vector2(900f, -900f), new Vector2(1300f, -600f) },
            new[] { new Vector2(2700f, -2270f), new Vector2(2650f, -1500f), new Vector2(2250f, -900f), new Vector2(1950f, -600f) },
            new[] { new Vector2(-1500f, 1850f), new Vector2(-1600f, 2250f), new Vector2(-1800f, 2690f) },
            new[] { new Vector2(1650f, 1120f), new Vector2(1600f, 1550f), new Vector2(1650f, 2010f) },
            new[] { new Vector2(740f, 3350f), new Vector2(-200f, 3300f), new Vector2(-1060f, 3150f) },
            new[] { new Vector2(2490f, 700f), new Vector2(2800f, 760f), new Vector2(3090f, 750f) },
        };

        private struct Village
        {
            public Vector2 Center;
            public float Yaw;
            /// <summary>Where its lane meets a country road or a town.</summary>
            public Vector2 Junction;

            public Village(float x, float z, float yaw, float junctionX, float junctionZ)
            {
                Center = new Vector2(x, z);
                Yaw = yaw;
                Junction = new Vector2(junctionX, junctionZ);
            }
        }

        private static readonly Village[] Villages =
        {
            new Village(-1000f, -2150f, 12f, -1445f, -2050f),
            new Village(-2450f, -2250f, -20f, -1460f, -2300f),
            new Village(-3250f, -3350f, 5f, -2050f, -3380f),
            new Village(-150f, -3450f, 80f, -160f, -2770f),
            new Village(950f, -3400f, 100f, 930f, -2650f),
            new Village(1250f, -1850f, -8f, 475f, -1800f),
            new Village(1850f, -1450f, 25f, 2470f, -1240f),
            new Village(3550f, -1400f, 0f, 2645f, -1480f),
            new Village(3850f, -3350f, 30f, 3250f, -3000f),
            new Village(3650f, 1950f, 95f, 3560f, 1300f),
            new Village(3450f, 3550f, 15f, 2560f, 3400f),
            new Village(-450f, 3950f, 60f, -260f, 3300f),
            new Village(-3500f, 3650f, -15f, -2750f, 3350f),
            new Village(-3650f, 2450f, 35f, -2750f, 2850f),
            new Village(-560f, -2560f, 40f, -300f, -2830f),
        };

        private static Landscape _land;
        private static Vector2 _castle;

        /// <summary>Lane from the edge of a village to the next road.</summary>
        private static Vector2[] Lane(Village village)
        {
            Vector2 delta = village.Junction - village.Center;
            Vector2 side = new Vector2(delta.y, -delta.x) * 0.07f;
            return new[] { village.Center, village.Center + delta * 0.35f + side, village.Center + delta * 0.7f - side * 0.5f, village.Junction };
        }

        private static Landscape CreateLandscape()
        {
            Landscape land = new Landscape(GroundHalfSize);
            // Runway with air base, gates.
            land.AddArea(new Vector2(-70f, -2330f), new Vector2(70f, 2300f), 0f);
            land.AddArea(new Vector2(0f, -2300f), new Vector2(350f, -1440f), 0f);
            foreach (Vector2 gate in GateCenters) land.AddArea(gate - new Vector2(150f, 30f), gate + new Vector2(150f, 30f), 0f);
            foreach (Town town in Towns)
            {
                Vector2 half = CityMeshFactory.Size(town.Spec) * 0.5f;
                List<Vector2> approaches = new List<Vector2>();
                foreach (Vector2[] road in CountryRoads) { approaches.Add(road[0] - town.Center); approaches.Add(road[road.Length - 1] - town.Center); }
                foreach (Village village in Villages) approaches.Add(village.Junction - town.Center);
                CityMeshFactory.Shape(town.Spec, approaches);
                land.AddTown(town.Center, half * 2f, CityMeshFactory.Footprint(town.Spec), CityMeshFactory.CreateWarp(town.Spec));
                if (!CityMeshFactory.TryGetRiver(town.Spec, out float z, out float width)) continue;
                float river = town.Center.y + z;
                // Wider than the river: the streets inside a town wander with its bend.
                land.AddArea(new Vector2(town.Center.x - half.x, river - width * 0.5f - 60f), new Vector2(town.Center.x + half.x, river + width * 0.5f + 60f), -7f);
            }
            land.AddArea(new Vector2(Harbour.x, Harbour.y), new Vector2(Harbour.z, Harbour.w), -9f, true);
            Vector2[][] rivers = Rivers();
            for (int i = 0; i < rivers.Length; i++) land.AddPath(CityMeshFactory.Smooth(rivers[i], 60f), i < 2 ? ThamesWidth : SpreeWidth, true);
            foreach (Vector2[] road in CountryRoads) land.AddPath(CityMeshFactory.Smooth(road, 60f), 24f, false);
            foreach (Village village in Villages)
            {
                land.AddPath(CityMeshFactory.Smooth(Lane(village), 60f), 12f, false);
                // A short thick path is a round clearing.
                land.AddPath(new List<Vector2> { village.Center, village.Center + new Vector2(1f, 0f) }, 400f, false);
            }
            land.Build();
            _castle = land.FindSummit(700f);
            land.Flatten(_castle, 62f, Mathf.Min(land.Height(_castle.x, _castle.y), 350f) - 25f);
            return land;
        }

        private static CityMeshLibrary _library;

        private static void CreateMeshLibrary()
        {
            AssetDatabase.DeleteAsset(CityLibraryPath);
            _library = ScriptableObject.CreateInstance<CityMeshLibrary>();
            AssetDatabase.CreateAsset(_library, CityLibraryPath);
        }

        private static void BuildGround(Palette palette)
        {
            GameObject root = new GameObject("Ground");
            for (int x = 0; x < Landscape.TileCount; x++)
            {
                for (int z = 0; z < Landscape.TileCount; z++)
                {
                    Mesh mesh = _land.CreateTile(x, z);
                    AssetDatabase.AddObjectToAsset(mesh, _library);
                    GameObject tile = new GameObject("Tile_" + x + z);
                    tile.transform.SetParent(root.transform, false);
                    tile.AddComponent<MeshFilter>().sharedMesh = mesh;
                    tile.AddComponent<MeshRenderer>().sharedMaterial = palette.Ground;
                    tile.AddComponent<MeshCollider>().sharedMesh = mesh;
                    tile.AddComponent<TerrainSurface>();
                    tile.isStatic = true;
                }
            }
        }

        private static void BuildCountryside(Palette palette)
        {
            Transform root = new GameObject("Countryside").transform;

            StructureMeshFactory.Builder lanes = new StructureMeshFactory.Builder { UseSwatches = true };
            for (int i = 0; i < Villages.Length; i++)
            {
                CityMeshFactory.AddRibbon(lanes, Lane(Villages[i]), 9f, 0.30f + i * 0.005f, StructureMeshFactory.Surface.Asphalt);
                PlaceStructure(root, AddToLibrary(CountrysideFactory.Village("SM_Village_" + i.ToString("00"), 300 + i), _library), palette,
                    new Vector3(Villages[i].Center.x, 0f, Villages[i].Center.y), Villages[i].Yaw);
            }
            PlaceStructure(root, AddToLibrary(lanes.Build("SM_Lanes"), _library), palette, Vector3.zero, 0f);

            List<List<Vector2>> roads = new List<List<Vector2>>();
            foreach (Vector2[] road in CountryRoads) roads.Add(CityMeshFactory.Smooth(road, 42f));
            PlaceStructure(root, AddToLibrary(CountrysideFactory.Avenues("SM_Avenues", roads, 18f, _land), _library), palette, Vector3.zero, 0f);

            // Farms on level ground, turbines on the hills, the castle on the highest summit.
            StructureMeshFactory.Structure[] farms = new StructureMeshFactory.Structure[3];
            for (int i = 0; i < farms.Length; i++) farms[i] = AddToLibrary(CountrysideFactory.Farm("SM_Farm_" + i, 350 + i), _library);
            StructureMeshFactory.Structure tower = AddToLibrary(CountrysideFactory.TurbineTower(), _library);
            StructureMeshFactory.Structure rotor = AddToLibrary(CountrysideFactory.TurbineRotor(), _library);
            System.Random rng = new System.Random(78);
            List<Vector2> taken = new List<Vector2>();
            int farmCount = 0, turbineCount = 0;
            for (int attempt = 0; attempt < 4000; attempt++)
            {
                Vector2 p = new Vector2(((float)rng.NextDouble() - 0.5f) * 8500f, ((float)rng.NextDouble() - 0.5f) * 8500f);
                float height = _land.Height(p.x, p.y);
                if ((p - _castle).sqrMagnitude < 200f * 200f) continue;
                bool level = height >= 0f && height < 14f && _land.Slope(p.x, p.y) < 0.07f && _land.IsFree(p.x, p.y, 42f);
                bool windy = height > 70f && height < 230f && _land.Slope(p.x, p.y) < 0.45f;
                if (!level && !windy) continue;
                float spacing = level ? 230f : 260f;
                if (taken.Exists(o => (o - p).sqrMagnitude < spacing * spacing)) continue;
                if (level && farmCount < 40)
                {
                    PlaceStructure(root, farms[farmCount % farms.Length], palette, new Vector3(p.x, height, p.y), rng.Next(360));
                    farmCount++;
                }
                else if (windy && turbineCount < 26)
                {
                    GameObject mast = PlaceStructure(root, tower, palette, new Vector3(p.x, height, p.y), 215f);
                    GameObject blades = PlaceStructure(mast.transform, rotor, palette, new Vector3(0f, 79f, 6f), 0f);
                    blades.transform.localRotation = Quaternion.Euler(0f, 0f, rng.Next(120));
                    blades.AddComponent<Spin>();
                    turbineCount++;
                }
                else
                {
                    continue;
                }
                taken.Add(p);
            }
            PlaceStructure(root, AddToLibrary(CountrysideFactory.Castle(), _library), palette,
                new Vector3(_castle.x, _land.Height(_castle.x, _castle.y), _castle.y), 30f);

            const int squares = 9;
            float size = GroundHalfSize * 2f / squares;
            for (int x = 0; x < squares; x++)
            {
                for (int z = 0; z < squares; z++)
                {
                    Vector2 center = new Vector2((x + 0.5f) * size - GroundHalfSize, (z + 0.5f) * size - GroundHalfSize);
                    StructureMeshFactory.Structure woods = CountrysideFactory.Woods("SM_Woods_" + x + z, center, size, 2600, 600 + x * squares + z, _land);
                    if (woods != null) PlaceStructure(root, AddToLibrary(woods, _library), palette, new Vector3(center.x, 0f, center.y), 0f);
                }
            }
            for (int i = 0; i < 12; i++)
            {
                GameObject slope = PlaceStructure(root, AddToLibrary(CountrysideFactory.MountainWoods("SM_MountainWoods_" + i.ToString("00"), i, 12, GroundHalfSize, 1300), _library), palette, Vector3.zero, 0f);
                slope.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            AssetDatabase.SaveAssets();
        }

        private const float ThamesWidth = 216f;
        private const float SpreeWidth = 98f;

        // The Thames comes down from the eastern mountains, crosses London and ends in New York's
        // harbour; the Spree crosses Berlin and joins it.
        private static Vector2[][] Rivers()
        {
            float spree = RiverZ(Towns[1]), thames = RiverZ(Towns[2]);
            float berlin = CityMeshFactory.Size(Towns[1].Spec).x * 0.5f, london = CityMeshFactory.Size(Towns[2].Spec).x * 0.5f;
            return new[]
            {
                new[] { new Vector2(1650f + london, thames), new Vector2(3300f, thames + 60f), new Vector2(4900f, 2500f) },
                new[] { new Vector2(1650f - london, thames), new Vector2(200f, 2830f), new Vector2(-350f, 2600f), new Vector2(-600f, 1840f) },
                new[] { new Vector2(1650f + berlin, spree), new Vector2(2900f, 40f), new Vector2(3500f, -180f), new Vector2(4900f, -250f) },
                new[] { new Vector2(1650f - berlin, spree), new Vector2(570f, 700f), new Vector2(560f, 1700f), new Vector2(480f, 2820f) },
            };
        }

        private static float RiverZ(Town town)
        {
            CityMeshFactory.TryGetRiver(town.Spec, out float z, out float _);
            return town.Center.y + z;
        }

        // Water around New York (x min, z min, x max, z max).
        private static readonly Vector4 Harbour = new Vector4(-3680f, -1540f, -530f, 1880f);

        /// <summary>A district's details are drawn while it fills this share of the picture's height (halved by the LOD bias of 2).</summary>
        private const float DetailShare = 0.18f;

        private const string CityLibraryPath = "Assets/Art/Meshes/CityMeshes.asset";

        private static void BuildTowns(Palette palette)
        {
            // Meshes of earlier versions lay in the folder one by one.
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/Art/Meshes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileName(path);
                foreach (string old in new[] { "SM_Block", "SM_Skyscraper", "SM_Metropolis", "SM_EastCity", "SM_SouthTown", "SM_NorthTown", "SM_HarbourTown", "SM_Forest", "SM_CountryRoads" })
                {
                    if (!file.StartsWith(old)) continue;
                    AssetDatabase.DeleteAsset(path);
                    break;
                }
            }
            CityMeshLibrary library = _library;

            GameObject root = new GameObject("Towns");
            foreach (Town town in Towns)
            {
                GameObject townRoot = new GameObject(town.Spec.Name);
                townRoot.transform.SetParent(root.transform, false);
                townRoot.transform.position = new Vector3(town.Center.x, 0f, town.Center.y);
                foreach (CityMeshFactory.Chunk chunk in CityMeshFactory.CreateCity(town.Spec))
                {
                    PlaceStructure(townRoot.transform, AddToLibrary(chunk.Main, library), palette, Vector3.zero, 0f);
                    if (chunk.Detail.Mesh.vertexCount == 0)
                    {
                        Object.DestroyImmediate(chunk.Detail.Mesh);
                        continue;
                    }

                    // Cars, trees and chimneys vanish where they are smaller than a pixel.
                    GameObject detail = PlaceStructure(townRoot.transform, AddToLibrary(chunk.Detail, library), palette, Vector3.zero, 0f);
                    Renderer detailRenderer = detail.GetComponent<Renderer>();
                    detailRenderer.shadowCastingMode = ShadowCastingMode.Off;
                    LODGroup lod = detail.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(DetailShare, new[] { detailRenderer }) });
                    lod.RecalculateBounds();
                }
            }

            StructureMeshFactory.Builder country = new StructureMeshFactory.Builder();
            for (int i = 0; i < CountryRoads.Length; i++)
            {
                // Slightly below the town streets, each at its own height so junctions never flicker.
                CityMeshFactory.AddRibbon(country, CountryRoads[i], 22f, 0.45f + i * 0.02f, StructureMeshFactory.Surface.Road);
            }
            Vector2[][] rivers = Rivers();
            for (int i = 0; i < rivers.Length; i++)
            {
                CityMeshFactory.AddRibbon(country, rivers[i], (i < 2 ? ThamesWidth : SpreeWidth) + 30f, CityMeshFactory.WaterHeight - 0.05f - i * 0.02f, StructureMeshFactory.Surface.Water);
            }
            country.Flat(new Vector3((Harbour.x + Harbour.z) * 0.5f, CityMeshFactory.WaterHeight, (Harbour.y + Harbour.w) * 0.5f),
                Harbour.z - Harbour.x + 160f, Harbour.w - Harbour.y + 160f, StructureMeshFactory.Surface.Water);
            // Quay walls below the streets of New York. They reach below the water and would stand in front of the mirror image.
            StructureMeshFactory.Builder quays = new StructureMeshFactory.Builder();
            foreach (Vector4 block in CityMeshFactory.Footprint(Towns[0].Spec))
            {
                Vector2 quay = new Vector2(block.z - block.x + 3f, block.w - block.y + 3f);
                quays.Tower(new Vector3(Towns[0].Center.x + (block.x + block.z) * 0.5f, -9f, Towns[0].Center.y + (block.y + block.w) * 0.5f), quay, quay, 9.3f,
                    StructureMeshFactory.Surface.Concrete, StructureMeshFactory.Surface.Concrete, false);
            }
            PlaceStructure(root.transform, AddToLibrary(country.Build("SM_Country"), library), palette, Vector3.zero, 0f);
            PlaceStructure(root.transform, AddToLibrary(quays.Build("SM_Quays"), library), palette, Vector3.zero, 0f).layer = WaterMirror.UnmirroredLayer;
            PlaceStructure(root.transform, AddToLibrary(CityMeshFactory.StatueOfLiberty(), library), palette, new Vector3(-780f, -2f, -1360f), 200f);

            AssetDatabase.SaveAssets();
        }

        private static StructureMeshFactory.Structure AddToLibrary(StructureMeshFactory.Structure structure, CityMeshLibrary library)
        {
            // 16-bit storage: about a centimetre of precision per district at a third of the size.
            MeshUtility.SetMeshCompression(structure.Mesh, ModelImporterMeshCompression.Low);
            AssetDatabase.AddObjectToAsset(structure.Mesh, library);
            return structure;
        }

        private static void BuildAirBase(Palette palette)
        {
            // East of the runway, before the first gate. Hangar doors (+Z) face the runway.
            GameObject root = new GameObject("AirBase");
            Transform parent = root.transform;
            // Paved area with taxiways to the runway and yellow guide lines.
            StructureMeshFactory.Builder ground = new StructureMeshFactory.Builder();
            ground.Flat(new Vector3(190f, 0.4f, -1850f), 290f, 720f, StructureMeshFactory.Surface.Concrete);
            ground.Flat(new Vector3(38f, 0.45f, -2120f), 30f, 40f, StructureMeshFactory.Surface.Asphalt);
            ground.Flat(new Vector3(38f, 0.45f, -1620f), 30f, 40f, StructureMeshFactory.Surface.Asphalt);
            ground.Flat(new Vector3(85f, 0.52f, -1870f), 44f, 540f, StructureMeshFactory.Surface.Asphalt);
            ground.Flat(new Vector3(85f, 0.62f, -1870f), 1.2f, 520f, StructureMeshFactory.Surface.White);
            PlaceStructure(parent, SaveStructure(ground.Build("SM_AirBaseGround")), palette, Vector3.zero, 0f);

            StructureMeshFactory.Structure hangar = SaveStructure(StructureMeshFactory.Hangar());
            for (int i = 0; i < 6; i++)
            {
                PlaceStructure(parent, hangar, palette, new Vector3(265f, 0.4f, -2150f + i * 84f), -90f);
            }
            PlaceStructure(parent, SaveStructure(StructureMeshFactory.ControlTower()), palette, new Vector3(215f, 0.4f, -1630f), -90f);
            PlaceStructure(parent, SaveStructure(StructureMeshFactory.RadarStation()), palette, new Vector3(295f, 0.4f, -1560f), 0f);
            PlaceStructure(parent, SaveStructure(StructureMeshFactory.FuelDepot()), palette, new Vector3(235f, 0.4f, -1530f), 0f);

            // Parked jets in front of the hangars.
            Mesh jet = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Meshes/SM_PlayerJet.asset");
            for (int i = 0; i < 8; i++)
            {
                GameObject parked = new GameObject("ParkedJet_" + i);
                parked.transform.SetParent(parent, false);
                parked.transform.SetPositionAndRotation(new Vector3(150f, 2f, -2160f + i * 58f), Quaternion.Euler(0f, -65f, 0f));
                parked.AddComponent<MeshFilter>().sharedMesh = jet;
                parked.AddComponent<MeshRenderer>().sharedMaterials = palette.Jet;
            }
        }

        // The red and white training gates spoil the realistic look; set to true to get them back.
        private static readonly bool TrainingGates = false;

        private static void BuildGates(Palette palette)
        {
            GameObject root = new GameObject("Gates");
            StructureMeshFactory.Structure gate = SaveStructure(StructureMeshFactory.Gate(120f, 420f));
            for (int i = 0; i < GateCenters.Length; i++)
            {
                PlaceStructure(root.transform, gate, palette, new Vector3(GateCenters[i].x, 0f, GateCenters[i].y), 0f);
            }
        }

        private static StructureMeshFactory.Structure SaveStructure(StructureMeshFactory.Structure structure)
        {
            structure.Mesh = ReplaceMeshAsset("Assets/Art/Meshes/" + structure.Mesh.name + ".asset", structure.Mesh);
            return structure;
        }

        private static GameObject PlaceStructure(Transform parent, StructureMeshFactory.Structure structure, Palette palette, Vector3 localPosition, float yaw)
        {
            GameObject go = new GameObject(structure.Mesh.name.Substring(3));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = structure.Mesh;

            Material[] materials = new Material[structure.Surfaces.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = palette.Surfaces[(int)structure.Surfaces[i]];
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;

            foreach (Bounds bounds in structure.Colliders)
            {
                BoxCollider box = go.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
            }
            return go;
        }

        private static Mesh ReplaceMeshAsset(string path, Mesh mesh)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);

            // 16-bit storage: about a centimetre of precision per district at a third of the file size.
            if (mesh.name.StartsWith("SM_") && mesh.vertexCount > 3000 && !mesh.name.StartsWith("SM_Mountains"))
            {
                MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low);
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static GameObject BuildJetPrefab(Palette palette)
        {
            GameObject root = new GameObject("PlayerJet");

            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            // The whole model is one mesh with one material slot per JetMeshFactory.Part.
            GameObject hullGo = new GameObject("Hull");
            hullGo.transform.SetParent(visual, false);
            MeshFilter filter = hullGo.AddComponent<MeshFilter>();
            filter.sharedMesh = ReplaceMeshAsset("Assets/Art/Meshes/SM_PlayerJet.asset", JetMeshFactory.CreateJetMesh());
            MeshRenderer hullRenderer = hullGo.AddComponent<MeshRenderer>();
            hullRenderer.sharedMaterials = palette.Jet;
            hullRenderer.shadowCastingMode = ShadowCastingMode.On;
            hullRenderer.receiveShadows = true;

            Mesh flameMesh = ReplaceMeshAsset("Assets/Art/Meshes/SM_JetFlame.asset", JetMeshFactory.CreateFlameMesh());
            Transform flameLeft = CreateFlamePivot(visual, "FlamePivotLeft", new Vector3(-0.55f, 0.02f, -6.78f), flameMesh, palette.JetFlame);
            Transform flameRight = CreateFlamePivot(visual, "FlamePivotRight", new Vector3(0.55f, 0.02f, -6.78f), flameMesh, palette.JetFlame);
            // The same shape, wider and longer, bends the view through the hot air.
            for (int side = -1; side <= 1; side += 2)
            {
                Transform haze = CreateFlamePivot(visual, side < 0 ? "HeatHazeLeft" : "HeatHazeRight", new Vector3(side * 0.6f, 0.02f, -6.6f), flameMesh, palette.HeatHaze);
                haze.localScale = new Vector3(2.6f, 2.6f, 9f);
                haze.GetChild(0).gameObject.layer = WaterMirror.UnmirroredLayer; // needs the finished picture, which the mirror has not
            }
            Transform glowLeft = CreateGlowQuad(visual, "ExhaustGlowLeft", new Vector3(-0.55f, 0.02f, -6.8f), palette.Glow);
            Transform glowRight = CreateGlowQuad(visual, "ExhaustGlowRight", new Vector3(0.55f, 0.02f, -6.8f), palette.Glow);

            Light lightLeft = CreateEngineLight(visual, "EngineLightLeft", new Vector3(-0.55f, 0.02f, EngineLightZ));
            Light lightRight = CreateEngineLight(visual, "EngineLightRight", new Vector3(0.55f, 0.02f, EngineLightZ));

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
            JetMissiles missiles = root.AddComponent<JetMissiles>();
            JetBomb bomb = root.AddComponent<JetBomb>();
            JetAudio audio = root.AddComponent<JetAudio>();
            JetHealth health = root.AddComponent<JetHealth>();
            JetSpeedFx speedFx = root.AddComponent<JetSpeedFx>();
            TrailRenderer vapourLeft = CreateTrail(visual, "VapourLeft", new Vector3(-5.84f, -0.24f, -3.3f), palette.Vapour, 3.2f, 0.26f);
            TrailRenderer vapourRight = CreateTrail(visual, "VapourRight", new Vector3(5.84f, -0.24f, -3.3f), palette.Vapour, 3.2f, 0.26f);

            TrailRenderer contrailLeft = CreateTrail(visual, "ContrailLeft", new Vector3(-0.55f, 0.02f, -14f), palette.Vapour, 7f, 1.1f);
            TrailRenderer contrailRight = CreateTrail(visual, "ContrailRight", new Vector3(0.55f, 0.02f, -14f), palette.Vapour, 7f, 1.1f);
            foreach (TrailRenderer contrail in new[] { contrailLeft, contrailRight })
            {
                contrail.endWidth = 9f;
                contrail.minVertexDistance = 12f;
            }

            JetNavLights navLights = root.AddComponent<JetNavLights>();
            SetObjectReference(navLights, "left", CreateGlowQuad(visual, "NavLeft", new Vector3(-5.72f, -0.17f, -1.25f), palette.Glow));
            SetObjectReference(navLights, "right", CreateGlowQuad(visual, "NavRight", new Vector3(5.72f, -0.17f, -1.25f), palette.Glow));
            SetObjectReference(navLights, "tail", CreateGlowQuad(visual, "NavTail", new Vector3(1.88f, 2.56f, -6.14f), palette.Glow));
            SetObjectReference(navLights, "beacon", CreateGlowQuad(visual, "Beacon", new Vector3(0f, 1.12f, -1.3f), palette.Glow));
            foreach (string lamp in new[] { "NavLeft", "NavRight", "NavTail", "Beacon" }) visual.Find(lamp).localScale = Vector3.one * 0.34f;

            SetObjectReference(flight, "input", input);
            SetObjectReference(jetVisual, "flight", flight);
            SetObjectReferenceArray(jetVisual, "flamePivots", new Object[] { flameLeft, flameRight });
            SetObjectReferenceArray(jetVisual, "glowQuads", new Object[] { glowLeft, glowRight });
            SetObjectReferenceArray(jetVisual, "engineLights", new Object[] { lightLeft, lightRight });
            AudioBank bank = AudioSetup.LoadBank();
            SetObjectReference(audio, "bank", bank);
            foreach (MonoBehaviour part in new MonoBehaviour[] { root.AddComponent<JetEngineAudio>(), root.AddComponent<AirflowAudio>() })
            {
                SetObjectReference(part, "flight", flight);
                SetObjectReference(part, "health", health);
                SetObjectReference(part, "bank", bank);
            }
            JetDamageFx damageFx = root.AddComponent<JetDamageFx>();
            SetObjectReference(damageFx, "health", health);
            SetObjectReference(damageFx, "flight", flight);
            SetObjectReference(damageFx, "smokeMaterial", palette.Condensation);
            WarningAudio warning = root.AddComponent<WarningAudio>();
            SetObjectReference(warning, "flight", flight);
            SetObjectReference(warning, "health", health);
            SetObjectReference(gun, "input", input);
            SetObjectReference(gun, "flight", flight);
            SetObjectReferenceArray(gun, "muzzles", new Object[] { muzzleLeft, muzzleRight });
            SetObjectReference(gun, "tracerMaterial", palette.Tracer);
            SetObjectReference(missiles, "input", input);
            SetObjectReference(missiles, "gun", gun);
            Object[] racks = new Object[JetMissiles.RailPositions.Length];
            Mesh missile = null;
            for (int i = 0; i < racks.Length; i++)
            {
                // Left and right share one mesh. Replacing the asset twice would leave the first one empty.
                if (i % 2 == 0) missile = ReplaceMeshAsset("Assets/Art/Meshes/SM_JetMissile" + i / 2 + ".asset", JetMeshFactory.CreateMissileMesh(i));
                racks[i] = CreateStore(visual, "Missile_" + i, JetMissiles.RailPositions[i], missile, palette);
            }
            SetObjectReferenceArray(missiles, "racks", racks);
            SetObjectReference(bomb, "input", input);
            SetObjectReference(bomb, "gun", gun);
            SetObjectReference(bomb, "rack", CreateStore(visual, "Bomb", JetBomb.RackPosition,
                ReplaceMeshAsset("Assets/Art/Meshes/SM_JetBomb.asset", JetMeshFactory.CreateBombMesh()), palette));
            SetObjectReference(missiles, "bodyMaterial", palette.Surfaces[(int)StructureMeshFactory.Surface.White]);
            SetObjectReference(missiles, "smokeMaterial", palette.Vapour);
            SetObjectReference(missiles, "flameMaterial", palette.Glow);
            SetObjectReference(respawn, "flight", flight);
            SetObjectReference(respawn, "input", input);
            SetObjectReference(health, "flight", flight);
            SetObjectReference(health, "respawn", respawn);
            SetObjectReference(health, "gun", gun);
            SetObjectReference(health, "visual", visual.gameObject);
            SetObjectReference(speedFx, "flight", flight);
            SetObjectReference(speedFx, "respawn", respawn);
            SetObjectReferenceArray(speedFx, "wingTrails", new Object[] { vapourLeft, vapourRight });
            SetObjectReference(speedFx, "streakMaterial", palette.AirStreak);
            SetObjectReferenceArray(speedFx, "contrails", new Object[] { contrailLeft, contrailRight });
            JetVapour vapour = root.AddComponent<JetVapour>();
            SetObjectReference(vapour, "flight", flight);
            SetObjectReference(vapour, "wing", CreateVapour(visual, "WingVapour", VapourMeshFactory.CreateWingVapour(), palette.WingVapour));
            SetObjectReference(vapour, "cone", CreateVapour(visual, "VapourCone", VapourMeshFactory.CreateCone(), palette.VapourCone));

            JetControlSurfaces surfaces = root.AddComponent<JetControlSurfaces>();
            SetObjectReference(surfaces, "flight", flight);
            Material skin = palette.Jet[(int)JetMeshFactory.Part.Skin];
            SetObjectReferenceArray(surfaces, "ailerons", CreateControlPair(visual, JetMeshFactory.ControlSurface.Aileron, skin));
            SetObjectReferenceArray(surfaces, "tailplanes", CreateControlPair(visual, JetMeshFactory.ControlSurface.Tailplane, skin));
            SetObjectReferenceArray(surfaces, "rudders", CreateControlPair(visual, JetMeshFactory.ControlSurface.Rudder, skin));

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

        /// <summary>Starts switched off; JetVapour shows it when the air condenses.</summary>
        private static Renderer CreateVapour(Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ReplaceMeshAsset("Assets/Art/Meshes/" + mesh.name + ".asset", mesh);
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        /// <summary>Left and right surface, each under a pivot on its hinge line.</summary>
        /// <summary>Something that hangs on the jet and disappears when it is fired.</summary>
        private static GameObject CreateStore(Transform parent, string name, Vector3 position, Mesh mesh, Palette palette)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = palette.Jet;
            return go;
        }

        private static Object[] CreateControlPair(Transform parent, JetMeshFactory.ControlSurface surface, Material skin)
        {
            Object[] pivots = new Object[2];
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                JetMeshFactory.GetHinge(surface, side, out Vector3 position, out Vector3 axis);
                Transform pivot = new GameObject(surface + (side < 0 ? "Left" : "Right")).transform;
                pivot.SetParent(parent, false);
                pivot.localPosition = position;
                pivot.localRotation = Quaternion.FromToRotation(Vector3.right, axis);
                pivots[i] = pivot;

                Mesh mesh = JetMeshFactory.CreateControlSurface(surface, side);
                GameObject go = new GameObject("Mesh");
                go.transform.SetParent(pivot, false);
                // Undo the pivot, so the vertices keep their place on the hull.
                go.transform.localRotation = Quaternion.Inverse(pivot.localRotation);
                go.transform.localPosition = go.transform.localRotation * -position;
                go.AddComponent<MeshFilter>().sharedMesh = ReplaceMeshAsset("Assets/Art/Meshes/" + mesh.name + ".asset", mesh);
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = skin;
                renderer.shadowCastingMode = ShadowCastingMode.On;
            }
            return pivots;
        }

        private static TrailRenderer CreateTrail(Transform parent, string name, Vector3 localPosition, Material material, float seconds, float width)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = seconds;
            trail.widthMultiplier = 1f;
            trail.startWidth = width;
            trail.endWidth = width * 3f; // vapour spreads out behind the wing
            trail.minVertexDistance = 3f;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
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

        /// <summary>Well behind the nozzles: close to them the light burned out the tail between the engines.</summary>
        private const float EngineLightZ = -11f;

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
            SetObjectReference(hud, "missiles", jet.GetComponent<JetMissiles>());
            SetObjectReference(hud, "bomb", jet.GetComponent<JetBomb>());
            SetObjectReference(hud, "health", jet.GetComponent<JetHealth>());

            BuildWaterMirror();
            GraphicsOptions options = new GameObject("GraphicsOptions").AddComponent<GraphicsOptions>();
            SetObjectReference(options, "volume", Object.FindAnyObjectByType<Volume>());
            SetObjectReference(options, "input", jet.GetComponent<JetInputReader>());
        }

        private const string MirrorRendererPath = "Assets/Settings/PC_MirrorRenderer.asset";

        /// <summary>Reflections in harbour and rivers: a second, cheaper renderer and the boxes where there is water.</summary>
        private static void BuildWaterMirror()
        {
            WaterMirror mirror = new GameObject("WaterMirror").AddComponent<WaterMirror>();
            SerializedObject so = new SerializedObject(mirror);
            so.FindProperty("waterHeight").floatValue = CityMeshFactory.WaterHeight;
            so.FindProperty("rendererIndex").intValue = RegisterMirrorRenderer();
            List<Bounds> boxes = WaterBoxes();
            SerializedProperty list = so.FindProperty("water");
            list.arraySize = boxes.Count;
            for (int i = 0; i < boxes.Count; i++) list.GetArrayElementAtIndex(i).boundsValue = boxes[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static List<Bounds> WaterBoxes()
        {
            List<Bounds> boxes = new List<Bounds>();
            Add(new Vector2(Harbour.x, Harbour.y), new Vector2(Harbour.z, Harbour.w), 80f);
            Vector2[][] rivers = Rivers();
            foreach (Vector2[] river in rivers)
                for (int i = 1; i < river.Length; i++) Add(river[i - 1], river[i], 150f);
            // The parts inside London and Berlin, between two country rivers.
            Add(rivers[0][0], rivers[1][0], 150f);
            Add(rivers[2][0], rivers[3][0], 150f);
            return boxes;

            void Add(Vector2 a, Vector2 b, float margin)
            {
                Bounds box = new Bounds(new Vector3(a.x, CityMeshFactory.WaterHeight, a.y), Vector3.zero);
                box.Encapsulate(new Vector3(b.x, CityMeshFactory.WaterHeight, b.y));
                box.Expand(new Vector3(margin * 2f, 0.5f, margin * 2f));
                boxes.Add(box);
            }
        }

        /// <summary>A copy of the game renderer without ambient occlusion. Returns its place in the pipeline asset.</summary>
        private static int RegisterMirrorRenderer()
        {
            UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MirrorRendererPath);
            if (data == null)
            {
                AssetDatabase.CopyAsset("Assets/Settings/PC_Renderer.asset", MirrorRendererPath);
                data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MirrorRendererPath);
                SerializedObject copy = new SerializedObject(data);
                SerializedProperty features = copy.FindProperty("m_RendererFeatures"), map = copy.FindProperty("m_RendererFeatureMap");
                for (int i = features.arraySize - 1; i >= 0; i--)
                {
                    Object feature = features.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (feature is AtmosphereFeature) continue;
                    features.GetArrayElementAtIndex(i).objectReferenceValue = null;
                    features.DeleteArrayElementAtIndex(i);
                    map.DeleteArrayElementAtIndex(i);
                    if (feature != null) Object.DestroyImmediate(feature, true);
                }
                copy.ApplyModifiedPropertiesWithoutUndo();
                data.SetDirty();
                EditorUtility.SetDirty(data);
            }

            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            SerializedObject so = new SerializedObject(pipeline);
            SerializedProperty renderers = so.FindProperty("m_RendererDataList");
            int index = 0;
            while (index < renderers.arraySize && renderers.GetArrayElementAtIndex(index).objectReferenceValue != data) index++;
            if (index == renderers.arraySize)
            {
                // A deleted copy leaves an empty place behind: take that one again.
                for (index = 1; index < renderers.arraySize && renderers.GetArrayElementAtIndex(index).objectReferenceValue != null;) index++;
                if (index >= renderers.arraySize) renderers.arraySize = index + 1;
                renderers.GetArrayElementAtIndex(index).objectReferenceValue = data;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pipeline);
            }
            AssetDatabase.SaveAssets();
            return index;
        }

        // ------------------------------------------------------------------ combat range

        private static ExplosionDirector BuildCombatFx(Palette palette)
        {
            GameObject fxGo = new GameObject("CombatFx");
            SetObjectReference(fxGo.AddComponent<CombatFx>(), "smokeShader", Shader.Find("JetWars/Smoke"));
            new GameObject("FallingWrecks").AddComponent<FallingWrecks>();
            new GameObject("PerformanceGuard").AddComponent<PerformanceGuard>();

            SetObjectReference(new GameObject("FlybyAudio").AddComponent<FlybyAudio>(), "bank", AudioSetup.LoadBank());

            GameObject fireGo = new GameObject("EnemyFire");
            EnemyFire enemyFire = fireGo.AddComponent<EnemyFire>();
            SetObjectReference(enemyFire, "tracerMaterial", palette.EnemyTracer);
            return ExplosionSetup.Build(AudioSetup.LoadBank(), CityMeshFactory.WaterHeight);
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

            // Hull, coloured parts and glowing sensor are the three submeshes of one model.
            GameObject model = new GameObject("Model");
            model.transform.SetParent(visual, false);
            model.AddComponent<MeshFilter>().sharedMesh = ReplaceMeshAsset("Assets/Art/Meshes/SM_Drone.asset", JetMeshFactory.CreateDroneMesh());
            model.AddComponent<MeshRenderer>().sharedMaterials = new[] { palette.TargetBody, palette.TargetAccent, palette.TargetCore };

            PracticeTarget target = root.AddComponent<PracticeTarget>();
            SetObjectReference(target, "visual", visual);
            SetFloat(target, "maxHealth", 100f);
            SetFloat(target, "respawnDelay", 8f);
            root.AddComponent<DroneBrain>();
            root.transform.localScale = Vector3.one * 1.5f; // readable from further away

            // Thin exhaust trail: makes the drone's course readable from afar.
            TrailRenderer trail = CreateTrail(visual, "Exhaust", new Vector3(0f, 0f, -5.4f), palette.Vapour, 1.4f, 0.5f);
            trail.startColor = new Color(1f, 0.75f, 0.6f, 0.55f);
            trail.endColor = new Color(1f, 1f, 1f, 0f);
            trail.emitting = true;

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
