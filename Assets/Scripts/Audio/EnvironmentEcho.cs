using JetWars.World;
using UnityEngine;

namespace JetWars.Audio
{
    /// <summary>
    /// Lets the land answer to gunfire and explosions: short and hard between buildings, long and
    /// rolling between mountains, nothing high up. Five times a second a few rays measure the
    /// distances; one full look around takes 0.8 seconds.
    /// </summary>
    public sealed class EnvironmentEcho : MonoBehaviour
    {
        [SerializeField] private Transform jet;
        [SerializeField] private AudioBank bank;
        [SerializeField, Range(0f, 1.5f)] private float cityVolume = 0.9f;
        [SerializeField, Range(0f, 1.5f)] private float hillVolume = 0.9f;

        private const float Interval = 0.2f, DownRange = 4000f;
        private const int Directions = 8, RaysPerLook = 4;
        // Starts outside the jet's own colliders.
        private const float Skip = 14f;

        // Level rays find mountains and towers, lowered ones the roofs below.
        private readonly EchoSample[] _samples = new EchoSample[Directions * 2];
        private VoicePool _voices;
        private ClipPicker _city, _hills;
        private float _nextLook;
        private int _next;
        private float _groundHeight;

        public EchoMix Mix { get; private set; }
        /// <summary>1 close to the ground, near 0 high up.</summary>
        public float Ground { get; private set; } = 1f;

        private void Awake()
        {
            _voices = new VoicePool(transform, "Echo", 10, 90, 0f);
        }

        private void Update()
        {
            if (jet == null || Time.time < _nextLook) return;
            _nextLook = Time.time + Interval;
            LookDown();
            for (int i = 0; i < RaysPerLook; i++) LookAround();
            Mix = EchoRules.Mix(_samples);
        }

        /// <summary>The surroundings answer to something loud near the jet.</summary>
        public void Answer(float loudness, float delay, float pitch)
        {
            if (bank == null) return;
            EchoMix mix = Mix;
            _voices.Play(_city.Next(bank.echoCity), transform.position, loudness * mix.City * cityVolume, pitch, delay + mix.CityDelay, mix.CityPan);
            _voices.Play(_hills.Next(bank.echoHills), transform.position, loudness * mix.Hills * hillVolume, pitch, delay + mix.HillsDelay, mix.HillsPan);
        }

        private void LookDown()
        {
            Vector3 position = jet.position;
            bool found = Physics.Raycast(position + Vector3.down * Skip, Vector3.down, out RaycastHit hit, DownRange, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == null;
            _groundHeight = found ? hit.point.y : 0f;
            Ground = EchoRules.Ground(position.y - _groundHeight);
        }

        private void LookAround()
        {
            int index = _next;
            _next = (_next + 1) % _samples.Length;
            // Steps of five reach all sixteen, and never look twice in a row to the same side.
            int slot = index * 5 % _samples.Length;
            float angle = slot % Directions * (360f / Directions);
            bool lowered = slot >= Directions;
            Vector3 direction = Quaternion.Euler(lowered ? 22f : 0f, angle, 0f) * Vector3.forward;

            EchoSample sample = default;
            if (Physics.Raycast(jet.position + direction * Skip, direction, out RaycastHit hit, EchoRules.SlopeRange, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == null) // drones are no landscape
            {
                sample.Surface = EchoRules.Classify(hit.collider.TryGetComponent(out TerrainSurface _), hit.normal.y, hit.point.y, _groundHeight);
                sample.Distance = hit.distance + Skip;
                sample.Side = Vector3.Dot(direction, jet.right);
            }
            _samples[slot] = sample;
        }
    }
}
