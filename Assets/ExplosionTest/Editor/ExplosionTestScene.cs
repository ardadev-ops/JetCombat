using System.Collections.Generic;
using System.IO;
using JetWars.Combat;
using JetWars.Rendering;
using JetWars.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;
using Surface = JetWars.EditorTools.StructureMeshFactory.Surface;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Small scene with a field, a house and a piece of forest to judge one explosion. It stands on its
    /// own: the flight scene is not touched, and deleting Assets/ExplosionTest removes everything again.
    /// </summary>
    internal static class ExplosionTestScene
    {
        internal const string Root = "Assets/ExplosionTest/", Made = Root + "Generated/", ScenePath = Root + "ExplosionTest.unity";

        /// <summary>What went wrong while building, in German, because the owner reads it on the screen.</summary>
        internal static readonly List<string> Problems = new List<string>();

        [MenuItem("JetWars/Explosion Test Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("JetWars", "Bitte zuerst Play beenden.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Problems.Clear();
            Directory.CreateDirectory(Made);
            AssetDatabase.Refresh();
            ApplyImportSettings();
            RemoveOldPictures();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Random.State before = Random.state;
            Random.InitState(11);
            BuildSky();
            Transform field = Ground();
            Transform house = House(new Vector3(-85f, 0f, 70f));
            Transform forest = Forest(new Vector3(150f, 0f, 90f));
            SimulatedBlast blast = Blast();
            Camera(blast, field, house, forest);
            Random.state = before;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            // Otherwise Play would start the flight scene. "Build Flight Prototype Scene" sets it again.
            EditorSceneManager.playModeStartScene = null;
            Debug.Log("[JetWars] Explosion test scene ready, problems: " + Problems.Count);
            if (Problems.Count > 0) EditorUtility.DisplayDialog("JetWars: bitte Foto davon schicken", string.Join("\n", Problems), "OK");
            // The blast only exists in Play, so start it right away.
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        /// <summary>Unity may import the trees of the package before SimulationImporter is compiled. Then they are imported again.</summary>
        private static void ApplyImportSettings()
        {
            ModelImporter tree = AssetImporter.GetAtPath(Root + "Trees/Fir_A/SM_Fir_A.fbx") as ModelImporter;
            if (tree != null && tree.materialImportMode != ModelImporterMaterialImportMode.None)
                AssetDatabase.ImportAsset(Root + "Trees", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive);
        }

        /// <summary>Fire, smoke and soil were flat pictures in the first version of this package. Nothing uses them any more.</summary>
        private static void RemoveOldPictures()
        {
            foreach (string name in new[] { "Ball", "Flames", "Tower", "Soil" })
            {
                foreach (string part in new[] { "_A", "_B", "_Motion" }) Remove(Root + "Textures/Sim_" + name + part + ".png");
                Remove(Made + "M_Sim" + name + ".mat");
            }
        }

        private static void Remove(string path)
        {
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        }

        private enum Kind { Colour, Normal, Numbers }

        /// <summary>A picture of this package. If Unity has not imported it, it is read straight from the file.</summary>
        private static Texture2D Picture(string path, Kind kind)
        {
            if (!File.Exists(path))
            {
                Problems.Add("Datei fehlt: " + path);
                return null;
            }
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (importer != null)
            {
                TextureImporterType type = kind == Kind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool colour = kind == Kind.Colour;
                int most = kind == Kind.Numbers ? 4096 : 2048;
                if (importer.textureType != type || importer.textureShape != TextureImporterShape.Texture2D || importer.maxTextureSize != most
                    || (kind != Kind.Normal && importer.sRGBTexture != colour) || (kind == Kind.Numbers && importer.wrapMode != TextureWrapMode.Clamp))
                {
                    importer.textureType = type;
                    importer.textureShape = TextureImporterShape.Texture2D;
                    importer.maxTextureSize = most;
                    if (kind != Kind.Normal) importer.sRGBTexture = colour;
                    if (kind == Kind.Numbers) importer.wrapMode = TextureWrapMode.Clamp;
                    importer.SaveAndReimport();
                }
            }
            Texture2D picture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (picture != null) return picture;

            Debug.LogWarning("[JetWars] Explosion test: Unity did not import " + path + ", importer: " + importer + ". Reading the file instead.");
            if (kind == Kind.Normal) return null; // only fine bumps are missing
            picture = new Texture2D(2, 2, TextureFormat.RGBA32, true, kind == Kind.Numbers);
            if (!picture.LoadImage(File.ReadAllBytes(path)))
            {
                Problems.Add("Bild nicht lesbar: " + path);
                return null;
            }
            picture.wrapMode = kind == Kind.Numbers ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            picture.filterMode = FilterMode.Trilinear;
            EditorUtility.CompressTexture(picture, TextureFormat.BC7, TextureCompressionQuality.Fast);
            Replace(picture, Made + Path.GetFileNameWithoutExtension(path) + ".asset");
            return picture;
        }

        // ------------------------------------------------------------------ surroundings

        private static void BuildSky()
        {
            RenderSettings.skybox = Load<Material>("Assets/Art/Materials/M_Skybox.mat");
            RenderSettings.fog = false;
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.95f;
            RenderSettings.sun = sun;

            GameObject go = new GameObject("SkyWeather");
            go.SetActive(false); // SkyWeather starts in OnEnable and needs its references by then
            SkyWeather weather = go.AddComponent<SkyWeather>();
            Set(weather, "sun", sun);
            Set(weather, "cloudNoise", Load<Texture3D>("Assets/Art/Textures/T_CloudNoise.asset"));
            Set(weather, "weatherMap", Load<Texture2D>("Assets/Art/Textures/T_CloudWeather.asset"));
            go.SetActive(true);

            Volume volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Load<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
        }

        private static Transform Ground()
        {
            const string photos = "Assets/Art/Textures/Terrain/";
            Plane("Meadow", Vector3.zero, 4000f, Lit("M_TestMeadow", photos + "T_Grass.jpg", photos + "T_Grass_Normal.jpg", 170f, new Color(0.62f, 0.80f, 0.55f)));
            Transform soil = Plane("Field", new Vector3(0f, 0.05f, -20f), 190f, Lit("M_TestField", Root + "Textures/T_Field.jpg", Root + "Textures/T_Field_Normal.jpg", 38f, Color.white));
            Transform place = new GameObject("PlaceField").transform;
            place.position = new Vector3(0f, 0.06f, -20f);
            place.SetParent(soil.parent, true);
            return place;
        }

        private static Transform Plane(string name, Vector3 position, float size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = name;
            go.transform.position = position;
            go.transform.localScale = new Vector3(size / 10f, 1f, size / 10f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        private static Transform House(Vector3 at)
        {
            StructureMeshFactory.Builder b = new StructureMeshFactory.Builder();
            b.Place(Vector3.zero, 0);
            b.RowHouse(Vector3.zero, 16f, 11f, 7f, 5.5f, Surface.Plaster, Surface.Roof);
            b.Box(new Vector3(4.5f, 9f, 1.5f), new Vector3(1.1f, 4.2f, 1.1f), Surface.Concrete, Surface.Concrete);
            b.Collider(new Vector3(0f, 5f, 0f), new Vector3(16f, 10f, 11f));
            StructureMeshFactory.Structure house = b.Build("SM_TestHouse");
            Replace(house.Mesh, Made + "SM_TestHouse.asset");

            GameObject go = new GameObject("House");
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 25f, 0f));
            go.AddComponent<MeshFilter>().sharedMesh = house.Mesh;
            Material[] materials = new Material[house.Surfaces.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = MaterialOf(house.Surfaces[i]);
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;

            Transform place = new GameObject("PlaceHouse").transform;
            place.position = at + new Vector3(4f, 0f, -15f);
            return place;
        }

        private static Material MaterialOf(Surface surface)
        {
            switch (surface)
            {
                case Surface.Plaster: return Load<Material>("Assets/Art/Materials/M_Plaster.mat");
                case Surface.Roof: return Load<Material>("Assets/Art/Materials/M_RoofTiles.mat");
                case Surface.White: return Load<Material>("Assets/Art/Materials/M_PaintWhite.mat");
                case Surface.Dark: return Load<Material>("Assets/Art/Materials/M_DarkGlass.mat");
                default: return Load<Material>("Assets/Art/Materials/M_Concrete.mat");
            }
        }

        private static Transform Forest(Vector3 middle)
        {
            Transform root = new GameObject("Forest").transform;
            GameObject fir = Tree("Fir_A"), broadleaf = Tree("Broadleaf_A");
            List<Vector3> taken = new List<Vector3>();
            for (int i = 0; i < 1500 && taken.Count < 260; i++)
            {
                Vector2 at = Random.insideUnitCircle * 95f;
                Vector3 p = middle + new Vector3(at.x * 1.2f, 0f, at.y);
                // A small clearing for the blast.
                if ((p - middle).magnitude < 11f || taken.Exists(t => (t - p).sqrMagnitude < 36f)) continue;
                taken.Add(p);
                GameObject model = Random.value < 0.65f ? fir : broadleaf;
                if (model == null) continue;
                GameObject tree = Object.Instantiate(model, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), root);
                tree.transform.localScale = Vector3.one * Random.Range(0.75f, 1.2f);
                tree.SetActive(true);
            }
            if (fir != null) Object.DestroyImmediate(fir);
            if (broadleaf != null) Object.DestroyImmediate(broadleaf);
            Transform place = new GameObject("PlaceForest").transform;
            place.position = middle;
            return place;
        }

        /// <summary>A tree with two levels of detail from one of the models.</summary>
        private static GameObject Tree(string name)
        {
            string folder = Root + "Trees/" + name + "/";
            GameObject model = Load<GameObject>(folder + "SM_" + name + ".fbx");
            if (model == null) return null;
            GameObject tree = Object.Instantiate(model);
            tree.name = name;
            Material bark = Lit("M_Test" + name + "_Bark", folder + "T_" + name + "_Bark.jpg", folder + "T_" + name + "_BarkNormal.png", 1f, Color.white);
            Material leaves = Lit("M_Test" + name + "_Leaves", folder + "T_" + name + "_Leaves.png", null, 1f, Color.white);
            leaves.SetFloat("_AlphaClip", 1f);
            leaves.SetFloat("_Cutoff", 0.4f);
            leaves.SetFloat("_Cull", 0f);
            leaves.EnableKeyword("_ALPHATEST_ON");
            leaves.renderQueue = (int)RenderQueue.AlphaTest;
            List<Renderer> near = new List<Renderer>(), far = new List<Renderer>();
            foreach (MeshRenderer renderer in tree.GetComponentsInChildren<MeshRenderer>())
            {
                bool second = renderer.name.Contains("LOD1");
                (second ? far : near).Add(renderer);
                renderer.sharedMaterials = Skins(model, renderer.name, renderer.sharedMaterials.Length, bark, leaves);
            }
            LODGroup group = tree.GetComponent<LODGroup>();
            if (group == null) group = tree.AddComponent<LODGroup>();
            if (near.Count > 0 && far.Count > 0) group.SetLODs(new[] { new LOD(0.12f, near.ToArray()), new LOD(0.005f, far.ToArray()) });
            group.RecalculateBounds();
            return tree;
        }

        /// <summary>Which part is bark and which is leaves: the crown is the larger part.</summary>
        private static Material[] Skins(GameObject model, string part, int count, Material bark, Material leaves)
        {
            Material[] skins = new Material[count];
            Mesh mesh = null;
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>()) if (filter.name == part) mesh = filter.sharedMesh;
            int crown = 0;
            for (int i = 1; mesh != null && i < mesh.subMeshCount; i++) if (mesh.GetSubMesh(i).bounds.size.sqrMagnitude > mesh.GetSubMesh(crown).bounds.size.sqrMagnitude) crown = i;
            for (int i = 0; i < count; i++) skins[i] = i == crown ? leaves : bark;
            return skins;
        }

        // ------------------------------------------------------------------ explosion

        private static SimulatedBlast Blast()
        {
            return Fill(new GameObject("SimulatedBlast").AddComponent<SimulatedBlast>());
        }

        /// <summary>Gives the component its simulations and materials. Also used for the game, see GameExplosionSetup.</summary>
        internal static SimulatedBlast Fill(SimulatedBlast blast)
        {
            SerializedObject so = new SerializedObject(blast);
            SerializedProperty sheets = so.FindProperty("sheets");
            Sheet[] flat = System.Array.FindAll(JsonUtility.FromJson<SheetTable>(File.ReadAllText(Root + "Textures/sheets.json")).sheets, x => x.name == "Dust");
            sheets.arraySize = flat.Length;
            for (int i = 0; i < flat.Length; i++) Fill(sheets.GetArrayElementAtIndex(i), flat[i]);

            SerializedProperty volumes = so.FindProperty("volumes");
            Volume3D[] deep = JsonUtility.FromJson<VolumeTable>(File.ReadAllText(Root + "Volumes/volumes.json")).volumes;
            volumes.arraySize = deep.Length;
            for (int i = 0; i < deep.Length; i++) Fill(volumes.GetArrayElementAtIndex(i), deep[i]);
            so.FindProperty("detail").objectReferenceValue = Load<TextAsset>(Root + "Volumes/Detail.bytes");

            so.FindProperty("ember").objectReferenceValue = Create("M_TestEmber", "JetWars/Ember");
            Material spark = Create("M_TestSpark", "JetWars/FxGlow");
            spark.SetTexture("_MainTex", Load<Texture2D>("Assets/Art/Textures/T_Glow.png"));
            spark.SetColor("_Tint", new Color(9f, 6.3f, 4f));
            so.FindProperty("spark").objectReferenceValue = spark;
            so.FindProperty("scorch").objectReferenceValue = Load<Material>("Assets/Art/Materials/M_Scorch.mat");
            so.FindProperty("scorchBox").objectReferenceValue = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            so.ApplyModifiedPropertiesWithoutUndo();
            return blast;
        }

        [System.Serializable]
        private sealed class SheetTable
        {
            public Sheet[] sheets;
        }

        [System.Serializable]
        private sealed class Sheet
        {
            public string name;
            public int columns, rows, frames;
            public float seconds, crowding, width, height, motion, fire;
            public bool loop;
            public float[] albedo;
        }

        [System.Serializable]
        private sealed class VolumeTable
        {
            public Volume3D[] volumes;
        }

        [System.Serializable]
        private sealed class Volume3D
        {
            public string name;
            public int frames, columns, rows;
            public int[] fine, coarse;
            public float seconds, crowding, thick, speed, fire, step, middle;
            public bool loop;
            public float[] half, top, albedo, cells;
        }

        private static void Fill(SerializedProperty target, Volume3D sheet)
        {
            Material material = Create("M_Volume" + sheet.name, "JetWars/SimulatedVolume");
            // Vectors, so Unity does not convert the numbers as it would colours.
            material.SetVector("_Albedo", new Vector4(sheet.albedo[0], sheet.albedo[1], sheet.albedo[2], 1f));
            material.SetVector("_Cells", new Vector4(sheet.cells[0], sheet.cells[1], sheet.cells[2], 0f));
            material.SetFloat("_Fire", sheet.fire);
            material.SetFloat("_Step", sheet.step);
            EditorUtility.SetDirty(material);

            target.FindPropertyRelative("name").stringValue = sheet.name;
            target.FindPropertyRelative("data").objectReferenceValue = Load<TextAsset>(Root + "Volumes/Vol_" + sheet.name + ".bytes");
            target.FindPropertyRelative("material").objectReferenceValue = material;
            target.FindPropertyRelative("frames").intValue = sheet.frames;
            target.FindPropertyRelative("columns").intValue = sheet.columns;
            target.FindPropertyRelative("rows").intValue = sheet.rows;
            target.FindPropertyRelative("fine").vector3IntValue = new Vector3Int(sheet.fine[0], sheet.fine[1], sheet.fine[2]);
            target.FindPropertyRelative("coarse").vector3IntValue = new Vector3Int(sheet.coarse[0], sheet.coarse[1], sheet.coarse[2]);
            target.FindPropertyRelative("seconds").floatValue = sheet.seconds;
            target.FindPropertyRelative("crowding").floatValue = sheet.crowding;
            target.FindPropertyRelative("loop").boolValue = sheet.loop;
            target.FindPropertyRelative("thick").floatValue = sheet.thick;
            target.FindPropertyRelative("middle").floatValue = sheet.middle;
            target.FindPropertyRelative("speed").floatValue = sheet.speed;
            SerializedProperty half = target.FindPropertyRelative("half"), top = target.FindPropertyRelative("top");
            half.arraySize = top.arraySize = sheet.frames;
            for (int i = 0; i < sheet.frames; i++)
            {
                half.GetArrayElementAtIndex(i).floatValue = sheet.half[i];
                top.GetArrayElementAtIndex(i).floatValue = sheet.top[i];
            }
        }

        private static void Fill(SerializedProperty target, Sheet sheet)
        {
            Material material = Create("M_Sim" + sheet.name, "JetWars/SimulatedFx");
            string path = Root + "Textures/Sim_" + sheet.name;
            material.SetTexture("_LightA", Picture(path + "_A.png", Kind.Numbers));
            material.SetTexture("_LightB", Picture(path + "_B.png", Kind.Numbers));
            material.SetTexture("_Motion", Picture(path + "_Motion.png", Kind.Numbers));
            material.SetVector("_Grid", new Vector4(sheet.columns, sheet.rows, sheet.motion, 0f));
            // A vector, so Unity does not convert the numbers as it would a colour.
            material.SetVector("_Albedo", new Vector4(sheet.albedo[0], sheet.albedo[1], sheet.albedo[2], 1f));
            material.SetFloat("_Fire", sheet.fire);
            EditorUtility.SetDirty(material);

            target.FindPropertyRelative("material").objectReferenceValue = material;
            target.FindPropertyRelative("frames").intValue = sheet.frames;
            target.FindPropertyRelative("seconds").floatValue = sheet.seconds;
            target.FindPropertyRelative("crowding").floatValue = sheet.crowding;
            target.FindPropertyRelative("loop").boolValue = sheet.loop;
            target.FindPropertyRelative("metres").vector2Value = new Vector2(sheet.width, sheet.height);
        }

        private static void Camera(SimulatedBlast blast, params Transform[] places)
        {
            GameObject go = new GameObject("TestCamera") { tag = "MainCamera" };
            Camera camera = go.AddComponent<Camera>();
            camera.fieldOfView = 50f;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 40000f;
            camera.allowHDR = true;
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            go.AddComponent<AudioListener>();
            BlastTestControls controls = go.AddComponent<BlastTestControls>();
            SerializedObject so = new SerializedObject(controls);
            so.FindProperty("blast").objectReferenceValue = blast;
            so.FindProperty("problems").stringValue = string.Join("\n", Problems);
            SerializedProperty list = so.FindProperty("places"), earth = so.FindProperty("earth");
            list.arraySize = earth.arraySize = places.Length;
            for (int i = 0; i < places.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = places[i];
                earth.GetArrayElementAtIndex(i).floatValue = i == 0 ? 1f : 0.6f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            go.transform.position = new Vector3(0f, 8f, -210f);
        }

        // ------------------------------------------------------------------ helpers

        private static T Load<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) Problems.Add("Fehlt: " + path);
            return asset;
        }

        private static void Set(Object target, string property, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Replace(Object asset, string path)
        {
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
        }

        private static Material Create(string name, string shaderName)
        {
            string path = Made + name + ".mat";
            Shader shader = Shader.Find(shaderName);
            if (shader == null) Problems.Add("Shader fehlt: " + shaderName);
            else if (ShaderUtil.ShaderHasError(shader)) Problems.Add("Shader hat Fehler: " + shaderName);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else material.shader = shader;
            return material;
        }

        private static Material Lit(string name, string colour, string normal, float tiles, Color tint)
        {
            Material material = Create(name, "Universal Render Pipeline/Lit");
            material.SetTexture("_BaseMap", colour.StartsWith(Root) ? Picture(colour, Kind.Colour) : Load<Texture2D>(colour));
            material.SetTextureScale("_BaseMap", new Vector2(tiles, tiles));
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", 0.08f);
            if (normal != null)
            {
                Texture2D bumps = normal.StartsWith(Root) ? Picture(normal, Kind.Normal) : Load<Texture2D>(normal);
                material.SetTexture("_BumpMap", bumps);
                if (bumps != null) material.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
