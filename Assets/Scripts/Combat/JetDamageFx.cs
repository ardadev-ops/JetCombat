using JetWars.Flight;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>Smoke trail of a damaged jet: thin and grey at first, thick and black shortly before the end.</summary>
    public sealed class JetDamageFx : MonoBehaviour
    {
        [SerializeField] private JetHealth health;
        [SerializeField] private JetFlightModel flight;
        [SerializeField] private Material smokeMaterial;
        [Tooltip("Where the smoke leaves the jet (local). Low, so the trail passes below the camera.")]
        [SerializeField] private Vector3 origin = new Vector3(0.55f, -0.6f, -6f);
        [Tooltip("Hull fraction below which smoke appears.")]
        [SerializeField, Range(0f, 1f)] private float smokeBelow = 0.6f;

        private const float FullRate = 90f;

        private ParticleSystem _smoke;
        private float _carry;
        private Vector3 _last;
        private bool _emitting;

        private void Awake()
        {
            GameObject go = new GameObject("DamageSmoke");
            go.transform.SetParent(transform, false);
            _smoke = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = _smoke.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            ParticleSystem.EmissionModule emission = _smoke.emission;
            emission.enabled = false; // emitted by hand along the flight path
            ParticleSystem.ShapeModule shape = _smoke.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = _smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.25f, 0.45f), new Keyframe(1f, 1f)));
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = _smoke.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(fade);

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smokeMaterial;
            renderer.maxParticleSize = 0.2f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _smoke.Play();
        }

        private void Update()
        {
            if (health == null || smokeMaterial == null) return;
            float damage = health.IsAlive ? Mathf.Clamp01((smokeBelow - health.Health01) / smokeBelow) : 0f;
            Vector3 position = transform.TransformPoint(origin);
            Vector3 step = position - _last;
            // No streak from the crash site to the spawn point, nor from before the damage.
            bool continuous = _emitting && step.sqrMagnitude < 100f * 100f;
            _last = position;
            _emitting = damage > 0f;
            if (!_emitting || !continuous) return;

            float burner = flight != null && flight.AfterburnerActive ? 1.2f : 1f;
            _carry += Mathf.Lerp(0.35f, 1f, damage) * FullRate * burner * Time.deltaTime;
            int count = (int)_carry;
            _carry -= count;
            float tone = Mathf.Lerp(0.55f, 0.06f, damage);
            Vector3 drift = health.Velocity * 0.06f;
            for (int i = 0; i < count; i++)
            {
                _smoke.Emit(new ParticleSystem.EmitParams
                {
                    // Spread over the distance flown this frame, otherwise clumps appear at high speed.
                    position = position - step * ((i + Random.value) / count),
                    velocity = drift + Random.insideUnitSphere * 1.5f,
                    startSize = Random.Range(5f, 8f) * Mathf.Lerp(0.7f, 1.2f, damage),
                    startLifetime = Random.Range(1.4f, 2.4f),
                    rotation = Random.Range(0f, 360f),
                    startColor = new Color(tone, tone, tone, Mathf.Lerp(0.25f, 0.75f, damage)),
                }, 1);
            }
        }
    }
}
