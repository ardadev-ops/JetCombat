using System;
using System.IO;
using JetWars.Audio;
using JetWars.Cameras;
using JetWars.Combat;
using JetWars.Flight;
using JetWars.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace JetWars.EditorTools
{
    /// <summary>Materials, profiles and wiring of the explosions. Part of the scene build.</summary>
    internal static class ExplosionSetup
    {
        private const string TextureFolder = "Assets/Art/Textures/Effects/", MaterialFolder = "Assets/Art/Materials/";
        private const string ProfileFolder = "Assets/Settings/Explosions";

        public static ExplosionDirector Build(AudioBank bank, float waterHeight)
        {
            ExplosionDirector director = new GameObject("Explosions").AddComponent<ExplosionDirector>();
            SerializedObject so = new SerializedObject(director);
            SerializedProperty profiles = so.FindProperty("profiles");
            Array kinds = Enum.GetValues(typeof(ExplosionKind));
            profiles.arraySize = kinds.Length;
            for (int i = 0; i < kinds.Length; i++) profiles.GetArrayElementAtIndex(i).objectReferenceValue = Profile((ExplosionKind)kinds.GetValue(i));

            Texture2D glow = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/T_Glow.png");
            SerializedProperty materials = so.FindProperty("materials");
            void Assign(string name, Material material) => materials.FindPropertyRelative(name).objectReferenceValue = material;
            Material shock = Create("M_Shockwave", "JetWars/Shockwave", null);
            if (shock != null)
            {
                shock.SetFloat("_Strength", 0.045f);
                shock.SetFloat("_Mist", 0.35f);
            }
            Assign("shock", shock);
            Assign("billow", Puff("M_FxBillow", "T_Billow", 8, 0f, 0.55f, 0.75f));
            Material smoke = Puff("M_FxSmoke", "T_Billow", 8, 0f, 0.55f, 0.75f);
            if (smoke != null) smoke.SetFloat("_Ember", 2.2f);
            Assign("smoke", smoke);
            Material fireball = Create("M_Fireball", "JetWars/Fireball", null);
            if (fireball != null)
            {
                fireball.SetFloat("_Glow", 1.35f);
                fireball.SetColor("_Soot", new Color(0.20f, 0.18f, 0.165f));
            }
            if (fireball != null) fireball.SetFloat("_Glow", 1.35f);
            so.FindProperty("fireballMaterial").objectReferenceValue = fireball;
            Assign("flames", Puff("M_FxFlames", "T_Flames", 8, 1.15f, 0.5f, 0.7f));
            Assign("fireA", Puff("M_FxFireA", "T_FireA", 5, 3.5f, 0.35f, 1.1f));
            Assign("fireB", Puff("M_FxFireB", "T_FireB", 5, 3.5f, 0.35f, 1.1f));
            Assign("spark", Glow("M_FxSpark", glow, new Color(9f, 6.3f, 4f), false));
            Assign("flash", Glow("M_FxFlash", glow, new Color(13f, 11f, 8.5f), false));
            Assign("smokeLine", Glow("M_FxSmokeLine", null, Color.white, true));
            Assign("debris", Debris());
            so.FindProperty("scorchMaterial").objectReferenceValue = Create("M_Scorch", "JetWars/Scorch", null);
            so.FindProperty("rubbleMaterial").objectReferenceValue = Rubble();
            so.FindProperty("scorchBox").objectReferenceValue = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            so.FindProperty("waterHeight").floatValue = waterHeight;
            so.ApplyModifiedPropertiesWithoutUndo();

            ExplosionAudio audio = new GameObject("ExplosionAudio").AddComponent<ExplosionAudio>();
            Connect(audio, director);
            SerializedObject audioObject = new SerializedObject(audio);
            audioObject.FindProperty("bank").objectReferenceValue = bank;
            audioObject.ApplyModifiedPropertiesWithoutUndo();
            return director;
        }

        /// <summary>Gives everything in the scene that explodes, or reacts to it, its reference.</summary>
        public static void ConnectScene(ExplosionDirector director, GameObject jet)
        {
            foreach (PracticeTarget target in Object.FindObjectsByType<PracticeTarget>()) Connect(target, director);
            foreach (FallingWrecks wrecks in Object.FindObjectsByType<FallingWrecks>()) Connect(wrecks, director);
            Connect(jet.GetComponent<JetHealth>(), director);
            Connect(jet.GetComponent<JetMissiles>(), director);
            Connect(jet.GetComponent<JetBomb>(), director);
            ChaseCamera chase = Object.FindAnyObjectByType<ChaseCamera>();
            if (chase == null) return;
            BlastFeedback feedback = chase.gameObject.AddComponent<BlastFeedback>();
            Connect(feedback, director);
            SerializedObject so = new SerializedObject(feedback);
            so.FindProperty("jetModel").objectReferenceValue = jet.transform.Find("Visual");
            so.ApplyModifiedPropertiesWithoutUndo();
            Connect(new GameObject("BlastFlash").AddComponent<BlastFlash>(), director);
        }

        private static void Connect(Object target, ExplosionDirector director)
        {
            if (target == null)
            {
                Debug.LogError("[JetWars] Explosions: a component to connect is missing.");
                return;
            }
            SerializedObject so = new SerializedObject(target);
            so.FindProperty("explosions").objectReferenceValue = director;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Existing profiles stay as they are, so values tuned in the Inspector survive a build.</summary>
        private static ExplosionProfile Profile(ExplosionKind kind)
        {
            Directory.CreateDirectory(ProfileFolder);
            string path = ProfileFolder + "/Explosion_" + kind + ".asset";
            ExplosionProfile profile = AssetDatabase.LoadAssetAtPath<ExplosionProfile>(path);
            if (profile != null) return profile;
            profile = ExplosionProfile.CreateDefault(kind);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        [MenuItem("JetWars/Reset Explosion Profiles")]
        private static void ResetProfiles()
        {
            foreach (ExplosionKind kind in Enum.GetValues(typeof(ExplosionKind)))
            {
                ExplosionProfile defaults = ExplosionProfile.CreateDefault(kind), profile = Profile(kind);
                EditorUtility.CopySerialized(defaults, profile);
                EditorUtility.SetDirty(profile);
                Object.DestroyImmediate(defaults);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[JetWars] Explosion profiles reset to their starting values.");
        }

        // ------------------------------------------------------------------ materials

        private static Material Puff(string name, string texture, int tiles, float fire, float erode, float cover)
        {
            Material material = Create(name, "JetWars/FxPuff", LoadFlipbook(texture));
            if (material == null) return null;
            material.SetVector("_Tiles", new Vector4(tiles, tiles, 0f, 0f));
            material.SetFloat("_Fire", fire);
            material.SetFloat("_Erode", erode);
            material.SetFloat("_MaxCover", cover);
            return material;
        }

        private static Material Glow(string name, Texture2D texture, Color tint, bool smoke)
        {
            Material material = Create(name, "JetWars/FxGlow", texture);
            if (material == null) return null;
            material.SetColor("_Tint", tint);
            material.SetFloat("_Lit", smoke ? 1f : 0f);
            material.SetFloat("_Dst", (float)(smoke ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
            return material;
        }

        /// <summary>Clods and rubble on the ground; soot darkens them like everything else there.</summary>
        private static Material Rubble()
        {
            Material material = Create("M_Rubble", "JetWars/City", null);
            if (material == null) return null;
            material.SetColor("_BaseColor", new Color(0.60f, 0.54f, 0.46f));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_Cutoff", 0f); // rubble stays as it is, see City.shader
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RubbleTextures.ColourPath));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RubbleTextures.NormalPath));
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RubbleTextures.MaskPath));
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            return material;
        }

        private static Material Debris()
        {
            Material material = Create("M_Debris", "Universal Render Pipeline/Lit", null);
            if (material == null) return null;
            material.SetColor("_BaseColor", new Color(0.09f, 0.085f, 0.08f));
            material.SetFloat("_Metallic", 0.3f);
            material.SetFloat("_Smoothness", 0.35f);
            return material;
        }

        private static Material Create(string name, string shaderName, Texture2D texture)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError("[JetWars] Shader not found: " + shaderName);
                return null;
            }
            string path = MaterialFolder + name + ".mat";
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
            if (texture != null) material.SetTexture("_MainTex", texture);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The channels hold data, not colours, so no gamma conversion.</summary>
        private static Texture2D LoadFlipbook(string name)
        {
            string path = TextureFolder + name + ".png";
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("[JetWars] Missing texture: " + path);
                return null;
            }
            if (importer.sRGBTexture || !importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.sRGBTexture = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
