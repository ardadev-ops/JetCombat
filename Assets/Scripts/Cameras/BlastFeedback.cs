using JetWars.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetWars.Cameras
{
    /// <summary>Lets close explosions shake the picture and the gamepad.</summary>
    [RequireComponent(typeof(ChaseCamera))]
    public sealed class BlastFeedback : MonoBehaviour
    {
        [SerializeField] private ExplosionDirector explosions;
        [Tooltip("Strength of the shaking after close explosions. 0 switches it off, gamepad included.")]
        [SerializeField, Range(0f, 2f)] private float explosionShake = 1f;
        [SerializeField, Range(0f, 1f)] private float gamepadRumble = 0.8f;

        private ChaseCamera _camera;
        private float _rumble;
        private Gamepad _pad;

        private void Awake()
        {
            _camera = GetComponent<ChaseCamera>();
        }

        private void OnEnable()
        {
            if (explosions != null) explosions.Exploded += OnExploded;
        }

        private void OnDisable()
        {
            if (explosions != null) explosions.Exploded -= OnExploded;
            StopRumble();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) StopRumble();
        }

        private void OnExploded(Blast blast)
        {
            Vector3 away = transform.position - blast.Position;
            float shock = BlastRules.Shake(blast.Shake, away.magnitude) * explosionShake;
            if (shock <= 0.01f) return;
            _camera.AddBlast(shock, away.normalized);
            _rumble = Mathf.Min(1f, _rumble + shock);
        }

        private void Update()
        {
            if (_rumble <= 0f) return;
            _rumble = Mathf.Max(0f, _rumble - 2f * Time.unscaledDeltaTime);
            if (_rumble <= 0f || gamepadRumble <= 0f || Time.timeScale <= 0f)
            {
                StopRumble();
                return;
            }
            if (_pad != Gamepad.current)
            {
                StopMotors();
                _pad = Gamepad.current;
            }
            _pad?.SetMotorSpeeds(_rumble * gamepadRumble, _rumble * _rumble * gamepadRumble);
        }

        private void StopRumble()
        {
            _rumble = 0f;
            StopMotors();
        }

        private void StopMotors()
        {
            if (_pad != null && _pad.added) _pad.SetMotorSpeeds(0f, 0f);
            _pad = null;
        }
    }
}
