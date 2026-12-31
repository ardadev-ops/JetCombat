using JetWars.Flight;
using UnityEngine;

namespace JetWars.Cameras
{
    /// <summary>
    /// Third-person chase camera for the jet. Follows with a little lag, only
    /// partially rolls with the aircraft and widens the field of view with speed.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ChaseCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Rigidbody targetBody;

        [Header("Rig")]
        [Tooltip("Camera offset in the jet's local space (x = right, y = up, z = forward).")]
        [SerializeField] private Vector3 offset = new Vector3(0f, 4.5f, -17f);
        [Tooltip("How far in front of the jet the camera looks (metres).")]
        [SerializeField] private float lookAhead = 80f;

        [Header("Smoothing")]
        [SerializeField] private float positionSmoothTime = 0.12f;
        [Tooltip("How quickly the camera rotation catches up (higher = tighter).")]
        [SerializeField] private float rotationSharpness = 10f;
        [Tooltip("0 = camera stays perfectly level, 1 = camera rolls fully with the jet.")]
        [SerializeField, Range(0f, 1f)] private float rollFollow = 0.25f;

        [Header("Field of view")]
        [SerializeField] private float baseFov = 60f;
        [Tooltip("Field of view while the aim button (right mouse / LT) is held.")]
        [SerializeField] private float aimFov = 36f;
        [Tooltip("Extra degrees of FOV per m/s of speed.")]
        [SerializeField] private float fovPerSpeed = 0.03f;
        [SerializeField] private float maxSpeedForFov = 500f;
        [SerializeField] private float fovSharpness = 6f;

        [Header("G-force")]
        [Tooltip("Fraction the field of view narrows at high G (0 = off). Gives a light tunnel-vision feel in hard turns.")]
        [SerializeField, Range(0f, 0.25f)] private float highGFovNarrowing = 0.1f;
        [Tooltip("Additional FOV narrowing at full G-blackout (0 = off).")]
        [SerializeField, Range(0f, 0.25f)] private float blackoutFovNarrowing = 0.12f;

        [Header("Weapon recoil")]
        [Tooltip("Backwards/upwards camera kick per cannon shot (metres).")]
        [SerializeField, Min(0f)] private float recoilKick = 0.22f;
        [Tooltip("Small pitch kick per shot (degrees).")]
        [SerializeField, Min(0f)] private float recoilPitch = 0.35f;
        [Tooltip("How quickly the recoil settles (per second).")]
        [SerializeField, Min(1f)] private float recoilRecovery = 14f;
        [Tooltip("Cap on accumulated recoil while firing continuously.")]
        [SerializeField, Range(0.2f, 3f)] private float recoilMax = 1.2f;

        private Camera _camera;
        private JetInputReader _input;
        private JetFlightModel _flight;
        private Vector3 _smoothedPosition;
        private Vector3 _positionVelocity;
        private float _recoil;
        private float _recoilImpulse;

        public Transform Target => target;

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            targetBody = newTarget != null ? newTarget.GetComponent<Rigidbody>() : null;
            _input = newTarget != null ? newTarget.GetComponent<JetInputReader>() : null;
            _flight = newTarget != null ? newTarget.GetComponent<JetFlightModel>() : null;
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (target != null && targetBody == null) targetBody = target.GetComponent<Rigidbody>();
            if (target != null && _input == null) _input = target.GetComponent<JetInputReader>();
            if (target != null && _flight == null) _flight = target.GetComponent<JetFlightModel>();
        }

        private void Start()
        {
            SnapToTarget();
        }

        /// <summary>Adds a short camera kick when the cannon fires.</summary>
        public void AddRecoil(float strength = 1f)
        {
            _recoil = Mathf.Min(recoilMax, _recoil + Mathf.Max(0f, strength));
        }

        /// <summary>Jump straight to the ideal camera pose (after spawn/respawn).</summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            if (_camera == null) _camera = GetComponent<Camera>();
            _recoil = 0f;
            _recoilImpulse = 0f;

            _smoothedPosition = IdealPosition();
            _positionVelocity = Vector3.zero;
            transform.position = _smoothedPosition;

            Vector3 lookAt = target.position + target.forward * lookAhead;
            Vector3 up = Vector3.Slerp(Vector3.up, target.up, rollFollow);
            if (up.sqrMagnitude < 0.001f) up = Vector3.up;
            transform.rotation = Quaternion.LookRotation(lookAt - transform.position, up);

            _camera.fieldOfView = baseFov;
        }

        /// <summary>
        /// Camera offset plus a velocity lead that cancels the steady-state lag of
        /// SmoothDamp, so the jet keeps the same size on screen at any speed.
        /// </summary>
        private Vector3 IdealPosition()
        {
            Vector3 position = target.TransformPoint(offset);
            if (targetBody != null) position += targetBody.linearVelocity * positionSmoothTime;
            return position;
        }

        private void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Recoil decays smoothly; a fast attack on each shot and slower release give
            // a punchy kick without shaking the view apart at full fire rate.
            _recoil = Mathf.Max(0f, _recoil - recoilRecovery * dt);
            float kick = Mathf.Max(0f, _recoil - _recoilImpulse);
            _recoilImpulse = Mathf.Lerp(_recoilImpulse, _recoil, 1f - Mathf.Exp(-recoilRecovery * 1.6f * dt));
            float punch = Mathf.Max(kick, _recoil * 0.35f);

            Vector3 desiredPosition = IdealPosition();
            _smoothedPosition = Vector3.SmoothDamp(_smoothedPosition, desiredPosition, ref _positionVelocity, positionSmoothTime, Mathf.Infinity, dt);
            Vector3 recoilOffset = (-target.forward * 0.75f + target.up * 0.25f) * recoilKick * punch;
            transform.position = _smoothedPosition + recoilOffset;

            Vector3 lookAt = target.position + target.forward * lookAhead;
            Vector3 up = Vector3.Slerp(Vector3.up, target.up, rollFollow);
            if (up.sqrMagnitude < 0.001f) up = Vector3.up;
            Quaternion desiredRotation = Quaternion.LookRotation(lookAt - transform.position, up);
            float rotationBlend = 1f - Mathf.Exp(-rotationSharpness * dt);
            Quaternion recoilRotation = Quaternion.Euler(-recoilPitch * punch, 0f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotationBlend) * recoilRotation;

            float speed = targetBody != null ? targetBody.linearVelocity.magnitude : 0f;
            float speedFov = Mathf.Clamp(speed, 0f, maxSpeedForFov) * fovPerSpeed;
            bool aiming = _input != null && _input.AimHeld;
            float targetFov = aiming ? aimFov + speedFov * 0.25f : baseFov + speedFov;

            // Light tunnel vision from about 4 G upward, plus the sustained blackout effect.
            float gStress = _flight != null ? Mathf.Clamp01((_flight.GLoad - 4f) / 5f) : 0f;
            float blackout = _flight != null ? Mathf.Clamp01(_flight.GBlackout) : 0f;
            targetFov *= 1f - Mathf.Clamp01(gStress * highGFovNarrowing + blackout * blackoutFovNarrowing);

            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, 1f - Mathf.Exp(-fovSharpness * dt));
        }
    }
}
