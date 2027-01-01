using JetWars.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Flight
{
    /// <summary>
    /// Cosmetic sense of speed: vapour trails from the wing tips in hard turns and faint streaks
    /// of air rushing past the camera at high speed, and contrails high up.
    /// The vapour over the wings themselves is JetVapour.
    /// No gameplay effect, no camera movement.
    /// </summary>
    public sealed class JetSpeedFx : MonoBehaviour
    {
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private JetRespawn respawn;
        [SerializeField] private TrailRenderer[] wingTrails;
        [SerializeField] private Material streakMaterial;

        [Header("Wing tip vapour")]
        [SerializeField] private float vapourStartG = 3.2f;
        [SerializeField] private float vapourFullG = 6.5f;
        [SerializeField, Range(0f, 1f)] private float vapourAlpha = 0.6f;

        [Header("Contrails")]
        [SerializeField] private TrailRenderer[] contrails;
        [Tooltip("Height at which contrails start to form (m).")]
        [SerializeField] private float contrailStartHeight = 1900f;
        [SerializeField] private float contrailFullHeight = 2500f;
        [SerializeField, Range(0f, 1f)] private float contrailAlpha = 0.55f;

        [Header("Air streaks")]
        [Tooltip("Speed at which the first streaks appear (m/s).")]
        [SerializeField] private float streakStartSpeed = 220f;
        [SerializeField] private float streakFullSpeed = 420f;
        [SerializeField] private float streaksPerSecond = 70f;
        [SerializeField, Range(0f, 1f)] private float streakAlpha = 0.3f;

        private const float StreakSpawnDistance = 140f;

        private Rigidbody _rb;
        private Camera _camera;
        private ParticleSystem _streaks;
        private Transform _streakSpace;
        private float _vapour;
        private float _pendingStreaks;

        private void Awake()
        {
            if (flight == null) flight = GetComponent<JetFlightModel>();
            if (respawn == null) respawn = GetComponent<JetRespawn>();
            _rb = GetComponent<Rigidbody>();
            BuildStreaks();
        }

        private void OnEnable()
        {
            if (respawn != null) respawn.Respawned += ClearEffects;
        }

        private void OnDisable()
        {
            if (respawn != null) respawn.Respawned -= ClearEffects;
        }

        private void OnDestroy()
        {
            if (_streakSpace != null) Destroy(_streakSpace.gameObject);
        }

        private void BuildStreaks()
        {
            _streakSpace = new GameObject("AirStreaks").transform;
            _streakSpace.gameObject.layer = WaterMirror.UnmirroredLayer;
            _streaks = _streakSpace.gameObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = _streaks.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 200;
            ParticleSystem.EmissionModule emission = _streaks.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = _streaks.shape;
            shape.enabled = false;

            ParticleSystemRenderer streakRenderer = _streaks.GetComponent<ParticleSystemRenderer>();
            streakRenderer.sharedMaterial = streakMaterial;
            streakRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            streakRenderer.velocityScale = 0.022f;
            streakRenderer.lengthScale = 1f;
            streakRenderer.shadowCastingMode = ShadowCastingMode.Off;
            streakRenderer.receiveShadows = false;
            _streaks.Play();
        }

        /// <summary>A respawn is a jump through the world; without this it would draw a line.</summary>
        private void ClearEffects()
        {
            _vapour = 0f;
            _pendingStreaks = 0f;
            if (_streaks != null) _streaks.Clear();
            ClearTrails(wingTrails);
            ClearTrails(contrails);
        }

        private static void ClearTrails(TrailRenderer[] trails)
        {
            if (trails == null) return;
            for (int i = 0; i < trails.Length; i++)
            {
                if (trails[i] != null) trails[i].Clear();
            }
        }

        private void LateUpdate()
        {
            if (flight == null) return;
            UpdateVapour(Time.deltaTime);
            UpdateStreaks(Time.deltaTime);
            UpdateContrails();
        }

        private void UpdateVapour(float dt)
        {
            float target = flight.enabled ? Mathf.InverseLerp(vapourStartG, vapourFullG, flight.GLoad) : 0f;
            // Appears at once, but the drawn line lingers so the flown curve stays readable.
            _vapour = Mathf.MoveTowards(_vapour, target, dt * (target > _vapour ? 3f : 0.45f));
            if (wingTrails == null) return;

            for (int i = 0; i < wingTrails.Length; i++)
            {
                TrailRenderer trail = wingTrails[i];
                if (trail == null) continue;
                trail.emitting = target > 0.02f;
                trail.startColor = new Color(1f, 1f, 1f, vapourAlpha * _vapour);
                trail.endColor = new Color(1f, 1f, 1f, 0f);
            }
        }

        private void UpdateContrails()
        {
            if (contrails == null) return;
            float strength = flight.enabled ? Mathf.InverseLerp(contrailStartHeight, contrailFullHeight, transform.position.y) : 0f;
            for (int i = 0; i < contrails.Length; i++)
            {
                TrailRenderer trail = contrails[i];
                if (trail == null) continue;
                trail.emitting = strength > 0.02f;
                trail.startColor = new Color(1f, 1f, 1f, contrailAlpha * strength);
                trail.endColor = new Color(1f, 1f, 1f, 0f);
            }
        }

        private void UpdateStreaks(float dt)
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null || _rb == null) return;

            Vector3 velocity = _rb.linearVelocity;
            float speed = velocity.magnitude;
            float strength = flight.enabled ? Mathf.InverseLerp(streakStartSpeed, streakFullSpeed, speed) : 0f;

            // The streaks live in a space that travels with the camera and points along the flight path.
            _streakSpace.position = _camera.transform.position;
            if (speed > 1f) _streakSpace.rotation = Quaternion.LookRotation(velocity);
            if (strength <= 0f) return;

            _pendingStreaks = Mathf.Min(10f, _pendingStreaks + streaksPerSecond * strength * dt);
            while (_pendingStreaks >= 1f)
            {
                _pendingStreaks -= 1f;
                float angle = Random.Range(0f, Mathf.PI * 2f);
                // Leaves the centre of the view free so targets stay visible.
                float radius = Random.Range(11f, 38f);
                ParticleSystem.EmitParams streak = new ParticleSystem.EmitParams
                {
                    position = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, StreakSpawnDistance),
                    velocity = new Vector3(0f, 0f, -speed),
                    startSize = Random.Range(0.05f, 0.11f),
                    startLifetime = (StreakSpawnDistance + 10f) / speed,
                    startColor = new Color(1f, 1f, 1f, streakAlpha * strength * Random.Range(0.5f, 1f)),
                };
                _streaks.Emit(streak, 1);
            }
        }
    }
}
