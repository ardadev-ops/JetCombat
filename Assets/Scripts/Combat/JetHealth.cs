using JetWars.Audio;
using JetWars.Flight;
using JetWars.World;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Hull integrity of the player's jet. Repairs itself after a while without hits. When it
    /// reaches zero the jet explodes where it is, the view stays there for a moment and the jet
    /// then respawns with a short protection phase.
    /// </summary>
    public sealed class JetHealth : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private JetRespawn respawn;
        [SerializeField] private JetGun gun;
        [Tooltip("Hidden while the jet is destroyed.")]
        [SerializeField] private GameObject visual;

        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [Tooltip("Seconds without a hit before the hull starts to repair itself.")]
        [SerializeField, Min(0f)] private float repairDelay = 6f;
        [SerializeField, Min(0f)] private float repairPerSecond = 8f;
        [Tooltip("How long the explosion is shown before the jet respawns.")]
        [SerializeField, Min(0.1f)] private float respawnDelay = 2f;
        [Tooltip("Seconds after a respawn in which drones hold their fire and hits do nothing.")]
        [SerializeField, Min(0f)] private float protectionTime = 5f;

        public float Health01 => Mathf.Clamp01(_health / Mathf.Max(1f, maxHealth));
        public bool IsAlive { get; private set; } = true;
        public bool IsProtected => Time.time < _protectedUntil;
        /// <summary>Time.time of the last hit and the world position it was fired from (HUD).</summary>
        public float LastHitTime { get; private set; } = -100f;
        public Vector3 LastHitSource { get; private set; }
        /// <summary>True when the current course hits the ground within the next seconds.</summary>
        public bool TerrainAhead { get; private set; }
        public Vector3 Velocity => IsAlive && _rb != null ? _rb.linearVelocity : Vector3.zero;

        private Rigidbody _rb;
        private JetMissiles _missiles;
        private float _health;
        private float _protectedUntil;
        private float _respawnAt;
        private Vector3 _lastPosition;

        private const float WarningTime = 2.6f;

        private void Awake()
        {
            if (flight == null) flight = GetComponent<JetFlightModel>();
            if (respawn == null) respawn = GetComponent<JetRespawn>();
            if (gun == null) gun = GetComponent<JetGun>();
            _rb = GetComponent<Rigidbody>();
            _missiles = GetComponent<JetMissiles>();
            _health = maxHealth;
            _lastPosition = transform.position;
        }

        private void OnEnable()
        {
            if (respawn != null) respawn.Respawned += OnRespawned;
        }

        private void OnDisable()
        {
            if (respawn != null) respawn.Respawned -= OnRespawned;
        }

        private void Update()
        {
            if (!IsAlive)
            {
                if (Time.time >= _respawnAt && respawn != null) respawn.Respawn();
                return;
            }

            if (_health < maxHealth && Time.time - LastHitTime > repairDelay)
            {
                _health = Mathf.Min(maxHealth, _health + repairPerSecond * Time.deltaTime);
            }
        }

        /// <summary>
        /// The jet has no collider, so hills are checked along the path it has just flown.
        /// </summary>
        private void FixedUpdate()
        {
            TerrainAhead = false;
            Vector3 position = _rb.position;
            if (IsAlive)
            {
                Vector3 step = position - _lastPosition;
                if (step.sqrMagnitude > 0.0001f && HitsTerrain(_lastPosition, step.normalized, step.magnitude + 2f))
                {
                    LastHitTime = -100f;
                    Die();
                }
                else
                {
                    Vector3 velocity = _rb.linearVelocity;
                    if (velocity.sqrMagnitude > 1f) TerrainAhead = HitsTerrain(position, velocity.normalized, velocity.magnitude * WarningTime);
                }
            }
            _lastPosition = position;
        }

        private static bool HitsTerrain(Vector3 from, Vector3 direction, float distance)
        {
            return Physics.Raycast(from, direction, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponent<TerrainSurface>() != null;
        }

        public void TakeHit(float damage, Vector3 source)
        {
            if (!IsAlive || IsProtected) return;

            _health -= Mathf.Max(0f, damage);
            LastHitTime = Time.time;
            LastHitSource = source;
            if (JetAudio.Instance != null) JetAudio.Instance.PlayImpact(transform.position, true);
            if (_health <= 0f) Die();
        }

        private void Die()
        {
            IsAlive = false;
            _health = 0f;
            _respawnAt = Time.time + respawnDelay;

            if (CombatFx.Instance != null) CombatFx.Instance.PlayExplosion(transform.position, 1f);
            if (JetAudio.Instance != null) JetAudio.Instance.PlayExplosion(transform.position);

            SetJetActive(false);
            _rb.linearVelocity = Vector3.zero;
        }

        /// <summary>Also runs for a manual reset (R), which may interrupt the death phase.</summary>
        private void OnRespawned()
        {
            IsAlive = true;
            _health = maxHealth;
            LastHitTime = -100f;
            _protectedUntil = Time.time + protectionTime;
            _lastPosition = _rb.position; // the jump to the spawn point is not a flight path
            SetJetActive(true);
        }

        private void SetJetActive(bool active)
        {
            if (visual != null) visual.SetActive(active);
            if (flight != null) flight.enabled = active;
            if (gun != null) gun.enabled = active;
            if (_missiles != null) _missiles.SetArmed(active);
        }
    }
}
