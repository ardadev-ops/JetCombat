using JetWars.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>
    /// Pooled tracer rounds fired by drones. The player's jet has no collider, so hits are
    /// detected by the closest approach between round and jet within a frame; buildings and
    /// ground stop rounds through a raycast.
    /// </summary>
    public sealed class EnemyFire : MonoBehaviour
    {
        public static EnemyFire Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [SerializeField] private Material tracerMaterial;
        [SerializeField, Min(8)] private int poolSize = 96;
        [Tooltip("World speed of a round (m/s).")]
        [SerializeField, Min(50f)] private float roundSpeed = 750f;
        [SerializeField, Min(0.1f)] private float lifeTime = 1.7f;
        [Tooltip("A round closer than this to the jet's centre counts as a hit (metres).")]
        [SerializeField, Min(0.5f)] private float hitRadius = 4f;
        [SerializeField, Min(0f)] private float damagePerRound = 5f;

        public float RoundSpeed => roundSpeed;

        private sealed class Round
        {
            public GameObject Go;
            public TrailRenderer Trail;
            public Vector3 Velocity;
            public Vector3 Source;
            public float Life;
            public float HideAt;
            public bool Active;
            public bool Heard;
        }

        private Round[] _pool;
        private int _next;
        private JetHealth _player;
        private Vector3 _lastPlayerPosition;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _pool = new Round[Mathf.Max(8, poolSize)];
            for (int i = 0; i < _pool.Length; i++)
            {
                GameObject go = new GameObject("EnemyRound_" + i.ToString("00"));
                go.transform.SetParent(transform, false);
                TrailRenderer trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = tracerMaterial;
                trail.time = 0.12f;
                trail.startWidth = 0.6f;
                trail.endWidth = 0f;
                trail.minVertexDistance = 1.5f;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.emitting = false;
                go.SetActive(false);
                _pool[i] = new Round { Go = go, Trail = trail };
            }
        }

        private void Start()
        {
            _player = FindFirstObjectByType<JetHealth>();
            if (_player != null) _lastPlayerPosition = _player.transform.position;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Fire(Vector3 position, Vector3 direction)
        {
            Round round = _pool[_next];
            _next = (_next + 1) % _pool.Length;

            round.Go.SetActive(true);
            round.Go.transform.position = position;
            round.Trail.Clear();
            round.Trail.emitting = true;
            round.Velocity = direction * roundSpeed;
            round.Source = position;
            round.Life = lifeTime;
            round.Heard = false;
            round.Active = true;

            if (JetAudio.Instance != null) JetAudio.Instance.PlayEnemyShot(position);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector3 playerPosition = _player != null ? _player.transform.position : Vector3.zero;

            for (int i = 0; i < _pool.Length; i++)
            {
                Round round = _pool[i];
                if (!round.Active)
                {
                    if (round.Go.activeSelf && Time.time >= round.HideAt) round.Go.SetActive(false);
                    continue;
                }

                Vector3 from = round.Go.transform.position;
                Vector3 step = round.Velocity * dt;

                // Both move several metres per frame, so test in the jet's frame of reference.
                float miss = _player != null && _player.IsAlive
                    ? DistanceToOrigin(from - _lastPlayerPosition, from + step - playerPosition)
                    : float.MaxValue;
                if (miss <= NearMissRadius && !round.Heard)
                {
                    round.Heard = true;
                    if (miss > hitRadius && JetAudio.Instance != null) JetAudio.Instance.PlayBulletPass(from + step);
                }
                if (miss <= hitRadius)
                {
                    _player.TakeHit(damagePerRound, round.Source);
                    if (CombatFx.Instance != null) CombatFx.Instance.PlayImpact(playerPosition, -round.Velocity.normalized, false);
                    round.Go.transform.position = playerPosition;
                    Retire(round);
                    continue;
                }

                if (step.sqrMagnitude > 0f
                    && Physics.Raycast(from, step.normalized, out RaycastHit hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<PracticeTarget>() == null)
                {
                    round.Go.transform.position = hit.point;
                    if (CombatFx.Instance != null) CombatFx.Instance.PlayImpact(hit.point, hit.normal, false);
                    Retire(round);
                    continue;
                }

                round.Go.transform.position = from + step;
                round.Life -= dt;
                if (round.Life <= 0f) Retire(round);
            }

            _lastPlayerPosition = playerPosition;
        }

        private const float NearMissRadius = 30f;

        private static float DistanceToOrigin(Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float length = ab.sqrMagnitude;
            float t = length > 1e-6f ? Mathf.Clamp01(-Vector3.Dot(a, ab) / length) : 0f;
            return (a + ab * t).magnitude;
        }

        private static void Retire(Round round)
        {
            round.Active = false;
            round.Trail.emitting = false;
            round.HideAt = Time.time + 0.2f;
        }
    }
}
