using JetWars.Flight;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// Placeholder twin cannon: fires pooled tracer rounds from the muzzle transforms,
    /// sweeps them against colliders every frame and damages <see cref="PracticeTarget"/>s.
    /// Continuous fire heats the barrel; at 100% the gun locks up until it has cooled down.
    /// </summary>
    [RequireComponent(typeof(JetInputReader))]
    public sealed class JetGun : MonoBehaviour
    {
        [SerializeField] private JetInputReader input;
        [SerializeField] private JetFlightModel flight;
        [Tooltip("Muzzles alternate from left to right.")]
        [SerializeField] private Transform[] muzzles;
        [SerializeField] private Material tracerMaterial;

        [Header("Gun")]
        [Tooltip("Rounds per second (alternating between muzzles).")]
        [SerializeField, Min(1f)] private float fireRate = 15f;
        [Tooltip("Extra speed of a round relative to the jet (m/s).")]
        [SerializeField] private float muzzleVelocity = 950f;
        [SerializeField, Min(0f)] private float spreadDegrees = 0.2f;
        [SerializeField, Min(0.1f)] private float tracerLifeTime = 1.3f;

        [Header("Damage")]
        [SerializeField, Min(0f)] private float damagePerRound = 12f;

        [Header("Heat")]
        [Tooltip("Heat added by each round, in fraction of the heat bar (0..1).")]
        [SerializeField, Min(0f)] private float heatPerRound = 0.046f;
        [Tooltip("Heat bar fraction that cools down per second. Applies while firing too.")]
        [SerializeField, Min(0f)] private float coolingPerSecond = 0.38f;
        [Tooltip("After overheating, the gun unlocks once heat has dropped to this fraction.")]
        [SerializeField, Range(0f, 1f)] private float overheatRecovery = 0.25f;

        [Header("Tracer look")]
        [SerializeField, Min(4)] private int poolSize = 64;
        [SerializeField, Min(0.01f)] private float tracerWidth = 0.28f;
        [SerializeField, Min(0.01f)] private float tracerTime = 0.1f;

        /// <summary>Heat bar 0..1. At 1 the gun overheats and locks until it cools down.</summary>
        public float Heat01 => _heat;
        public bool IsOverheated => _overheated;
        /// <summary>True while the gun is actually shooting (or just shot).</summary>
        public bool IsFiring => Time.time - _lastFireTime < 0.15f;
        /// <summary>Time.time of the last damaging hit / last destroying hit (for the HUD hit marker).</summary>
        public float LastHitTime { get; private set; } = -10f;
        public float LastKillTime { get; private set; } = -10f;
        public int Hits { get; private set; }
        public int Kills { get; private set; }

        private sealed class Tracer
        {
            public GameObject Go;
            public Transform Tr;
            public TrailRenderer Trail;
            public Vector3 Velocity;
            public float Life;
            public float HideAt;
            public bool Active;
        }

        private Rigidbody _rb;
        private Transform _container;
        private Tracer[] _pool;
        private int _nextTracer;
        private int _nextMuzzle;
        private float _cooldown;
        private float _heat;
        private bool _overheated;
        private float _lastFireTime = -10f;

        private void Awake()
        {
            if (input == null) input = GetComponent<JetInputReader>();
            if (flight == null) flight = GetComponent<JetFlightModel>();
            _rb = GetComponent<Rigidbody>();
            BuildPool();
        }

        private void BuildPool()
        {
            _container = new GameObject("Tracers").transform;
            _pool = new Tracer[Mathf.Max(4, poolSize)];

            for (int i = 0; i < _pool.Length; i++)
            {
                GameObject go = new GameObject("Tracer_" + i.ToString("00"));
                go.transform.SetParent(_container, false);

                TrailRenderer trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = tracerMaterial;
                trail.time = tracerTime;
                trail.startWidth = tracerWidth;
                trail.endWidth = 0f;
                trail.minVertexDistance = 1.5f;
                trail.numCapVertices = 0;
                trail.numCornerVertices = 0;
                trail.alignment = LineAlignment.View;
                trail.textureMode = LineTextureMode.Stretch;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.autodestruct = false;
                trail.emitting = false;
                go.SetActive(false);

                _pool[i] = new Tracer { Go = go, Tr = go.transform, Trail = trail };
            }
        }

        private void OnDestroy()
        {
            if (_container != null) Destroy(_container.gameObject);
        }

        private void Update()
        {
            if (input == null) return;
            float dt = Time.deltaTime;

            _cooldown -= dt;
            _heat = Mathf.Max(0f, _heat - coolingPerSecond * dt);

            if (_overheated)
            {
                if (_heat <= overheatRecovery) _overheated = false;
                if (_cooldown < 0f) _cooldown = 0f;
            }
            else if (input.FireHeld && muzzles != null && muzzles.Length > 0)
            {
                float interval = 1f / Mathf.Max(1f, fireRate);
                int guard = 0;
                while (_cooldown <= 0f && guard++ < 8 && !_overheated)
                {
                    FireRound();
                    _cooldown += interval;
                    if (_heat >= 1f)
                    {
                        _heat = 1f;
                        _overheated = true;
                    }
                }
                if (_overheated) _cooldown = 0f;
            }
            else if (_cooldown < 0f)
            {
                _cooldown = 0f;
            }

            UpdateTracers(dt);
        }

        private void FireRound()
        {
            if (_pool == null || _pool.Length == 0) return;

            Transform muzzle = muzzles[_nextMuzzle % muzzles.Length];
            _nextMuzzle++;
            if (muzzle == null) return;

            Tracer tracer = _pool[_nextTracer % _pool.Length];
            _nextTracer++;

            float spread = Mathf.Tan(spreadDegrees * Mathf.Deg2Rad);
            Vector3 direction = (muzzle.forward + Random.insideUnitSphere * spread).normalized;
            Vector3 inherited = _rb != null ? _rb.linearVelocity : Vector3.zero;

            tracer.Go.SetActive(true);
            tracer.Tr.position = muzzle.position;
            tracer.Trail.Clear();
            tracer.Trail.emitting = true;

            tracer.Velocity = inherited + direction * muzzleVelocity;
            tracer.Life = tracerLifeTime;
            tracer.Active = true;

            _heat = Mathf.Min(1f, _heat + heatPerRound);
            _lastFireTime = Time.time;
        }

        private void UpdateTracers(float dt)
        {
            for (int i = 0; i < _pool.Length; i++)
            {
                Tracer t = _pool[i];
                if (t.Active)
                {
                    Vector3 step = t.Velocity * dt;
                    float distance = step.magnitude;
                    if (distance > 0.0001f)
                    {
                        Vector3 direction = step / distance;
                        if (Physics.Raycast(t.Tr.position, direction, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore)
                            && !hit.collider.transform.IsChildOf(transform))
                        {
                            // Stop the tracer on the surface and apply the hit.
                            t.Tr.position = hit.point;
                            HandleHit(hit);
                            Retire(t);
                            continue;
                        }
                        t.Tr.position += step;
                    }

                    t.Life -= dt;
                    if (t.Life <= 0f) Retire(t);
                }
                else if (t.Go.activeSelf && Time.time >= t.HideAt)
                {
                    t.Go.SetActive(false);
                }
            }
        }

        private void Retire(Tracer t)
        {
            t.Active = false;
            t.Trail.emitting = false;
            t.HideAt = Time.time + tracerTime + 0.05f;
        }

        private void HandleHit(RaycastHit hit)
        {
            PracticeTarget target = hit.collider.GetComponentInParent<PracticeTarget>();
            if (target != null && target.IsAlive)
            {
                bool destroyed = target.TakeHit(damagePerRound);
                LastHitTime = Time.time;
                Hits++;
                if (destroyed)
                {
                    LastKillTime = Time.time;
                    Kills++;
                }
                if (CombatFx.Instance != null) CombatFx.Instance.PlayImpact(hit.point, hit.normal, destroyed);
            }
            else if (CombatFx.Instance != null)
            {
                CombatFx.Instance.PlayImpact(hit.point, hit.normal, false);
            }
        }
    }
}
