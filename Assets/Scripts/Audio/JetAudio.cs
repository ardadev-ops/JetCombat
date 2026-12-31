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
        [SerializeField, Range(0f, 1f)] private float engineVolume = 0.42f;
        [SerializeField, Range(0f, 1f)] private float brakeVolume = 0.18f;
        [Tooltip("Air rushing past; grows with speed and G-load.")]
        [SerializeField, Range(0f, 1f)] private float windVolume = 0.2f;
        [Tooltip("Low rumble while the afterburner is lit.")]
        [SerializeField, Range(0f, 1f)] private float afterburnerVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float gunVolume = 0.52f;
        [SerializeField, Range(0f, 1f)] private float impactVolume = 0.28f;
        [SerializeField, Range(0f, 1f)] private float explosionVolume = 0.85f;
        [SerializeField, Min(2)] private int oneShotVoices = 10;

        private AudioClip _gunClip;
        private AudioClip _impactClip;
        private AudioClip _explosionClip;
        private AudioClip _toneClip;
        private AudioClip _gunTailClip;
        private AudioClip _rocketClip;
        private AudioSource _gunSource;
        private float _gunRate;
        private float _duck = 1f;
        private float _nextImpact;

        private const float GunLoopRate = 60f;
        // Sound reaches the player late, but not as late as in reality: the kill must still feel linked.
        private const float SoundSpeed = 1000f;
        private const float MaxSoundDelay = 0.6f;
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
            _gunTailClip = CreateClip("SFX_CannonTail", BuildGunTail(sampleRate), sampleRate);
            _rocketClip = CreateClip("SFX_Rocket", BuildRocket(sampleRate), sampleRate);
            _gunSource = CreateLoop("CannonLoop", CreateClip("SFX_CannonLoop", BuildGunLoop(sampleRate), sampleRate), 0f);

            _engineSource = CreateLoop("EngineLoop", CreateClip("SFX_Engine", BuildEngineLoop(sampleRate), sampleRate), engineVolume * masterVolume);
            _brakeSource = CreateLoop("AirbrakeLoop", CreateClip("SFX_Airbrake", BuildAirbrakeLoop(sampleRate), sampleRate), 0f);

            _windSource = CreateLoop("WindLoop", CreateClip("SFX_Wind", BuildNoiseLoop(sampleRate, 606, 0.1f, 2.2f), sampleRate), 0f);
            _burnerSource = CreateLoop("AfterburnerLoop", CreateClip("SFX_Afterburner", BuildBurnerLoop(sampleRate), sampleRate), 0f);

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

            // The cannon is right beside the pilot: everything else steps back while it fires.
            _duck = Mathf.MoveTowards(_duck, _gunRate > 0f ? 0.6f : 1f, Time.deltaTime * 3f);

            if (_engineSource != null)
            {
                _engineSource.pitch = Mathf.Lerp(0.72f, 1.25f, throttle) + (afterburner ? 0.22f : 0f);
                _engineSource.volume = Mathf.Clamp01(masterVolume * engineVolume * Mathf.Lerp(0.45f, 1f, throttle) * (afterburner ? 1.25f : 1f) * _duck);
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
                float target = afterburner ? masterVolume * afterburnerVolume * _duck : 0f;
                _burnerSource.volume = Mathf.MoveTowards(_burnerSource.volume, target, Time.deltaTime * (afterburner ? 3f : 0.8f));
            }

            if (_gunSource != null)
            {
                // The pitch follows the barrels, so a burst audibly winds up.
                if (_gunRate > 0f) _gunSource.pitch = _gunRate / GunLoopRate;
                float target = _gunRate > 0f ? masterVolume * gunVolume : 0f;
                _gunSource.volume = Mathf.MoveTowards(_gunSource.volume, target, Time.deltaTime * (_gunRate > 0f ? 20f : 8f));
            }

            if (_brakeSource != null)
            {
                float speedFactor = Mathf.Clamp01(flight.ForwardSpeed / 140f);
                _brakeSource.pitch = 0.85f + speedFactor * 0.5f;
                _brakeSource.volume = braking ? Mathf.Clamp01(masterVolume * brakeVolume * Mathf.Lerp(0.3f, 1f, speedFactor)) : 0f;
            }
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Current fire rate of the player's cannon, 0 when silent. Ends a burst with its echo.</summary>
        public void SetGunRate(float roundsPerSecond)
        {
            if (_gunRate > 0f && roundsPerSecond <= 0f)
            {
                PlayOneShot(_gunTailClip, transform.position, masterVolume * gunVolume * 0.8f, 1f, 0f);
            }
            else if (_gunRate <= 0f && roundsPerSecond > 0f)
            {
                // The first round hits hardest; without it a short burst sounds thin.
                PlayOneShot(_gunClip, transform.position, masterVolume * gunVolume, 0.85f, 0f);
            }
            _gunRate = roundsPerSecond;
        }

        /// <summary>Drone gunfire; fades with distance from the listener.</summary>
        public void PlayEnemyShot(Vector3 position)
        {
            PlayOneShot(_gunClip, position, masterVolume * gunVolume * 0.38f * DistanceAttenuation(position, 260f),
                UnityEngine.Random.Range(0.68f, 0.76f), 0.6f);
        }

        /// <summary>Metallic strike ping; fades with distance from the listener.</summary>
        public void PlayImpact(Vector3 position, bool strong)
        {
            if (!strong && Time.time < _nextImpact) return; // a burst lands 60 rounds per second
            _nextImpact = Time.time + 0.06f;
            float attenuation = DistanceAttenuation(position, 520f);
            float volume = masterVolume * impactVolume * (strong ? 1.25f : 1f) * attenuation;
            PlayOneShot(_impactClip, position, volume, UnityEngine.Random.Range(0.85f, 1.15f), 0.3f);
        }

        /// <summary>Deep rumble for a destroyed drone.</summary>
        public void PlayExplosion(Vector3 position)
        {
            float attenuation = DistanceAttenuation(position, 1400f);
            float distance = ListenerDistance(position);
            // Far explosions arrive later and duller.
            float pitch = UnityEngine.Random.Range(0.9f, 1.1f) * Mathf.Lerp(1f, 0.72f, distance / 1800f);
            PlayOneShot(_explosionClip, position, masterVolume * explosionVolume * attenuation, pitch, 0.45f,
                Mathf.Min(MaxSoundDelay, distance / SoundSpeed));
        }

        /// <summary>Clunk of the pylon letting go of a missile.</summary>
        public void PlayMissileRelease(Vector3 position)
        {
            PlayOneShot(_impactClip, position, masterVolume * impactVolume * 0.9f, 0.32f, 0.1f);
        }

        /// <summary>Rocket motor lighting up and racing away.</summary>
        public void PlayMissileIgnition(Vector3 position)
        {
            PlayOneShot(_rocketClip, position, masterVolume * explosionVolume * 0.95f, UnityEngine.Random.Range(0.95f, 1.05f), 0.2f);
        }

        /// <summary>Quiet beep of the missile seeker, higher once locked.</summary>
        public void PlaySeekerTone(bool locked)
        {
            PlayOneShot(_toneClip, transform.position, masterVolume * (locked ? 0.16f : 0.09f), locked ? 1.5f : 1f, 0f);
        }

        private float DistanceAttenuation(Vector3 position, float range)
        {
            return 1f / (1f + Mathf.Pow(ListenerDistance(position) / range, 1.6f));
        }

        private float ListenerDistance(Vector3 position)
        {
            if (_listener == null) _listener = FindFirstObjectByType<AudioListener>();
            return _listener != null ? Vector3.Distance(_listener.transform.position, position) : 0f;
        }

        private void PlayOneShot(AudioClip clip, Vector3 position, float volume, float pitch, float spatialBlend, float delay = 0f)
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
            if (delay > 0.01f) voice.PlayDelayed(delay);
            else voice.Play();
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
            int length = Mathf.RoundToInt(0.2f * sampleRate);
            float[] data = new float[length];
            System.Random rng = new System.Random(101);
            float bright = 0f, body = 0f, low = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                bright = Mathf.Lerp(bright, noise, 0.75f);
                body = Mathf.Lerp(body, noise, 0.32f);
                low = Mathf.Lerp(low, noise, 0.05f);
                // The blast sits between 300 and 3000 Hz, where every speaker can play it.
                float blast = (body - low) * Mathf.Exp(-34f * t) * 2.6f;
                float crack = (bright - body) * Mathf.Exp(-130f * t) * 1.6f;
                float thump = Mathf.Sin(2f * Mathf.PI * (170f - 380f * t) * t) * Mathf.Exp(-24f * t) * 1.1f;
                float ring = Mathf.Sin(2f * Mathf.PI * 620f * t) * Mathf.Exp(-55f * t) * 0.35f;
                float fade = Mathf.Clamp01((0.2f - t) * 40f);
                data[i] = (float)Math.Tanh((blast + crack + thump + ring) * 1.5f) * (1f - Mathf.Exp(-3000f * t)) * fade * 0.95f;
            }
            return data;
        }

        /// <summary>One second of rotary cannon: single shots so dense that they merge into a growl.</summary>
        private static float[] BuildGunLoop(int sampleRate)
        {
            float[] shot = BuildGunshot(sampleRate);
            float[] data = new float[sampleRate];
            System.Random rng = new System.Random(111);
            int shots = Mathf.RoundToInt(GunLoopRate);
            for (int s = 0; s < shots; s++)
            {
                int start = Mathf.RoundToInt(s * sampleRate / GunLoopRate);
                // Uneven shots keep the loop rattling instead of humming one note.
                float gain = (s % 6 == 0 ? 0.95f : 0.6f) + 0.25f * (float)rng.NextDouble();
                // Wrapping round the end keeps the loop seamless.
                for (int i = 0; i < shot.Length; i++) data[(start + i) % sampleRate] += shot[i] * gain;
            }
            for (int i = 0; i < data.Length; i++) data[i] = (float)Math.Tanh(data[i] * 1.5f) * 0.9f;
            return data;
        }

        /// <summary>Last shot of a burst and its echo rolling away.</summary>
        private static float[] BuildGunTail(int sampleRate)
        {
            float[] shot = BuildGunshot(sampleRate);
            float[] data = new float[Mathf.RoundToInt(0.8f * sampleRate)];
            System.Random rng = new System.Random(112);
            float lowpass = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                lowpass = Mathf.Lerp(lowpass, (float)(rng.NextDouble() * 2f - 1f), 0.09f);
                float echo = lowpass * 1.9f * Mathf.Exp(-5f * t) * Mathf.Clamp01((0.8f - t) * 8f);
                data[i] = Mathf.Clamp((i < shot.Length ? shot[i] * 0.6f : 0f) + echo, -1f, 1f);
            }
            return data;
        }

        /// <summary>Rocket motor: a sharp start, a crackling roar, then fading and darker with distance.</summary>
        private static float[] BuildRocket(int sampleRate)
        {
            float[] data = new float[Mathf.RoundToInt(2.2f * sampleRate)];
            System.Random rng = new System.Random(113);
            float low = 0f, body = 0f, crackle = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                float brightness = Mathf.Lerp(0.5f, 0.07f, t / 1.6f);
                body = Mathf.Lerp(body, noise, brightness);
                low = Mathf.Lerp(low, noise, 0.03f);
                crackle = rng.NextDouble() < 0.004 ? 1f : crackle * 0.985f;
                float envelope = (1f - Mathf.Exp(-60f * t)) * Mathf.Exp(-1.5f * t) * Mathf.Clamp01((2.2f - t) * 4f);
                data[i] = Mathf.Clamp((body * (0.8f + crackle * 0.7f) + low * 2.6f) * envelope, -1f, 1f);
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
            // Two seconds with whole-numbered frequencies: every tone meets itself at the seam; a
            // short crossfade hides the noise-filter state.
            int length = sampleRate * 2;
            int overlap = Mathf.RoundToInt(0.1f * sampleRate);
            float[] data = new float[length + overlap];
            System.Random rng = new System.Random(404);
            float bright = 0f, body = 0f, low = 0f;

            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                bright = Mathf.Lerp(bright, noise, 0.4f);
                body = Mathf.Lerp(body, bright, 0.3f);
                low = Mathf.Lerp(low, noise, 0.05f);
                // Exhaust roar in the middle range; a low hum alone vanishes on small speakers.
                float roar = (body - low) * 1.5f * (1f + 0.18f * Mathf.Sin(2f * Mathf.PI * 7f * t));
                float hum = Mathf.Sin(2f * Mathf.PI * 70f * t) * 0.14f + Mathf.Sin(2f * Mathf.PI * 140f * t) * 0.12f
                          + Mathf.Sin(2f * Mathf.PI * 281f * t) * 0.07f;
                // Compressor whine: two close tones beat against each other.
                float whine = Mathf.Sin(2f * Mathf.PI * 1180f * t) * 0.035f + Mathf.Sin(2f * Mathf.PI * 1187f * t) * 0.035f
                            + Mathf.Sin(2f * Mathf.PI * 2360f * t) * 0.018f;
                data[i] = (float)Math.Tanh((roar + low * 1.2f + hum + whine) * 1.25f) * 0.9f;
            }
            return CloseLoop(data, length, overlap);
        }

        /// <summary>Afterburner: deep rumble with a tearing crackle on top.</summary>
        private static float[] BuildBurnerLoop(int sampleRate)
        {
            int length = sampleRate * 2;
            int overlap = Mathf.RoundToInt(0.1f * sampleRate);
            float[] data = new float[length + overlap];
            System.Random rng = new System.Random(707);
            float low = 0f, deep = 0f, body = 0f, crackle = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float noise = (float)(rng.NextDouble() * 2f - 1f);
                low = Mathf.Lerp(low, noise, 0.04f);
                deep = Mathf.Lerp(deep, low, 0.08f);
                body = Mathf.Lerp(body, noise, 0.28f);
                if (rng.NextDouble() < 0.0025) crackle = 1f;
                crackle *= 0.99f;
                data[i] = (float)Math.Tanh(deep * 5f + (body - low) * (0.5f + crackle * 1.4f)) * 0.9f;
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
