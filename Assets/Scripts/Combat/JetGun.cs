using JetWars.Flight;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// Placeholder cannon: fires pooled tracer-only rounds from the muzzle transforms.
    /// No damage or hit detection yet - rounds fly out and fade. Cosmetic only.
    /// &lt;/summary&gt;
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

        [Header("Tracer look")]
        [SerializeField, Min(4)] private int poolSize = 64;
        [SerializeField, Min(0.01f)] private float tracerWidth = 0.28f;
        [SerializeField, Min(0.01f)] private float tracerTime = 0.1f;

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
            if (input.FireHeld && muzzles != null && muzzles.Length > 0)
            {
                float interval = 1f / Mathf.Max(1f, fireRate);
                int guard = 0;
                while (_cooldown <= 0f && guard++ < 8)
                {
                    FireRound();
                    _cooldown += interval;
                }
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
        }

        private void UpdateTracers(float dt)
        {
            for (int i = 0; i < _pool.Length; i++)
            {
                Tracer t = _pool[i];
                if (t.Active)
                {
                    t.Tr.position += t.Velocity * dt;
                    t.Life -= dt;
                    if (t.Life <= 0f)
                    {
                        t.Active = false;
                        t.Trail.emitting = false;
                        t.HideAt = Time.time + tracerTime + 0.05f;
                    }
                }
                else if (t.Go.activeSelf && Time.time >= t.HideAt)
                {
                    t.Go.SetActive(false);
                }
            }
        }
    }
}
