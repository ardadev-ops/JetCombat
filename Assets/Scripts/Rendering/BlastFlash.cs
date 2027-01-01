using JetWars.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JetWars.Rendering
{
    /// <summary>Big and close explosions dazzle: the picture turns bright and warm and recovers within a third of a second.</summary>
    public sealed class BlastFlash : MonoBehaviour
    {
        [SerializeField] private ExplosionDirector explosions;
        [Tooltip("How much explosions dazzle. 0 switches it off. Never more than three flashes per second.")]
        [SerializeField, Range(0f, 2f)] private float explosionFlash = 1f;
        [Tooltip("Exposure the scene normally has, in stops.")]
        [SerializeField] private float normalExposure = 0.3f;
        [Tooltip("Extra stops at full strength.")]
        [SerializeField, Range(0f, 3f)] private float extraExposure = 1.3f;
        [SerializeField, Range(0.1f, 1f)] private float recoverSeconds = 0.3f;

        private readonly FlashLimiter _limiter = new FlashLimiter();
        private Volume _volume;
        private VolumeProfile _profile;
        private float _strength, _age;

        private void Awake()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            ColorAdjustments grading = _profile.Add<ColorAdjustments>();
            grading.postExposure.Override(normalExposure + extraExposure);
            grading.colorFilter.Override(new Color(1f, 0.86f, 0.68f));
            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 50f;
            _volume.sharedProfile = _profile;
            _volume.weight = 0f;
        }

        private void OnDestroy()
        {
            if (_profile != null) Destroy(_profile);
        }

        private void OnEnable()
        {
            if (explosions != null) explosions.Exploded += OnExploded;
        }

        private void OnDisable()
        {
            if (explosions != null) explosions.Exploded -= OnExploded;
        }

        private void OnExploded(Blast blast)
        {
            Camera view = Camera.main;
            if (view == null || explosionFlash <= 0f) return;
            Vector3 to = blast.Position - view.transform.position;
            float distance = to.magnitude;
            float strength = Mathf.Clamp01(BlastRules.Dazzle(blast.FireSize, distance, Vector3.Dot(to / Mathf.Max(distance, 0.01f), view.transform.forward)) * explosionFlash);
            if (strength < 0.05f || !_limiter.Allow(Time.unscaledTime)) return;
            _strength = Mathf.Max(strength, _volume.weight);
            _age = 0f;
        }

        private void Update()
        {
            if (_strength <= 0f) return;
            float left = Mathf.Clamp01(1f - _age / recoverSeconds);
            _volume.weight = _strength * left * left;
            if (left <= 0f) _strength = 0f;
            _age += Time.unscaledDeltaTime;
        }
    }
}
