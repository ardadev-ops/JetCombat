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
        private const int MaxPending = 16;
        private readonly Vector3[] _shocks = new Vector3[MaxPending]; // direction, length is the strength
        private readonly float[] _waits = new float[MaxPending];
        private int _pending;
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
            // The jolt arrives together with the bang.
            if (_pending == MaxPending) return;
            _shocks[_pending] = away.normalized * shock;
            _waits[_pending++] = BlastRules.SoundDelay(away.magnitude);
        }

        private void Update()
        {
            for (int i = _pending - 1; i >= 0; i--)
            {
                _waits[i] -= Time.deltaTime;
                if (_waits[i] > 0f) continue;
                float shock = _shocks[i].magnitude;
                _camera.AddBlast(shock, _shocks[i] / shock);
                _rumble = Mathf.Min(1f, _rumble + shock);
                _pending--;
                _shocks[i] = _shocks[_pending];
                _waits[i] = _waits[_pending];
            }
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
