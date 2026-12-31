using System.Collections.Generic;
using JetWars.Audio;
using JetWars.Cameras;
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

        [Header("Aim assist")]
        [Tooltip("Viewport height (0 = bottom, 1 = top) of the HUD reticle. Rounds converge on the point under it.")]
        [SerializeField, Range(0.05f, 0.95f)] private float reticleViewportY = 0.54f;
        [Tooltip("Distance at which rounds cross the reticle line when nothing is under the reticle (metres).")]
        [SerializeField] private float convergenceDistance = 700f;
        [Tooltip("A drone within this angle of the reticle is tracked automatically (degrees).")]
        [SerializeField, Range(0f, 15f)] private float aimAssistAngle = 4f;
        [Tooltip("Maximum distance for target tracking and convergence (metres).")]
        [SerializeField] private float maxAimRange = 2500f;
        [Tooltip("Collision radius of a drone, used to measure its angular size for target tracking.")]
        [SerializeField] private float targetRadius = 3.2f;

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
        /// <summary>Drone currently tracked by the aim assist, or null if none is near the reticle.</summary>
        public PracticeTarget LockedTarget { get; private set; }
        /// <summary>World point the rounds are currently converging on.</summary>
        public Vector3 AimPoint { get; private set; }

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
        private Camera _camera;
        private ChaseCamera _chaseCamera;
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
            _camera = Camera.main;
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

            UpdateAim();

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

        // ------------------------------------------------------------------ aiming

        /// <summary>
        /// Picks where the next rounds should converge: the point under the HUD reticle
        /// (or the world surface there), overridden by the drone closest to the reticle
        /// within the aim-assist cone, including a small lead for its hover motion.
        /// </summary>
        private void UpdateAim()
        {
            LockedTarget = null;
            if (muzzles == null || muzzles.Length == 0) return;

            if (_camera == null) _camera = Camera.main;

            Vector3 aimPoint;
            if (_camera != null)
            {
                Ray ray = _camera.ViewportPointToRay(new Vector3(0.5f, reticleViewportY, 0f));
                aimPoint = ray.GetPoint(convergenceDistance);

                // Reticle resting on the ground or a landmark: converge right there.
                if (Physics.Raycast(ray, out RaycastHit worldHit, maxAimRange, ~0, QueryTriggerInteraction.Ignore)
                    && !worldHit.collider.transform.IsChildOf(transform))
                {
                    aimPoint = worldHit.point;
                }

                PracticeTarget best = null;
                float bestAngle = aimAssistAngle;
                IReadOnlyList<PracticeTarget> targets = PracticeTarget.All;
                for (int i = 0; i < targets.Count; i++)
                {
                    PracticeTarget target = targets[i];
                    if (target == null || !target.IsAlive) continue;

                    Vector3 center = target.transform.position;
                    Vector3 toTarget = center - ray.origin;
                    float along = Vector3.Dot(toTarget, ray.direction);
                    if (along < 30f || along > maxAimRange) continue;

                    // Angle from the reticle to the nearest edge of the drone's hull.
                    float lateral = (toTarget - ray.direction * along).magnitude;
                    float edgeAngle = Mathf.Atan2(Mathf.Max(0f, lateral - targetRadius), along) * Mathf.Rad2Deg;
                    if (edgeAngle > bestAngle) continue;

                    // Ignore drones hidden behind terrain or landmarks.
                    if (Physics.Linecast(ray.origin, center, out RaycastHit blocker, ~0, QueryTriggerInteraction.Ignore)
                        && blocker.collider.GetComponentInParent<PracticeTarget>() != target)
                    {
                        continue;
                    }

                    best = target;
                    bestAngle = edgeAngle;
                }

                if (best != null)
                {
                    LockedTarget = best;
                    aimPoint = LeadPoint(best);
                }
            }
            else
            {
                // No camera (e.g. headless tests): fire straight ahead from the muzzles.
                Transform muzzle = muzzles[0] != null ? muzzles[0] : transform;
                aimPoint = muzzle.position + muzzle.forward * convergenceDistance;
            }

            AimPoint = aimPoint;
        }

        private Vector3 LeadPoint(PracticeTarget target)
        {
            Transform muzzle = muzzles[0] != null ? muzzles[0] : transform;
            Vector3 center = target.transform.position;
            Vector3 toCenter = center - muzzle.position;
            float distance = toCenter.magnitude;
            if (distance < 0.01f) return center;

            Vector3 jetVelocity = _rb != null ? _rb.linearVelocity : Vector3.zero;
            Vector3 direction = toCenter / distance;
            float worldSpeed = muzzleVelocity + Mathf.Max(0f, Vector3.Dot(jetVelocity, direction));
            float flightTime = distance / Mathf.Max(1f, worldSpeed);
            return center + target.Velocity * flightTime;
        }

        private void FireRound()
        {
            if (_pool == null || _pool.Length == 0) return;

            Transform muzzle = muzzles[_nextMuzzle % muzzles.Length];
            _nextMuzzle++;
            if (muzzle == null) return;

            Tracer tracer = _pool[_nextTracer % _pool.Length];
            _nextTracer++;

            Vector3 inherited = _rb != null ? _rb.linearVelocity : Vector3.zero;

            // Fly from the muzzle to the current aim point instead of straight ahead, so the
            // rounds actually hit where the reticle is (and the tracked drone).
            Vector3 direction = AimPoint - muzzle.position;
            if (direction.sqrMagnitude < 1f) direction = muzzle.forward;
            direction.Normalize();

            float spread = Mathf.Tan(spreadDegrees * Mathf.Deg2Rad);
            direction = (direction + Random.insideUnitSphere * spread).normalized;

            tracer.Go.SetActive(true);
            tracer.Tr.position = muzzle.position;
            tracer.Trail.Clear();
            tracer.Trail.emitting = true;

            // The jet's forward speed adds to the round's speed, but the path stays on target.
            float worldSpeed = muzzleVelocity + Mathf.Max(0f, Vector3.Dot(inherited, direction));
            tracer.Velocity = direction * worldSpeed;
            tracer.Life = tracerLifeTime;
            tracer.Active = true;

            _heat = Mathf.Min(1f, _heat + heatPerRound);
            _lastFireTime = Time.time;

            // Weapon feel: flash, crack and a short camera kick for every round.
            if (CombatFx.Instance != null) CombatFx.Instance.PlayMuzzleFlash(muzzle.position, direction);
            if (JetAudio.Instance != null) JetAudio.Instance.PlayGunshot(muzzle.position);
            if (_chaseCamera == null) _chaseCamera = FindFirstObjectByType<ChaseCamera>();
            if (_chaseCamera != null) _chaseCamera.AddRecoil();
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
                if (JetAudio.Instance != null) JetAudio.Instance.PlayImpact(hit.point, destroyed);
            }
            else
            {
                if (CombatFx.Instance != null) CombatFx.Instance.PlayImpact(hit.point, hit.normal, false);
                if (JetAudio.Instance != null) JetAudio.Instance.PlayImpact(hit.point, false);
            }
        }
    }
}
