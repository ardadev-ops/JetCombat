using JetWars.Cameras;
using UnityEngine;

namespace JetWars.Flight
{
    /// <summary>
    /// Resets the jet to its spawn pose when it hits the ground, leaves the play area
    /// or when the pilot presses the reset key (R / gamepad Start).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class JetRespawn : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private JetInputReader input;

        [Tooltip("Optional transform that defines the spawn pose. Falls back to this object's start pose.")]
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private float spawnSpeed = 230f;

        [Header("Limits")]
        [SerializeField] private float minAltitude = 2f;
        [SerializeField] private float maxAltitude = 3500f;
        [Tooltip("Half size of the square play area in metres.")]
        [SerializeField] private float worldHalfExtent = 4400f;

        [SerializeField] private ChaseCamera chaseCamera;

        public int RespawnCount { get; private set; }
        /// <summary>Raised after every respawn, once the jet is at its spawn pose.</summary>
        public event System.Action Respawned;

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        private void Awake()
        {
            if (flight == null) flight = GetComponent<JetFlightModel>();
            if (input == null) input = GetComponent<JetInputReader>();
            if (chaseCamera == null) chaseCamera = FindAnyObjectByType<ChaseCamera>();

            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
        }

        private void OnEnable()
        {
            if (input != null) input.ResetRequested += Respawn;
        }

        private void OnDisable()
        {
            if (input != null) input.ResetRequested -= Respawn;
        }

        private void Start()
        {
            Respawn();
        }

        private void Update()
        {
            Vector3 p = transform.position;
            if (p.y < minAltitude || p.y > maxAltitude ||
                Mathf.Abs(p.x) > worldHalfExtent || Mathf.Abs(p.z) > worldHalfExtent)
            {
                Respawn();
            }
        }

        public void Respawn()
        {
            Vector3 position = spawnPoint != null ? spawnPoint.position : _spawnPosition;
            Quaternion rotation = spawnPoint != null ? spawnPoint.rotation : _spawnRotation;

            flight.Teleport(position, rotation, spawnSpeed);
            if (chaseCamera != null) chaseCamera.SnapToTarget();
            RespawnCount++;
            Respawned?.Invoke();
        }
    }
}
