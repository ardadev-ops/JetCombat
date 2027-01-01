using JetWars.Combat;
using JetWars.Flight;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// The player's engine: three recordings blended by turbine speed, plus the afterburner.
    /// </summary>
    public sealed class JetEngineAudio : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private JetHealth health;
        [SerializeField] private AudioBank bank;

        [SerializeField, Range(0f, 1f)] private float engineVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float afterburnerVolume = 0.75f;
        [Tooltip("The bang when the afterburner lights.")]
        [SerializeField, Range(0f, 1f)] private float igniteVolume = 0.6f;

        // Same speed as the flame in JetVisual, so eye and ear agree.
        private const float BurnerPerSecond = 5f;

        private EngineSpool _spool;
        private AudioSource _idle, _mid, _high, _burner, _ignite;
        private float _burn;
        private float _power;
        private bool _wasBurning;

        private void Awake()
        {
            if (bank == null) { enabled = false; return; } // JetAudio reports the missing bank
            _idle = SoundMix.CreateLoop(transform, "EngineIdle", bank.engineIdle, 0f);
            _mid = SoundMix.CreateLoop(transform, "EngineCruise", bank.engineMid, 0f);
            _high = SoundMix.CreateLoop(transform, "EngineFull", bank.engineHigh, 0f);
            _burner = SoundMix.CreateLoop(transform, "Afterburner", bank.afterburner, 0f);
            _ignite = SoundMix.CreateLoop(transform, "AfterburnerIgnite", null, 0f);
            _ignite.loop = false;
            if (flight != null) _spool.Reset(flight.Throttle);
        }

        private void Update()
        {
            if (flight == null) return;
            float dt = Time.deltaTime;
            bool alive = health == null || health.IsAlive;
            bool burning = alive && flight.AfterburnerActive;

            _spool.Step(burning ? 1f : flight.Throttle, dt);
            _power = Mathf.MoveTowards(_power, alive ? 1f : 0f, dt * (alive ? 1.2f : 8f));
            _burn = Mathf.MoveTowards(_burn, burning ? 1f : 0f, dt * BurnerPerSecond);

            // A damaged engine stutters and wavers; the worse the hull, the deeper.
            float damage = health != null ? Mathf.Clamp01((0.5f - health.Health01) * 2f) : 0f;
            float stutter = 1f - damage * 0.55f * Mathf.PerlinNoise(Time.time * 9f, 0.3f);
            float waver = 1f - damage * 0.10f * Mathf.PerlinNoise(Time.time * 3f, 7.7f);

            // Pulling hard or speeding up loads the engine.
            float load = 1f + 0.15f * Mathf.Clamp01(flight.ForwardAcceleration / 40f);
            float volume = SoundMix.Master * SoundMix.Background * _power * stutter * load;
            Vector3 weights = _spool.LayerWeights();
            float engine = engineVolume * volume * Mathf.Lerp(0.55f, 1f, _spool.Rpm);

            Set(_idle, engine * weights.x, _spool.LayerPitch(0f) * waver);
            Set(_mid, engine * weights.y, _spool.LayerPitch(0.5f) * waver);
            Set(_high, engine * weights.z, _spool.LayerPitch(1f) * waver);
            Set(_burner, afterburnerVolume * volume * _burn, waver);

            if (burning && !_wasBurning && bank.burnerIgnite != null)
            {
                _ignite.pitch = Random.Range(0.94f, 1.06f);
                _ignite.volume = 1f;
                _ignite.Stop();
                _ignite.PlayOneShot(bank.burnerIgnite, SoundMix.Master * igniteVolume);
            }
            if (!burning && _ignite.isPlaying) _ignite.volume = Mathf.MoveTowards(_ignite.volume, 0f, dt * 4f);
            _wasBurning = burning;
        }

        private static void Set(AudioSource source, float volume, float pitch)
        {
            source.volume = Mathf.Clamp01(volume);
            source.pitch = pitch;
        }
    }
}
