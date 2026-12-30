using System.IO;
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
            Texture2D grid = CreateOrUpdateGroundTexture();
            // 45 tiles across 9000 m -> 200 m per tile -> 25 m major grid, 6.25 m minor grid.
            Material ground = CreateLitMaterial("M_Ground", new Color(0.85f, 0.9f, 0.88f), 0f, 0.08f, null, grid, new Vector2(45f, 45f));

            return new Palette
            {
                Ground = ground,
                JetBody = CreateLitMaterial("M_JetBody", new Color(0.10f, 0.115f, 0.14f), 0.55f, 0.70f),
                JetAccent = CreateLitMaterial("M_JetAccent", new Color(0.80f, 0.20f, 0.025f), 0.20f, 0.55f),
                JetCockpit = CreateLitMaterial("M_JetCockpit", new Color(0.015f, 0.035f, 0.055f), 0.40f, 0.95f),
                JetEngine = CreateLitMaterial("M_JetEngine", new Color(0.03f, 0.03f, 0.035f), 0.80f, 0.60f),
                JetFlame = CreateLitMaterial("M_JetFlame", new Color(0.8f, 0.3f, 0.05f), 0f, 0.2f, new Color(5f, 1.6f, 0.3f)),
                // HDR colour so the tracer glows through the bloom pass.
                Tracer = CreateUnlitMaterial("M_Tracer", new Color(6f, 2.6f, 0.55f, 1f)),
                BlockLight = CreateLitMaterial("M_BlockLight", new Color(0.22f, 0.24f, 0.25f), 0f, 0.12f),
                BlockDark = CreateLitMaterial("M_BlockDark", new Color(0.10f, 0.11f, 0.12f), 0f, 0.12f),
                BlockAccent = CreateLitMaterial("M_BlockAccent", new Color(0.65f, 0.16f, 0.03f), 0f, 0.20f),
                Gate = CreateLitMaterial("M_Gate", new Color(0.75f, 0.62f, 0.08f), 0.1f, 0.35f),
                // Target materials keep the emission keyword enabled (black = no glow) so the
                // hit flash can drive _EmissionColor through a MaterialPropertyBlock.
                TargetBody = CreateLitMaterial("M_TargetBody", new Color(0.15f, 0.16f, 0.18f), 0.5f, 0.6f, Color.black),
                TargetAccent = CreateLitMaterial("M_TargetAccent", new Color(0.62f, 0.13f, 0.03f), 0.25f, 0.5f, Color.black),
                TargetCore = CreateLitMaterial("M_TargetCore", new Color(0.12f, 0.03f, 0.01f), 0f, 0.3f, new Color(4.5f, 1.3f, 0.28f)),
            };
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
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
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

        private static Texture2D CreateOrUpdateGroundTexture()
        {
            const string path = "Assets/Art/Textures/T_GroundGrid.png";

            if (!File.Exists(path))
            {
                const int size = 512;
                Color background = new Color(0.38f, 0.42f, 0.40f, 1f);
                Color minor = new Color(0.44f, 0.49f, 0.46f, 1f);
                Color major = new Color(0.56f, 0.65f, 0.58f, 1f);

                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        bool majorLine = (x % 64 == 0) || (y % 64 == 0);
                        bool minorLine = (x % 16 == 0) || (y % 16 == 0);
                        pixels[y * size + x] = majorLine ? major : (minorLine ? minor : background);
                    }
                }
                texture.SetPixels(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ scene setup

        private static void ConfigureSceneLighting(Palette palette)
        {
            Material skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            if (skybox == null)
            {
                Shader skyShader = Shader.Find("Skybox/Procedural");
                if (skyShader != null)
                {
                    string path = "Assets/Art/Materials/M_Skybox.mat";
                    skybox = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (skybox == null)
                    {
                        skybox = new Material(skyShader);
                        AssetDatabase.CreateAsset(skybox, path);
                    }
                }
            }
            RenderSettings.skybox = skybox;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 2500f;
            RenderSettings.fogEndDistance = 9000f;
            RenderSettings.fogColor = new Color(0.55f, 0.65f, 0.75f, 1f);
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

            BuildLandmarks(palette);
            BuildGates(palette);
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

        private static GameObject BuildJetPrefab(Palette palette)
        {
            GameObject root = new GameObject("PlayerJet");

            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            // Fuselage: capsule laid on its side (length along Z).
            CreatePrimitivePart(visual, "Fuselage", PrimitiveType.Capsule, new Vector3(0f, 0f, 0f), new Vector3(90f, 0f, 0f), new Vector3(1.5f, 5.8f, 1.5f), palette.JetBody);
            CreatePrimitivePart(visual, "Cockpit", PrimitiveType.Sphere, new Vector3(0f, 0.62f, 1.2f), Vector3.zero, new Vector3(0.95f, 0.72f, 2.6f), palette.JetCockpit);

            // Main wings (swept back) with accent wing tips.
            CreatePrimitivePart(visual, "WingLeft", PrimitiveType.Cube, new Vector3(-3.1f, -0.05f, -0.9f), new Vector3(0f, -20f, 0f), new Vector3(5.2f, 0.16f, 2.3f), palette.JetBody);
            CreatePrimitivePart(visual, "WingRight", PrimitiveType.Cube, new Vector3(3.1f, -0.05f, -0.9f), new Vector3(0f, 20f, 0f), new Vector3(5.2f, 0.16f, 2.3f), palette.JetBody);
            CreatePrimitivePart(visual, "WingTipLeft", PrimitiveType.Cube, new Vector3(-5.28f, -0.05f, -1.69f), new Vector3(0f, -20f, 0f), new Vector3(0.55f, 0.185f, 2.3f), palette.JetAccent);
            CreatePrimitivePart(visual, "WingTipRight", PrimitiveType.Cube, new Vector3(5.28f, -0.05f, -1.69f), new Vector3(0f, 20f, 0f), new Vector3(0.55f, 0.185f, 2.3f), palette.JetAccent);

            // Tail.
            CreatePrimitivePart(visual, "VerticalStabilizer", PrimitiveType.Cube, new Vector3(0f, 1.45f, -4.9f), new Vector3(-10f, 0f, 0f), new Vector3(0.18f, 2.6f, 2.4f), palette.JetAccent);
            CreatePrimitivePart(visual, "HStabLeft", PrimitiveType.Cube, new Vector3(-1.7f, 0.05f, -5.0f), new Vector3(0f, -22f, 0f), new Vector3(2.8f, 0.14f, 1.3f), palette.JetBody);
            CreatePrimitivePart(visual, "HStabRight", PrimitiveType.Cube, new Vector3(1.7f, 0.05f, -5.0f), new Vector3(0f, 22f, 0f), new Vector3(2.8f, 0.14f, 1.3f), palette.JetBody);

            // Engines + afterburner flames.
            CreatePrimitivePart(visual, "EngineLeft", PrimitiveType.Cylinder, new Vector3(-0.55f, 0.05f, -5.0f), new Vector3(90f, 0f, 0f), new Vector3(0.78f, 1.3f, 0.78f), palette.JetEngine);
            CreatePrimitivePart(visual, "EngineRight", PrimitiveType.Cylinder, new Vector3(0.55f, 0.05f, -5.0f), new Vector3(90f, 0f, 0f), new Vector3(0.78f, 1.3f, 0.78f), palette.JetEngine);

            Transform flameLeft = CreateFlamePivot(visual, "FlamePivotLeft", new Vector3(-0.55f, 0.05f, -6.32f), palette.JetFlame);
            Transform flameRight = CreateFlamePivot(visual, "FlamePivotRight", new Vector3(0.55f, 0.05f, -6.32f), palette.JetFlame);

            // Cannon muzzles on both sides of the forward fuselage.
            Transform muzzleLeft = CreateMuzzle(visual, "MuzzleLeft", new Vector3(-0.85f, -0.15f, 3.4f));
            Transform muzzleRight = CreateMuzzle(visual, "MuzzleRight", new Vector3(0.85f, -0.15f, 3.4f));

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

            SetObjectReference(flight, "input", input);
            SetObjectReference(jetVisual, "flight", flight);
            SetObjectReferenceArray(jetVisual, "flamePivots", new Object[] { flameLeft, flameRight });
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

        private static Transform CreateFlamePivot(Transform parent, string name, Vector3 localPosition, Material flameMaterial)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPosition;
            pivot.localScale = new Vector3(1f, 1f, 0.4f);

            GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            mesh.name = "FlameMesh";
            mesh.transform.SetParent(pivot, false);
            mesh.transform.localPosition = new Vector3(0f, 0f, -1f);
            mesh.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            mesh.transform.localScale = new Vector3(0.62f, 1f, 0.62f);
            mesh.GetComponent<Renderer>().sharedMaterial = flameMaterial;
            return pivot;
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
            cam.nearClipPlane = 0.3f;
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
