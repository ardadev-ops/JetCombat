using JetWars.Combat;
using JetWars.Flight;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>Air around the jet: rush with speed, buffeting in hard turns and before a stall, hiss of the airbrake.</summary>
    public sealed class AirflowAudio : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private JetHealth health;
        [SerializeField] private AudioBank bank;

        [SerializeField, Range(0f, 1f)] private float rushVolume = 0.3f;
        [Tooltip("Airframe shaking while pulling G.")]
        [SerializeField, Range(0f, 1f)] private float buffetVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float brakeVolume = 0.25f;

        private const float FullSpeed = 420f;
        // The air gets thinner with height, and with it the noise it makes.
        private const float AirScaleHeight = 8500f;

        private AudioSource _rush, _buffet, _brake;
        private float _strain;

        private void Awake()
        {
            if (bank == null) { enabled = false; return; }
            _rush = SoundMix.CreateLoop(transform, "AirRush", bank.airflow, 0f);
            _buffet = SoundMix.CreateLoop(transform, "Buffet", ClipSynth.Buffet(), 0f);
            _brake = SoundMix.CreateLoop(transform, "Airbrake", ClipSynth.Airbrake(), 0f);
        }

        private void Update()
        {
            if (flight == null) return;
            float dt = Time.deltaTime;
            bool alive = health == null || health.IsAlive;
            float speed = Mathf.Clamp01(flight.ForwardSpeed / FullSpeed);
            float air = Mathf.Exp(-Mathf.Max(0f, flight.Altitude) / AirScaleHeight);
            // Dynamic pressure: grows with the square of the speed.
            float pressure = alive ? speed * speed * air : 0f;
            _strain = Mathf.MoveTowards(_strain, alive ? Mathf.Max(Mathf.Clamp01((Mathf.Abs(flight.GLoad) - 3.5f) / 5f), flight.Buffet) : 0f, dt * 3f);

            float mix = SoundMix.Master * SoundMix.Background;
            _rush.volume = Mathf.Clamp01(mix * rushVolume * (pressure + _strain * 0.5f));
            _rush.pitch = 0.8f + 0.45f * speed + 0.1f * _strain;

            float shake = 0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 11f, 2.1f);
            _buffet.volume = Mathf.Clamp01(mix * buffetVolume * _strain * shake);

            float brake = flight.AirbrakeActive ? mix * brakeVolume * Mathf.Sqrt(pressure) : 0f;
            _brake.volume = Mathf.MoveTowards(_brake.volume, Mathf.Clamp01(brake), dt * 1.5f);
            _brake.pitch = 0.85f + 0.5f * speed;
        }
    }
}
