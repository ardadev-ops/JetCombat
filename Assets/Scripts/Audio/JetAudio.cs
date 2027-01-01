using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Combat sounds and the overall mix: cannon, hits, explosions, missiles. Engine, airflow,
    /// passing drones and warnings have their own components.
    /// </summary>
    public sealed class JetAudio : MonoBehaviour
    {
        public static JetAudio Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [SerializeField] private AudioBank bank;

        [Header("Mix")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float gunVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float enemyGunVolume = 0.2f;
        [SerializeField, Range(0f, 1f)] private float impactVolume = 0.28f;
        [SerializeField, Range(0f, 1f)] private float explosionVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float missileVolume = 0.66f;
        [SerializeField, Min(2)] private int oneShotVoices = 14;

        // Rounds per second at which the cannon recording plays at its original pitch.
        private const float GunLoopRate = 60f;
        // Sound reaches the player late, but not as late as in reality: the kill must still feel linked.
        private const float SoundSpeed = 1000f;
        private const float MaxSoundDelay = 0.6f;
        private const float BlastDistance = 350f;

        private AudioClip _gunClip, _impactClip, _toneClip, _rocketClip;
        private AudioSource _gunSource;
        private float _gunRate;
        private float _nextImpact;
        private float _nextBulletPass;
        private AudioSource[] _voices;
        private GameObject _voiceRoot;
        private int _nextVoice;
        private int _lastExplosion = -1;
        private AudioListener _listener;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (bank == null)
            {
                Debug.LogWarning("[JetWars] No audio bank: run JetWars > Build Flight Prototype Scene once.");
                bank = ScriptableObject.CreateInstance<AudioBank>();
            }

            _gunClip = ClipSynth.Gunshot();
            _impactClip = ClipSynth.Impact();
            _rocketClip = ClipSynth.Rocket();
            _toneClip = ClipSynth.SeekerTone();
            _gunSource = SoundMix.CreateLoop(transform, "CannonLoop", bank.cannonLoop, 0f);

            // Every voice needs its own object outside the jet: PlayOneShot moves it to the sound's
            // position, and a voice on the jet itself would teleport the jet to every hit.
            _voiceRoot = new GameObject("JetAudioVoices");
            _voices = new AudioSource[Mathf.Max(2, oneShotVoices)];
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i] = SoundMix.CreateLoop(_voiceRoot.transform, "Voice_" + i.ToString("00"), null, 0f);
                _voices[i].loop = false;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_voiceRoot != null) Destroy(_voiceRoot);
        }

        private void Update()
        {
            SoundMix.Master = masterVolume;
            SoundMix.Step(_gunRate > 0f, Time.deltaTime);

            // The pitch follows the barrels, so a burst audibly winds up.
            if (_gunRate > 0f) _gunSource.pitch = Mathf.Lerp(0.75f, 1f, _gunRate / GunLoopRate);
            float target = _gunRate > 0f ? masterVolume * gunVolume : 0f;
            _gunSource.volume = Mathf.MoveTowards(_gunSource.volume, target, Time.deltaTime * (_gunRate > 0f ? 20f : 12f));
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Current fire rate of the player's cannon, 0 when silent. Ends a burst with its echo.</summary>
        public void SetGunRate(float roundsPerSecond)
        {
            if (_gunRate > 0f && roundsPerSecond <= 0f)
            {
                PlayOneShot(bank.cannonTail, transform.position, masterVolume * gunVolume, 1f, 0f);
            }
            else if (_gunRate <= 0f && roundsPerSecond > 0f)
            {
                // The first round hits hardest; without it a short burst sounds thin.
                PlayOneShot(bank.cannonStart, transform.position, masterVolume * gunVolume, 1f, 0f);
            }
            _gunRate = roundsPerSecond;
        }

        /// <summary>Drone gunfire; fades with distance from the listener.</summary>
        public void PlayEnemyShot(Vector3 position)
        {
            PlayOneShot(_gunClip, position, masterVolume * enemyGunVolume * DistanceAttenuation(position, 260f),
                Random.Range(0.68f, 0.76f), 0.6f);
        }

        /// <summary>Metallic strike ping; fades with distance from the listener.</summary>
        public void PlayImpact(Vector3 position, bool strong)
        {
            if (!strong && Time.time < _nextImpact) return; // a burst lands 60 rounds per second
            _nextImpact = Time.time + 0.06f;
            float attenuation = DistanceAttenuation(position, 520f);
            float volume = masterVolume * impactVolume * (strong ? 1.1f : 0.75f) * attenuation;
            PlayOneShot(_impactClip, position, volume, Random.Range(0.85f, 1.15f), 0.3f);
        }

        /// <summary>
        /// Close by, the sharp blast with debris dominates; far away only the deep roll arrives, and later.
        /// </summary>
        public void PlayExplosion(Vector3 position)
        {
            float distance = ListenerDistance(position);
            float delay = Mathf.Min(MaxSoundDelay, distance / SoundSpeed);
            float volume = masterVolume * explosionVolume;
            float pitch = Random.Range(0.9f, 1.08f);
            PlayOneShot(NextExplosion(), position, volume * DistanceAttenuation(position, 450f), pitch, 0.4f, delay);
            PlayOneShot(bank.explosionFar, position, volume * 0.8f * DistanceAttenuation(position, 1800f), pitch, 0.5f, delay);
            if (distance < BlastDistance) SoundMix.Blast(0.35f);
        }

        /// <summary>An enemy round cracks past the canopy.</summary>
        public void PlayBulletPass(Vector3 position)
        {
            if (Time.time < _nextBulletPass) return;
            _nextBulletPass = Time.time + 0.07f;
            PlayOneShot(bank.bulletPass, position, masterVolume * 0.5f, Random.Range(0.85f, 1.2f), 0.9f);
        }

        /// <summary>Never the same recording twice in a row.</summary>
        private AudioClip NextExplosion()
        {
            AudioClip[] clips = bank.explosions;
            if (clips == null || clips.Length == 0) return null;
            int index = Random.Range(0, clips.Length);
            if (index == _lastExplosion) index = (index + 1) % clips.Length;
            _lastExplosion = index;
            return clips[index];
        }

        /// <summary>Clunk of the pylon letting go of a missile.</summary>
        public void PlayMissileRelease(Vector3 position)
        {
            PlayOneShot(_impactClip, position, masterVolume * impactVolume * 0.9f, 0.32f, 0.1f);
        }

        /// <summary>Rocket motor lighting up and racing away.</summary>
        public void PlayMissileIgnition(Vector3 position)
        {
            PlayOneShot(_rocketClip, position, masterVolume * missileVolume, Random.Range(0.95f, 1.05f), 0.2f);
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
    }
}
