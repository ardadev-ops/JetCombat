using System;
using JetWars.Audio;
using JetWars.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JetWars.EditorTools
{
    /// <summary>Sound files, their import settings and the wiring of the sound components. Part of the scene build.</summary>
    internal static class AudioSetup
    {
        private const string Folder = "Assets/Audio/";
        // Explosions, echoes, gun and engines together need more than Unity's 32.
        private const int RealVoices = 64;

        /// <summary>One asset with all recordings, so components share a single reference.</summary>
        public static AudioBank LoadBank()
        {
            AudioBank bank = AssetDatabase.LoadAssetAtPath<AudioBank>(Folder + "AudioBank.asset");
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<AudioBank>();
                AssetDatabase.CreateAsset(bank, Folder + "AudioBank.asset");
            }
            bank.engineIdle = Load("engine_idle");
            bank.engineMid = Load("engine_mid");
            bank.engineHigh = Load("engine_high");
            bank.afterburner = Load("afterburner");
            bank.burnerIgnite = Load("burner_ignite");
            bank.airflow = Load("airflow");
            bank.cannonStarts = LoadAll("cannon_start_", 4);
            bank.cannonLoop = Load("cannon_loop");
            bank.cannonTails = LoadAll("cannon_tail_", 4);
            bank.hits = LoadAll("hit_", 4);
            bank.misses = LoadAll("miss_", 4);
            bank.kill = Load("kill");
            bank.missileRelease = Load("missile_release");
            bank.missileIgnitions = LoadAll("missile_ignite_", 3);
            bank.missileBurn = Load("missile_burn");
            bank.enemyShot = Load("enemy_gun");
            bank.bulletPasses = LoadAll("bullet_pass_", 4);
            bank.droneEngine = Load("drone_engine");
            bank.blastsNear = LoadAll("blast_near_", 4);
            bank.blastsMid = LoadAll("blast_mid_", 4);
            bank.blastsFar = LoadAll("blast_far_", 4);
            bank.blastSub = Load("blast_sub");
            bank.debris = LoadAll("debris_", 4);
            bank.echoCity = LoadAll("echo_city_", 4);
            bank.echoHills = LoadAll("echo_hills_", 4);
            EditorUtility.SetDirty(bank);
            return bank;
        }

        /// <summary>Connects everything that lies between the single sounds and the speakers.</summary>
        public static void ConnectScene(AudioBank bank, GameObject jet)
        {
            AudioListener listener = Object.FindAnyObjectByType<AudioListener>();
            ExplosionAudio blasts = Object.FindAnyObjectByType<ExplosionAudio>();
            if (listener == null || blasts == null)
            {
                Debug.LogError("[JetWars] Sound: listener or explosion sound is missing.");
                return;
            }
            listener.gameObject.AddComponent<MasterOutput>();

            EnvironmentEcho echo = new GameObject("EnvironmentEcho").AddComponent<EnvironmentEcho>();
            Set(echo, "jet", jet.transform);
            Set(echo, "bank", bank);
            Set(jet.GetComponent<JetAudio>(), "echo", echo);
            Set(blasts, "echo", echo);

            MissileAudio motors = new GameObject("MissileAudio").AddComponent<MissileAudio>();
            Set(motors, "bank", bank);
            Set(motors, "player", jet.GetComponent<JetHealth>());
            Set(motors, "listener", listener.transform);
            Set(jet.GetComponent<JetMissiles>(), "motorSound", motors);
            RaiseVoiceLimit();
        }

        private static AudioClip[] LoadAll(string name, int count)
        {
            AudioClip[] clips = new AudioClip[count];
            for (int i = 0; i < count; i++) clips[i] = Load(name + (i + 1));
            return clips;
        }

        private static AudioClip Load(string name)
        {
            string path = Folder + name + ".wav";
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                Debug.LogError("[JetWars] Missing sound: " + path);
                return null;
            }
            // Compression smears hard attacks; loops and long rolls do not suffer from it.
            bool hardAttack = Array.Exists(new[] { "cannon_start", "hit_", "miss_", "kill", "blast_near", "bullet_pass", "missile_ignite", "enemy_gun" }, name.StartsWith);
            AudioCompressionFormat format = hardAttack ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.compressionFormat != format || settings.loadType != AudioClipLoadType.DecompressOnLoad || !settings.preloadAudioData)
            {
                settings.compressionFormat = format;
                settings.quality = 0.85f;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void RaiseVoiceLimit()
        {
            Object[] managers = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
            if (managers.Length == 0) return;
            SerializedObject so = new SerializedObject(managers[0]);
            SerializedProperty voices = so.FindProperty("m_RealVoiceCount");
            if (voices == null || voices.intValue >= RealVoices) return;
            voices.intValue = RealVoices;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(Object target, string property, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
