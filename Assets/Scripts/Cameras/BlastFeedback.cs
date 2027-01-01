using JetWars.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JetWars.Cameras
{
    /// <summary>
    /// Makes explosions felt when their pressure wave arrives: a hard push of the camera, a jolt of
    /// the jet model, rumble, splinters racing past, and trembling in the torn air afterwards.
    /// Only the picture moves. Flight path and aim stay as they are.
    /// </summary>
    [RequireComponent(typeof(ChaseCamera))]
    public sealed class BlastFeedback : MonoBehaviour
    {
        [SerializeField] private ExplosionDirector explosions;
        [Tooltip("Strength of the shaking after explosions, felt up to 1500 m. 0 switches it off, gamepad included.")]
        [SerializeField, Range(0f, 2f)] private float explosionShake = 1f;
        [SerializeField, Range(0f, 1f)] private float gamepadRumble = 0.8f;
        [Tooltip("The jet's model. It is jolted, the jet itself flies on undisturbed.")]
        [SerializeField] private Transform jetModel;
        [Tooltip("Degrees the model is thrown about by a close explosion.")]
        [SerializeField, Range(0f, 15f)] private float jetJolt = 7f;
        [Tooltip("Trembling while flying through smoke and hot air (metres).")]
        [SerializeField, Range(0f, 0.5f)] private float smokeTremble = 0.16f;

        private ChaseCamera _camera;
        private const int MaxPending = 16;
        private readonly Vector3[] _shocks = new Vector3[MaxPending]; // direction, length is the strength
        private readonly float[] _waits = new float[MaxPending];
        private int _pending;
        private float _rumble, _jolt, _joltTime, _joltSide;
        private Quaternion _modelRest = Quaternion.identity;
        private Gamepad _pad;

        private void Awake()
        {
            _camera = GetComponent<ChaseCamera>();
            if (jetModel != null) _modelRest = jetModel.localRotation;
        }

        private void OnEnable()
        {
            if (explosions != null) explosions.Exploded += OnExploded;
        }

        private void OnDisable()
        {
            if (explosions != null) explosions.Exploded -= OnExploded;
            StopRumble();
            _jolt = 0f;
            if (jetModel != null) jetModel.localRotation = _modelRest;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) StopRumble();
        }

        private void OnExploded(Blast blast)
        {
            Vector3 away = transform.position - blast.Position;
            float shock = BlastRules.Shake(blast.Shake, away.magnitude / BlastRules.ShakeReach(blast.FireSize)) * explosionShake;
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
                Arrive(_shocks[i]);
                _pending--;
                _shocks[i] = _shocks[_pending];
                _waits[i] = _waits[_pending];
            }
            float tremble = explosions != null && explosionShake > 0f ? explosions.TrembleAt(transform.position) * Mathf.Min(1f, explosionShake) : 0f;
            _camera.Tremble = tremble * smokeTremble;
            JoltModel(Time.deltaTime);

            _rumble = Mathf.Max(0f, _rumble - (0.35f + 1.6f * _rumble) * Time.unscaledDeltaTime);
            Rumble(Mathf.Max(_rumble, tremble * 0.25f));
        }

        private void Arrive(Vector3 push)
        {
            float shock = push.magnitude;
            Vector3 away = push / shock;
            _camera.AddBlast(shock, away);
            _rumble = Mathf.Min(1f, _rumble + shock);
            _jolt = Mathf.Min(1f, _jolt + shock);
            _joltTime = 0f;
            _joltSide = Vector3.Dot(away, transform.right) < 0f ? -1f : 1f;
            if (shock > 0.55f) explosions.SparksAhead(transform.position, transform.forward, away, shock);
        }

        /// <summary>A dying swing: first away from the blast, then back and forth.</summary>
        private void JoltModel(float dt)
        {
            if (jetModel == null || _jolt <= 0f) return;
            _joltTime += dt;
            float swing = _jolt * _jolt * jetJolt * Mathf.Exp(-3.2f * _joltTime);
            if (swing < 0.02f)
            {
                _jolt = 0f;
                jetModel.localRotation = _modelRest;
                return;
            }
            float roll = -_joltSide * Mathf.Cos(_joltTime * 15f) * Mathf.Clamp01(_joltTime * 14f), pitch = Mathf.Sin(_joltTime * 21f) * 0.35f;
            jetModel.localRotation = _modelRest * Quaternion.Euler(pitch * swing, 0f, roll * swing);
        }

        /// <summary>The heavy motor carries the long fade, the light one only the hit itself.</summary>
        private void Rumble(float strength)
        {
            if (strength < 0.02f || gamepadRumble <= 0f || Time.timeScale <= 0f)
            {
                if (_pad != null) StopMotors();
                return;
            }
            if (_pad != Gamepad.current)
            {
                StopMotors();
                _pad = Gamepad.current;
            }
            _pad?.SetMotorSpeeds(Mathf.Sqrt(strength) * gamepadRumble, strength * strength * gamepadRumble);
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
