using System.Collections.Generic;
using JetWars.Audio;
using JetWars.Flight;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// One atomic bomb under the belly. It falls without guidance, destroys every drone its pressure wave
    /// reaches and levels the houses around the hit. A new one is loaded after a while.
    /// </summary>
    [RequireComponent(typeof(JetInputReader))]
    public sealed class JetBomb : MonoBehaviour
    {
        /// <summary>Where the bomb hangs, seen from the jet.</summary>
        public static readonly Vector3 RackPosition = new Vector3(0f, -1.0f, -0.6f);

        [SerializeField] private JetInputReader input;
        [SerializeField] private JetGun gun;
        [Tooltip("Set in the scene by the builder; the prefab cannot point into the scene.")]
        [SerializeField] private ExplosionDirector explosions;
        [Tooltip("The bomb under the belly. Hidden while a new one is loaded.")]
        [SerializeField] private GameObject rack;
        [SerializeField, Min(1f)] private float reloadTime = 25f;
        [Tooltip("Drones within this distance of the hit are destroyed (metres).")]
        [SerializeField, Min(0f)] private float deadlyRadius = 1600f;
        [Tooltip("The falling bomb is drawn larger, or nobody would see it.")]
        [SerializeField, Min(1f)] private float fallingSize = 2f;

        public float Reload01 => Mathf.Clamp01(1f - (_readyAt - Time.time) / reloadTime);
        public bool IsReady => _armed && !IsFalling && Time.time >= _readyAt;
        public bool IsFalling { get; private set; }
        /// <summary>Where the bomb will hit: the falling one, or the next one if it were dropped now.</summary>
        public bool HasImpact { get; private set; }
        public Vector3 Impact { get; private set; }
        public float SecondsToImpact { get; private set; }

        private Rigidbody _rb;
        private Transform _falling;
        private Vector3 _velocity, _centre;
        private float _readyAt, _age, _waveAge;
        private bool _armed = true, _wave;

        private void Awake()
        {
            if (input == null) input = GetComponent<JetInputReader>();
            if (gun == null) gun = GetComponent<JetGun>();
            _rb = GetComponent<Rigidbody>();
            if (rack == null) return;
            _falling = Instantiate(rack).transform;
            _falling.name = "FallingBomb";
            _falling.localScale = Vector3.one * fallingSize;
            _falling.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_falling != null) Destroy(_falling.gameObject);
        }

        /// <summary>Off while the jet is destroyed. A bomb already falling keeps falling.</summary>
        public void SetArmed(bool armed)
        {
            _armed = armed;
        }

        private void Update()
        {
            if (input != null && input.ConsumeBombRequest() && IsReady) Drop();
            if (_wave) SpreadWave(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (rack != null && rack.activeSelf != IsReady) rack.SetActive(IsReady);
            if (IsFalling) Fall(Time.deltaTime);
            HasImpact = false;
            if (!IsFalling && !IsReady) return;
            Vector3 from = IsFalling ? _falling.position : Hook(), velocity = IsFalling ? _velocity : StartVelocity();
            HasImpact = BombRules.Predict(from, velocity, out RaycastHit hit, out float seconds);
            Impact = hit.point;
            SecondsToImpact = seconds;
        }

        private Vector3 Hook() => transform.TransformPoint(RackPosition);

        private Vector3 StartVelocity() => BombRules.Release(_rb != null ? _rb.linearVelocity : Vector3.zero, transform.forward);

        private void Drop()
        {
            if (_falling == null) return;
            _readyAt = Time.time + reloadTime;
            _velocity = StartVelocity();
            _age = 0f;
            IsFalling = true;
            _falling.SetPositionAndRotation(Hook(), transform.rotation);
            _falling.gameObject.SetActive(true);
            if (JetAudio.Instance != null) JetAudio.Instance.PlayMissileRelease(Hook());
        }

        private void Fall(float dt)
        {
            if (dt <= 0f) return;
            _age += dt;
            Vector3 step = Ballistics.Step(ref _velocity, dt);
            if (BombRules.Blocked(_falling.position, step, out RaycastHit hit))
            {
                EndFall();
                if (explosions == null) return;
                _centre = explosions.Detonate(hit);
                _wave = true;
                _waveAge = 0f;
                return;
            }
            // The nose follows the path.
            _falling.SetPositionAndRotation(_falling.position + step, Quaternion.LookRotation(_velocity));
            if (_age > BombRules.LongestFall) EndFall(); // left the world
        }

        private void EndFall()
        {
            IsFalling = false;
            _falling.gameObject.SetActive(false);
        }

        private void SpreadWave(float dt)
        {
            _waveAge += dt;
            _wave = _waveAge * BlastWaves.Speed < deadlyRadius;
            IReadOnlyList<PracticeTarget> all = PracticeTarget.All;
            for (int i = 0; i < all.Count; i++)
            {
                PracticeTarget drone = all[i];
                if (drone == null || !drone.IsAlive || !BombRules.Reaches(Vector3.Distance(drone.transform.position, _centre), _waveAge, deadlyRadius)) continue;
                if (drone.TakeHit(float.MaxValue) && gun != null) gun.RegisterHit(true);
            }
        }
    }
}
