using System;
using JetWars.Flight;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Procedural sound for the flight prototype: synthesized engine turbine drone, airbrake
    /// rush, cannon cracks, hit pings and explosions. No external audio assets are needed —
    /// all clips are generated once at runtime as float samples.
    /// </summary>
    [RequireComponent(typeof(JetInputReader))]
    public sealed class JetAudio : MonoBehaviour
    {
        public static JetAudio Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [SerializeField] private JetFlightModel flight;
        [SerializeField] private JetInputReader input;

        [Header("Mix")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float engineVolume = 0.28f;
        [SerializeField, Range(0f, 1f)] private float brakeVolume = 0.18f;
        [Tooltip("Air rushing past; grows with speed and G-load.")]
        [SerializeField, Range(0f, 1f)] private float windVolume = 0.3f;
        [Tooltip("Low rumble while the afterburner is lit.")]
        [SerializeField, Range(0f, 1f)] private float afterburnerVolume = 0.4f;
        [SerializeField, Range(0f, 1f)] private float gunVolume = 0.42f;
        [SerializeField, Range(0f, 1f)] private float impactVolume = 0.28f;
        [SerializeField, Range(0f, 1f)] private float explosionVolume = 0.62f;
        [SerializeField, Min(2)] private int oneShotVoices = 10;

        private AudioClip _gunClip;
        private AudioClip _impactClip;
        private AudioClip _explosionClip;
        private AudioClip _toneClip;
        private AudioSource _engineSource;
        private AudioSource _brakeSource;
        private AudioSource _windSource;
        private AudioSource _burnerSource;
        private AudioSource[] _voices;
        private GameObject _voiceRoot;
        private int _nextVoice;
        private AudioListener _listener;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (flight == null) flight = GetComponent<JetFlightModel>();
            if (input == null) input = GetComponent<JetInputReader>();

            const int sampleRate = 22050;
            _gunClip = CreateClip("SFX_Cannon", BuildGunshot(sampleRate), sampleRate);
            _impactClip = CreateClip("SFX_Impact", BuildImpact(sampleRate), sampleRate);
            _explosionClip = CreateClip("SFX_Explosion", BuildExplosion(sampleRate), sampleRate);

            float[] tone = new float[Mathf.RoundToInt(0.07f * sampleRate)];
            for (int i = 0; i < tone.Length; i++)
            {
                float edge = Mathf.Clamp01(Mathf.Min(i, tone.Length - 1 - i) / (0.008f * sampleRate));
                tone[i] = Mathf.Sin(i * 2f * Mathf.PI * 1150f / sampleRate) * 0.5f * edge;
            }
            _toneClip = CreateClip("SFX_Seeker", tone, sampleRate);

            _engineSource = CreateLoop("EngineLoop", CreateClip("SFX_Engine", BuildEngineLoop(sampleRate), sampleRate), engineVolume * masterVolume);
            _brakeSource = CreateLoop("AirbrakeLoop", CreateClip("SFX_Airbrake", BuildAirbrakeLoop(sampleRate), sampleRate), 0f);

            _windSource = CreateLoop("WindLoop", CreateClip("SFX_Wind", BuildNoiseLoop(sampleRate, 606, 0.1f, 2.2f), sampleRate), 0f);
            _burnerSource = CreateLoop("AfterburnerLoop", CreateClip("SFX_Afterburner", BuildNoiseLoop(sampleRate, 707, 0.025f, 5f), sampleRate), 0f);

            // Every voice needs its own object outside the jet: PlayOneShot moves it to the sound's
            // position, and a voice on the jet itself would teleport the jet to every hit.
            _voiceRoot = new GameObject("JetAudioVoices");
            _voices = new AudioSource[Mathf.Max(2, oneShotVoices)];
            for (int i = 0; i < _voices.Length; i++)
            {
                GameObject voiceObject = new GameObject("Voice_" + i.ToString("00"));
                voiceObject.transform.SetParent(_voiceRoot.transform, false);
                AudioSource source = voiceObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0.15f;
                source.dopplerLevel = 0f;
                source.volume = 0f;
                _voices[i] = source;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_voiceRoot != null) Destroy(_voiceRoot);
        }

        private void Update()
        {
            if (flight == null) return;

            float throttle = Mathf.Clamp01(flight.Throttle);
            bool afterburner = flight.AfterburnerActive;
            bool braking = flight.AirbrakeActive;

            if (_engineSource != null)
            {
                _engineSource.pitch = Mathf.Lerp(0.72f, 1.25f, throttle) + (afterburner ? 0.22f : 0f);
                _engineSource.volume = Mathf.Clamp01(masterVolume * engineVolume * Mathf.Lerp(0.45f, 1f, throttle) * (afterburner ? 1.35f : 1f));
            }

            if (_windSource != null)
            {
                float rush = Mathf.Clamp01((flight.ForwardSpeed - 90f) / 330f);
                float strain = Mathf.Clamp01((flight.GLoad - 3f) / 6f);
                _windSource.pitch = 0.75f + rush * 0.7f + strain * 0.2f;
                _windSource.volume = Mathf.Clamp01(masterVolume * windVolume * (rush * rush + strain * 0.5f));
            }

            if (_burnerSource != null)
            {
                // Quick ignition, softer shutdown.
                float target = afterburner ? masterVolume * afterburnerVolume : 0f;
                _burnerSource.volume = Mathf.MoveTowards(_burnerSource.volume, target, Time.deltaTime * (afterburner ? 3f : 0.8f));
            }

            if (_brakeSource != null)
            {
                float speedFactor = Mathf.Clamp01(flight.ForwardSpeed / 140f);
                _brakeSource.pitch = 0.85f + speedFactor * 0.5f;
                _brakeSource.volume = braking ? Mathf.Clamp01(masterVolume * brakeVolume * Mathf.Lerp(0.3f, 1f, speedFactor)) : 0f;
            }
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Short autocannon crack at the firing muzzle.</summary>
        public void PlayGunshot(Vector3 position)
        {
            PlayOneShot(_gunClip, position, masterVolume * gunVolume, UnityEngine.Random.Range(0.94f, 1.06f), 0.12f);
        }

        /// <summary>Drone gunfire; fades with distance from the listener.</summary>
        public void PlayEnemyShot(Vector3 position)
        {
            PlayOneShot(_gunClip, position, masterVolume * gunVolume * 0.7f * DistanceAttenuation(position, 260f),
                UnityEngine.Random.Range(0.68f, 0.76f), 0.6f);
        }

        /// <summary>Metallic strike ping; fades with distance from the listener.</summary>
        public void PlayImpact(Vector3 position, bool strong)
        {
            float attenuation = DistanceAttenuation(position, 520f);
            float volume = masterVolume * impactVolume * (strong ? 1.25f : 1f) * attenuation;
            PlayOneShot(_impactClip, position, volume, UnityEngine.Random.Range(0.85f, 1.15f), 0.3f);
        }

        /// <summary>Deep rumble for a destroyed drone.</summary>
        public void PlayExplosion(Vector3 position)
        {
            float attenuation = DistanceAttenuation(position, 1400f);
            PlayOneShot(_explosionClip, position, masterVolume * explosionVolume * attenuation,
                UnityEngine.Random.Range(0.9f, 1.1f), 0.45f);
        }

        /// <summary>Missile leaving the rail: a short, bright roar.</summary>
        public void PlayMissileLaunch(Vector3 position)
        {
            PlayOneShot(_explosionClip, position, masterVolume * explosionVolume * 0.6f, UnityEngine.Random.Range(1.7f, 1.9f), 0.2f);
        }

        /// <summary>Quiet beep of the missile seeker, higher once locked.</summary>
        public void PlaySeekerTone(bool locked)
        {
            PlayOneShot(_toneClip, transform.position, masterVolume * (locked ? 0.16f : 0.09f), locked ? 1.5f : 1f, 0f);
        }

        private float DistanceAttenuation(Vector3 position, float range)
        {
            if (_listener == null) _listener = FindFirstObjectByType<AudioListener>();
            if (_listener == null) return 1f;
            float distance = Vector3.Distance(_listener.transform.position, position);
            return 1f / (1f + Mathf.Pow(distance / range, 1.6f));
        }

        private void PlayOneShot(AudioClip clip, Vector3 position, float volume, float pitch, float spatialBlend)
        {
            if (clip == null || _voices == null || volume < 0.005f) return;

            AudioSource voice = null;
            for (int i = 0; i < _voices.Length; i++)
            {
                int index = (_nextVoice + i) % _voices.Length;
                if (!_voices[index].isPlaying)
                {
                    voice = _voices[index];
                    _nextVoice = (index + 1) % _voices.Length;
                    break;
                }
            }
            if (voice == null)
            {
                voice = _voices[_nextVoice];
                _nextVoice = (_nextVoice + 1) % _voices.Length;
            }

            voice.transform.position = position;
            voice.clip = clip;
            voice.pitch = pitch;
            voice.volume = Mathf.Clamp01(volume);
            voice.spatialBlend = spatialBlend;
            voice.Play();
        }

        // ------------------------------------------------------------------ clip helpers

        private AudioSource CreateLoop(string objectName, AudioClip clip, float volume)
        {
            GameObject go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = true;
            source.spatialBlend = 0f;
            source.volume = Mathf.Clamp01(volume);
            source.dopplerLevel = 0f;
            return source;
        }

        private static AudioClip CreateClip(string name, float[] samples, int sampleRate)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float[] BuildGunshot(int sampleRate)
        {
            int length = Mathf.RoundToInt(0.15f * sampleRate);
            float[] data = new float[length];
            System.Random rng = new System.Random(101);
            float lowpass = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)sampleRate;
                float attack = 1f - Mathf.Exp(-900f * t);
                float thump = Mathf.Sin(2f * Mathf.PI * (105f - 55f * t / 0.15f) * t) * Mathf.Exp(-26f * t) * 0.6f;
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                lowpass = Mathf.Lerp(lowpass, noise, 0.45f);
                float crack = (noise - lowpass * 0.55f) * Mathf.Exp(-52f * t) * 0.85f;
                float click = Mathf.Sin(2f * Mathf.PI * 1750f * t) * Mathf.Exp(-180f * t) * 0.25f;
                data[i] = Mathf.Clamp((thump + crack + click) * attack, -1f, 1f);
            }
            return data;
        }

        private static float[] BuildImpact(int sampleRate)
        {
            int length = Mathf.RoundToInt(0.1f * sampleRate);
            float[] data = new float[length];
            System.Random rng = new System.Random(202);

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)sampleRate;
                float ping = Mathf.Sin(2f * Mathf.PI * (1150f - 550f * t / 0.1f) * t) * Mathf.Exp(-42f * t) * 0.7f;
                float noise = (float)(rng.NextDouble() * 2f - 1f) * Mathf.Exp(-110f * t) * 0.5f;
                data[i] = Mathf.Clamp(ping + noise, -1f, 1f);
            }
            return data;
        }

        private static float[] BuildExplosion(int sampleRate)
        {
            int length = Mathf.RoundToInt(0.85f * sampleRate);
            float[] data = new float[length];
            System.Random rng = new System.Random(303);
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)sampleRate;
                float attack = 1f - Mathf.Exp(-140f * t);
                float decay = Mathf.Exp(-3.6f * t);
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                lp1 = Mathf.Lerp(lp1, noise, 0.14f);
                lp2 = Mathf.Lerp(lp2, lp1, 0.22f);
                float rumble = lp2 * 2.4f * decay;
                float sub = Mathf.Sin(2f * Mathf.PI * (58f - 32f * t / 0.85f) * t) * Mathf.Exp(-4.5f * t) * 0.55f;
                float initialCrack = (noise - lp1) * Mathf.Exp(-48f * t) * 0.4f;
                data[i] = Mathf.Clamp((rumble + sub + initialCrack) * attack, -1f, 1f);
            }
            return data;
        }

        private static float[] BuildEngineLoop(int sampleRate)
        {
            // One second at an integer sample rate: every integer-Hz harmonic and the 9 Hz
            // turbine pulse meet at the seam; a short crossfade hides the noise-filter state.
            int length = sampleRate;
            int overlap = Mathf.RoundToInt(0.05f * sampleRate);
            float[] data = new float[length + overlap];
            System.Random rng = new System.Random(404);
            float lp = 0f;

            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                float drone = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.35f
                            + Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.2f
                            + Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.1f;
                float whine = Mathf.Sin(2f * Mathf.PI * 440f * t) * (0.06f + 0.04f * Mathf.Sin(2f * Mathf.PI * 9f * t));
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                lp = Mathf.Lerp(lp, noise, 0.12f);
                data[i] = Mathf.Clamp((drone + whine + lp * 0.35f) * 0.85f, -1f, 1f);
            }
            return CloseLoop(data, length, overlap);
        }

        /// <summary>Seamless low-passed noise; a smaller cutoff sounds deeper.</summary>
        private static float[] BuildNoiseLoop(int sampleRate, int seed, float cutoff, float gain)
        {
            int length = sampleRate * 2;
            int overlap = Mathf.RoundToInt(0.1f * sampleRate);
            float[] data = new float[length + overlap];
            System.Random rng = new System.Random(seed);
            float first = 0f, second = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                first = Mathf.Lerp(first, (float)(rng.NextDouble() * 2f - 1f), cutoff);
                second = Mathf.Lerp(second, first, cutoff * 2f);
                data[i] = Mathf.Clamp(second * gain, -1f, 1f);
            }
            return CloseLoop(data, length, overlap);
        }

        private static float[] BuildAirbrakeLoop(int sampleRate)
        {
            int length = sampleRate;
            int overlap = Mathf.RoundToInt(0.05f * sampleRate);
            float[] data = new float[length + overlap];
            System.Random rng = new System.Random(505);
            float lp = 0f;

            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                lp = Mathf.Lerp(lp, noise, 0.25f);
                float hiss = (noise - lp) * (0.75f + 0.15f * Mathf.Sin(2f * Mathf.PI * 6f * t));
                data[i] = Mathf.Clamp(hiss * 0.55f, -1f, 1f);
            }
            return CloseLoop(data, length, overlap);
        }

        /// <summary>Blends the natural continuation after one loop period into the head, then truncates.</summary>
        private static float[] CloseLoop(float[] data, int length, int overlap)
        {
            for (int i = 0; i < overlap; i++)
            {
                data[i] = Mathf.Lerp(data[length + i], data[i], i / (float)overlap);
            }
            System.Array.Resize(ref data, length);
            return data;
        }
    }
}
