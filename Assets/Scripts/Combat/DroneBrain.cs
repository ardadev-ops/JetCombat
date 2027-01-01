using System.Collections.Generic;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Flies a drone with three states: Patrol circles the home position, Attack turns towards
    /// the player and fires short bursts, Evade dives between the towers after being shot at, or weaves
    /// for a moment where there is nothing to hide behind.
    /// Only a few drones attack at once, and they hold fire right after the player respawned.
    /// </summary>
    [RequireComponent(typeof(PracticeTarget))]
    public sealed class DroneBrain : MonoBehaviour
    {
        public enum Mode { Patrol, Attack, Evade }

        [Tooltip("Off = drones only patrol and evade, but never attack.")]
        [SerializeField] private bool fightsBack = true;

        [Header("Flight")]
        [SerializeField] private float patrolSpeed = 95f;
        [SerializeField] private float attackSpeed = 150f;
        [SerializeField] private float evadeSpeed = 150f;
        [SerializeField] private float acceleration = 60f;
        [Tooltip("Maximum turn rate (deg/s).")]
        [SerializeField] private float turnRate = 40f;
        [SerializeField] private float patrolRadius = 320f;
        [Tooltip("Stays above every building and gate.")]
        [SerializeField] private float minAltitude = 480f;
        [SerializeField] private float maxAltitude = 2200f;

        [Header("Attack")]
        [SerializeField] private float detectionRange = 1700f;
        [Tooltip("Breaks off when the player gets this far from the drone's home position.")]
        [SerializeField] private float leashRange = 3000f;
        [SerializeField] private float fireRange = 950f;
        [Tooltip("The nose has to point this close to the lead point before it fires (degrees).")]
        [SerializeField] private float fireAngle = 9f;
        [SerializeField, Min(1)] private int maxAttackers = 2;
        [SerializeField, Min(1)] private int burstRounds = 5;
        [SerializeField] private float burstInterval = 0.12f;
        [SerializeField] private float burstPause = 2.4f;
        [SerializeField] private float spreadDegrees = 0.8f;

        [Header("Evade")]
        [SerializeField] private float evadeDuration = 1.6f;
        [Tooltip("After weaving, the drone flies steadily for this long, which is the chance to hit it.")]
        [SerializeField] private float evadeCooldown = 5f;

        [Header("Hiding")]
        [Tooltip("Off = drones only weave when they are hit, as before.")]
        [SerializeField] private bool hidesInCity = true;
        [SerializeField] private float hideSpeed = 125f;
        [Tooltip("Turn rate between the towers (deg/s).")]
        [SerializeField] private float hideTurnRate = 95f;
        [Tooltip("Longest time it stays down there (seconds).")]
        [SerializeField] private float hideDuration = 11f;

        public Mode CurrentMode { get; private set; } = Mode.Patrol;

        private PracticeTarget _target;
        private JetHealth _player;
        private Transform _visual;
        private Vector3 _home;
        private float _speed;
        private float _bank;
        private float _patrolAngle;
        private float _patrolDirection;
        private float _evadeUntil;
        private float _nextEvade;
        private float _nextWeave;
        private Vector2 _weave;
        private int _burstLeft;
        private float _nextShot;
        private FlightRoutes _routes;
        private readonly RouteFollower _route = new RouteFollower();
        private bool _hiding;
        private float _nextLook;
        private bool _blocked;

        private void Awake()
        {
            _target = GetComponent<PracticeTarget>();
            _visual = _target.Visual;
            _home = transform.position;
            _patrolAngle = Mathf.Repeat(_home.x * 0.7f + _home.z * 0.3f, 360f);
            _patrolDirection = (Mathf.Abs(Mathf.RoundToInt(_home.z)) / 10) % 2 == 0 ? 1f : -1f;
        }

        private void OnEnable()
        {
            _target.Damaged += OnDamaged;
            _target.Respawned += ResetState;
        }

        private void OnDisable()
        {
            _target.Damaged -= OnDamaged;
            _target.Respawned -= ResetState;
        }

        private void Start()
        {
            _player = FindFirstObjectByType<JetHealth>();
            if (hidesInCity)
            {
                // All drones share one map.
                _routes = FindAnyObjectByType<FlightRoutes>();
                if (_routes == null) _routes = new GameObject("FlightRoutes").AddComponent<FlightRoutes>();
            }
            ResetState();
        }

        private void ResetState()
        {
            CurrentMode = Mode.Patrol;
            _speed = patrolSpeed;
            _bank = 0f;
            _burstLeft = 0;
            _nextShot = Time.time + Random.Range(1f, burstPause);
            _nextEvade = 0f;
            _hiding = false;
            _blocked = false;
        }

        private void OnDamaged()
        {
            if (Time.time < _nextEvade) return;
            CurrentMode = Mode.Evade;
            _burstLeft = 0;
            _hiding = _routes != null && _player != null && _routes.FindEscape(transform.position, _player.transform.position, _route.Path);
            if (_hiding) _route.Restart();
            _evadeUntil = Time.time + (_hiding ? hideDuration : evadeDuration);
            _nextEvade = _evadeUntil + evadeCooldown;
            _nextWeave = 0f;
        }

        private void Update()
        {
            if (!_target.IsAlive) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            CurrentMode = Decide();

            Vector3 desired;
            float targetSpeed;
            switch (CurrentMode)
            {
                case Mode.Attack:
                    desired = LeadPoint() - transform.position;
                    // Too close: extend past the player instead of ramming.
                    if (desired.sqrMagnitude < 140f * 140f) desired = transform.forward + transform.right * 0.6f;
                    targetSpeed = attackSpeed;
                    TryShoot();
                    break;
                case Mode.Evade:
                    desired = _hiding ? HideDirection() : WeaveDirection();
                    targetSpeed = _hiding ? hideSpeed : evadeSpeed;
                    break;
                default:
                    desired = PatrolDirection(dt);
                    targetSpeed = patrolSpeed;
                    break;
            }

            Move(desired, targetSpeed, dt);
        }

        // ------------------------------------------------------------------ decisions

        private Mode Decide()
        {
            if (CurrentMode == Mode.Evade && Time.time < _evadeUntil && !(_hiding && _route.IsDone)) return Mode.Evade;
            _hiding = false;
            if (!fightsBack || _player == null || !_player.IsAlive || _player.IsProtected) return Mode.Patrol;

            Vector3 playerPosition = _player.transform.position;
            if ((playerPosition - _home).sqrMagnitude > leashRange * leashRange) return Mode.Patrol;

            float distance = Vector3.Distance(playerPosition, transform.position);
            if (CurrentMode == Mode.Attack) return distance < detectionRange * 1.3f ? Mode.Attack : Mode.Patrol;
            return distance < detectionRange && CountAttackers() < maxAttackers ? Mode.Attack : Mode.Patrol;
        }

        private static int CountAttackers()
        {
            int count = 0;
            IReadOnlyList<PracticeTarget> all = PracticeTarget.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].IsAlive && all[i].Brain != null && all[i].Brain.CurrentMode == Mode.Attack) count++;
            }
            return count;
        }

        // ------------------------------------------------------------------ steering

        private Vector3 PatrolDirection(float dt)
        {
            _patrolAngle += _patrolDirection * patrolSpeed / Mathf.Max(1f, patrolRadius) * Mathf.Rad2Deg * dt;
            float radians = _patrolAngle * Mathf.Deg2Rad;
            Vector3 waypoint = _home + new Vector3(Mathf.Cos(radians) * patrolRadius, Mathf.Sin(radians * 2f) * 35f, Mathf.Sin(radians) * patrolRadius);
            return waypoint - transform.position;
        }

        private Vector3 HideDirection()
        {
            Vector3 position = transform.position;
            Vector2 aim = _route.Aim(new Vector2(position.x, position.z), 130f);
            return new Vector3(aim.x - position.x, FlightRoutes.Level - position.y, aim.y - position.z);
        }

        /// <summary>Something solid close ahead. Checked ten times a second, only below the usual height.</summary>
        private bool IsBlocked(Vector3 position)
        {
            if (Time.time < _nextLook) return _blocked;
            _nextLook = Time.time + 0.1f;
            _blocked = Physics.SphereCast(position + transform.forward * 15f, 12f, transform.forward, out RaycastHit hit, 150f, ~0, QueryTriggerInteraction.Ignore) && !FlightRoutes.Flies(hit.collider);
            return _blocked;
        }

        private Vector3 WeaveDirection()
        {
            if (Time.time >= _nextWeave)
            {
                _nextWeave = Time.time + Random.Range(0.6f, 1.1f);
                float side = _weave.x > 0f ? -1f : 1f;
                _weave = new Vector2(side, Random.Range(-0.7f, 0.7f));
            }

            Vector3 away = _player != null ? transform.position - _player.transform.position : transform.forward;
            away = away.sqrMagnitude > 1f ? away.normalized : transform.forward;
            Vector3 sideways = Vector3.Cross(Vector3.up, away);
            if (sideways.sqrMagnitude < 0.01f) sideways = transform.right;
            return away * 0.45f + sideways.normalized * _weave.x + Vector3.up * _weave.y;
        }

        private void Move(Vector3 desired, float targetSpeed, float dt)
        {
            Vector3 position = transform.position;
            desired = desired.sqrMagnitude > 0.01f ? desired.normalized : transform.forward;

            // Keep some distance to other drones.
            IReadOnlyList<PracticeTarget> all = PracticeTarget.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || all[i] == _target || !all[i].IsAlive) continue;
                Vector3 offset = position - all[i].transform.position;
                float distance = offset.magnitude;
                if (distance > 0.1f && distance < 70f) desired += offset / distance * (1f - distance / 70f) * 1.5f;
            }

            bool low = position.y < minAltitude - 5f;
            if (low && IsBlocked(position)) desired.y = 1.5f;
            else if (!_hiding && position.y < minAltitude + 40f) desired.y = Mathf.Max(desired.y, low ? 0.8f : 0.35f);
            if (position.y > maxAltitude) desired.y = Mathf.Min(desired.y, -0.2f);
            desired.y = Mathf.Clamp(desired.y, -0.8f, 0.8f); // never straight up or down
            if (new Vector2(desired.x, desired.z).sqrMagnitude < 0.02f) desired += transform.forward * 0.5f;

            Quaternion before = transform.rotation;
            Quaternion rotation = Quaternion.RotateTowards(before, Quaternion.LookRotation(desired, Vector3.up), (_hiding || low ? hideTurnRate : turnRate) * dt);
            _speed = Mathf.MoveTowards(_speed, targetSpeed, acceleration * dt);
            Vector3 velocity = rotation * Vector3.forward * _speed;
            transform.SetPositionAndRotation(position + velocity * dt, rotation);
            _target.SetVelocity(velocity);

            // Lean into the turn; purely visual.
            float yawRate = Mathf.DeltaAngle(before.eulerAngles.y, rotation.eulerAngles.y) / dt;
            _bank = Mathf.Lerp(_bank, Mathf.Clamp(-yawRate * 1.3f, -60f, 60f), 1f - Mathf.Exp(-5f * dt));
            if (_visual != null) _visual.localRotation = Quaternion.Euler(0f, 0f, _bank);
        }

        // ------------------------------------------------------------------ gunnery

        /// <summary>Where a round fired now meets the player if the course stays unchanged.</summary>
        private Vector3 LeadPoint()
        {
            Vector3 point = _player.transform.position;
            if (EnemyFire.Instance == null) return point;

            Vector3 aim = point;
            for (int i = 0; i < 3; i++)
            {
                float time = Vector3.Distance(aim, transform.position) / EnemyFire.Instance.RoundSpeed;
                aim = point + _player.Velocity * time;
            }
            return aim;
        }

        private void TryShoot()
        {
            if (EnemyFire.Instance == null || Time.time < _nextShot) return;

            Vector3 toLead = LeadPoint() - transform.position;
            bool inPosition = toLead.sqrMagnitude < fireRange * fireRange
                && Vector3.Angle(transform.forward, toLead) < fireAngle;
            if (_burstLeft <= 0)
            {
                if (!inPosition) return;
                _burstLeft = burstRounds;
            }
            else if (!inPosition)
            {
                _burstLeft = 0;
                _nextShot = Time.time + burstPause;
                return;
            }

            Vector3 direction = toLead.normalized;
            direction = (direction + Random.insideUnitSphere * Mathf.Tan(spreadDegrees * Mathf.Deg2Rad)).normalized;
            EnemyFire.Instance.Fire(transform.position + direction * 13f, direction);

            _burstLeft--;
            _nextShot = Time.time + (_burstLeft > 0 ? burstInterval : burstPause * Random.Range(0.8f, 1.3f));
        }
    }
}
