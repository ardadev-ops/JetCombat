using System.Collections.Generic;
using JetWars.Audio;
using JetWars.Core;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Practice drone: takes cannon damage, flashes white on every hit, explodes when its
    /// health runs out and respawns after a short delay. A <see cref="DroneBrain"/> on the same
    /// object flies it; without one it hovers and slowly yaws in place.
    /// </summary>
    public sealed class PracticeTarget : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private float maxHealth = 100f;
        [Tooltip("Seconds until a destroyed drone respawns.")]
        [SerializeField] private float respawnDelay = 4f;
        [Tooltip("How long the white hit flash lasts (seconds).")]
        [SerializeField] private float flashDuration = 0.12f;
        [SerializeField] private float hoverAmplitude = 1.2f;
        [SerializeField] private float hoverSpeed = 0.6f;
        [Tooltip("Slow yaw rotation in deg/s; set to 0 for stationary targets.")]
        [SerializeField] private float spinSpeed = 12f;
        [Tooltip("Seconds for the scale-in animation when a drone respawns.")]
        [SerializeField] private float spawnAnimDuration = 0.35f;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        // HDR so the hit flash glows through bloom.
        private static readonly Color FlashColor = new Color(8f, 7.5f, 6f, 1f);

        // Registry of all live-in-the-scene drones so the cannon can find aim-assist targets
        // without scanning the scene every frame.
        private static readonly List<PracticeTarget> Active = new List<PracticeTarget>();
        public static IReadOnlyList<PracticeTarget> All => Active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            // Needed because "Enter Play Mode Options" keeps domain reload disabled.
            Active.Clear();
        }

        private Renderer[] _renderers;
        private Collider[] _colliders;
        private TrailRenderer _trail;
        private MaterialPropertyBlock _block;
        private Vector3 _basePosition;
        private Vector3 _visualBaseScale;
        private float _phase;
        private HealthPool _health;
        private float _flash;
        private float _respawnAt = -1f;
        private float _spawnAnim = 1f;

        public bool IsAlive => _health != null && _health.IsAlive;
        public float Health01 => _health != null ? _health.Fraction : 0f;
        /// <summary>Current hover velocity, used by the gun's lead calculation.</summary>
        public Vector3 Velocity { get; private set; }
        public DroneBrain Brain { get; private set; }
        public Transform Visual => visual != null ? visual : (transform.childCount > 0 ? transform.GetChild(0) : transform);

        public event System.Action Damaged;
        public event System.Action Respawned;

        public void SetVelocity(Vector3 velocity)
        {
            Velocity = velocity;
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
        }

        private void Awake()
        {
            visual = Visual;
            Brain = GetComponent<DroneBrain>();
            _trail = GetComponentInChildren<TrailRenderer>(true);
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            _block = new MaterialPropertyBlock();
            _basePosition = transform.position;
            _visualBaseScale = visual.localScale;
            _phase = Mathf.Repeat(transform.position.x * 0.13f + transform.position.z * 0.07f, Mathf.PI * 2f);
            _health = new HealthPool(maxHealth);
        }

        /// <summary>
        /// Applies damage. Returns true if this hit destroyed the drone, false otherwise
        /// (including hits on an already destroyed drone).
        /// </summary>
        public bool TakeHit(float damage)
        {
            if (!IsAlive) return false;

            bool destroyed = _health.Damage(damage);
            _flash = 1f;

            if (destroyed)
            {
                Die();
                return true;
            }

            ApplyFlash();
            Damaged?.Invoke();
            return false;
        }

        private void Die()
        {
            _flash = 0f;
            ApplyFlash();
            if (FallingWrecks.Instance != null) FallingWrecks.Instance.Spawn(Visual, Velocity);
            Velocity = Vector3.zero;
            _respawnAt = Time.time + Mathf.Max(0.1f, respawnDelay);
            SetVisible(false);
            SetColliders(false);
            if (CombatFx.Instance != null) CombatFx.Instance.PlayExplosion(transform.position, 1f);
            if (JetAudio.Instance != null) JetAudio.Instance.PlayExplosion(transform.position);
        }

        private void Respawn()
        {
            _health.Refill();
            _respawnAt = -1f;
            transform.position = _basePosition;
            _spawnAnim = 0f;
            _flash = 1f;
            SetVisible(true);
            SetColliders(true);
            if (visual != null) visual.localScale = _visualBaseScale * 0.05f;
            if (_trail != null) _trail.Clear(); // no streak from the wreck to the spawn point
            ApplyFlash();
            Respawned?.Invoke();
        }

        private void Update()
        {
            if (!IsAlive)
            {
                if (_respawnAt > 0f && Time.time >= _respawnAt) Respawn();
                return;
            }

            float dt = Time.deltaTime;

            // Gentle hover + slow yaw for drones without a brain.
            if (Brain == null)
            {
                _phase += hoverSpeed * dt;
                Vector3 position = _basePosition;
                position.y += Mathf.Sin(_phase) * hoverAmplitude;
                transform.position = position;
                Velocity = new Vector3(0f, Mathf.Cos(_phase) * hoverAmplitude * hoverSpeed, 0f);
                if (spinSpeed != 0f) transform.Rotate(0f, spinSpeed * dt, 0f, Space.World);
            }

            if (_spawnAnim < 1f)
            {
                _spawnAnim = Mathf.Min(1f, _spawnAnim + dt / Mathf.Max(0.01f, spawnAnimDuration));
                float easeOut = 1f - (1f - _spawnAnim) * (1f - _spawnAnim);
                if (visual != null) visual.localScale = _visualBaseScale * Mathf.Max(0.05f, easeOut);
            }

            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt / Mathf.Max(0.01f, flashDuration));
                ApplyFlash();
            }
        }

        private void SetVisible(bool visible)
        {
            if (visual != null) visual.gameObject.SetActive(visible);
        }

        private void SetColliders(bool enabled)
        {
            if (_colliders == null) return;
            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null) _colliders[i].enabled = enabled;
            }
        }

        private void ApplyFlash()
        {
            if (_renderers == null) return;

            if (_flash <= 0f)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null) _renderers[i].SetPropertyBlock(null);
                }
                return;
            }

            Color color = Color.Lerp(Color.black, FlashColor, _flash);
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer r = _renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetColor(EmissionId, color);
                r.SetPropertyBlock(_block);
            }
        }
    }
}
