using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Combat sounds and the overall mix: cannon, hits, missile launch. Explosions, echoes, rocket motors,
    /// engine, airflow, passing drones and warnings have their own components.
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

        [SerializeField] private EnvironmentEcho echo;

        [Header("Mix")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float gunVolume = 0.8f;
        [Tooltip("How loud a burst rolls on over the land after the last round.")]
        [SerializeField, Range(0f, 1f)] private float gunTailVolume = 0.75f;
        [SerializeField, Range(0f, 1f)] private float enemyGunVolume = 0.3f;
        [Tooltip("Own rounds striking a drone.")]
        [SerializeField, Range(0f, 1f)] private float hitVolume = 0.45f;
        [Tooltip("Own rounds striking the ground or a building.")]
        [SerializeField, Range(0f, 1f)] private float missVolume = 0.3f;
        [Tooltip("Heavy clank that confirms a kill.")]
        [SerializeField, Range(0f, 1f)] private float killVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float bulletPassVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float missileVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] private float seekerVolume = 0.16f;
        [SerializeField, Min(4)] private int oneShotVoices = 16;

        // Rounds per second at which the cannon recording plays at its original pitch.
        private const float GunLoopRate = 60f;
        // At 60 rounds per second single strikes would blur into noise.
        private const float HitInterval = 0.075f, MissInterval = 0.1f, PassInterval = 0.07f;

        private AudioSource _gunSource, _seekerSource;
        private AudioClip _toneClip;
        private VoicePool _voices;
        private GameObject _voiceRoot;
        private ClipPicker _starts, _tails, _hits, _misses, _ignitions, _passes;
        private AudioListener _listener;
        private float _gunRate;
        private float _nextHit, _nextMiss, _nextPass;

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

            if (bank.cannonStarts == null || bank.cannonStarts.Length == 0)
            {
                Debug.LogWarning("[JetWars] The audio bank is out of date: run JetWars > Build Flight Prototype Scene once.");
            }

            _gunSource = SoundMix.CreateLoop(transform, "CannonLoop", bank.cannonLoop, 0f);
            _gunSource.priority = 10;
            // The seeker has its own source, so no other sound can cut it off.
            _toneClip = ClipSynth.SeekerTone();
            _seekerSource = SoundMix.CreateLoop(transform, "Seeker", null, 0f);
            _seekerSource.loop = false;
            _seekerSource.priority = 0;

            // Outside the jet: a voice that moves to a hit must not take the jet along.
            _voiceRoot = new GameObject("JetAudioVoices");
            _voices = new VoicePool(_voiceRoot.transform, "Voice", Mathf.Max(4, oneShotVoices), 40, 0.35f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_voiceRoot != null) Destroy(_voiceRoot);
            if (_toneClip != null) Destroy(_toneClip);
        }

        private void Update()
        {
            SoundMix.Master = masterVolume;
            SoundMix.Step(_gunRate > 0f, Time.deltaTime);

            // The pitch follows the barrels, so a burst audibly winds up.
            if (_gunRate > 0f) _gunSource.pitch = Mathf.Lerp(0.75f, 1f, _gunRate / GunLoopRate);
            float target = _gunRate > 0f ? masterVolume * gunVolume * SoundMix.Weapons : 0f;
            _gunSource.volume = Mathf.MoveTowards(_gunSource.volume, target, Time.deltaTime * (_gunRate > 0f ? 20f : 16f));
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Current fire rate of the player's cannon, 0 when silent. The land answers when a burst starts and ends.</summary>
        public void SetGunRate(float roundsPerSecond)
        {
            float gun = masterVolume * gunVolume * SoundMix.Weapons;
            if (_gunRate <= 0f && roundsPerSecond > 0f)
            {
                // The first round hits hardest; without it a short burst sounds thin.
                _voices.Play(_starts.Next(bank.cannonStarts), transform.position, gun * 1.15f, Random.Range(0.97f, 1.03f));
                if (echo != null) echo.Answer(gun * 0.6f, 0f, Random.Range(0.95f, 1.05f));
            }
            else if (_gunRate > 0f && roundsPerSecond <= 0f)
            {
                float ground = echo != null ? echo.Ground : 1f;
                _voices.Play(_tails.Next(bank.cannonTails), transform.position, gun * gunTailVolume * Mathf.Lerp(0.3f, 1f, ground), Random.Range(0.96f, 1.04f));
                if (echo != null) echo.Answer(gun, 0f, Random.Range(0.95f, 1.05f));
            }
            _gunRate = roundsPerSecond;
        }

        /// <summary>Drone gunfire; fades with distance from the listener.</summary>
        public void PlayEnemyShot(Vector3 position)
        {
            _voices.Play(bank.enemyShot, position, masterVolume * enemyGunVolume * DistanceAttenuation(position, 260f), Random.Range(0.9f, 1.1f));
        }

        /// <summary>Own round on a drone: short, bright, metallic.</summary>
        public void PlayHit(Vector3 position)
        {
            if (Time.time < _nextHit) return;
            _nextHit = Time.time + HitInterval;
            float volume = masterVolume * hitVolume * Random.Range(0.75f, 1f) * DistanceAttenuation(position, 900f);
            _voices.Play(_hits.Next(bank.hits), position, volume, Random.Range(0.92f, 1.1f));
        }

        /// <summary>Own round in the dirt or a wall: a dull thud.</summary>
        public void PlayMiss(Vector3 position)
        {
            if (Time.time < _nextMiss) return;
            _nextMiss = Time.time + MissInterval;
            float volume = masterVolume * missVolume * Random.Range(0.6f, 1f) * DistanceAttenuation(position, 350f);
            _voices.Play(_misses.Next(bank.misses), position, volume, Random.Range(0.85f, 1.15f));
        }

        /// <summary>Confirms a kill, whatever weapon made it. Comes at once; the explosion follows with its delay.</summary>
        public void PlayKill()
        {
            _voices.Play(bank.kill, transform.position, masterVolume * killVolume, 1f);
        }

        /// <summary>The own hull is hit: lower and heavier than a hit on a drone.</summary>
        public void PlayOwnHit()
        {
            _voices.Play(_hits.Next(bank.hits), transform.position, masterVolume * 0.7f, Random.Range(0.45f, 0.55f));
        }

        /// <summary>An enemy round cracks past the canopy.</summary>
        public void PlayBulletPass(Vector3 position)
        {
            if (Time.time < _nextPass) return;
            _nextPass = Time.time + PassInterval;
            _voices.Play(_passes.Next(bank.bulletPasses), position, masterVolume * bulletPassVolume, Random.Range(0.85f, 1.15f));
        }

        /// <summary>Clunk of the pylon letting go of a missile.</summary>
        public void PlayMissileRelease(Vector3 position)
        {
            _voices.Play(bank.missileRelease, position, masterVolume * missileVolume * 0.7f, Random.Range(0.95f, 1.05f));
        }

        /// <summary>The hard bang of the rocket motor lighting up. The hiss after it belongs to MissileAudio.</summary>
        public void PlayMissileIgnition(Vector3 position)
        {
            _voices.Play(_ignitions.Next(bank.missileIgnitions), position, masterVolume * missileVolume, Random.Range(0.96f, 1.04f));
            if (echo != null) echo.Answer(masterVolume * missileVolume * 0.45f, 0f, 0.85f);
        }

        /// <summary>Quiet beep of the missile seeker, higher once locked.</summary>
        public void PlaySeekerTone(bool locked)
        {
            _seekerSource.pitch = locked ? 1.5f : 1f;
            _seekerSource.volume = 1f;
            _seekerSource.PlayOneShot(_toneClip, masterVolume * seekerVolume * (locked ? 1f : 0.55f));
        }

        private float DistanceAttenuation(Vector3 position, float range)
        {
            if (_listener == null) _listener = FindFirstObjectByType<AudioListener>();
            float distance = _listener != null ? Vector3.Distance(_listener.transform.position, position) : 0f;
            return 1f / (1f + Mathf.Pow(distance / range, 1.6f));
        }
    }
}
