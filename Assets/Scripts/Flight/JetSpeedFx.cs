using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Flight
{
    /// <summary>
    /// Cosmetic sense of speed: vapour trails from the wing tips in hard turns and faint streaks
    /// of air rushing past the camera at high speed, condensation over the wings and contrails high up.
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

        [Header("Condensation over the wings")]
        [SerializeField] private Material condensationMaterial;
        [SerializeField] private float condensationStartG = 4.5f;
        [SerializeField] private float condensationFullG = 7.5f;
        [SerializeField] private float puffsPerSecond = 150f;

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
        private ParticleSystem _condensation;
        private float _pendingPuffs;

        private void Awake()
        {
            if (flight == null) flight = GetComponent<JetFlightModel>();
            if (respawn == null) respawn = GetComponent<JetRespawn>();
            _rb = GetComponent<Rigidbody>();
            BuildStreaks();
            BuildCondensation();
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

        private void BuildCondensation()
        {
            if (condensationMaterial == null) return;
            GameObject go = new GameObject("WingCondensation");
            go.transform.SetParent(transform, false);
            _condensation = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = _condensation.main;
            main.playOnAwake = false;
            // Moves with the jet: the cloud sits on the wing while the air rushes through it.
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 120;
            ParticleSystem.EmissionModule emission = _condensation.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = _condensation.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = _condensation.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 1.2f)));
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = _condensation.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(fade);

            ParticleSystemRenderer puffRenderer = go.GetComponent<ParticleSystemRenderer>();
            puffRenderer.sharedMaterial = condensationMaterial;
            puffRenderer.maxParticleSize = 0.3f;
            puffRenderer.shadowCastingMode = ShadowCastingMode.Off;
            puffRenderer.receiveShadows = false;
            _condensation.Play();
        }

        /// <summary>A respawn is a jump through the world; without this it would draw a line.</summary>
        private void ClearEffects()
        {
            _vapour = 0f;
            _pendingStreaks = 0f;
            if (_streaks != null) _streaks.Clear();
            if (_condensation != null) _condensation.Clear();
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
            UpdateCondensation(Time.deltaTime);
            UpdateContrails();
        }

        private void UpdateVapour(float dt)
        {
            float target = flight.enabled ? Mathf.InverseLerp(vapourStartG, vapourFullG, flight.GLoad) : 0f;
            _vapour = Mathf.MoveTowards(_vapour, target, dt * 3f);
            if (wingTrails == null) return;

            for (int i = 0; i < wingTrails.Length; i++)
            {
                TrailRenderer trail = wingTrails[i];
                if (trail == null) continue;
                trail.emitting = _vapour > 0.02f;
                trail.startColor = new Color(1f, 1f, 1f, vapourAlpha * _vapour);
                trail.endColor = new Color(1f, 1f, 1f, 0f);
            }
        }

        private void UpdateCondensation(float dt)
        {
            if (_condensation == null) return;
            float strength = flight.enabled ? Mathf.InverseLerp(condensationStartG, condensationFullG, flight.GLoad) : 0f;
            if (strength <= 0f) return;
            _pendingPuffs = Mathf.Min(12f, _pendingPuffs + puffsPerSecond * strength * dt);
            while (_pendingPuffs >= 1f)
            {
                _pendingPuffs -= 1f;
                float side = Random.value < 0.5f ? -1f : 1f, span = Random.Range(0.75f, 3.6f);
                ParticleSystem.EmitParams puff = new ParticleSystem.EmitParams
                {
                    // Along the swept leading edge, just above the wing.
                    position = new Vector3(side * span, Random.Range(0.25f, 0.6f), Mathf.Lerp(1.9f, -0.6f, span / 3.6f)),
                    velocity = new Vector3(0f, Random.Range(0f, 1.5f), -Random.Range(16f, 26f)),
                    startSize = Random.Range(0.9f, 1.8f),
                    startLifetime = Random.Range(0.12f, 0.24f),
                    startColor = new Color(1f, 1f, 1f, 0.34f * strength),
                    rotation = Random.Range(0f, 360f),
                };
                _condensation.Emit(puff, 1);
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
